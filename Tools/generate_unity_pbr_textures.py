#!/usr/bin/env python3
"""
Generate procedural PBR texture PNGs and crisp Vietnamese UI/screen textures
directly for the Unity 6 URP project (Assets/VungCachLy/Textures/PBR/).

Outputs per PBR set:
  <Name>_Albedo.png  (sRGB RGB)
  <Name>_Normal.png  (tangent-space OpenGL normal map, RGB)
  <Name>_Mask.png    (linear RGBA for Unity URP _MetallicGlossMap: R=Metal, G=AO, B=0, A=Smoothness)
And in Tools/.cache/:
  <Name>_MR.png      (linear RGB for glTF metallicRoughnessTexture: R=0, G=Roughness, B=Metallic)
"""
import math
import multiprocessing as mp
import os
import random
from array import array
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont, ImageMath

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets/VungCachLy/Textures/PBR"
CACHE = ROOT / "Tools/.cache"
GLB_CACHE = CACHE / "glb"
FONT_PATH = ROOT / "Assets/VungCachLy/Resources/VCLMenuFont.ttf"

OUT.mkdir(parents=True, exist_ok=True)
CACHE.mkdir(parents=True, exist_ok=True)
GLB_CACHE.mkdir(parents=True, exist_ok=True)

HERO_SETS = {
    "WoodFloor",
    "PlasterWall",
    "WalnutWood",
    "ConcreteRain",
    "QuartzCounter",
    "BrushedMetal",
}


def clamp01(x):
    return 0.0 if x < 0.0 else (1.0 if x > 1.0 else x)


def clamp255(x):
    xi = int(x)
    return 0 if xi < 0 else (255 if xi > 255 else xi)


def sstep(a, b, x):
    t = clamp01((x - a) / (b - a)) if b != a else 0.0
    return t * t * (3.0 - 2.0 * t)


def load_font(size):
    try:
        return ImageFont.truetype(str(FONT_PATH), size)
    except Exception:
        return ImageFont.load_default()


def hex_rgb(h):
    return (((h >> 16) & 255) / 255.0, ((h >> 8) & 255) / 255.0, (h & 255) / 255.0)


def tileable_noise_img(size, freq_x, freq_y, seed):
    """Fast seamlessly tileable value noise returning an 'L' PIL Image."""
    rng = random.Random(seed)
    fx = max(1, min(int(freq_x), size))
    fy = max(1, min(int(freq_y), size))
    grid = rng.randbytes(fx * fy)
    # Pad by 2 cells around edges for seamless bicubic filtering
    pw, ph = fx + 4, fy + 4
    padded = bytearray(pw * ph)
    for y in range(ph):
        sy = (y - 2) % fy
        row_off = y * pw
        srow = sy * fx
        for x in range(pw):
            sx = (x - 2) % fx
            padded[row_off + x] = grid[srow + sx]
    im = Image.frombytes("L", (pw, ph), bytes(padded))
    scale_x = size / fx
    scale_y = size / fy
    up = im.resize(
        (int(round(pw * scale_x)), int(round(ph * scale_y))),
        Image.Resampling.BICUBIC,
    )
    ox = int(round(2 * scale_x))
    oy = int(round(2 * scale_y))
    return up.crop((ox, oy, ox + size, oy + size))


def tileable_noise_bytes(size, freq_x, freq_y, seed):
    return tileable_noise_img(size, freq_x, freq_y, seed).tobytes()


def tileable_fbm_img(size, base_fx, base_fy, octaves, seed, persistence=0.5):
    """Seamless multi-octave fBm computed in C via Pillow ImageMath, returned as 'F' in [0, 1]."""
    acc = None
    amp = 0.5
    norm = 0.0
    fx, fy = base_fx, base_fy
    for i in range(octaves):
        layer = tileable_noise_img(size, fx, fy, seed + i * 37).convert("F")
        a = amp / 255.0
        if acc is None:
            acc = ImageMath.lambda_eval(lambda e, _a=a: e["l"] * _a, l=layer)
        else:
            acc = ImageMath.lambda_eval(lambda e, _a=a: e["acc"] + e["l"] * _a, acc=acc, l=layer)
        norm += amp
        amp *= persistence
        fx *= 2
        fy *= 2
    inv_n = 1.0 / norm
    return ImageMath.lambda_eval(lambda e, _k=inv_n: e["acc"] * _k, acc=acc)


def tileable_fbm(size, base_fx, base_fy, octaves, seed):
    """Return list of floats in [0,1] length size*size."""
    fimg = tileable_fbm_img(size, base_fx, base_fy, octaves, seed)
    buf = array("f")
    buf.frombytes(fimg.tobytes())
    return buf


def _img_clamp01_to_L(img_f):
    return ImageMath.lambda_eval(lambda e: e["x"] * 255.0, x=img_f).convert("L")


def _wrap_draw(draw_fn, size):
    """Draw a tileable canvas by wrapping shapes at tile boundaries."""
    im = Image.new("L", (size, size), 0)
    d = ImageDraw.Draw(im)
    draw_fn(d, size)
    return im


def _seamless_micro_noise(size, seed, blur=0.0):
    """Fast tileable high-frequency noise in 'F' [0,1] via deterministic RNG + optional wrap blur."""
    rng = random.Random(seed)
    raw = Image.frombytes("L", (size, size), rng.randbytes(size * size))
    if blur > 0.0:
        # Tile 3x3 for seamless blur, crop center
        big = Image.new("L", (size * 3, size * 3))
        for oy in (0, size, size * 2):
            for ox in (0, size, size * 2):
                big.paste(raw, (ox, oy))
        raw = big.filter(ImageFilter.GaussianBlur(blur)).crop((size, size, size * 2, size * 2))
    return raw


def _f_to_normal_img(h_img_f, strength):
    """OpenGL (+Y up) seamless tangent-space normal map from float heightmap 'F' in [0, 1]."""
    sz = h_img_f.width
    s = float(strength) * (sz / 256.0)
    xp = ImageChops.offset(h_img_f, -1, 0)
    xm = ImageChops.offset(h_img_f, 1, 0)
    yp = ImageChops.offset(h_img_f, 0, -1)
    ym = ImageChops.offset(h_img_f, 0, 1)
    # Match exact sign convention: dx = (h[x+1]-h[x-1])*s, dy = -(h[y+1]-h[y-1])*s, n=(-dx,-dy,1)
    dx = ImageMath.lambda_eval(lambda e, _s=s: (e["xp"] - e["xm"]) * _s, xp=xp, xm=xm)
    dy = ImageMath.lambda_eval(lambda e, _s=s: (e["ym"] - e["yp"]) * _s, yp=yp, ym=ym)
    inv_l = ImageMath.lambda_eval(
        lambda e: 127.5 / ((e["dx"] * e["dx"] + e["dy"] * e["dy"] + 1.0) ** 0.5),
        dx=dx,
        dy=dy,
    )
    r = ImageMath.lambda_eval(lambda e: (-e["dx"]) * e["il"] + 127.5, dx=dx, il=inv_l).convert("L")
    g = ImageMath.lambda_eval(lambda e: (-e["dy"]) * e["il"] + 127.5, dy=dy, il=inv_l).convert("L")
    b = ImageMath.lambda_eval(lambda e: e["il"] + 127.5, il=inv_l).convert("L")
    return Image.merge("RGB", (r, g, b))


def _save_png(img, path):
    img.save(path, compress_level=4)


def height_to_normal_png(hgt, size, strength, out_path):
    """Sobel tangent-space OpenGL normal map (Y+ up)."""
    if isinstance(hgt, Image.Image):
        hf = hgt.convert("F")
    else:
        arr = hgt if isinstance(hgt, array) and hgt.typecode == "f" else array("f", hgt)
        hf = Image.frombytes("F", (size, size), arr.tobytes())
    _save_png(_f_to_normal_img(hf, strength), out_path)


def _save_pbr_images(name, albedo_im, hgt_f, rough_f, metal_f, ao_f=None, normal_strength=2.2):
    """Fast C-level save of Albedo, OpenGL Normal, Unity Mask (R=M,G=AO,B=0,A=1-R), glTF MR (R=0,G=R,B=M)."""
    sz = albedo_im.width
    norm_im = _f_to_normal_img(hgt_f, normal_strength)
    m_L = _img_clamp01_to_L(metal_f)
    r_L = _img_clamp01_to_L(rough_f)
    sm_L = ImageChops.invert(r_L)
    ao_L = Image.new("L", (sz, sz), 255) if ao_f is None else _img_clamp01_to_L(ao_f)
    zero_L = Image.new("L", (sz, sz), 0)

    mask_im = Image.merge("RGBA", (m_L, ao_L, zero_L, sm_L))
    mr_im = Image.merge("RGB", (zero_L, r_L, m_L))

    _save_png(albedo_im, OUT / f"{name}_Albedo.png")
    _save_png(norm_im, OUT / f"{name}_Normal.png")
    _save_png(mask_im, OUT / f"{name}_Mask.png")
    _save_png(mr_im, CACHE / f"{name}_MR.png")

    # Write crisp 512x512 GLB-embedded copies for 1024x1024 hero sets to keep GLBs lean
    if name in HERO_SETS and sz > 512:
        gsz = (512, 512)
        _save_png(albedo_im.resize(gsz, Image.Resampling.LANCZOS), GLB_CACHE / f"{name}_Albedo.png")
        _save_png(norm_im.resize(gsz, Image.Resampling.LANCZOS), GLB_CACHE / f"{name}_Normal.png")
        _save_png(mr_im.resize(gsz, Image.Resampling.LANCZOS), GLB_CACHE / f"{name}_MR.png")


def save_pbr(name, size, col_rgb, hgt, rough, metal, ao=None, normal_strength=2.2):
    n = size * size
    albedo = bytearray(n * 3)
    mask = bytearray(n * 4)
    mr = bytearray(n * 3)
    for i in range(n):
        c3 = i * 3
        albedo[c3] = clamp255(col_rgb[c3] * 255.0)
        albedo[c3 + 1] = clamp255(col_rgb[c3 + 1] * 255.0)
        albedo[c3 + 2] = clamp255(col_rgb[c3 + 2] * 255.0)
        r = clamp01(rough[i])
        m = clamp01(metal[i])
        a = 1.0 if ao is None else clamp01(ao[i])
        j = i * 4
        mask[j] = clamp255(m * 255.0)
        mask[j + 1] = clamp255(a * 255.0)
        mask[j + 2] = 0
        mask[j + 3] = clamp255((1.0 - r) * 255.0)
        mr[c3] = 0
        mr[c3 + 1] = clamp255(r * 255.0)
        mr[c3 + 2] = clamp255(m * 255.0)
    _save_png(Image.frombytes("RGB", (size, size), bytes(albedo)), OUT / f"{name}_Albedo.png")
    height_to_normal_png(hgt, size, normal_strength, OUT / f"{name}_Normal.png")
    _save_png(Image.frombytes("RGBA", (size, size), bytes(mask)), OUT / f"{name}_Mask.png")
    _save_png(Image.frombytes("RGB", (size, size), bytes(mr)), CACHE / f"{name}_MR.png")


def hash2(x, y, s=0):
    h = (x * 374761393 + y * 668265263 + s * 1442695041) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFFFFFF) / 4294967296.0


def gen_wood_floor():
    """1024x1024 multi-plank warm Indochine oak floor with bevels, cathedral grain, pores, knots & wear."""
    sz = 1024
    rows, cols = 8, 3
    rng = random.Random(205)

    # Precompute tileable wood noise maps at C speed
    warp_macro = tileable_fbm_img(sz, 3, 24, 4, 5)
    pores_fine = tileable_fbm_img(sz, 8, 256, 3, 17)
    pores_ultra = tileable_noise_img(sz, 24, 512, 23).convert("F")
    scuff = tileable_fbm_img(sz, 12, 12, 3, 29)

    # Create seamless per-plank layout + bevel/gap + hue/value maps in fast 1D/draw ops
    gap_im = Image.new("L", (sz, sz), 255)
    bevel_im = Image.new("L", (sz, sz), 255)
    pid_im = Image.new("L", (sz, sz), 128)
    knot_im = Image.new("L", (sz, sz), 0)
    shift_im = Image.new("L", (sz, sz), 0)
    dg = ImageDraw.Draw(gap_im)
    db = ImageDraw.Draw(bevel_im)
    dp = ImageDraw.Draw(pid_im)
    dk = ImageDraw.Draw(knot_im)
    ds = ImageDraw.Draw(shift_im)

    rh = sz // rows
    cw = sz // cols
    for r in range(rows):
        y0, y1 = r * rh, (r + 1) * rh
        off = int(hash2(r, 7, 3) * sz) % sz
        for c in range(-1, cols + 1):
            x0 = (c * cw + off) % sz
            pid_val = hash2(r, c % cols, 11)
            tone_byte = int(50 + pid_val * 155)
            phase_byte = int(pid_val * 255)
            # Draw wrapped segments if plank crosses seam
            segs = [(x0, x0 + cw)] if x0 + cw <= sz else [(x0, sz), (0, x0 + cw - sz)]
            for sx0, sx1 in segs:
                dp.rectangle((sx0, y0, sx1 - 1, y1 - 1), fill=tone_byte)
                ds.rectangle((sx0, y0, sx1 - 1, y1 - 1), fill=phase_byte)
            # Crisp dark V-groove seams (horizontal + butt joint)
            for k in range(2):
                dg.line((0, y0 + k, sz - 1, y0 + k), fill=40 + k * 70)
                dg.line((0, y1 - 1 - k, sz - 1, y1 - 1 - k), fill=40 + k * 70)
                bx_l = (x0 + k) % sz
                bx_r = (x0 - 1 - k) % sz
                dg.line((bx_l, y0, bx_l, y1 - 1), fill=45 + k * 80)
                dg.line((bx_r, y0, bx_r, y1 - 1), fill=45 + k * 80)
            # Subtle plank bevel slope
            for k in range(6):
                bv = int(60 + (k / 5.0) * 195)
                db.line((0, y0 + k, sz - 1, y0 + k), fill=bv)
                db.line((0, y1 - 1 - k, sz - 1, y1 - 1 - k), fill=bv)
                bx_l = (x0 + k) % sz
                bx_r = (x0 - 1 - k) % sz
                db.line((bx_l, y0, bx_l, y1 - 1), fill=bv)
                db.line((bx_r, y0, bx_r, y1 - 1), fill=bv)
            # Realistic knots with elliptical halo on ~45% of planks
            if rng.random() < 0.48:
                kx = (x0 + rng.randint(48, cw - 48)) % sz
                ky = y0 + rng.randint(24, rh - 24)
                krx = rng.randint(10, 22)
                kry = rng.randint(5, 11)
                for ox in (-sz, 0, sz):
                    if -40 <= kx + ox <= sz + 40:
                        dk.ellipse((kx + ox - krx * 1.9, ky - kry * 1.9, kx + ox + krx * 1.9, ky + kry * 1.9), fill=110)
                        dk.ellipse((kx + ox - krx, ky - kry, kx + ox + krx, ky + kry), fill=225)
                        dk.ellipse((kx + ox - krx // 2, ky - kry // 2, kx + ox + krx // 2, ky + kry // 2), fill=255)

    knot_im = knot_im.filter(ImageFilter.GaussianBlur(2.2))
    gap_f = gap_im.filter(ImageFilter.GaussianBlur(0.8)).convert("F")
    bevel_f = bevel_im.filter(ImageFilter.GaussianBlur(1.4)).convert("F")

    # Fine horizontal scratch streaks across floor
    scratch_im = Image.new("L", (sz, sz), 0)
    dsc = ImageDraw.Draw(scratch_im)
    for _ in range(95):
        sy = rng.randint(0, sz - 1)
        sx = rng.randint(0, sz - 1)
        ln = rng.randint(36, 210)
        val = rng.randint(35, 95)
        for ox in (0, -sz):
            dsc.line((sx + ox, sy, sx + ox + ln, sy + rng.randint(-2, 2)), fill=val, width=1)

    # Cathedral growth ring phase field computed swiftly row-wise via bytes buffer
    # (sin(v * rows * 10 + warp * 11 + phase * 18) -> sharp rich oak bands)
    wm = array("f")
    wm.frombytes(warp_macro.tobytes())
    pf = array("f")
    pf.frombytes(pores_fine.tobytes())
    pu_b = pores_ultra.tobytes()
    sc_f = array("f")
    sc_f.frombytes(scuff.tobytes())
    pid_b = pid_im.tobytes()
    sh_b = shift_im.tobytes()
    kn_b = knot_im.tobytes()
    gap_b = gap_f.tobytes()
    bev_b = bevel_f.tobytes()
    scr_b = scratch_im.tobytes()
    pu_f = array("f")
    pu_f.frombytes(pu_b)
    gap_arr = array("f")
    gap_arr.frombytes(gap_b)
    bev_arr = array("f")
    bev_arr.frombytes(bev_b)

    B = hex_rgb(0x734926)
    C = hex_rgb(0xCAA06E)
    D = hex_rgb(0x9F7143)
    n = sz * sz
    albedo = bytearray(n * 3)
    hgt = array("f", [0.0]) * n
    rgh = array("f", [0.0]) * n
    met = array("f", [0.0]) * n
    ao = array("f", [1.0]) * n

    sin = math.sin
    inv255 = 1.0 / 255.0
    freq_v = rows * 10.5 * math.pi
    for y in range(sz):
        v = (y + 0.5) / sz
        vb = v * freq_v
        row_off = y * sz
        for x in range(sz):
            i = row_off + x
            w = wm[i]
            p = pf[i]
            u_pore = pu_f[i] * inv255
            pid = pid_b[i] * inv255
            ph = sh_b[i] * inv255
            kn = kn_b[i] * inv255
            sc = sc_f[i]
            # Cathedral wavy ring + sharp latewood line
            ring_arg = vb + w * 11.5 + ph * 19.0 + kn * 4.5 + p * 1.4
            ring_s = sin(ring_arg) * 0.5 + 0.5
            ring_sharp = ring_s * ring_s
            pore_groove = 1.0 if u_pore < 0.23 else (u_pore - 0.23) * 0.4 + 0.69
            t = 0.22 + pid * 0.36 + (ring_sharp - 0.5) * 0.30 + (p - 0.5) * 0.24 + (sc - 0.5) * 0.12
            if t < 0.0: t = 0.0
            elif t > 1.0: t = 1.0
            if t < 0.5:
                k = t * 2.0
                r = B[0] + (D[0] - B[0]) * k
                g = B[1] + (D[1] - B[1]) * k
                bl = B[2] + (D[2] - B[2]) * k
            else:
                k = (t - 0.5) * 2.0
                r = D[0] + (C[0] - D[0]) * k
                g = D[1] + (C[1] - D[1]) * k
                bl = D[2] + (C[2] - D[2]) * k
            # Subtle pore darkening & warm plank shift
            p_dark = 0.88 + 0.12 * pore_groove
            if kn > 0.18:
                kd = min(0.55, (kn - 0.18) * 0.72)
                p_dark *= 1.0 - kd
            gap = gap_arr[i] * inv255
            bev = bev_arr[i] * inv255
            scr = scr_b[i] * inv255
            shade = (0.36 + 0.64 * gap) * p_dark * (1.0 + scr * 0.12)
            c3 = i * 3
            albedo[c3] = clamp255(r * shade * 255.0)
            albedo[c3 + 1] = clamp255(g * shade * (0.97 + 0.03 * gap) * 255.0)
            albedo[c3 + 2] = clamp255(bl * shade * (0.93 + 0.07 * gap) * 255.0)
            hgt[i] = bev * 0.55 + gap * 0.25 + ring_sharp * 0.07 + p * 0.08 + pore_groove * 0.05 - kn * 0.08 - scr * 0.05
            rg = 0.28 + (1.0 - gap) * 0.52 + (1.0 - pore_groove) * 0.12 + (p - 0.5) * 0.14 + (sc - 0.5) * 0.12 + scr * 0.18 + pid * 0.07
            rgh[i] = 0.16 if rg < 0.16 else (0.92 if rg > 0.92 else rg)
            ao[i] = 0.48 + 0.52 * (gap * 0.7 + bev * 0.3)

    _save_pbr_images(
        "WoodFloor",
        Image.frombytes("RGB", (sz, sz), bytes(albedo)),
        Image.frombytes("F", (sz, sz), hgt.tobytes()),
        Image.frombytes("F", (sz, sz), rgh.tobytes()),
        Image.frombytes("F", (sz, sz), met.tobytes()),
        Image.frombytes("F", (sz, sz), ao.tobytes()),
        normal_strength=2.6,
    )


def gen_plaster_wall():
    """1024x1024 hand-troweled Vietnamese lime plaster with sweeps, stipple, micro-crazing & age mottling."""
    sz = 1024
    rng = random.Random(1010)
    low = tileable_fbm_img(sz, 3, 3, 4, 101)
    mid = tileable_fbm_img(sz, 16, 16, 4, 102)
    stipple = _seamless_micro_noise(sz, 103, blur=0.55).convert("F")
    stipple = ImageMath.lambda_eval(lambda e: e["s"] * (1.0 / 255.0), s=stipple)

    # Trowel curved arc sweeps (wrapped seamlessly across tile boundaries)
    trowel_im = Image.new("L", (sz, sz), 128)
    dt = ImageDraw.Draw(trowel_im)
    for _ in range(110):
        cx = rng.randint(0, sz - 1)
        cy = rng.randint(0, sz - 1)
        rad = rng.randint(65, 190)
        a0 = rng.randint(0, 360)
        a1 = a0 + rng.randint(45, 130)
        w = rng.randint(6, 22)
        hi = rng.randint(145, 200)
        lo = rng.randint(70, 110)
        for ox in (-sz, 0, sz):
            for oy in (-sz, 0, sz):
                x, y = cx + ox, cy + oy
                if -rad - 24 <= x <= sz + rad + 24 and -rad - 24 <= y <= sz + rad + 24:
                    dt.arc((x - rad, y - rad, x + rad, y + rad), a0, a1, fill=hi, width=w)
                    dt.arc((x - rad - 3, y - rad - 3, x + rad - 3, y + rad - 3), a0, a1, fill=lo, width=max(2, w // 3))
    trowel_im = trowel_im.filter(ImageFilter.GaussianBlur(4.0))

    # Hairline age micro-crazing cracks
    crack_im = Image.new("L", (sz, sz), 0)
    dc = ImageDraw.Draw(crack_im)
    for _ in range(16):
        px, py = rng.uniform(0, sz), rng.uniform(0, sz)
        ang = rng.uniform(0, math.tau)
        pts = [(px, py)]
        for _step in range(rng.randint(8, 22)):
            ang += rng.uniform(-0.45, 0.45)
            ln = rng.uniform(8, 22)
            px += math.cos(ang) * ln
            py += math.sin(ang) * ln
            pts.append((px, py))
        val = rng.randint(90, 185)
        for ox in (-sz, 0, sz):
            for oy in (-sz, 0, sz):
                shifted = [(x + ox, y + oy) for x, y in pts]
                if any(-20 <= x <= sz + 20 and -20 <= y <= sz + 20 for x, y in shifted):
                    dc.line(shifted, fill=val, width=1)
    crack_f = ImageMath.lambda_eval(lambda e: e["c"] * (1.0 / 255.0), c=crack_im.convert("F"))
    trowel_f = ImageMath.lambda_eval(lambda e: e["t"] * (1.0 / 255.0), t=trowel_im.convert("F"))

    # Combine height, AO, albedo, roughness in C via ImageMath
    hgt_f = ImageMath.lambda_eval(
        lambda e: e["low"] * 0.22 + e["mid"] * 0.24 + e["tr"] * 0.30 + e["st"] * 0.24 - e["cr"] * 0.38,
        low=low,
        mid=mid,
        tr=trowel_f,
        st=stipple,
        cr=crack_f,
    )
    ao_f = ImageMath.lambda_eval(
        lambda e: 0.86 + e["tr"] * 0.14 - e["cr"] * 0.28,
        tr=trowel_f,
        cr=crack_f,
    )
    rgh_f = ImageMath.lambda_eval(
        lambda e: 0.78 + (e["mid"] - 0.5) * 0.10 + (e["st"] - 0.5) * 0.10 + (e["tr"] - 0.5) * 0.08 + e["cr"] * 0.12,
        mid=mid,
        st=stipple,
        tr=trowel_f,
        cr=crack_f,
    )
    met_f = Image.new("F", (sz, sz), 0.0)
    k_f = ImageMath.lambda_eval(
        lambda e: 0.92 + (e["low"] - 0.5) * 0.11 + (e["mid"] - 0.5) * 0.07 + (e["tr"] - 0.5) * 0.06 + (e["st"] - 0.5) * 0.05 - e["cr"] * 0.16,
        low=low,
        mid=mid,
        tr=trowel_f,
        st=stipple,
        cr=crack_f,
    )
    c = hex_rgb(0xE6DFD1)
    r_im = ImageMath.lambda_eval(lambda e, _v=c[0] * 255.0: e["k"] * _v, k=k_f).convert("L")
    g_im = ImageMath.lambda_eval(lambda e, _v=c[1] * 255.0: e["k"] * _v, k=k_f).convert("L")
    b_im = ImageMath.lambda_eval(lambda e, _v=c[2] * 255.0: e["k"] * _v, k=k_f).convert("L")
    _save_pbr_images("PlasterWall", Image.merge("RGB", (r_im, g_im, b_im)), hgt_f, rgh_f, met_f, ao_f, normal_strength=0.72)


def gen_porcelain_tile():
    sz = 512
    w = tileable_fbm(sz, 4, 4, 4, 21)
    tone_n = tileable_fbm(sz, 8, 8, 3, 7)
    c = hex_rgb(0xDBD8D2)
    col = array("f", [0.0] * (sz * sz * 3))
    hgt = array("f", [0.0] * (sz * sz))
    rgh = array("f", [0.0] * (sz * sz))
    met = array("f", [0.0] * (sz * sz))
    ao = array("f", [1.0] * (sz * sz))
    for y in range(sz):
        v = (y + 0.5) / sz
        fy = (v * 2.0) % 1.0
        ey = min(fy, 1.0 - fy)
        for x in range(sz):
            u = (x + 0.5) / sz
            fx = (u * 2.0) % 1.0
            e = min(fx, 1.0 - fx, ey)
            i = y * sz + x
            wv = w[i]
            vein = (1.0 - abs(math.sin((u * 3.0 + v * 2.0 + wv * 3.2) * math.tau))) ** 12
            tone = 0.95 + (tone_n[i] - 0.5) * 0.08 - vein * 0.20
            g = sstep(0.0, 0.008, e)
            gs = 0.58 + 0.42 * g
            c3 = i * 3
            col[c3] = c[0] * tone * gs
            col[c3 + 1] = c[1] * tone * gs
            col[c3 + 2] = c[2] * tone * 1.015 * gs
            hgt[i] = g
            rgh[i] = 0.14 + (1.0 - g) * 0.62 + vein * 0.06
            ao[i] = 0.62 + 0.38 * g
    save_pbr("PorcelainTile", sz, col, hgt, rgh, met, ao, 1.8)


def gen_gach_bong():
    sz = 512
    wear = tileable_fbm(sz, 16, 16, 3, 44)
    cream = hex_rgb(0xEAE0C8)
    teal = hex_rgb(0x2E6E6B)
    terra = hex_rgb(0xB4553A)
    navy = hex_rgb(0x223248)
    grout = hex_rgb(0xC9C0AE)
    col = array("f", [0.0] * (sz * sz * 3))
    hgt = array("f", [0.0] * (sz * sz))
    rgh = array("f", [0.0] * (sz * sz))
    met = array("f", [0.0] * (sz * sz))
    ao = array("f", [1.0] * (sz * sz))
    n = 4.0
    for y in range(sz):
        v = (y + 0.5) / sz
        fy = (v * n) % 1.0
        b = fy * 2.0 - 1.0
        ab = abs(b)
        cy = 1.0 - ab
        for x in range(sz):
            u = (x + 0.5) / sz
            fx = (u * n) % 1.0
            a = fx * 2.0 - 1.0
            aa = abs(a)
            cx = 1.0 - aa
            r = math.hypot(a, b)
            rc = math.hypot(cx, cy)
            e = min(fx, fy, 1.0 - fx, 1.0 - fy)
            c = cream
            if aa + ab < 0.42:
                c = terra
            elif aa + ab < 0.53:
                c = cream
            elif 0.55 < r < 0.78 and abs((math.atan2(b, a) * 4.0) % math.pi) < 0.95:
                c = teal
            if rc < 0.38:
                c = navy
            if rc < 0.24:
                c = cream
            if rc < 0.14:
                c = terra
            if 0.03 < e < 0.05:
                c = teal
            i = y * sz + x
            wn = wear[i]
            k = 0.93 + wn * 0.11
            g = sstep(0.0, 0.015, e)
            c3 = i * 3
            col[c3] = grout[0] * (1.0 - g) + c[0] * k * g
            col[c3 + 1] = grout[1] * (1.0 - g) + c[1] * k * g
            col[c3 + 2] = grout[2] * (1.0 - g) + c[2] * k * g
            hgt[i] = g * 0.9 + wn * 0.05
            rgh[i] = 0.22 + (1.0 - g) * 0.58 + wn * 0.12
            ao[i] = 0.65 + 0.35 * g
    save_pbr("GachBong", sz, col, hgt, rgh, met, ao, 2.5)


def gen_balcony_terrazzo():
    sz = 256
    pud = tileable_fbm(sz, 3, 3, 3, 88)
    speck = tileable_fbm(sz, 48, 48, 2, 89)
    c = hex_rgb(0x8D8A82)
    col = array("f", [0.0] * (sz * sz * 3))
    hgt = array("f", [0.0] * (sz * sz))
    rgh = array("f", [0.0] * (sz * sz))
    met = array("f", [0.0] * (sz * sz))
    ao = array("f", [1.0] * (sz * sz))
    rng = random.Random(71)
    for y in range(sz):
        fy = ((y + 0.5) / sz * 3.0) % 1.0
        ey = min(fy, 1.0 - fy)
        for x in range(sz):
            fx = ((x + 0.5) / sz * 3.0) % 1.0
            e = min(fx, 1.0 - fx, ey)
            i = y * sz + x
            chip = rng.random()
            a = pud[i]
            puddle = sstep(0.46, 0.62, a)
            wet_dark = 1.0 - puddle * 0.26
            k = (0.88 + (0.20 if chip > 0.87 else (-0.18 if chip < 0.08 else 0.0)) + (speck[i] - 0.5) * 0.12) * wet_dark
            g = sstep(0.0, 0.022, e)
            gs = 0.52 + 0.48 * g
            c3 = i * 3
            col[c3] = c[0] * k * gs
            col[c3 + 1] = c[1] * k * gs
            col[c3 + 2] = c[2] * k * gs * (1.0 + puddle * 0.04)
            hgt[i] = g * 0.88 + speck[i] * 0.08
            rgh[i] = (0.34 - puddle * 0.26) + (1.0 - g) * 0.35
            ao[i] = 0.6 + 0.4 * g
    save_pbr("BalconyTerrazzo", sz, col, hgt, rgh, met, ao, 2.2)


def gen_subway_tile():
    sz = 512
    var = tileable_fbm(sz, 8, 8, 2, 13)
    c = hex_rgb(0xEFEFE9)
    gr = hex_rgb(0xB4AFA4)
    col = array("f", [0.0] * (sz * sz * 3))
    hgt = array("f", [0.0] * (sz * sz))
    rgh = array("f", [0.0] * (sz * sz))
    met = array("f", [0.0] * (sz * sz))
    ao = array("f", [1.0] * (sz * sz))
    rows, cols = 8, 4
    for y in range(sz):
        v = (y + 0.5) / sz
        row = int(v * rows)
        fy = v * rows - row
        for x in range(sz):
            u = (x + 0.5) / sz
            uu = (u * cols + (row % 2) * 0.5) % cols
            fx = uu - int(uu)
            e = min(fx * 2.0, fy, (1.0 - fx) * 2.0, 1.0 - fy)
            bevel = sstep(0.0, 0.13, e)
            g = sstep(0.0, 0.032, e)
            tid = hash2(row, int(uu), 2)
            i = y * sz + x
            k = 0.94 + tid * 0.06 + (var[i] - 0.5) * 0.03
            c3 = i * 3
            col[c3] = c[0] * k * g + gr[0] * (1.0 - g)
            col[c3 + 1] = c[1] * k * g + gr[1] * (1.0 - g)
            col[c3 + 2] = c[2] * k * g + gr[2] * (1.0 - g)
            hgt[i] = bevel
            rgh[i] = 0.09 + (1.0 - g) * 0.72
            ao[i] = 0.65 + 0.35 * g
    save_pbr("SubwayTile", sz, col, hgt, rgh, met, ao, 3.8)


def gen_fabric(name, base_hex, scale=36, rough=0.92, seed=31):
    sz = 256
    fz = tileable_fbm(sz, 16, 16, 3, seed)
    c = hex_rgb(base_hex)
    col = array("f", [0.0] * (sz * sz * 3))
    hgt = array("f", [0.0] * (sz * sz))
    rgh = array("f", [0.0] * (sz * sz))
    met = array("f", [0.0] * (sz * sz))
    for y in range(sz):
        v = (y + 0.5) / sz
        wv = math.sin(v * scale * math.tau) * 0.5 + 0.5
        ry = int(v * scale * 2) & 1
        for x in range(sz):
            u = (x + 0.5) / sz
            wu = math.sin(u * scale * math.tau) * 0.5 + 0.5
            rx = int(u * scale * 2) & 1
            weave = wu * (1.0 if ry else 0.55) + wv * (0.55 if rx else 1.0)
            i = y * sz + x
            k = 0.80 + weave * 0.13 + (fz[i] - 0.5) * 0.16
            c3 = i * 3
            col[c3] = c[0] * k
            col[c3 + 1] = c[1] * k
            col[c3 + 2] = c[2] * k
            hgt[i] = weave * 0.45 + fz[i] * 0.3
            rgh[i] = rough
    save_pbr(name, sz, col, hgt, rgh, met, None, 1.9)


def gen_rug_indochine():
    sz = 512
    fz = tileable_fbm(sz, 32, 32, 3, 55)
    base = hex_rgb(0x36464F)
    ivory = hex_rgb(0xD8CCB2)
    rust = hex_rgb(0xA4553A)
    mustard = hex_rgb(0xC69A42)
    col = array("f", [0.0] * (sz * sz * 3))
    hgt = array("f", [0.0] * (sz * sz))
    rgh = array("f", [0.0] * (sz * sz))
    met = array("f", [0.0] * (sz * sz))
    for y in range(sz):
        v = (y + 0.5) / sz
        by = min(v, 1.0 - v)
        dy = abs(v - 0.5) * 2.0
        for x in range(sz):
            u = (x + 0.5) / sz
            bx = min(u, 1.0 - u)
            b = min(bx, by)
            c = base
            if b < 0.04:
                c = ivory
            elif b < 0.062:
                c = rust
            elif b < 0.078:
                c = ivory
            else:
                dx = abs(u - 0.5) * 2.0
                dm = dx * 0.8 + dy
                if abs(dm - 0.58) < 0.032:
                    c = mustard
                elif abs(dm - 0.48) < 0.016:
                    c = ivory
                elif dm < 0.27 and ((int(u * 38) + int(v * 38)) % 2 == 0):
                    c = rust
                elif dm > 0.72 and math.sin(u * 58.0) * math.sin(v * 58.0) > 0.82:
                    c = ivory
            i = y * sz + x
            wv = math.sin(u * 700.0) * math.sin(v * 700.0)
            k = 0.84 + fz[i] * 0.24 + wv * 0.03
            c3 = i * 3
            col[c3] = c[0] * k
            col[c3 + 1] = c[1] * k
            col[c3 + 2] = c[2] * k
            hgt[i] = fz[i] * 0.7 + wv * 0.2
            rgh[i] = 0.96
    save_pbr("RugIndochine", sz, col, hgt, rgh, met, None, 1.6)


def gen_walnut_wood():
    """1024x1024 rich dark walnut veneer with sweeping cathedral grain, fine open pores & satin bands."""
    sz = 1024
    rng = random.Random(610)
    warp = tileable_fbm_img(sz, 3, 2, 4, 61)
    fine = tileable_fbm_img(sz, 96, 6, 3, 62)
    pores = tileable_noise_img(sz, 512, 18, 63).convert("F")
    pores = ImageMath.lambda_eval(lambda e: e["p"] * (1.0 / 255.0), p=pores)
    band = tileable_fbm_img(sz, 2, 10, 2, 64)

    # Extra crisp vertical open-vessel pore flecks
    vessel_im = Image.new("L", (sz, sz), 0)
    dv = ImageDraw.Draw(vessel_im)
    for _ in range(1800):
        vx = rng.randint(0, sz - 1)
        vy = rng.randint(0, sz - 1)
        vl = rng.randint(10, 52)
        val = rng.randint(110, 235)
        for oy in (0, -sz):
            dv.line((vx, vy + oy, vx + rng.randint(-1, 1), vy + oy + vl), fill=val, width=1)
    vessel_f = ImageMath.lambda_eval(lambda e: e["v"] * (1.0 / 255.0), v=vessel_im.convert("F"))

    wm = array("f")
    wm.frombytes(warp.tobytes())
    ff = array("f")
    ff.frombytes(fine.tobytes())
    pf = array("f")
    pf.frombytes(pores.tobytes())
    vf = array("f")
    vf.frombytes(vessel_f.tobytes())
    bf = array("f")
    bf.frombytes(band.tobytes())

    A = hex_rgb(0x6B4226)
    B = hex_rgb(0x2A170D)
    C = hex_rgb(0x885834)
    n = sz * sz
    albedo = bytearray(n * 3)
    hgt = array("f", [0.0]) * n
    rgh = array("f", [0.0]) * n
    met = array("f", [0.0]) * n
    ao = array("f", [1.0]) * n
    sin = math.sin
    tau = math.tau

    for y in range(sz):
        row_off = y * sz
        for x in range(sz):
            u = (x + 0.5) / sz
            i = row_off + x
            ring = sin((u * 16.0 + wm[i] * 7.2 + ff[i] * 0.55) * tau) * 0.5 + 0.5
            ring_c = ring * ring * (3.0 - 2.0 * ring)
            vsl = vf[i]
            pr = pf[i]
            bd = bf[i]
            t = ring_c * 0.50 + ff[i] * 0.28 + wm[i] * 0.16 + (bd - 0.5) * 0.18
            if t < 0.0: t = 0.0
            elif t > 1.0: t = 1.0
            if t < 0.65:
                k = t / 0.65
                r = B[0] + (A[0] - B[0]) * k
                g = B[1] + (A[1] - B[1]) * k
                bl = B[2] + (A[2] - B[2]) * k
            else:
                k = (t - 0.65) / 0.35
                r = A[0] + (C[0] - A[0]) * k
                g = A[1] + (C[1] - A[1]) * k
                bl = A[2] + (C[2] - A[2]) * k
            dark = 1.0 - vsl * 0.30 - (0.14 if pr < 0.18 else 0.0)
            c3 = i * 3
            albedo[c3] = clamp255(r * dark * 255.0)
            albedo[c3 + 1] = clamp255(g * dark * 255.0)
            albedo[c3 + 2] = clamp255(bl * dark * 255.0)
            hgt[i] = ring_c * 0.22 + ff[i] * 0.28 + pr * 0.16 - vsl * 0.42
            rgh[i] = 0.36 + (1.0 - ring_c) * 0.10 + vsl * 0.24 + (ff[i] - 0.5) * 0.10
            ao[i] = 1.0 - vsl * 0.32 - (0.12 if pr < 0.18 else 0.0)

    _save_pbr_images(
        "WalnutWood",
        Image.frombytes("RGB", (sz, sz), bytes(albedo)),
        Image.frombytes("F", (sz, sz), hgt.tobytes()),
        Image.frombytes("F", (sz, sz), rgh.tobytes()),
        Image.frombytes("F", (sz, sz), met.tobytes()),
        Image.frombytes("F", (sz, sz), ao.tobytes()),
        normal_strength=1.9,
    )


def gen_brushed_metal():
    """1024x1024 anisotropic brushed stainless steel with dense hairline streaks & micro-sheen."""
    sz = 1024
    rng = random.Random(910)
    s1 = tileable_fbm_img(sz, 1, 256, 3, 91)
    s2 = tileable_fbm_img(sz, 4, 128, 3, 92)
    band = tileable_fbm_img(sz, 2, 16, 2, 93)

    # Dense razor-sharp horizontal brushed draw-lines wrapped seamlessly
    lines_hi = Image.new("L", (sz, sz), 128)
    dl = ImageDraw.Draw(lines_hi)
    for _ in range(3600):
        y = rng.randint(0, sz - 1)
        x = rng.randint(0, sz - 1)
        ln = rng.randint(90, 520)
        val = rng.randint(150, 240) if rng.random() > 0.48 else rng.randint(30, 105)
        for ox in (0, -sz):
            dl.line((x + ox, y, x + ox + ln, y), fill=val, width=1)
    # Subtle micro-scuff patches
    for _ in range(30):
        x = rng.randint(0, sz - 1)
        y = rng.randint(0, sz - 1)
        ln = rng.randint(18, 65)
        ang = rng.uniform(-0.18, 0.18)
        dy = int(math.sin(ang) * ln)
        val = rng.randint(60, 190)
        for ox in (-sz, 0, sz):
            for oy in (-sz, 0, sz):
                if -80 <= x + ox <= sz + 80 and -80 <= y + oy <= sz + 80:
                    dl.line((x + ox, y + oy, x + ox + ln, y + oy + dy), fill=val, width=1)

    lh_f = ImageMath.lambda_eval(lambda e: e["l"] * (1.0 / 255.0), l=lines_hi.convert("F"))
    s_f = ImageMath.lambda_eval(
        lambda e: e["s1"] * 0.42 + e["s2"] * 0.23 + e["lh"] * 0.35,
        s1=s1,
        s2=s2,
        lh=lh_f,
    )
    k_f = ImageMath.lambda_eval(
        lambda e: 0.85 + e["s"] * 0.22 + (e["bd"] - 0.5) * 0.08,
        s=s_f,
        bd=band,
    )
    c = hex_rgb(0xC2C8CE)
    r_im = ImageMath.lambda_eval(lambda e, _v=c[0] * 255.0: e["k"] * _v, k=k_f).convert("L")
    g_im = ImageMath.lambda_eval(lambda e, _v=c[1] * 255.0: e["k"] * _v, k=k_f).convert("L")
    b_im = ImageMath.lambda_eval(lambda e, _v=c[2] * 255.0: e["k"] * _v, k=k_f).convert("L")
    hgt_f = ImageMath.lambda_eval(lambda e: e["s"] * 0.55 + e["lh"] * 0.45, s=s_f, lh=lh_f)
    rgh_f = ImageMath.lambda_eval(lambda e: 0.27 + (e["s"] - 0.5) * 0.40 + (e["bd"] - 0.5) * 0.12 + (e["lh"] - 0.5) * 0.14, s=s_f, bd=band, lh=lh_f)
    met_f = ImageMath.lambda_eval(lambda e: 0.90 + e["s"] * 0.06, s=s_f)
    ao_f = ImageMath.lambda_eval(lambda e: 0.91 + e["lh"] * 0.09, lh=lh_f)
    _save_pbr_images("BrushedMetal", Image.merge("RGB", (r_im, g_im, b_im)), hgt_f, rgh_f, met_f, ao_f, normal_strength=0.95)


def gen_quartz_counter():
    """1024x1024 Calacatta engineered quartz with flowing branching veins & sparkling crystalline flecks."""
    sz = 1024
    rng = random.Random(3040)
    warp1 = tileable_fbm_img(sz, 4, 4, 4, 12)
    warp2 = tileable_fbm_img(sz, 10, 10, 3, 14)
    fleck_hi = _seamless_micro_noise(sz, 305, blur=0.0).convert("F")
    fleck_lo = _seamless_micro_noise(sz, 306, blur=0.45).convert("F")

    # Compute primary & secondary gossamer Calacatta veins seamlessly via Python arrays (wrapped coords)
    w1 = array("f")
    w1.frombytes(warp1.tobytes())
    w2 = array("f")
    w2.frombytes(warp2.tobytes())
    fh = fleck_hi.tobytes()
    fl = fleck_lo.tobytes()
    fh_f = array("f")
    fh_f.frombytes(fh)
    fl_f = array("f")
    fl_f.frombytes(fl)

    c = hex_rgb(0xECE9E2)
    vg = hex_rgb(0x9EA2A8)
    vw = hex_rgb(0xB8B1A6)
    n = sz * sz
    albedo = bytearray(n * 3)
    hgt = array("f", [0.0]) * n
    rgh = array("f", [0.0]) * n
    met = array("f", [0.0]) * n
    ao = array("f", [1.0]) * n

    sin = math.sin
    tau = math.tau
    inv255 = 1.0 / 255.0
    for y in range(sz):
        v = (y + 0.5) / sz
        row_off = y * sz
        for x in range(sz):
            u = (x + 0.5) / sz
            i = row_off + x
            a = w1[i]
            b = w2[i]
            # Primary sweeping diagonal vein (periodic in u,v!)
            p1 = 1.0 - abs(sin((u * 2.0 + v * 1.0 + a * 2.1) * tau))
            vein1 = p1 ** 18
            # Secondary delicate branching wispy vein
            p2 = 1.0 - abs(sin((u * 1.0 - v * 3.0 + a * 1.6 + b * 0.9) * tau))
            vein2 = (p2 ** 24) * 0.65
            # Crystalline quartz flecks (bright glitter & smoky mineral grains)
            sp = fh_f[i] * inv255
            sm = fl_f[i] * inv255
            bright = 0.08 if sp > 0.965 else (0.04 if sm > 0.92 else 0.0)
            dark = 0.30 if sp < 0.032 else (0.14 if sm < 0.05 else 0.0)

            base_k = 0.95 + (a - 0.5) * 0.06 + (b - 0.5) * 0.04 + bright - dark
            r = c[0] * base_k
            g = c[1] * base_k
            bl = c[2] * base_k
            if vein1 > 0.01:
                vk = vein1 * 0.58
                r = r * (1.0 - vk) + vg[0] * vk
                g = g * (1.0 - vk) + vg[1] * vk
                bl = bl * (1.0 - vk) + vg[2] * vk
            if vein2 > 0.01:
                vk = vein2 * 0.42
                r = r * (1.0 - vk) + vw[0] * vk
                g = g * (1.0 - vk) + vw[1] * vk
                bl = bl * (1.0 - vk) + vw[2] * vk
            c3 = i * 3
            albedo[c3] = clamp255(r * 255.0)
            albedo[c3 + 1] = clamp255(g * 255.0)
            albedo[c3 + 2] = clamp255(bl * 255.0)
            hgt[i] = 0.5 + b * 0.08 - vein1 * 0.22 - vein2 * 0.14 + (bright - dark * 0.3) * 0.5
            rgh[i] = 0.14 + a * 0.08 + vein1 * 0.09 + (0.10 if dark > 0.1 else 0.0) - (0.06 if bright > 0.05 else 0.0)
            ao[i] = 1.0 - vein1 * 0.12 - vein2 * 0.06

    # Sprinkle subtle crisp 1px crystalline mineral flecks at 1024x1024
    alb_im = Image.frombytes("RGB", (sz, sz), bytes(albedo))
    apx = alb_im.load()
    for _ in range(1800):
        fx = rng.randint(0, sz - 1)
        fy = rng.randint(0, sz - 1)
        apx[fx, fy] = (234, 232, 228) if rng.random() > 0.42 else (172, 170, 168)

    _save_pbr_images(
        "QuartzCounter",
        alb_im,
        Image.frombytes("F", (sz, sz), hgt.tobytes()),
        Image.frombytes("F", (sz, sz), rgh.tobytes()),
        Image.frombytes("F", (sz, sz), met.tobytes()),
        Image.frombytes("F", (sz, sz), ao.tobytes()),
        normal_strength=1.05,
    )


def gen_concrete_rain():
    """1024x1024 rainy Can Tho poured concrete with aggregate, wet patches, seepage streaks, cracks & pitting."""
    sz = 1024
    rng = random.Random(4100)
    macro = tileable_fbm_img(sz, 3, 3, 4, 41)
    agg = tileable_fbm_img(sz, 24, 24, 4, 42)
    streaks = tileable_fbm_img(sz, 28, 2, 3, 43)
    sand = _seamless_micro_noise(sz, 44, blur=0.35).convert("F")

    # Pitting, aggregate pebbles, formwork tie holes & branching hairline cracks
    pit_im = Image.new("L", (sz, sz), 0)
    dp = ImageDraw.Draw(pit_im)
    for _ in range(2400):
        px = rng.randint(0, sz - 1)
        py = rng.randint(0, sz - 1)
        pr = rng.randint(1, 3)
        val = rng.randint(85, 225)
        for ox in (0, -sz) if px < 4 else ((0, sz) if px > sz - 5 else (0,)):
            dp.ellipse((px + ox - pr, py - pr, px + ox + pr, py + pr), fill=val)
    # Subtle formwork tie holes (4x2 regular panel grid)
    tie_im = Image.new("L", (sz, sz), 0)
    dt = ImageDraw.Draw(tie_im)
    for gy in (sz // 4, (sz * 3) // 4):
        for gx in (sz // 4, (sz * 3) // 4):
            dt.ellipse((gx - 10, gy - 10, gx + 10, gy + 10), fill=150)
            dt.ellipse((gx - 5, gy - 5, gx + 5, gy + 5), fill=255)
    # Hairline branching concrete cracks
    crack_im = Image.new("L", (sz, sz), 0)
    dc = ImageDraw.Draw(crack_im)
    for _ in range(10):
        px, py = rng.uniform(0, sz), rng.uniform(0, sz)
        ang = rng.uniform(0, math.tau)
        pts = [(px, py)]
        for s_i in range(rng.randint(14, 34)):
            ang += rng.uniform(-0.38, 0.38)
            ln = rng.uniform(10, 26)
            nx, ny = px + math.cos(ang) * ln, py + math.sin(ang) * ln
            pts.append((nx, ny))
            if s_i == 8 and rng.random() < 0.7:
                bang = ang + rng.choice([-0.8, 0.8])
                bpx, bpy = nx, ny
                bpts = [(bpx, bpy)]
                for _ in range(rng.randint(5, 11)):
                    bang += rng.uniform(-0.4, 0.4)
                    bpx += math.cos(bang) * rng.uniform(8, 18)
                    bpy += math.sin(bang) * rng.uniform(8, 18)
                    bpts.append((bpx, bpy))
                for ox in (-sz, 0, sz):
                    for oy in (-sz, 0, sz):
                        sb = [(x + ox, y + oy) for x, y in bpts]
                        if any(-20 <= x <= sz + 20 and -20 <= y <= sz + 20 for x, y in sb):
                            dc.line(sb, fill=160, width=1)
            px, py = nx, ny
        w = rng.choice([1, 2])
        for ox in (-sz, 0, sz):
            for oy in (-sz, 0, sz):
                sh = [(x + ox, y + oy) for x, y in pts]
                if any(-20 <= x <= sz + 20 and -20 <= y <= sz + 20 for x, y in sh):
                    dc.line(sh, fill=225, width=w)
    # Subtle poured-slab joint seams (2x2 grid)
    dt.line((0, sz // 2, sz - 1, sz // 2), fill=100, width=2)
    dt.line((sz // 2, 0, sz // 2, sz - 1), fill=100, width=2)

    pit_f = ImageMath.lambda_eval(lambda e: e["p"] * (1.0 / 255.0), p=pit_im.filter(ImageFilter.GaussianBlur(0.6)).convert("F"))
    tie_f = ImageMath.lambda_eval(lambda e: e["t"] * (1.0 / 255.0), t=tie_im.filter(ImageFilter.GaussianBlur(1.2)).convert("F"))
    cr_f = ImageMath.lambda_eval(lambda e: e["c"] * (1.0 / 255.0), c=crack_im.filter(ImageFilter.GaussianBlur(0.5)).convert("F"))
    sand_f = ImageMath.lambda_eval(lambda e: e["s"] * (1.0 / 255.0), s=sand)

    # Combine seamlessly in C via ImageMath (true per-pixel [0,1] clamp via abs())
    wet_raw = ImageMath.lambda_eval(
        lambda e: ((e["m"] * 0.74 + e["st"] * 0.26) - 0.42) * 5.2,
        m=macro,
        st=streaks,
    )
    wet_lo = ImageMath.lambda_eval(lambda e: (e["w"] + abs(e["w"])) * 0.5, w=wet_raw)
    wet_f = ImageMath.lambda_eval(lambda e: 1.0 - ((1.0 - e["w"] + abs(1.0 - e["w"])) * 0.5), w=wet_lo)
    # Smoothstep wet mask
    wet_s = ImageMath.lambda_eval(lambda e: e["w"] * e["w"] * (3.0 - 2.0 * e["w"]), w=wet_f)

    k_f = ImageMath.lambda_eval(
        lambda e: (0.84 + (e["m"] - 0.5) * 0.28 + (e["ag"] - 0.5) * 0.22 + (e["sd"] - 0.5) * 0.14 - e["pt"] * 0.22 - e["ti"] * 0.28 - e["cr"] * 0.42 - e["st"] * 0.08) * (1.0 - e["wt"] * 0.28),
        m=macro,
        ag=agg,
        sd=sand_f,
        pt=pit_f,
        ti=tie_f,
        cr=cr_f,
        st=streaks,
        wt=wet_s,
    )
    c = hex_rgb(0x888783)
    r_im = ImageMath.lambda_eval(lambda e, _v=c[0] * 255.0: e["k"] * _v, k=k_f).convert("L")
    g_im = ImageMath.lambda_eval(lambda e, _v=c[1] * 255.0: e["k"] * _v, k=k_f).convert("L")
    b_im = ImageMath.lambda_eval(lambda e, _v=c[2] * 255.0: e["k"] * _v * (1.0 + e["wt"] * 0.04), k=k_f, wt=wet_s).convert("L")
    hgt_f = ImageMath.lambda_eval(
        lambda e: e["ag"] * 0.42 + e["sd"] * 0.26 - e["pt"] * 0.34 - e["ti"] * 0.45 - e["cr"] * 0.65,
        ag=agg,
        sd=sand_f,
        pt=pit_f,
        ti=tie_f,
        cr=cr_f,
    )
    rgh_f = ImageMath.lambda_eval(
        lambda e: (0.86 - e["wt"] * 0.56) + (e["ag"] - 0.5) * 0.12 + e["pt"] * 0.08 + e["cr"] * 0.12,
        wt=wet_s,
        ag=agg,
        pt=pit_f,
        cr=cr_f,
    )
    met_f = Image.new("F", (sz, sz), 0.0)
    ao_f = ImageMath.lambda_eval(
        lambda e: 0.96 - e["pt"] * 0.22 - e["ti"] * 0.42 - e["cr"] * 0.52 - e["wt"] * 0.05,
        pt=pit_f,
        ti=tie_f,
        cr=cr_f,
        wt=wet_s,
    )
    _save_pbr_images("ConcreteRain", Image.merge("RGB", (r_im, g_im, b_im)), hgt_f, rgh_f, met_f, ao_f, normal_strength=1.45)


def gen_city_facade():
    sz = 512
    noise = tileable_fbm(sz, 8, 8, 3, 777)
    rng = random.Random(2030)
    lit = [(rng.random(), rng.random(), rng.random()) for _ in range(64)]
    col = bytearray(sz * sz * 3)
    emi = bytearray(sz * sz * 3)
    mask = bytearray(sz * sz * 4)
    mr = bytearray(sz * sz * 3)
    for y in range(sz):
        v = (y + 0.5) / sz
        fl = int(v * 8)
        fv = v * 8 - fl
        for x in range(sz):
            u = (x + 0.5) / sz
            bay = int(u * 8)
            fu = u * 8 - bay
            i = y * sz + x
            j = i * 3
            n = noise[i]
            L = lit[(fl * 8 + bay) % 64]
            win = (0.14 < fu < 0.86) and (0.20 < fv < 0.84)
            bal = fv < 0.13
            er = eg = eb = 0.0
            ro = 0.82
            if win:
                r, g, b = 0.11, 0.15, 0.20
                ro = 0.12
                if L[0] > 0.42:
                    warm = L[1] > 0.32
                    k = (0.55 + L[2] * 0.45) * (0.65 if fu > 0.5 and L[2] > 0.55 else 1.0)
                    if warm:
                        er, eg, eb = 1.0 * k, 0.72 * k, 0.40 * k
                    else:
                        er, eg, eb = 0.68 * k, 0.86 * k, 1.0 * k
                if 0.48 < fu < 0.52:
                    r = g = b = 0.22
                    er = eg = eb = 0.0
            elif bal:
                r = g = b = 0.30 + n * 0.08
                ro = 0.68
            else:
                r = 0.44 + n * 0.12
                g = 0.46 + n * 0.12
                b = 0.48 + n * 0.11
            col[j] = clamp255(r * 255)
            col[j + 1] = clamp255(g * 255)
            col[j + 2] = clamp255(b * 255)
            emi[j] = clamp255(er * 255)
            emi[j + 1] = clamp255(eg * 255)
            emi[j + 2] = clamp255(eb * 255)
            m4 = i * 4
            mask[m4] = 0
            mask[m4 + 1] = 255
            mask[m4 + 2] = 0
            mask[m4 + 3] = clamp255((1.0 - ro) * 255)
            mr[j] = 0
            mr[j + 1] = clamp255(ro * 255)
            mr[j + 2] = 0
    Image.frombytes("RGB", (sz, sz), bytes(col)).save(OUT / "CityFacade_Albedo.png", compress_level=4)
    Image.frombytes("RGB", (sz, sz), bytes(emi)).save(OUT / "CityFacade_Emission.png", compress_level=4)
    Image.frombytes("RGBA", (sz, sz), bytes(mask)).save(OUT / "CityFacade_Mask.png", compress_level=4)
    Image.frombytes("RGB", (sz, sz), bytes(mr)).save(CACHE / "CityFacade_MR.png", compress_level=4)


def gen_rain_drop_normal():
    sz = 256
    im = Image.new("L", (sz, sz), 0)
    d = ImageDraw.Draw(im)
    rng = random.Random(909)
    # Long running streaks
    for _ in range(95):
        x = rng.randint(0, sz - 1)
        y = rng.randint(0, sz - 1)
        ln = rng.randint(24, 96)
        w = rng.randint(1, 3)
        for k in range(ln):
            yy = (y + k) % sz
            xx = (x + int(math.sin(k * 0.14) * 1.1)) % sz
            val = int(120 + 130 * (k / ln))
            d.ellipse((xx - w, yy - w, xx + w, yy + w), fill=val)
    # Scattered droplets
    for _ in range(280):
        x = rng.randint(0, sz - 1)
        y = rng.randint(0, sz - 1)
        r = rng.randint(1, 4)
        d.ellipse((x - r, y - r, x + r, y + r), fill=rng.randint(160, 255))
    im = im.filter(ImageFilter.GaussianBlur(1.2))
    hgt = [b / 255.0 for b in im.tobytes()]
    height_to_normal_png(hgt, sz, 4.5, OUT / "RainDropNormal_Normal.png")


def gen_screen_pc_main():
    w, h = 512, 320
    im = Image.new("RGB", (w, h), (13, 19, 30))
    d = ImageDraw.Draw(im)
    # Top titlebar
    d.rectangle((0, 0, w, 24), fill=(20, 29, 44))
    for i, c in enumerate([(239, 68, 68), (245, 158, 11), (16, 185, 129)]):
        d.ellipse((10 + i * 14, 7, 19 + i * 14, 16), fill=c)
    d.text((62, 5), "vung-cach-ly/VCLNetwork.cs  —  Cần Thơ 2030", fill=(185, 206, 228), font=load_font(12))
    # Left sidebar
    d.rectangle((0, 24, 34, h - 26), fill=(17, 25, 38))
    for i in range(5):
        d.rounded_rectangle((8, 36 + i * 26, 26, 52 + i * 26), radius=3, fill=(45, 65, 92) if i else (16, 185, 129))
    # Code editor pane
    d.rectangle((34, 24, 296, h - 26), fill=(11, 17, 27))
    code_lines = [
        ("public sealed class VCLSession", (96, 165, 250)),
        ("  // Ninh Kiều — Mạng nội bộ 0603", (100, 116, 139)),
        ("  const int PORT = 28760;", (52, 211, 153)),
        ("  bool lockDownActive = true;", (251, 191, 36)),
        ("  void CheckAlert(string zone) {", (192, 132, 252)),
        ("    if (zone == \"CAN_THO_06\")", (226, 232, 240)),
        ("      NotifyResidents(17, 15);", (248, 113, 113)),
        ("    SyncDoorState(\"0603\", open);", (56, 189, 248)),
        ("  }", (226, 232, 240)),
        ("  // Signal drop: -18.4 dBm", (100, 116, 139)),
        ("  Reconnect(retryMs: 2500);", (52, 211, 153)),
        ("  STATUS: CHỜ XÁC NHẬN TẦNG 6", (251, 146, 60)),
    ]
    fc = load_font(12)
    for idx, (txt, col) in enumerate(code_lines):
        y = 36 + idx * 20
        d.text((40, y), f"{idx + 1:2d}", fill=(71, 85, 105), font=fc)
        d.text((62, y), txt, fill=col, font=fc)
    # Right alert dashboard pane
    d.rectangle((298, 24, w, h - 26), fill=(18, 24, 36))
    d.rounded_rectangle((308, 34, w - 10, 96), radius=6, fill=(136, 24, 32), outline=(248, 113, 113), width=2)
    d.text((318, 41), "TIN KHẨN CẦN THƠ", fill=(255, 236, 236), font=load_font(16))
    d.text((318, 63), "CẢNH BÁO CÁCH LY · 17:15", fill=(255, 198, 198), font=load_font(12))
    # Network / signal graph
    d.rounded_rectangle((308, 108, w - 10, 206), radius=6, fill=(11, 20, 32), outline=(45, 75, 102), width=1)
    d.text((318, 115), "LƯU LƯỢNG MẠNG TẦNG 6", fill=(125, 211, 252), font=load_font(11))
    pts = []
    for k in range(18):
        px = 318 + k * 10
        val = 192 - int(18 + 15 * math.sin(k * 0.7) + (12 if 8 <= k <= 12 else 0))
        pts.append((px, val))
    d.line(pts, fill=(34, 211, 238), width=3)
    for k in range(3):
        d.line((316, 140 + k * 20, w - 18, 140 + k * 20), fill=(30, 48, 68), width=1)
    # Bottom status card
    d.rounded_rectangle((308, 218, w - 10, 282), radius=6, fill=(16, 36, 36), outline=(16, 185, 129), width=1)
    d.text((318, 227), "CĂN 0603 · CAMERA & CỬA", fill=(110, 231, 183), font=load_font(12))
    d.text((318, 249), "Mưa lớn · Gió 38 km/h · Sẵn sàng", fill=(209, 250, 229), font=load_font(12))
    # Taskbar
    d.rectangle((0, h - 26, w, h), fill=(15, 23, 36))
    for i in range(6):
        d.rounded_rectangle((170 + i * 28, h - 21, 190 + i * 28, h - 5), radius=4, fill=(56, 189, 248) if i == 1 else (51, 65, 85))
    d.text((w - 58, h - 21), "17:15", fill=(241, 245, 249), font=load_font(13))
    im.save(OUT / "Screen_PC_Main_Emission.png", compress_level=4)


def gen_screen_laptop():
    w, h = 512, 320
    im = Image.new("RGB", (w, h), (15, 23, 36))
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, w, 28), fill=(19, 32, 50))
    d.text((16, 6), "17:15  ·  NINH KIỀU  ·  KIỂM TRA KẾT NỐI", fill=(186, 230, 253), font=load_font(15))
    # Mini radar map
    d.rounded_rectangle((16, 40, 252, 276), radius=8, fill=(9, 22, 32), outline=(45, 130, 145), width=2)
    cx, cy = 134, 158
    for r in (32, 62, 92):
        d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=(22, 98, 108), width=2)
    d.line((cx - 95, cy, cx + 95, cy), fill=(22, 98, 108), width=1)
    d.line((cx, cy - 95, cx, cy + 95), fill=(22, 98, 108), width=1)
    d.pieslice((cx - 92, cy - 92, cx + 92, cy + 92), start=220, end=275, fill=(18, 86, 88))
    for px, py, c in [(134, 158, (52, 211, 153)), (168, 128, (248, 113, 113)), (98, 184, (251, 191, 36))]:
        d.ellipse((px - 6, py - 6, px + 6, py + 6), fill=c)
    # Chat / log
    d.rounded_rectangle((266, 40, w - 16, 276), radius=8, fill=(18, 28, 44), outline=(51, 65, 85), width=1)
    d.text((280, 52), "TIN NHẮN NỘI BỘ", fill=(148, 163, 184), font=load_font(12))
    msgs = [
        ("Mỹ · 17:09", "Em chưa thấy shipper tới lấy hàng.", (30, 58, 95)),
        ("Thiên · 17:12", "Ngoài cầu Cần Thơ kẹt cứng rồi.", (16, 78, 72)),
        ("Hệ thống · 17:15", "Hạn chế rời tòa nhà Hiên Nam!", (127, 29, 29)),
    ]
    y = 78
    for who, body, bg in msgs:
        d.rounded_rectangle((280, y, w - 28, y + 54), radius=6, fill=bg)
        d.text((290, y + 6), who, fill=(186, 230, 253), font=load_font(11))
        d.text((290, y + 25), body, fill=(241, 245, 249), font=load_font(12))
        y += 64
    d.rectangle((0, h - 24, w, h), fill=(11, 17, 28))
    d.text((16, h - 20), "Wi-Fi: HienNam_0603  ● Tốt", fill=(110, 231, 183), font=load_font(12))
    im.save(OUT / "Screen_Laptop_Emission.png", compress_level=4)


def gen_screen_tv():
    w, h = 512, 288
    im = Image.new("RGB", (w, h), (16, 28, 48))
    d = ImageDraw.Draw(im)
    # Moody rainy skyline silhouette
    for y in range(h):
        t = y / h
        r = int(20 + 28 * t)
        g = int(38 + 42 * t)
        b = int(62 + 52 * t)
        d.line((0, y, w, y), fill=(r, g, b))
    rng = random.Random(12)
    for i in range(16):
        bx = i * 34 - 8
        bh = rng.randint(60, 145)
        bw = rng.randint(24, 38)
        d.rectangle((bx, 204 - bh, bx + bw, 204), fill=(14, 22, 34))
        for wy in range(204 - bh + 8, 198, 12):
            for wx in range(bx + 5, bx + bw - 5, 8):
                if rng.random() > 0.45:
                    d.rectangle((wx, wy, wx + 4, wy + 6), fill=(248, 202, 122))
    # Bridge cable silhouette
    d.line((260, 196, 330, 88), fill=(180, 210, 235), width=4)
    d.line((330, 88, 410, 196), fill=(180, 210, 235), width=4)
    for i in range(6):
        d.line((330, 96 + i * 10, 270 + i * 10, 196), fill=(140, 175, 210), width=1)
        d.line((330, 96 + i * 10, 400 - i * 10, 196), fill=(140, 175, 210), width=1)
    # Top station banner
    d.rectangle((0, 0, w, 40), fill=(12, 20, 36))
    d.rounded_rectangle((14, 8, 86, 32), radius=4, fill=(185, 28, 28))
    d.text((22, 11), "TRỰC TIẾP", fill=(255, 255, 255), font=load_font(12))
    d.text((98, 10), "ĐÀI PT-TH CẦN THƠ · TIN KHẨN CẤP", fill=(241, 245, 249), font=load_font(16))
    # Bottom breaking red strip
    d.rectangle((0, 204, w, 254), fill=(158, 22, 28))
    d.text((16, 214), "PHONG TỎA TẠM THỜI · CƯ DÂN Ở TRONG NHÀ", fill=(255, 248, 240), font=load_font(20))
    d.rectangle((0, 254, w, h), fill=(16, 24, 38))
    d.text((16, 262), "17:15  •  Mưa lớn diện rộng  •  Nhiều tuyến đường Ninh Kiều đang ùn tắc", fill=(203, 213, 225), font=load_font(13))
    im.save(OUT / "Screen_TV_Emission.png", compress_level=4)


def gen_screen_phone():
    w, h = 256, 512
    im = Image.new("RGB", (w, h), (15, 23, 38))
    d = ImageDraw.Draw(im)
    for y in range(h):
        t = y / h
        d.line((0, y, w, y), fill=(int(18 + 20 * t), int(34 + 28 * t), int(58 + 24 * t)))
    d.text((48, 66), "17:15", fill=(248, 250, 252), font=load_font(58))
    d.text((54, 134), "Thứ Sáu · Cần Thơ", fill=(186, 230, 253), font=load_font(16))
    d.rounded_rectangle((16, 198, w - 16, 306), radius=16, fill=(140, 26, 34), outline=(248, 113, 113), width=2)
    d.text((28, 212), "CẢNH BÁO KHẨN", fill=(255, 226, 226), font=load_font(15))
    d.text((28, 238), "Khuyến cáo ở trong", fill=(255, 245, 245), font=load_font(15))
    d.text((28, 260), "nhà & khóa chặt cửa.", fill=(255, 245, 245), font=load_font(15))
    d.rounded_rectangle((16, 326, w - 16, 396), radius=14, fill=(24, 38, 56))
    d.text((28, 338), "Mỹ · 67% pin", fill=(125, 211, 252), font=load_font(14))
    d.text((28, 362), "Anh đóng cửa ban công nhé.", fill=(226, 232, 240), font=load_font(13))
    im.save(OUT / "Screen_Phone_Emission.png", compress_level=4)


def gen_sign_exit():
    w, h = 512, 192
    im = Image.new("RGB", (w, h), (10, 128, 72))
    d = ImageDraw.Draw(im)
    d.rectangle((8, 8, w - 8, h - 8), outline=(235, 255, 245), width=8)
    # Running person pictogram
    d.ellipse((78, 36, 108, 66), fill=(255, 255, 255))
    d.line((92, 68, 78, 116), fill=(255, 255, 255), width=14)
    d.line((78, 114, 116, 148), fill=(255, 255, 255), width=12)
    d.line((78, 114, 52, 152), fill=(255, 255, 255), width=12)
    d.line((88, 80, 128, 96), fill=(255, 255, 255), width=11)
    d.line((88, 80, 56, 98), fill=(255, 255, 255), width=11)
    # Doorway frame
    d.rectangle((34, 28, 134, 162), outline=(255, 255, 255), width=6)
    # Text
    d.text((156, 44), "LỐI THOÁT", fill=(255, 255, 255), font=load_font(46))
    d.text((158, 106), "EXIT  →", fill=(214, 255, 232), font=load_font(40))
    im.save(OUT / "Sign_Exit_Emission.png", compress_level=4)


def gen_art_cantho():
    w, h = 512, 512
    im = Image.new("RGB", (w, h), (36, 54, 72))
    d = ImageDraw.Draw(im)
    # Stylized rainy sunset over Hau River & Can Tho Bridge
    for y in range(h):
        t = y / h
        if t < 0.56:
            k = t / 0.56
            r = int(46 + 150 * k * k)
            g = int(68 + 82 * k)
            b = int(94 - 16 * k)
        else:
            k = (t - 0.56) / 0.44
            r = int(130 - 95 * k)
            g = int(102 - 64 * k)
            b = int(92 - 42 * k)
        d.line((0, y, w, y), fill=(r, g, b))
    # Soft overcast clouds
    rng = random.Random(33)
    for _ in range(18):
        cx = rng.randint(-40, w)
        cy = rng.randint(15, 210)
        rw = rng.randint(80, 180)
        rh = rng.randint(24, 52)
        d.ellipse((cx - rw, cy - rh, cx + rw, cy + rh), fill=(52 + rng.randint(0, 30), 68 + rng.randint(0, 26), 88 + rng.randint(0, 22)))
    # Distant riverbank trees
    for i in range(40):
        tx = i * 14
        th = rng.randint(12, 34)
        d.ellipse((tx - 16, 286 - th, tx + 16, 296), fill=(26, 42, 46))
    # Iconic Can Tho bridge A-pylons
    for px in (152, 360):
        d.line((px - 36, 306, px, 134), fill=(238, 228, 214), width=10)
        d.line((px + 36, 306, px, 134), fill=(238, 228, 214), width=10)
        d.line((px - 22, 232, px + 22, 232), fill=(238, 228, 214), width=7)
        for s in range(1, 7):
            d.line((px, 144 + s * 11, px - 42 - s * 14, 288), fill=(242, 224, 198), width=2)
            d.line((px, 144 + s * 11, px + 42 + s * 14, 288), fill=(242, 224, 198), width=2)
    # Deck & warm reflection on river
    d.rectangle((0, 282, w, 294), fill=(232, 206, 172))
    for i in range(28):
        ry = 304 + i * 7
        rw = rng.randint(12, 58)
        rx = rng.randint(40, w - 40)
        d.rectangle((rx - rw, ry, rx + rw, ry + 3), fill=(245, 198, 128))
    im.save(OUT / "Art_CanTho_Albedo.png", compress_level=4)


def gen_photo_family():
    w, h = 256, 320
    im = Image.new("RGB", (w, h), (58, 96, 118))
    d = ImageDraw.Draw(im)
    for y in range(h):
        t = y / h
        d.line((0, y, w, y), fill=(int(92 + 125 * t), int(146 + 48 * t), int(172 - 42 * t)))
    d.ellipse((150, 48, 214, 112), fill=(252, 224, 168))
    d.rectangle((0, 214, w, h), fill=(48, 92, 86))
    # Two stylized silhouettes (Thiên & Mỹ)
    for cx, dy, jacket in [(96, 0, (44, 62, 86)), (158, 22, (168, 86, 68))]:
        d.ellipse((cx - 26, 128 + dy, cx + 26, 184 + dy), fill=(236, 202, 172))
        d.pieslice((cx - 28, 124 + dy, cx + 28, 174 + dy), 180, 360, fill=(32, 28, 26))
        d.rounded_rectangle((cx - 38, 184 + dy, cx + 38, 320), radius=24, fill=jacket)
    im.save(OUT / "Photo_Family_Albedo.png", compress_level=4)


def gen_pillar_sign(code, sublabel, filename):
    w, h = 512, 512
    im = Image.new("RGB", (w, h), (212, 210, 204))
    d = ImageDraw.Draw(im)
    # Subtle concrete grain
    rng = random.Random(hash(code) & 0xFFFF)
    for _ in range(1800):
        px = rng.randint(0, w - 1)
        py = rng.randint(0, h - 1)
        v = rng.randint(188, 224)
        d.point((px, py), fill=(v, v - 2, v - 6))
    # Top clean band & number
    d.rectangle((0, 0, w, 64), fill=(26, 86, 56))
    d.text((28, 16), "HẦM B1 · HIÊN NAM", fill=(232, 248, 238), font=load_font(28))
    d.rectangle((40, 96, w - 40, 274), fill=(240, 238, 232), outline=(42, 46, 50), width=6)
    f_code = load_font(104)
    cb = d.textbbox((0, 0), code, font=f_code)
    d.text(((w - (cb[2] - cb[0])) // 2, 102), code, fill=(24, 28, 34), font=f_code)
    f_sub = load_font(22)
    sb = d.textbbox((0, 0), sublabel, font=f_sub)
    d.text(((w - (sb[2] - sb[0])) // 2, 228), sublabel, fill=(78, 86, 94), font=f_sub)
    # Yellow-black diagonal chevron band (parking bumper zone)
    band_top, band_bot = 310, 474
    d.rectangle((0, band_top, w, band_bot), fill=(232, 184, 24))
    for x in range(-h, w + h, 72):
        poly = [(x, band_bot), (x + 36, band_bot), (x + 116, band_top), (x + 80, band_top)]
        d.polygon(poly, fill=(26, 26, 28))
    # Slight tire/bumper scuff near bottom (still Day 2 clean modern building)
    d.rectangle((0, 474, w, h), fill=(116, 114, 110))
    for _ in range(28):
        sx = rng.randint(20, w - 60)
        sy = rng.randint(430, 498)
        d.line((sx, sy, sx + rng.randint(18, 52), sy + rng.randint(-4, 4)), fill=(48, 46, 44), width=3)
    im.save(OUT / filename, compress_level=4)


def gen_sign_basement_exit():
    w, h = 512, 192
    im = Image.new("RGB", (w, h), (8, 122, 68))
    d = ImageDraw.Draw(im)
    d.rectangle((8, 8, w - 8, h - 8), outline=(230, 255, 242), width=7)
    d.text((28, 30), "HẦM B1 · LỐI RA XE", fill=(255, 255, 255), font=load_font(40))
    d.text((34, 102), "EXIT RAMP  →", fill=(208, 255, 228), font=load_font(42))
    d.polygon([(442, 92), (484, 126), (442, 160)], fill=(232, 255, 240))
    im.save(OUT / "Sign_BasementExit_Emission.png", compress_level=4)


def gen_sign_generator():
    w, h = 512, 256
    im = Image.new("RGB", (w, h), (240, 236, 226))
    d = ImageDraw.Draw(im)
    # Red top header
    d.rectangle((10, 10, w - 10, 92), fill=(184, 30, 32))
    d.rectangle((10, 10, w - 10, h - 10), outline=(184, 30, 32), width=10)
    d.text((42, 30), "CẢNH BÁO · NGUY HIỂM", fill=(255, 248, 240), font=load_font(34))
    # Yellow lightning triangle
    d.polygon([(78, 120), (34, 212), (122, 212)], fill=(246, 196, 28), outline=(26, 26, 26), width=5)
    d.polygon([(82, 146), (64, 178), (82, 178), (72, 204), (96, 168), (78, 168)], fill=(24, 24, 24))
    d.text((144, 120), "PHÒNG MÁY", fill=(24, 26, 30), font=load_font(38))
    d.text((144, 168), "PHÁT ĐIỆN", fill=(24, 26, 30), font=load_font(38))
    d.text((146, 214), "KHÔNG PHẬN SỰ CẤM VÀO", fill=(168, 28, 30), font=load_font(18))
    im.save(OUT / "Sign_Generator_Albedo.png", compress_level=4)


def gen_sign_room_0405():
    w, h = 256, 128
    im = Image.new("RGB", (w, h), (42, 48, 56))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((6, 6, w - 6, h - 6), radius=12, fill=(42, 48, 56), outline=(212, 184, 132), width=5)
    d.text((48, 22), "0405", fill=(244, 224, 182), font=load_font(62))
    d.text((64, 92), "TẦNG 04 · PHÍA ĐÔNG", fill=(192, 198, 206), font=load_font(14))
    im.save(OUT / "Sign_Room0405_Albedo.png", compress_level=4)


def _run_job(job):
    name = job[0]
    if name == "wood_floor": gen_wood_floor()
    elif name == "plaster_wall": gen_plaster_wall()
    elif name == "porcelain_tile": gen_porcelain_tile()
    elif name == "gach_bong": gen_gach_bong()
    elif name == "balcony_terrazzo": gen_balcony_terrazzo()
    elif name == "subway_tile": gen_subway_tile()
    elif name == "fabric": gen_fabric(*job[1:])
    elif name == "rug_indochine": gen_rug_indochine()
    elif name == "walnut_wood": gen_walnut_wood()
    elif name == "brushed_metal": gen_brushed_metal()
    elif name == "quartz_counter": gen_quartz_counter()
    elif name == "concrete_rain": gen_concrete_rain()
    elif name == "city_facade": gen_city_facade()
    elif name == "rain_drop_normal": gen_rain_drop_normal()
    elif name == "screen_pc_main": gen_screen_pc_main()
    elif name == "screen_laptop": gen_screen_laptop()
    elif name == "screen_tv": gen_screen_tv()
    elif name == "screen_phone": gen_screen_phone()
    elif name == "sign_exit": gen_sign_exit()
    elif name == "art_cantho": gen_art_cantho()
    elif name == "photo_family": gen_photo_family()
    elif name == "pillar_sign": gen_pillar_sign(*job[1:])
    elif name == "sign_basement_exit": gen_sign_basement_exit()
    elif name == "sign_generator": gen_sign_generator()
    elif name == "sign_room_0405": gen_sign_room_0405()
    return name


def main():
    import time
    t0 = time.time()
    print("Generating PBR textures into", OUT)
    jobs = [
        ("wood_floor",),
        ("plaster_wall",),
        ("walnut_wood",),
        ("concrete_rain",),
        ("quartz_counter",),
        ("brushed_metal",),
        ("porcelain_tile",),
        ("gach_bong",),
        ("balcony_terrazzo",),
        ("subway_tile",),
        ("fabric", "FabricSofa", 0x52636D, 32, 0.92, 31),
        ("fabric", "FabricLinen", 0xDDD4C2, 42, 0.95, 33),
        ("fabric", "FabricTeal", 0x265452, 36, 0.94, 35),
        ("rug_indochine",),
        ("city_facade",),
        ("rain_drop_normal",),
        ("screen_pc_main",),
        ("screen_laptop",),
        ("screen_tv",),
        ("screen_phone",),
        ("sign_exit",),
        ("art_cantho",),
        ("photo_family",),
        ("pillar_sign", "H08", "Ô ĐỖ XE CƯ DÂN 0603", "Pillar_H08_Albedo.png"),
        ("pillar_sign", "H07", "KHU KỸ THUẬT · I07", "Pillar_H07_Albedo.png"),
        ("sign_basement_exit",),
        ("sign_generator",),
        ("sign_room_0405",),
    ]
    workers = min(4, os.cpu_count() or 1)
    with mp.Pool(processes=workers) as pool:
        pool.map(_run_job, jobs)
    files = sorted(OUT.glob("*.png"))
    total_kb = sum(p.stat().st_size for p in files) / 1024
    print(f"Done in {time.time() - t0:.2f}s ({workers} workers): {len(files)} PNG files ({total_kb:.1f} KB) in {OUT}")


if __name__ == "__main__":
    main()

