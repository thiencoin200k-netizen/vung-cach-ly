#!/usr/bin/env node
/**
 * Generate all 14 high-craft PBR Weapon & Pickup GLBs + valid glTFast .meta files
 * into Assets/VungCachLy/Art/Weapons/ (plus Assets/VungCachLy/Art/Weapons.meta).
 *
 * Canonical glTF orientation for held/melee props:
 *   - Origin (0, 0, 0) = palm grip / center (per explorer handoff §5)
 *   - +Y = handle-to-tip / upright axis
 *   - +Z = cutting edge / skillet concave bowl / spray horn / label front
 *   - Exception: DenPin.glb has +Z = lens/beam forward, +Y = power button
 *
 * Strict compliance:
 *   - Zero external URIs (all PNG textures embedded inside GLB BIN chunk)
 *   - Zero KHR_materials_emissive_strength extensions
 *   - Valid POSITION (with min/max), unit NORMAL, TEXCOORD_0 (v flipped for glTF)
 *   - Zero loose helper files left in Tools/ or Assets/ (textures rendered to temp dir, deleted in finally)
 *   - Zero node_modules inside the repo (use NODE_PATH pointing to vcl3d/node_modules)
 *   - Valid glTFast ScriptedImporter .meta files (animationMethod: 2, anisotropicFilterLevel: 4, unique GUIDs)
 *
 * Usage:
 *   NODE_PATH=<path-to>/node_modules node Tools/generate_unity_weapons_and_props.mjs
 */
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import crypto from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { fileURLToPath, pathToFileURL } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const ROOT = path.resolve(__dirname, '..');
const OUT_DIR = path.join(ROOT, 'Assets/VungCachLy/Art/Weapons');
const OUT_DIR_META = OUT_DIR + '.meta';
const FONT_PATH = path.join(ROOT, 'Assets/VungCachLy/Resources/VCLMenuFont.ttf');
const GLTFAST_SCRIPT_GUID = '715df9372183c47e389bb6e19fbc3b52';

const DEFAULT_NM = '/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/a193a90d-e9c8-4f2d-8930-9c2d9f5f9ca6/scratch/vcl3d/node_modules';
const NM_LIST = [
  process.env.THREE_NM,
  ...(process.env.NODE_PATH ? process.env.NODE_PATH.split(path.delimiter) : []),
  DEFAULT_NM,
].filter(Boolean);
const NM = NM_LIST.find((p) => fs.existsSync(path.join(p, 'three/build/three.module.js')));
if (!NM) {
  throw new Error('Could not locate three.js module. Set NODE_PATH or THREE_NM.');
}
const loadMod = (rel) => import(pathToFileURL(path.join(NM, rel)).href);
const THREE = await loadMod('three/build/three.module.js');
const { RoundedBoxGeometry } = await loadMod('three/examples/jsm/geometries/RoundedBoxGeometry.js');
const { mergeGeometries } = await loadMod('three/examples/jsm/utils/BufferGeometryUtils.js');

// ---------------------------------------------------------------------------
// 1. Inline Python Pillow texture & Vietnamese label generator (zero loose files)
// ---------------------------------------------------------------------------
const PY_GEN_TEXTURES = String.raw`
import sys, os, math, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT = sys.argv[1]
FONT_PATH = sys.argv[2]

def fnt(size):
    return ImageFont.truetype(FONT_PATH, max(8, int(round(size))))

def clamp(v, lo=0, hi=255):
    return lo if v < lo else (hi if v > hi else int(round(v)))

def draw_center_text(draw, cx, cy, text, size, fill, stroke_w=0, stroke_fill=None):
    f = fnt(size)
    bbox = draw.textbbox((0, 0), text, font=f, stroke_width=stroke_w)
    tw, th = bbox[2] - bbox[0], bbox[3] - bbox[1]
    x = cx - tw / 2 - bbox[0]
    y = cy - th / 2 - bbox[1]
    draw.text((x, y), text, font=f, fill=fill, stroke_width=stroke_w, stroke_fill=stroke_fill or fill)

def draw_left_text(draw, x, y, text, size, fill, stroke_w=0, stroke_fill=None):
    f = fnt(size)
    draw.text((x, y), text, font=f, fill=fill, stroke_width=stroke_w, stroke_fill=stroke_fill or fill)

def px_list(img):
    return list(img.get_flattened_data() if hasattr(img, "get_flattened_data") else img.getdata())

def save_height_normal(h_img, out_path, strength=2.2):
    w, h = h_img.size
    px = px_list(h_img)
    out = bytearray(w * h * 3)
    for y in range(h):
        ym = (y - 1) % h
        yp = (y + 1) % h
        row = y * w
        row_m = ym * w
        row_p = yp * w
        for x in range(w):
            xm = (x - 1) % w
            xp = (x + 1) % w
            dx = ((px[row + xp] - px[row + xm]) / 255.0) * strength
            dy = ((px[row_p + x] - px[row_m + x]) / 255.0) * strength
            nx, ny, nz = -dx, -dy, 1.0
            inv = 127.5 / math.sqrt(nx * nx + ny * ny + nz * nz)
            j = (row + x) * 3
            out[j] = clamp(nx * inv + 127.5)
            out[j + 1] = clamp(ny * inv + 127.5)
            out[j + 2] = clamp(nz * inv + 127.5)
    Image.frombytes("RGB", (w, h), bytes(out)).save(out_path, optimize=True)

def save_mr(w, h, r_func_or_img, m_func_or_img, out_path):
    r_px = px_list(r_func_or_img)
    m_px = px_list(m_func_or_img)
    buf = bytearray(w * h * 3)
    for i in range(w * h):
        j = i * 3
        buf[j] = 255
        buf[j + 1] = r_px[i]
        buf[j + 2] = m_px[i]
    Image.frombytes("RGB", (w, h), bytes(buf)).save(out_path, optimize=True)

def noise_gray(w, h, seed, blur=0.0):
    rng = random.Random(seed)
    data = bytes(rng.randrange(256) for _ in range(w * h))
    im = Image.frombytes("L", (w, h), data)
    if blur > 0:
        im = im.filter(ImageFilter.GaussianBlur(blur))
    return im

# --- A. Brushed stainless steel (DaoBep, CayLauNha, hardware) ---
def gen_brushed_steel():
    sz = 256
    rng = random.Random(101)
    alb = bytearray(sz * sz * 3)
    hgt = bytearray(sz * sz)
    rgh = bytearray(sz * sz)
    mtl = bytearray(sz * sz)
    streaks = [rng.uniform(-1, 1) for _ in range(sz)]
    for y in range(sz):
        sy = streaks[y] * 0.4 + streaks[(y - 1) % sz] * 0.3 + streaks[(y + 1) % sz] * 0.3
        for x in range(sz):
            wave = math.sin(x * 0.049087 + y * 0.02454) * 5.0
            fine = rng.uniform(-7, 7)
            val = clamp(210 + sy * 18 + wave + fine * 0.45, 165, 244)
            i = y * sz + x
            j = i * 3
            alb[j] = val
            alb[j + 1] = clamp(val + 1)
            alb[j + 2] = clamp(val + 4)
            hgt[i] = clamp(128 + sy * 48 + fine * 2)
            rgh[i] = clamp(70 + (-sy) * 20 + fine * 1.5, 42, 118)
            mtl[i] = 242
    Image.frombytes("RGB", (sz, sz), bytes(alb)).save(os.path.join(OUT, "steel_alb.png"))
    save_height_normal(Image.frombytes("L", (sz, sz), bytes(hgt)), os.path.join(OUT, "steel_nrm.png"), 1.6)
    save_mr(sz, sz, Image.frombytes("L", (sz, sz), bytes(rgh)), Image.frombytes("L", (sz, sz), bytes(mtl)), os.path.join(OUT, "steel_mr.png"))

# --- B. Dark Vietnamese Walnut wood (DaoBep handle) ---
def gen_walnut():
    sz = 256
    rng = random.Random(202)
    alb = bytearray(sz * sz * 3)
    hgt = bytearray(sz * sz)
    rgh = bytearray(sz * sz)
    mtl = bytes([0] * (sz * sz))
    phases = [rng.uniform(0, 6.28318) for _ in range(5)]
    for y in range(sz):
        yn = y / sz
        for x in range(sz):
            xn = x / sz
            wob = math.sin(yn * 6.28318 * 2 + phases[0]) * 0.07 + math.sin(yn * 6.28318 * 4 + xn * 6.28318 + phases[1]) * 0.025
            g = math.sin((xn + wob) * 6.28318 * 9.0) * 0.5 + 0.5
            g2 = math.sin((xn + wob * 1.4) * 6.28318 * 23.0 + phases[2]) * 0.5 + 0.5
            pore = 1.0 if rng.random() > 0.028 else 0.35
            t = (0.62 * g + 0.28 * g2 + 0.10 * rng.random()) * (0.78 + 0.22 * pore)
            r = clamp(42 + t * 62)
            gr = clamp(24 + t * 38)
            b = clamp(15 + t * 23)
            i = y * sz + x
            j = i * 3
            alb[j], alb[j + 1], alb[j + 2] = r, gr, b
            hgt[i] = clamp(85 + t * 120 * pore)
            rgh[i] = clamp(128 + (1.0 - t) * 48 + (0 if pore > 0.5 else 35), 110, 210)
    Image.frombytes("RGB", (sz, sz), bytes(alb)).save(os.path.join(OUT, "walnut_alb.png"))
    save_height_normal(Image.frombytes("L", (sz, sz), bytes(hgt)), os.path.join(OUT, "walnut_nrm.png"), 2.0)
    save_mr(sz, sz, Image.frombytes("L", (sz, sz), bytes(rgh)), Image.frombytes("L", (sz, sz), mtl), os.path.join(OUT, "walnut_mr.png"))

# --- C. Seasoned forged cast iron (ChaoGang) ---
def gen_cast_iron():
    sz = 256
    n_lo = noise_gray(sz, sz, 303, 1.8)
    n_hi = noise_gray(sz, sz, 304, 0.3)
    p_lo = px_list(n_lo)
    p_hi = px_list(n_hi)
    alb = bytearray(sz * sz * 3)
    hgt = bytearray(sz * sz)
    rgh = bytearray(sz * sz)
    mtl = bytearray(sz * sz)
    for i in range(sz * sz):
        g = (p_lo[i] * 0.45 + p_hi[i] * 0.55) / 255.0
        warm = max(0.0, g - 0.55) * 2.2
        base = 24 + g * 32
        j = i * 3
        alb[j] = clamp(base + warm * 16)
        alb[j + 1] = clamp(base + warm * 8)
        alb[j + 2] = clamp(base + 2)
        hgt[i] = clamp(g * 255)
        rgh[i] = clamp(148 + (1.0 - g) * 58, 120, 220)
        mtl[i] = clamp(175 + g * 35)
    Image.frombytes("RGB", (sz, sz), bytes(alb)).save(os.path.join(OUT, "iron_alb.png"))
    save_height_normal(Image.frombytes("L", (sz, sz), bytes(hgt)), os.path.join(OUT, "iron_nrm.png"), 2.8)
    save_mr(sz, sz, Image.frombytes("L", (sz, sz), bytes(rgh)), Image.frombytes("L", (sz, sz), bytes(mtl)), os.path.join(OUT, "iron_mr.png"))

# --- D. Damp twisted microfiber (CayLauNha strips) ---
def gen_microfiber():
    sz = 256
    rng = random.Random(404)
    alb = bytearray(sz * sz * 3)
    hgt = bytearray(sz * sz)
    rgh = bytearray(sz * sz)
    mtl = bytes([0] * (sz * sz))
    for y in range(sz):
        vn = y / (sz - 1)  # 0=clamp, 1=dirty damp tips
        dirt = max(0.0, (vn - 0.45) / 0.55) ** 1.6
        for x in range(sz):
            xn = x / sz
            weave = math.sin(xn * 6.28318 * 14 + vn * 8.0) * 0.5 + 0.5
            fuzz = rng.uniform(-0.1, 0.1)
            tone = 0.80 + 0.14 * weave + fuzz
            r = clamp((216 * tone) * (1 - dirt * 0.44))
            g = clamp((211 * tone) * (1 - dirt * 0.46))
            b = clamp((198 * tone) * (1 - dirt * 0.48))
            i = y * sz + x
            j = i * 3
            alb[j], alb[j + 1], alb[j + 2] = r, g, b
            hgt[i] = clamp(90 + weave * 120 + fuzz * 90)
            rgh[i] = clamp(232 - dirt * 42)
    Image.frombytes("RGB", (sz, sz), bytes(alb)).save(os.path.join(OUT, "mop_alb.png"))
    save_height_normal(Image.frombytes("L", (sz, sz), bytes(hgt)), os.path.join(OUT, "mop_nrm.png"), 2.2)
    save_mr(sz, sz, Image.frombytes("L", (sz, sz), bytes(rgh)), Image.frombytes("L", (sz, sz), mtl), os.path.join(OUT, "mop_mr.png"))

# --- E. Weathered safety red-orange enamel (XaBeng shaft) ---
def gen_crowbar_enamel():
    sz = 256
    n_chip = px_list(noise_gray(sz, sz, 505, 1.3))
    n_fine = px_list(noise_gray(sz, sz, 506, 0.25))
    rng = random.Random(507)
    alb = Image.new("RGB", (sz, sz))
    hgt = Image.new("L", (sz, sz))
    rgh = Image.new("L", (sz, sz))
    mtl = Image.new("L", (sz, sz))
    ap, hp, rp, mp = [], [], [], []
    for i in range(sz * sz):
        v = (n_chip[i] * 0.65 + n_fine[i] * 0.35) / 255.0
        chip = v > 0.725
        if chip:
            sv = clamp(120 + (v - 0.725) * 260)
            ap.append((sv, clamp(sv - 2), clamp(sv - 4)))
            hp.append(60)
            rp.append(105)
            mp.append(225)
        else:
            wear = (v - 0.4) * 28
            ap.append((clamp(198 - wear), clamp(56 - wear * 0.4), clamp(26 - wear * 0.2)))
            hp.append(clamp(165 + n_fine[i] * 0.12))
            rp.append(clamp(124 + (0.5 - v) * 44))
            mp.append(18)
    alb.putdata(ap)
    hgt.putdata(hp)
    rgh.putdata(rp)
    mtl.putdata(mp)
    # Add realistic scrape lines
    da, dh, dr, dm = ImageDraw.Draw(alb), ImageDraw.Draw(hgt), ImageDraw.Draw(rgh), ImageDraw.Draw(mtl)
    for _ in range(32):
        x0, y0 = rng.randrange(sz), rng.randrange(sz)
        x1, y1 = x0 + rng.randint(-18, 18), y0 + rng.randint(-60, 60)
        w = rng.choice([1, 1, 2])
        da.line([(x0, y0), (x1, y1)], fill=(158, 160, 166), width=w)
        dh.line([(x0, y0), (x1, y1)], fill=40, width=w)
        dr.line([(x0, y0), (x1, y1)], fill=88, width=w)
        dm.line([(x0, y0), (x1, y1)], fill=235, width=w)
    alb.save(os.path.join(OUT, "enamel_alb.png"))
    save_height_normal(hgt, os.path.join(OUT, "enamel_nrm.png"), 2.4)
    save_mr(sz, sz, rgh, mtl, os.path.join(OUT, "enamel_mr.png"))

# --- F. Diamond-knurled anodized aluminum (DenPin grip) ---
def gen_knurl():
    sz = 256
    alb = bytearray(sz * sz * 3)
    hgt = bytearray(sz * sz)
    rgh = bytearray(sz * sz)
    mtl = bytearray(sz * sz)
    freq = 16.0
    for y in range(sz):
        yn = y / sz
        for x in range(sz):
            xn = x / sz
            a = abs(((xn + yn) * freq) % 1.0 - 0.5) * 2.0
            b = abs(((xn - yn) * freq) % 1.0 - 0.5) * 2.0
            d = min(a, b)
            crest = min(1.0, max(0.0, d * 1.45))
            c = clamp(24 + crest * 34)
            i = y * sz + x
            j = i * 3
            alb[j], alb[j + 1], alb[j + 2] = c, clamp(c + 2), clamp(c + 6)
            hgt[i] = clamp(crest * 255)
            rgh[i] = clamp(150 - crest * 62)
            mtl[i] = clamp(185 + crest * 38)
    Image.frombytes("RGB", (sz, sz), bytes(alb)).save(os.path.join(OUT, "knurl_alb.png"))
    save_height_normal(Image.frombytes("L", (sz, sz), bytes(hgt)), os.path.join(OUT, "knurl_nrm.png"), 3.6)
    save_mr(sz, sz, Image.frombytes("L", (sz, sz), bytes(rgh)), Image.frombytes("L", (sz, sz), bytes(mtl)), os.path.join(OUT, "knurl_mr.png"))

# --- G. Blow-molded red HDPE & ivory ABS micro-grain ---
def gen_plastic_grains():
    sz = 256
    n = px_list(noise_gray(sz, sz, 707, 0.7))
    # HDPE red
    alb, hgt, rgh = bytearray(sz*sz*3), bytearray(sz*sz), bytearray(sz*sz)
    for i in range(sz*sz):
        g = (n[i] - 128) / 128.0
        j = i * 3
        alb[j] = clamp(186 + g * 12)
        alb[j+1] = clamp(28 + g * 5)
        alb[j+2] = clamp(24 + g * 5)
        hgt[i] = clamp(128 + g * 65)
        rgh[i] = clamp(118 - g * 18)
    Image.frombytes("RGB", (sz, sz), bytes(alb)).save(os.path.join(OUT, "hdpe_red_alb.png"))
    save_height_normal(Image.frombytes("L", (sz, sz), bytes(hgt)), os.path.join(OUT, "hdpe_red_nrm.png"), 1.5)
    save_mr(sz, sz, Image.frombytes("L", (sz, sz), bytes(rgh)), Image.new("L", (sz, sz), 0), os.path.join(OUT, "hdpe_red_mr.png"))

    # ABS cream
    alb2, rgh2 = bytearray(sz*sz*3), bytearray(sz*sz)
    for i in range(sz*sz):
        g = (n[i] - 128) / 128.0
        j = i * 3
        alb2[j] = clamp(237 + g * 6)
        alb2[j+1] = clamp(234 + g * 6)
        alb2[j+2] = clamp(224 + g * 6)
        rgh2[i] = clamp(92 - g * 12)
    Image.frombytes("RGB", (sz, sz), bytes(alb2)).save(os.path.join(OUT, "abs_cream_alb.png"))
    save_height_normal(Image.frombytes("L", (sz, sz), bytes(hgt)), os.path.join(OUT, "abs_cream_nrm.png"), 0.8)
    save_mr(sz, sz, Image.frombytes("L", (sz, sz), bytes(rgh2)), Image.new("L", (sz, sz), 0), os.path.join(OUT, "abs_cream_mr.png"))

# --- H. BinhPCCC Vietnamese label (1024x512, centered at u=0.5) ---
def gen_pccc_label():
    w, h = 1024, 512
    im = Image.new("RGB", (w, h), (186, 28, 28))
    d = ImageDraw.Draw(im)
    # Subtle side metallic bands + caution striping
    d.rectangle([0, 0, w, 30], fill=(234, 185, 22))
    d.rectangle([0, h - 30, w, h], fill=(234, 185, 22))
    for x in range(-h, w + h, 42):
        d.polygon([(x, 0), (x + 20, 0), (x + 6, 30), (x - 14, 30)], fill=(25, 25, 25))
        d.polygon([(x, h - 30), (x + 20, h - 30), (x + 6, h), (x - 14, h)], fill=(25, 25, 25))
    # White main info card centered at u=0.5 (x=212..812)
    d.rounded_rectangle([208, 46, 816, h - 46], radius=24, fill=(246, 244, 238), outline=(24, 24, 28), width=5)
    # Red top banner inside card
    d.rounded_rectangle([222, 60, 802, 168], radius=16, fill=(186, 24, 24))
    draw_center_text(d, 512, 102, "BÌNH CHỮA CHÁY", 43, (255, 255, 255), stroke_w=2)
    draw_center_text(d, 512, 146, "BỘT ABC · MFZ4 · PCCC", 24, (255, 224, 102), stroke_w=1)
    # 3 step pictogram boxes
    steps = [
        ("1", "RÚT CHỐT", "an toàn"),
        ("2", "HƯỚNG LOA", "vào gốc lửa"),
        ("3", "BÓP VAN", "quét ngang"),
    ]
    for idx, (num, l1, l2) in enumerate(steps):
        bx = 240 + idx * 188
        d.rounded_rectangle([bx, 188, bx + 168, 342], radius=12, fill=(255, 255, 255), outline=(186, 28, 28), width=3)
        d.ellipse([bx + 54, 198, bx + 114, 258], fill=(186, 28, 28))
        draw_center_text(d, bx + 84, 228, num, 34, (255, 255, 255), stroke_w=1)
        draw_center_text(d, bx + 84, 284, l1, 20, (20, 20, 24), stroke_w=1)
        draw_center_text(d, bx + 84, 314, l2, 17, (85, 85, 92))
    # Fire class badges A B C
    d.rounded_rectangle([240, 360, 784, 444], radius=10, fill=(30, 34, 40))
    for i, (cls, desc) in enumerate([("A", "GỖ·VẢI"), ("B", "XĂNG·DẦU"), ("C", "ĐIỆN")]):
        cx = 316 + i * 196
        d.rounded_rectangle([cx - 56, 372, cx - 8, 432], radius=6, fill=(238, 192, 26))
        draw_center_text(d, cx - 32, 402, cls, 34, (20, 20, 24), stroke_w=2)
        draw_left_text(d, cx + 2, 389, desc, 21, (245, 245, 245), stroke_w=1)
    # Back barcode & spec stamp near u=0.06 & u=0.94
    d.rounded_rectangle([24, 140, 176, 360], radius=10, fill=(242, 240, 232))
    draw_center_text(d, 100, 185, "TCVN", 28, (28, 28, 32), stroke_w=1)
    draw_center_text(d, 100, 220, "7026:2013", 20, (186, 28, 28), stroke_w=1)
    draw_center_text(d, 100, 265, "4.0 KG", 24, (28, 28, 32), stroke_w=1)
    draw_center_text(d, 100, 305, "1.2 MPa", 20, (60, 60, 66))
    d.rounded_rectangle([848, 140, 1000, 360], radius=10, fill=(242, 240, 232))
    draw_center_text(d, 924, 195, "PCCC", 30, (186, 28, 28), stroke_w=2)
    draw_center_text(d, 924, 245, "CẦN THƠ", 22, (28, 28, 32), stroke_w=1)
    draw_center_text(d, 924, 290, "MFZ4", 26, (28, 28, 32), stroke_w=1)
    im.save(os.path.join(OUT, "pccc_label.png"))

# --- I. BinhPCCC brass pressure gauge dial (512x512) ---
def gen_pccc_gauge():
    sz = 512
    im = Image.new("RGB", (sz, sz), (242, 240, 232))
    d = ImageDraw.Draw(im)
    cx, cy = sz // 2, sz // 2
    d.ellipse([18, 18, sz - 18, sz - 18], fill=(248, 247, 242), outline=(45, 45, 48), width=10)
    # Red / Green / Red arc zones (angles: 135 to 405 degrees)
    bbox = [58, 58, sz - 58, sz - 58]
    d.arc(bbox, start=135, end=215, fill=(208, 34, 34), width=42)
    d.arc(bbox, start=215, end=310, fill=(24, 148, 68), width=42)
    d.arc(bbox, start=310, end=405, fill=(208, 34, 34), width=42)
    for k in range(11):
        ang = math.radians(135 + k * 27)
        r0 = 152 if k % 2 == 0 else 166
        r1 = 196
        d.line([(cx + math.cos(ang)*r0, cy + math.sin(ang)*r0), (cx + math.cos(ang)*r1, cy + math.sin(ang)*r1)], fill=(20, 20, 24), width=7 if k % 2 == 0 else 4)
    draw_center_text(d, cx, 165, "MFZ4", 34, (32, 32, 36), stroke_w=1)
    draw_center_text(d, cx, 362, "MPa", 38, (32, 32, 36), stroke_w=1)
    draw_center_text(d, cx, 408, "1.2", 26, (24, 148, 68), stroke_w=1)
    # Pointer needle pointing straight into green safe zone
    na = math.radians(268)
    d.polygon([
        (cx + math.cos(na)*172, cy + math.sin(na)*172),
        (cx + math.cos(na + 1.57)*12, cy + math.sin(na + 1.57)*12),
        (cx - math.cos(na)*38, cy - math.sin(na)*38),
        (cx + math.cos(na - 1.57)*12, cy + math.sin(na - 1.57)*12),
    ], fill=(18, 18, 22))
    d.ellipse([cx - 24, cy - 24, cx + 24, cy + 24], fill=(182, 142, 46), outline=(28, 28, 32), width=4)
    im.save(os.path.join(OUT, "pccc_gauge.png"))

# --- J. LonBia label: "BIA TÂY ĐÔ · 330ml" (1024x512 + MR + normal condensation) ---
def gen_lonbia_label():
    w, h = 1024, 512
    im = Image.new("RGB", (w, h), (13, 74, 52))
    rgh = Image.new("L", (w, h), 88)
    mtl = Image.new("L", (w, h), 175)
    d, dr, dm = ImageDraw.Draw(im), ImageDraw.Draw(rgh), ImageDraw.Draw(mtl)
    # Subtle radial metallic sheen stripes
    for x in range(w):
        s = math.sin(x * 0.02454) * 10 + math.sin(x * 0.14) * 3
        d.line([(x, 0), (x, h)], fill=(clamp(13 + s * 0.7), clamp(76 + s * 1.1), clamp(52 + s * 0.8)))
    # Top & bottom burnished gold metallic bands + cream pinstripe
    for y0, y1 in [(0, 48), (h - 48, h)]:
        d.rectangle([0, y0, w, y1], fill=(208, 168, 66))
        dr.rectangle([0, y0, w, y1], fill=56)
        dm.rectangle([0, y0, w, y1], fill=232)
    for y in [54, h - 58]:
        d.rectangle([0, y, w, y + 6], fill=(242, 232, 200))
        dr.rectangle([0, y, w, y + 6], fill=95)
        dm.rectangle([0, y, w, y + 6], fill=60)
    # Heritage shield crest centered at x=512 (u=0.5)
    d.rounded_rectangle([264, 88, 760, 424], radius=48, fill=(238, 228, 198), outline=(212, 168, 56), width=10)
    dr.rounded_rectangle([264, 88, 760, 424], radius=48, fill=102, outline=52, width=10)
    dm.rounded_rectangle([264, 88, 760, 424], radius=48, fill=35, outline=232, width=10)
    d.rounded_rectangle([282, 106, 742, 406], radius=38, fill=(14, 72, 48), outline=(196, 152, 46), width=4)
    # Wheat / rice stalk side flourishes
    for side in (-1, 1):
        bx = 512 + side * 176
        for k in range(6):
            yy = 190 + k * 24
            d.ellipse([bx - 16, yy - 6, bx + 16, yy + 6], fill=(224, 184, 72))
    # Main emerald oval emblem + bold Vietnamese typography
    draw_center_text(d, 512, 148, "★  CẦN THƠ  ★", 25, (238, 202, 92), stroke_w=1)
    draw_center_text(d, 512, 224, "BIA TÂY ĐÔ", 66, (250, 238, 196), stroke_w=2, stroke_fill=(14, 42, 28))
    d.rectangle([340, 276, 684, 282], fill=(224, 182, 68))
    draw_center_text(d, 512, 314, "LAGER ĐẶC BIỆT", 28, (240, 206, 98), stroke_w=1)
    d.rounded_rectangle([404, 342, 620, 390], radius=18, fill=(168, 26, 26), outline=(232, 196, 86), width=3)
    draw_center_text(d, 512, 366, "330 ml · 4.5%", 26, (255, 248, 225), stroke_w=1)
    # Subtle rear panel markings near edges
    d.rounded_rectangle([40, 170, 190, 340], radius=8, fill=(242, 238, 222))
    rng = random.Random(808)
    bx = 54
    while bx < 176:
        bw = rng.choice([2, 3, 5])
        d.rectangle([bx, 200, bx + bw, 310], fill=(20, 22, 24))
        bx += bw + rng.choice([2, 4])
    draw_center_text(d, 115, 186, "8934567 3301", 14, (20, 22, 24))
    draw_center_text(d, 920, 230, "BIA", 36, (238, 202, 92), stroke_w=1)
    draw_center_text(d, 920, 274, "TÂY ĐÔ", 28, (248, 238, 206), stroke_w=1)
    draw_center_text(d, 920, 312, "330ml", 22, (216, 178, 68))
    # Subtle condensation droplets on normal map
    hgt = Image.new("L", (256, 128), 128)
    dh = ImageDraw.Draw(hgt)
    for _ in range(95):
        px, py, pr = rng.randrange(256), rng.randrange(14, 114), rng.choice([1, 2, 2, 3])
        dh.ellipse([px - pr, py - pr, px + pr, py + pr], fill=215)
    hgt = hgt.filter(ImageFilter.GaussianBlur(0.6))
    im.save(os.path.join(OUT, "lonbia_label.png"))
    save_mr(w, h, rgh, mtl, os.path.join(OUT, "lonbia_mr.png"))
    save_height_normal(hgt, os.path.join(OUT, "lonbia_nrm.png"), 1.6)

# --- K. NuocUong label: "NƯỚC SUỐI PHÙ SA · 500ml" (1024x320) ---
def gen_nuocuong_label():
    w, h = 1024, 320
    im = Image.new("RGB", (w, h), (242, 249, 255))
    d = ImageDraw.Draw(im)
    # Deep aqua top & bottom ribbons
    d.rectangle([0, 0, w, 26], fill=(14, 110, 186))
    d.rectangle([0, h - 26, w, h], fill=(14, 110, 186))
    # Flowing Mekong wave curves across entire wrap
    pts1 = [(x, int(212 + math.sin(x * 0.012) * 18)) for x in range(0, w + 1, 16)] + [(w, h - 26), (0, h - 26)]
    pts2 = [(x, int(244 + math.sin(x * 0.012 + 1.4) * 14)) for x in range(0, w + 1, 16)] + [(w, h - 26), (0, h - 26)]
    d.polygon(pts1, fill=(92, 186, 232))
    d.polygon(pts2, fill=(22, 132, 204))
    # Central white-sky badge at u=0.5 (x=512)
    d.ellipse([482, 42, 542, 102], fill=(22, 138, 212))
    d.polygon([(512, 34), (492, 74), (532, 74)], fill=(22, 138, 212))
    d.ellipse([500, 62, 514, 78], fill=(182, 234, 255))
    draw_center_text(d, 512, 130, "NƯỚC SUỐI", 38, (14, 78, 146), stroke_w=1)
    draw_center_text(d, 512, 184, "PHÙ SA", 60, (8, 112, 188), stroke_w=2)
    d.rounded_rectangle([376, 232, 648, 276], radius=16, fill=(255, 255, 255), outline=(14, 110, 186), width=3)
    draw_center_text(d, 512, 254, "500ml · TINH KHIẾT", 24, (12, 82, 152), stroke_w=1)
    # Back nutrition/barcode info
    d.rounded_rectangle([42, 56, 206, 232], radius=8, fill=(255, 255, 255), outline=(140, 190, 224), width=2)
    draw_center_text(d, 124, 80, "KHOÁNG THIÊN NHIÊN", 15, (14, 82, 146), stroke_w=1)
    draw_center_text(d, 124, 106, "pH 7.4 · ĐỒNG BẰNG", 14, (45, 75, 105))
    rng = random.Random(909)
    bx = 62
    while bx < 186:
        bw = rng.choice([2, 3, 4])
        d.rectangle([bx, 132, bx + bw, 214], fill=(22, 34, 48))
        bx += bw + rng.choice([2, 3])
    draw_center_text(d, 902, 132, "CẦN THƠ", 24, (14, 82, 146), stroke_w=1)
    draw_center_text(d, 902, 168, "500 ml", 26, (22, 132, 204), stroke_w=1)
    im.save(os.path.join(OUT, "nuocuong_label.png"))

# --- L. HopSoCuu front label: Red Cross + "SƠ CỨU · Y TẾ" (1024x700) ---
def gen_hopsocuu_front():
    w, h = 1024, 700
    im = Image.new("RGB", (w, h), (242, 240, 232))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([24, 24, w - 24, h - 24], radius=38, fill=(250, 249, 245), outline=(196, 28, 28), width=12)
    d.rounded_rectangle([48, 48, w - 48, h - 48], radius=26, outline=(190, 198, 200), width=3)
    # Bold medical red cross in upper center
    cx, cy = 512, 250
    d.ellipse([cx - 160, cy - 160, cx + 160, cy + 160], fill=(255, 255, 255), outline=(202, 30, 30), width=10)
    d.rectangle([cx - 46, cy - 118, cx + 46, cy + 118], fill=(202, 26, 26))
    d.rectangle([cx - 118, cy - 46, cx + 118, cy + 46], fill=(202, 26, 26))
    # Crisp Vietnamese medical typography
    d.rounded_rectangle([136, 444, 888, 558], radius=18, fill=(198, 26, 26))
    draw_center_text(d, 512, 501, "SƠ CỨU · Y TẾ", 66, (255, 255, 255), stroke_w=2)
    draw_center_text(d, 512, 608, "FIRST AID KIT  ·  CẤP CỨU: 115", 34, (42, 48, 54), stroke_w=1)
    im.save(os.path.join(OUT, "hopsocuu_front.png"))

# --- M. CanXang warning label + level strip ---
def gen_canxang_textures():
    w, h = 768, 512
    im = Image.new("RGB", (w, h), (238, 188, 18))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, w, h], outline=(18, 18, 20), width=16)
    # Hazard black diagonal stripe bottom
    d.rectangle([16, h - 78, w - 16, h - 16], fill=(20, 20, 22))
    draw_center_text(d, w // 2, h - 47, "DỄ CHÁY · TRÁNH XA NGUỒN NHIỆT", 28, (248, 202, 30), stroke_w=1)
    # Red flame diamond on left
    cx, cy = 164, 212
    d.polygon([(cx, cy - 120), (cx + 120, cy), (cx, cy + 120), (cx - 120, cy)], fill=(204, 26, 22), outline=(18, 18, 20), width=10)
    d.polygon([(cx, cy - 84), (cx + 84, cy), (cx, cy + 84), (cx - 84, cy)], outline=(255, 255, 255), width=4)
    # Stylized flame icon
    d.polygon([(cx, cy - 56), (cx + 28, cy + 4), (cx + 18, cy + 42), (cx - 18, cy + 42), (cx - 32, cy + 4)], fill=(255, 232, 82))
    d.polygon([(cx, cy - 22), (cx + 14, cy + 18), (cx, cy + 36), (cx - 14, cy + 18)], fill=(204, 26, 22))
    d.rectangle([cx - 32, cy + 44, cx + 32, cy + 54], fill=(255, 255, 255))
    # Big Vietnamese text on right
    draw_center_text(d, 514, 150, "XĂNG", 118, (186, 22, 20), stroke_w=4, stroke_fill=(24, 18, 16))
    d.rounded_rectangle([322, 236, 706, 326], radius=14, fill=(18, 18, 20))
    draw_center_text(d, 514, 281, "5 LÍT · CẤM LỬA", 42, (255, 224, 62), stroke_w=1)
    draw_center_text(d, 514, 376, "PETROL · NO SMOKING", 26, (28, 28, 30), stroke_w=1)
    im.save(os.path.join(OUT, "canxang_label.png"))

    # Fuel level strip (256x512)
    lw, lh = 256, 512
    lv = Image.new("RGB", (lw, lh), (222, 214, 198))
    dl = ImageDraw.Draw(lv)
    # Amber trace fuel at very bottom (< 0.4L)
    dl.rectangle([0, lh - 46, lw, lh], fill=(196, 134, 42))
    for liter in range(1, 6):
        y = int(lh - (liter / 5.6) * (lh - 36) - 18)
        dl.rectangle([28, y - 4, 136, y + 4], fill=(42, 42, 46))
        draw_left_text(dl, 148, y - 22, f"{liter}L", 36, (32, 32, 36), stroke_w=1)
        if liter < 5:
            ym = int(y - (0.5 / 5.6) * (lh - 36))
            dl.rectangle([52, ym - 2, 118, ym + 2], fill=(95, 92, 88))
    lv.save(os.path.join(OUT, "canxang_level.png"))

# --- N. OngHutXang directional valve collar ---
def gen_siphon_collar():
    w, h = 512, 256
    im = Image.new("RGB", (w, h), (22, 86, 178))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, w, 24], fill=(14, 58, 128))
    d.rectangle([0, h - 24, w, h], fill=(14, 58, 128))
    # Bold directional flow chevrons (left -> right)
    for k in range(4):
        x = 76 + k * 102
        d.polygon([(x, 66), (x + 58, 128), (x, 190), (x + 26, 190), (x + 84, 128), (x + 26, 66)], fill=(250, 252, 255))
    im.save(os.path.join(OUT, "siphon_collar.png"))

# --- O. ChiaKhoa fob face + "0603 · H08" tag ---
def gen_chiakhoa_textures():
    # Smartkey fob face (512x768)
    fw, fh = 512, 768
    fob = Image.new("RGB", (fw, fh), (28, 30, 34))
    df = ImageDraw.Draw(fob)
    df.rounded_rectangle([24, 24, fw - 24, fh - 24], radius=160, fill=(32, 34, 38), outline=(92, 98, 108), width=10)
    # Upper button (lock/unlock)
    df.rounded_rectangle([120, 146, 392, 336], radius=48, fill=(58, 62, 68), outline=(170, 176, 184), width=6)
    df.arc([212, 188, 300, 266], start=180, end=360, fill=(232, 236, 242), width=12)
    df.rounded_rectangle([198, 224, 314, 298], radius=12, fill=(232, 236, 242))
    # Lower button (horn/locate)
    df.rounded_rectangle([120, 378, 392, 568], radius=48, fill=(58, 62, 68), outline=(170, 176, 184), width=6)
    df.polygon([(192, 456), (236, 456), (282, 418), (282, 526), (236, 488), (192, 488)], fill=(232, 236, 242))
    df.arc([270, 434, 332, 510], start=-50, end=50, fill=(232, 236, 242), width=10)
    df.arc([278, 414, 356, 530], start=-50, end=50, fill=(232, 236, 242), width=8)
    # Status LED dot
    df.ellipse([240, 616, 272, 648], fill=(216, 38, 38), outline=(110, 20, 20), width=4)
    draw_center_text(df, 256, 686, "SMART KEY", 24, (148, 154, 162), stroke_w=1)
    fob.save(os.path.join(OUT, "chiakhoa_fob.png"))

    # ID Tag: "0603 · H08" (512x280)
    tw, th = 512, 280
    tag = Image.new("RGB", (tw, th), (16, 118, 76))
    dt = ImageDraw.Draw(tag)
    dt.rounded_rectangle([10, 10, tw - 10, th - 10], radius=34, fill=(18, 122, 78), outline=(204, 32, 32), width=14)
    # White label window inside tag
    dt.rounded_rectangle([38, 62, tw - 38, th - 48], radius=18, fill=(248, 246, 238), outline=(18, 76, 50), width=4)
    draw_center_text(dt, tw // 2, 134, "0603 · H08", 74, (20, 24, 26), stroke_w=2)
    draw_center_text(dt, tw // 2, 202, "CĂN HỘ · XE B1", 26, (186, 28, 28), stroke_w=1)
    tag.save(os.path.join(OUT, "chiakhoa_tag.png"))

# --- P. BanDo Cần Thơ route map: "ĐỒN BỜ TÂY · TUẤT" (1024x1365) ---
def gen_bando_textures():
    w, h = 1024, 1365
    im = Image.new("RGB", (w, h), (235, 226, 204))
    rng = random.Random(1313)
    # Subtle paper fibers
    grain = noise_gray(256, 341, 1314, 0.8).resize((w, h), Image.BILINEAR)
    gp = px_list(grain)
    bp = bytearray(w * h * 3)
    for i, g in enumerate(gp):
        off = (g - 128) * 0.19
        j = i * 3
        bp[j] = clamp(220 + off)
        bp[j + 1] = clamp(206 + off)
        bp[j + 2] = clamp(176 + off)
    im = Image.frombytes("RGB", (w, h), bytes(bp))
    d = ImageDraw.Draw(im)

    # Outer map border
    d.rectangle([28, 28, w - 28, h - 28], outline=(82, 74, 62), width=4)
    d.rectangle([38, 38, w - 38, h - 38], outline=(112, 102, 86), width=2)

    # Subtle urban block street grid (west of Hậu river)
    for gx in range(72, 740, 48):
        d.line([(gx, 120), (gx, h - 110)], fill=(214, 204, 180), width=2)
    for gy in range(132, h - 110, 48):
        d.line([(48, gy), (748, gy)], fill=(214, 204, 180), width=2)
    # Park patches (Công viên Lưu Hữu Phước / riverfront green)
    d.polygon([(310, 310), (410, 310), (410, 390), (310, 390)], fill=(192, 208, 174))
    d.polygon([(560, 490), (650, 490), (650, 580), (560, 580)], fill=(192, 208, 174))
    d.polygon([(190, 960), (380, 960), (380, 1110), (190, 1110)], fill=(198, 210, 178))

    # Sweeping Sông Hậu (Hậu River) eastern curve
    river_pts = [
        (760, 38), (986, 38), (986, 1327), (642, 1327),
        (680, 1160), (742, 995), (812, 845), (856, 680),
        (850, 510), (808, 340), (748, 180),
    ]
    d.polygon(river_pts, fill=(104, 148, 178), outline=(62, 96, 122), width=4)
    # Sông Cần Thơ tributary branching west near Cái Răng
    trib_pts = [
        (40, 880), (240, 868), (470, 902), (690, 875), (810, 835),
        (802, 888), (682, 934), (464, 954), (235, 916), (40, 928),
    ]
    d.polygon(trib_pts, fill=(112, 154, 182), outline=(66, 98, 124), width=3)
    draw_center_text(d, 905, 520, "SÔNG HẬU", 28, (32, 62, 88), stroke_w=1)
    draw_center_text(d, 250, 898, "S. CẦN THƠ", 21, (32, 62, 88), stroke_w=1)

    # Major road corridors (white-cased amber arterial roads)
    def road(pts, w_out=22, w_in=14, col=(248, 240, 212)):
        d.line(pts, fill=(140, 126, 102), width=w_out, joint="curve")
        d.line(pts, fill=col, width=w_in, joint="curve")

    road([(148, 215), (368, 275), (485, 360)])                         # Nguyễn Việt Hồng
    road([(485, 360), (472, 540), (508, 705), (566, 840)], 26, 18, (250, 224, 150))  # Đường 30/4
    road([(220, 445), (370, 560), (508, 705)], 24, 16, (250, 232, 178))              # Đường 3/2
    road([(566, 840), (595, 965), (552, 1085), (488, 1245)], 28, 20, (246, 206, 126)) # Cầu Cái Răng -> QL1A
    road([(54, 1185), (340, 1140), (552, 1085), (720, 1055)], 24, 16, (248, 212, 134)) # QL1A east-west

    # Red ballpoint-pen evacuation route line + arrows!
    route = [(205, 228), (368, 275), (485, 360), (472, 540), (508, 705), (566, 840), (595, 965), (552, 1085), (528, 1146)]
    d.line(route, fill=(188, 26, 26), width=9, joint="curve")
    for p0, p1 in [((270, 248), (320, 262)), ((476, 465), (473, 515)), ((538, 772), (558, 818)), ((578, 1018), (562, 1062))]:
        dx, dy = p1[0] - p0[0], p1[1] - p0[1]
        L = math.hypot(dx, dy)
        ux, uy = dx / L, dy / L
        px, py = -uy, ux
        d.polygon([p1, (p1[0] - ux*24 + px*12, p1[1] - uy*24 + py*12), (p1[0] - ux*24 - px*12, p1[1] - uy*24 - py*12)], fill=(188, 26, 26))

    # Start circle (Apartment 0603 Hiền Nam)
    d.ellipse([172, 195, 238, 261], outline=(188, 26, 26), width=6)
    d.ellipse([193, 216, 217, 240], fill=(188, 26, 26))
    d.rounded_rectangle([62, 140, 326, 186], radius=6, fill=(244, 236, 214), outline=(140, 62, 54), width=2)
    draw_center_text(d, 194, 163, "0603 · HIỀN NAM", 22, (152, 24, 24), stroke_w=1)

    # Road name labels
    draw_center_text(d, 355, 224, "NGUYỄN VIỆT HỒNG", 20, (54, 48, 38), stroke_w=1)
    draw_center_text(d, 588, 535, "ĐƯỜNG 30/4", 24, (54, 48, 38), stroke_w=1)
    draw_center_text(d, 286, 560, "ĐƯỜNG 3/2", 24, (54, 48, 38), stroke_w=1)
    draw_center_text(d, 698, 922, "CẦU CÁI RĂNG", 21, (124, 34, 28), stroke_w=1)
    draw_center_text(d, 265, 1185, "QUỐC LỘ 1A", 26, (54, 48, 38), stroke_w=1)

    # Destination double messy red marker circle: ĐỒN BỜ TÂY
    d.ellipse([438, 1094, 622, 1218], outline=(188, 24, 24), width=8)
    d.ellipse([452, 1106, 614, 1208], outline=(168, 20, 20), width=4)
    d.polygon([(528, 1126), (546, 1166), (510, 1166)], fill=(188, 24, 24))
    # Prominent handwritten-style header & destination banner
    d.rectangle([58, 56, 700, 118], fill=(238, 229, 208))
    draw_left_text(d, 66, 64, "BẢN ĐỒ CẦN THƠ · LỘ TRÌNH THOÁT HIỂM", 27, (42, 38, 32), stroke_w=1)
    # Red handwritten marker note: "ĐỒN BỜ TÂY · TUẤT"
    d.rounded_rectangle([128, 1230, 896, 1306], radius=12, fill=(246, 238, 218), outline=(178, 24, 24), width=4)
    draw_center_text(d, 512, 1268, "ĐỒN BỜ TÂY · TUẤT", 46, (176, 20, 20), stroke_w=2)

    # Small compass rose (top right)
    rx, ry = 885, 165
    d.ellipse([rx - 52, ry - 52, rx + 52, ry + 52], outline=(58, 54, 46), width=3)
    d.polygon([(rx, ry - 44), (rx + 12, ry), (rx, ry + 44), (rx - 12, ry)], fill=(58, 54, 46))
    d.polygon([(rx, ry - 44), (rx + 12, ry), (rx, ry)], fill=(188, 26, 26))
    draw_center_text(d, rx, ry - 68, "B", 24, (188, 26, 26), stroke_w=1)
    # Scale bar
    d.rectangle([76, 1020, 206, 1030], fill=(48, 44, 38))
    d.rectangle([76, 1020, 141, 1030], fill=(240, 232, 210), outline=(48, 44, 38), width=2)
    draw_center_text(d, 141, 1050, "500 m", 19, (48, 44, 38), stroke_w=1)

    # Subtle fold crease shadows (matching 3D accordion folds at y=1/3, 2/3 & x=1/2!)
    crease_overlay = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    dc = ImageDraw.Draw(crease_overlay)
    for fy in [h // 3, (2 * h) // 3]:
        dc.rectangle([0, fy - 10, w, fy + 10], fill=(92, 76, 54, 34))
        dc.line([(0, fy), (w, fy)], fill=(70, 56, 38, 76), width=3)
    dc.rectangle([w // 2 - 8, 0, w // 2 + 8, h], fill=(92, 76, 54, 26))
    dc.line([(w // 2, 0), (w // 2, h)], fill=(70, 56, 38, 60), width=2)
    im = Image.alpha_composite(im.convert("RGBA"), crease_overlay).convert("RGB")
    im.save(os.path.join(OUT, "bando_front.png"))

    # Back panel texture
    back = Image.new("RGB", (512, 682), (224, 215, 194))
    db = ImageDraw.Draw(back)
    db.rectangle([20, 20, 492, 662], outline=(140, 130, 110), width=3)
    db.line([(0, 227), (512, 227)], fill=(158, 146, 124), width=3)
    db.line([(0, 454), (512, 454)], fill=(158, 146, 124), width=3)
    draw_center_text(db, 256, 315, "CẦN THƠ", 42, (112, 102, 86), stroke_w=1)
    draw_center_text(db, 256, 368, "ĐỒN BỜ TÂY", 28, (148, 86, 78))
    back.save(os.path.join(OUT, "bando_back.png"))

    # Paper crease normal map
    pn = Image.new("L", (256, 340), 128)
    dp = ImageDraw.Draw(pn)
    for fy in [113, 227]:
        dp.line([(0, fy), (256, fy)], fill=54, width=4)
        dp.line([(0, fy + 4), (256, fy + 4)], fill=185, width=3)
    dp.line([(128, 0), (128, 340)], fill=82, width=3)
    pn = pn.filter(ImageFilter.GaussianBlur(1.2))
    save_height_normal(pn, os.path.join(OUT, "paper_nrm.png"), 2.0)

# --- Q. PinDuPhong AA battery wrap: "PIN AA · 1.5V · +35%" (1024x512 + MR) ---
def gen_pin_label():
    w, h = 1024, 512
    im = Image.new("RGB", (w, h), (18, 24, 38))
    rgh = Image.new("L", (w, h), 86)
    mtl = Image.new("L", (w, h), 140)
    d, dr, dm = ImageDraw.Draw(im), ImageDraw.Draw(rgh), ImageDraw.Draw(mtl)
    # Metallic copper-gold upper third (y=0..168)
    for y in range(168):
        s = math.sin(y * 0.06) * 14
        d.line([(0, y), (w, y)], fill=(clamp(210 + s), clamp(144 + s * 0.7), clamp(58 + s * 0.3)))
    dr.rectangle([0, 0, w, 168], fill=54)
    dm.rectangle([0, 0, w, 168], fill=232)
    # Accent gold trim line
    d.rectangle([0, 168, w, 184], fill=(242, 200, 92))
    d.rectangle([0, h - 24, w, h], fill=(168, 174, 182))
    dm.rectangle([0, h - 24, w, h], fill=232)
    # Main front typography centered at u=0.5 (x=512)
    draw_center_text(d, 512, 86, "+", 96, (20, 18, 18), stroke_w=3)
    draw_center_text(d, 512, 250, "PIN AA", 84, (250, 212, 92), stroke_w=2)
    draw_center_text(d, 512, 344, "1.5V · +35%", 60, (248, 250, 255), stroke_w=2)
    d.rounded_rectangle([356, 398, 668, 456], radius=14, fill=(28, 108, 188))
    draw_center_text(d, 512, 427, "ALKALINE · DỰ PHÒNG", 24, (255, 255, 255), stroke_w=1)
    # Polarity markers on sides
    draw_center_text(d, 160, 86, "+", 72, (20, 18, 18), stroke_w=2)
    draw_center_text(d, 864, 86, "+", 72, (20, 18, 18), stroke_w=2)
    draw_center_text(d, 160, 422, "—", 52, (220, 224, 232), stroke_w=2)
    draw_center_text(d, 864, 422, "—", 52, (220, 224, 232), stroke_w=2)
    im.save(os.path.join(OUT, "pin_label.png"))
    save_mr(w, h, rgh, mtl, os.path.join(OUT, "pin_mr.png"))

gen_brushed_steel()
gen_walnut()
gen_cast_iron()
gen_microfiber()
gen_crowbar_enamel()
gen_knurl()
gen_plastic_grains()
gen_pccc_label()
gen_pccc_gauge()
gen_lonbia_label()
gen_nuocuong_label()
gen_hopsocuu_front()
gen_canxang_textures()
gen_siphon_collar()
gen_chiakhoa_textures()
gen_bando_textures()
gen_pin_label()
print("TEXTURES_OK", len(os.listdir(OUT)))
`;

// ---------------------------------------------------------------------------
// 2. High-precision glTF 2.0 binary builder (directly in glTF right-handed space!)
//    - flipV(geo) converts Three.js bottom-left UVs to glTF top-left UVs
//    - ZERO external URIs, ZERO KHR_materials_emissive_strength
//    - Hierarchy: one clean root node per GLB -> named mesh child nodes
// ---------------------------------------------------------------------------
class GLBAssetBuilder {
  constructor(name, texDir) {
    this.name = name;
    this.texDir = texDir;
    this.chunks = [];
    this.byteLen = 0;
    this.bufferViews = [];
    this.accessors = [];
    this.images = [];
    this.textures = [];
    this.samplers = [];
    this.samplerCache = new Map();
    this.materials = [];
    this.meshes = [];
    this.nodes = [];
    this.imgCache = new Map();
    this.texCache = new Map();
    this.matCache = new Map();
    this.batches = new Map();
    this.triCount = 0;
  }
  _pad4() {
    const rem = this.byteLen & 3;
    if (rem) {
      const pad = 4 - rem;
      this.chunks.push(Buffer.alloc(pad));
      this.byteLen += pad;
    }
  }
  _addView(buf, target) {
    this._pad4();
    const view = { buffer: 0, byteOffset: this.byteLen, byteLength: buf.length };
    if (target) view.target = target;
    this.bufferViews.push(view);
    this.chunks.push(buf);
    this.byteLen += buf.length;
    return this.bufferViews.length - 1;
  }
  _sampler(wrapRepeat = true) {
    const key = wrapRepeat ? 'R' : 'C';
    if (this.samplerCache.has(key)) return this.samplerCache.get(key);
    const wrap = wrapRepeat ? 10497 : 33071;
    const idx = this.samplers.push({ magFilter: 9729, minFilter: 9987, wrapS: wrap, wrapT: wrap }) - 1;
    this.samplerCache.set(key, idx);
    return idx;
  }
  _pngTex(filename, clamp = false) {
    const key = filename + (clamp ? '|C' : '|R');
    if (this.texCache.has(key)) return this.texCache.get(key);
    let imgIdx = this.imgCache.get(filename);
    if (imgIdx === undefined) {
      const full = path.join(this.texDir, filename);
      const buf = fs.readFileSync(full);
      const bv = this._addView(buf);
      imgIdx = this.images.push({
        bufferView: bv,
        mimeType: 'image/png',
        name: path.basename(filename, '.png'),
      }) - 1;
      this.imgCache.set(filename, imgIdx);
    }
    const texIdx = this.textures.push({
      source: imgIdx,
      sampler: this._sampler(!clamp),
    }) - 1;
    this.texCache.set(key, texIdx);
    return texIdx;
  }
  mat(name, cfg = {}) {
    if (this.matCache.has(name)) return this.matCache.get(name);
    // glTF 2.0 spec: baseColorFactor is LINEAR; convert authored sRGB color literals!
    const s2l = (c) => (c <= 0.04045 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4));
    const rawCol = cfg.color ?? [1, 1, 1, cfg.alpha ?? 1];
    const linCol = cfg.linear ? rawCol : [s2l(rawCol[0]), s2l(rawCol[1]), s2l(rawCol[2]), rawCol[3] ?? 1];
    const pbr = {
      baseColorFactor: linCol,
      metallicFactor: cfg.metal ?? 0.0,
      roughnessFactor: cfg.rough ?? 0.6,
    };
    if (cfg.baseMap) pbr.baseColorTexture = { index: this._pngTex(cfg.baseMap, !!cfg.clamp) };
    if (cfg.mrMap) {
      pbr.metallicRoughnessTexture = { index: this._pngTex(cfg.mrMap, !!cfg.clamp) };
      pbr.metallicFactor = cfg.metal ?? 1.0;
      pbr.roughnessFactor = cfg.rough ?? 1.0;
    }
    const m = { name, pbrMetallicRoughness: pbr };
    if (cfg.normalMap) {
      m.normalTexture = { index: this._pngTex(cfg.normalMap, !!cfg.clamp), scale: cfg.normalScale ?? 1.0 };
    }
    if (cfg.emissive) {
      m.emissiveFactor = cfg.emissive; // NEVER add KHR_materials_emissive_strength
    }
    if (cfg.alphaMode) m.alphaMode = cfg.alphaMode;
    if (cfg.doubleSided) m.doubleSided = true;
    const idx = this.materials.push(m) - 1;
    this.matCache.set(name, idx);
    return idx;
  }
  add(partName, matIdx, geo, opts = {}) {
    const g = geo.index ? geo.toNonIndexed() : geo.clone();
    for (const k of Object.keys(g.attributes)) {
      if (k !== 'position' && k !== 'normal' && k !== 'uv') g.deleteAttribute(k);
    }
    if (!g.attributes.normal) g.computeVertexNormals();
    if (!g.attributes.uv) {
      g.setAttribute('uv', new THREE.Float32BufferAttribute(new Float32Array(g.attributes.position.count * 2), 2));
    }
    // Flip V for glTF top-left PNG origin unless caller explicitly set keepUv
    if (!opts.keepUv) {
      const uv = g.attributes.uv;
      for (let i = 0; i < uv.count; i++) uv.setY(i, 1.0 - uv.getY(i));
    }
    if (opts.uvScale) {
      const [su, sv] = Array.isArray(opts.uvScale) ? opts.uvScale : [opts.uvScale, opts.uvScale];
      const uv = g.attributes.uv;
      for (let i = 0; i < uv.count; i++) uv.setXY(i, uv.getX(i) * su, uv.getY(i) * sv);
    }
    if (opts.pos || opts.rot || opts.scale) {
      const p = opts.pos ?? [0, 0, 0];
      const r = opts.rot ?? [0, 0, 0];
      const s = opts.scale ?? [1, 1, 1];
      const m = new THREE.Matrix4().compose(
        new THREE.Vector3(p[0], p[1], p[2]),
        new THREE.Quaternion().setFromEuler(new THREE.Euler(r[0], r[1], r[2], opts.order || 'YXZ')),
        new THREE.Vector3(s[0], s[1], s[2]),
      );
      g.applyMatrix4(m);
    }
    // Verify finite unit normals
    const nrm = g.attributes.normal;
    for (let i = 0; i < nrm.count; i++) {
      let nx = nrm.getX(i), ny = nrm.getY(i), nz = nrm.getZ(i);
      const len = Math.hypot(nx, ny, nz);
      if (!Number.isFinite(len) || len < 1e-6) {
        nrm.setXYZ(i, 0, 1, 0);
      } else {
        nrm.setXYZ(i, nx / len, ny / len, nz / len);
      }
    }
    // Keep insertion order so transparent water/glass nodes render AFTER opaque inner parts
    const key = `${partName}|${matIdx}`;
    let batch = this.batches.get(key);
    if (!batch) {
      batch = { name: partName, matIdx, geos: [] };
      this.batches.set(key, batch);
    }
    this.triCount += g.attributes.position.count / 3;
    batch.geos.push(g);
  }
  build() {
    const childNodeIndices = [];
    for (const [, batch] of this.batches) {
      const merged = mergeGeometries(batch.geos, false);
      batch.geos.forEach((g) => g.dispose());
      if (!merged) continue;
      const rawPos = merged.attributes.position.array;
      const rawNrm = merged.attributes.normal.array;
      const rawUv = merged.attributes.uv.array;
      const rawCount = rawPos.length / 3;
      const idxMap = new Map();
      const posL = [], nrmL = [], uvL = [], idxL = [];
      for (let i = 0; i < rawCount; i++) {
        const px = rawPos[i * 3], py = rawPos[i * 3 + 1], pz = rawPos[i * 3 + 2];
        const nx = rawNrm[i * 3], ny = rawNrm[i * 3 + 1], nz = rawNrm[i * 3 + 2];
        const u = rawUv[i * 2], v = rawUv[i * 2 + 1];
        // High precision (0.01 mm) so fine rivets, key teeth, and AA nubs never collapse
        const key = `${Math.round(px * 100000)},${Math.round(py * 100000)},${Math.round(pz * 100000)},${Math.round(nx * 1000)},${Math.round(ny * 1000)},${Math.round(nz * 1000)},${Math.round(u * 4000)},${Math.round(v * 4000)}`;
        let vi = idxMap.get(key);
        if (vi === undefined) {
          vi = posL.length / 3;
          idxMap.set(key, vi);
          posL.push(px, py, pz);
          const l = Math.hypot(nx, ny, nz) || 1;
          nrmL.push(nx / l, ny / l, nz / l);
          uvL.push(u, v);
        }
        idxL.push(vi);
      }
      const posArr = new Float32Array(posL);
      const nrmArr = new Float32Array(nrmL);
      const uvArr = new Float32Array(uvL);
      const count = posArr.length / 3;
      const useU16 = count <= 65535;
      const idxArr = useU16 ? new Uint16Array(idxL) : new Uint32Array(idxL);
      const min = [Infinity, Infinity, Infinity], max = [-Infinity, -Infinity, -Infinity];
      for (let i = 0; i < count; i++) {
        const x = posArr[i * 3], y = posArr[i * 3 + 1], z = posArr[i * 3 + 2];
        if (x < min[0]) min[0] = x; if (x > max[0]) max[0] = x;
        if (y < min[1]) min[1] = y; if (y > max[1]) max[1] = y;
        if (z < min[2]) min[2] = z; if (z > max[2]) max[2] = z;
      }
      const bvPos = this._addView(Buffer.from(posArr.buffer), 34962);
      const bvNrm = this._addView(Buffer.from(nrmArr.buffer), 34962);
      const bvUv = this._addView(Buffer.from(uvArr.buffer), 34962);
      const bvIdx = this._addView(Buffer.from(idxArr.buffer), 34963);
      const aPos = this.accessors.push({ bufferView: bvPos, componentType: 5126, count, type: 'VEC3', min, max }) - 1;
      const aNrm = this.accessors.push({ bufferView: bvNrm, componentType: 5126, count, type: 'VEC3' }) - 1;
      const aUv = this.accessors.push({ bufferView: bvUv, componentType: 5126, count, type: 'VEC2' }) - 1;
      const aIdx = this.accessors.push({ bufferView: bvIdx, componentType: useU16 ? 5123 : 5125, count: idxArr.length, type: 'SCALAR' }) - 1;
      const meshIdx = this.meshes.push({
        name: batch.name,
        primitives: [{ attributes: { POSITION: aPos, NORMAL: aNrm, TEXCOORD_0: aUv }, indices: aIdx, material: batch.matIdx }],
      }) - 1;
      const nodeIdx = this.nodes.push({ name: batch.name, mesh: meshIdx }) - 1;
      childNodeIndices.push(nodeIdx);
      merged.dispose();
    }
    const rootIdx = this.nodes.push({ name: this.name, children: childNodeIndices }) - 1;
    this._pad4();
    const binBuf = Buffer.concat(this.chunks);
    const gltf = {
      asset: { version: '2.0', generator: 'VCL Unity Weapons & Props Builder v1.0' },
      scene: 0,
      scenes: [{ name: this.name, nodes: [rootIdx] }],
      nodes: this.nodes,
      meshes: this.meshes,
      materials: this.materials,
      accessors: this.accessors,
      bufferViews: this.bufferViews,
      buffers: [{ byteLength: binBuf.length }],
    };
    if (this.textures.length) gltf.textures = this.textures;
    if (this.images.length) gltf.images = this.images;
    if (this.samplers.length) gltf.samplers = this.samplers;
    let jsonBuf = Buffer.from(JSON.stringify(gltf), 'utf8');
    const jpad = (4 - (jsonBuf.length & 3)) & 3;
    if (jpad) jsonBuf = Buffer.concat([jsonBuf, Buffer.alloc(jpad, 0x20)]);
    const totalLen = 12 + 8 + jsonBuf.length + 8 + binBuf.length;
    const header = Buffer.alloc(12);
    header.write('glTF', 0, 'ascii');
    header.writeUInt32LE(2, 4);
    header.writeUInt32LE(totalLen, 8);
    const jHdr = Buffer.alloc(8);
    jHdr.writeUInt32LE(jsonBuf.length, 0);
    jHdr.writeUInt32LE(0x4E4F534A, 4);
    const bHdr = Buffer.alloc(8);
    bHdr.writeUInt32LE(binBuf.length, 0);
    bHdr.writeUInt32LE(0x004E4942, 4);
    return { buffer: Buffer.concat([header, jHdr, jsonBuf, bHdr, binBuf]), tris: this.triCount };
  }
}

// Utility: box-projected planar UVs for custom non-UV'd shapes (in meters)
function boxProjectUV(geo, scale = 0.25) {
  const g = geo.index ? geo.toNonIndexed() : geo.clone();
  if (!g.attributes.normal) g.computeVertexNormals();
  const pos = g.attributes.position;
  const nrm = g.attributes.normal;
  const uvs = new Float32Array(pos.count * 2);
  for (let i = 0; i < pos.count; i++) {
    const x = pos.getX(i), y = pos.getY(i), z = pos.getZ(i);
    const ax = Math.abs(nrm.getX(i)), ay = Math.abs(nrm.getY(i)), az = Math.abs(nrm.getZ(i));
    let u, v;
    if (ay >= ax && ay >= az) { u = x; v = -z; }
    else if (ax >= az) { u = nrm.getX(i) > 0 ? -z : z; v = y; }
    else { u = nrm.getZ(i) > 0 ? x : -x; v = y; }
    uvs[i * 2] = u / scale;
    uvs[i * 2 + 1] = v / scale;
  }
  g.setAttribute('uv', new THREE.BufferAttribute(uvs, 2));
  return g;
}

// Helper: flat-sided quad strip ribbon / custom indexed mesh builder
function makeIndexedGeo(positions, uvs, indices, smooth = true) {
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  g.setAttribute('uv', new THREE.Float32BufferAttribute(uvs, 2));
  g.setIndex(indices);
  g.computeVertexNormals();
  if (!smooth) {
    const ni = g.toNonIndexed();
    ni.computeVertexNormals();
    g.dispose();
    return ni;
  }
  return g;
}

// Helper: lathe wrapper with clean outward normals
function makeLathe(pts, seg = 16) {
  return new THREE.LatheGeometry(pts.map(([r, y]) => new THREE.Vector2(Math.max(r, 0.0002), y)), seg);
}

// Helper: close a cylinder label nicely (rotateY PI so u=0.5 faces glTF +Z!)
function addWrappedLabel(b, partName, matIdx, r, h, yCenter, seg = 48) {
  const geo = new THREE.CylinderGeometry(r, r, h, seg, 1, true);
  b.add(partName, matIdx, geo, { pos: [0, yCenter, 0], rot: [0, Math.PI, 0] });
  geo.dispose();
}

// ---------------------------------------------------------------------------
// 3. The 14 High-Craft Weapon & Pickup Builders
// ---------------------------------------------------------------------------

function buildDaoBep(texDir) {
  // L=0.32m (y: -0.060..+0.260), blade 0.195m (+0.065..+0.260), handle 0.125m (-0.060..+0.065), edge +Z
  const b = new GLBAssetBuilder('DaoBep', texDir);
  const mSteel = b.mat('DaoBep_BrushedSteel', { baseMap: 'steel_alb.png', mrMap: 'steel_mr.png', normalMap: 'steel_nrm.png', color: [0.95, 0.96, 0.98, 1], normalScale: 0.65 });
  const mEdge = b.mat('DaoBep_BevelEdge', { color: [0.92, 0.94, 0.97, 1], metal: 0.98, rough: 0.14 });
  const mBolster = b.mat('DaoBep_Bolster', { color: [0.76, 0.78, 0.81, 1], metal: 0.94, rough: 0.24 });
  const mWalnut = b.mat('DaoBep_Walnut', { baseMap: 'walnut_alb.png', mrMap: 'walnut_mr.png', normalMap: 'walnut_nrm.png', normalScale: 0.85 });
  const mBrass = b.mat('DaoBep_BrassRivet', { color: [0.85, 0.68, 0.28, 1], metal: 0.92, rough: 0.24 });

  // Lofted wedge chef blade along Y (spine at -Z, cutting edge at +Z, thin in X)
  const stations = [
    // [y, zSpine, zBevel, zEdge, halfThickSpine]
    [0.064, -0.0170, 0.0210, 0.0290, 0.0016],
    [0.095, -0.0172, 0.0202, 0.0282, 0.0015],
    [0.135, -0.0170, 0.0176, 0.0252, 0.00135],
    [0.175, -0.0160, 0.0132, 0.0200, 0.00115],
    [0.212, -0.0136, 0.0068, 0.0124, 0.00090],
    [0.240, -0.0102, 0.0000, 0.0038, 0.00062],
    [0.260, -0.0062, -0.0056, -0.0050, 0.00025],
  ];
  const makeBladeFaces = (partName, mat, zAIdx, zBIdx, xHalfFn) => {
    const pos = [], uvs = [], idx = [];
    for (let i = 0; i < stations.length - 1; i++) {
      const s0 = stations[i], s1 = stations[i + 1];
      for (const side of [-1, 1]) {
        const base = pos.length / 3;
        const t0a = xHalfFn(s0, 0), t0b = xHalfFn(s0, 1);
        const t1a = xHalfFn(s1, 0), t1b = xHalfFn(s1, 1);
        pos.push(
          side * t0a, s0[0], s0[zAIdx],
          side * t0b, s0[0], s0[zBIdx],
          side * t1b, s1[0], s1[zBIdx],
          side * t1a, s1[0], s1[zAIdx],
        );
        const v0 = (s0[0] - 0.064) / 0.196, v1 = (s1[0] - 0.064) / 0.196;
        uvs.push(0, v0, 1, v0, 1, v1, 0, v1);
        if (side > 0) idx.push(base, base + 1, base + 2, base, base + 2, base + 3);
        else idx.push(base, base + 2, base + 1, base, base + 3, base + 2);
      }
    }
    const geo = makeIndexedGeo(pos, uvs, idx, true);
    b.add(partName, mat, geo);
    geo.dispose();
  };
  // Main brushed satin flat
  makeBladeFaces('DaoBep_BladeFlat', mSteel, 1, 2, (s, end) => (end === 0 ? s[4] : s[4] * 0.42));
  // Ground mirror bevel edge
  makeBladeFaces('DaoBep_BladeBevel', mEdge, 2, 3, (s, end) => (end === 0 ? s[4] * 0.42 : 0.00018));
  // Blade spine cap & heel cap (closed solid!)
  const spPos = [], spUv = [], spIdx = [];
  for (let i = 0; i < stations.length - 1; i++) {
    const s0 = stations[i], s1 = stations[i + 1];
    const base = spPos.length / 3;
    spPos.push(-s0[4], s0[0], s0[1], s0[4], s0[0], s0[1], s1[4], s1[0], s1[1], -s1[4], s1[0], s1[1]);
    spUv.push(0, i * 0.16, 0.1, i * 0.16, 0.1, (i + 1) * 0.16, 0, (i + 1) * 0.16);
    spIdx.push(base, base + 2, base + 1, base, base + 3, base + 2);
  }
  const s0 = stations[0];
  const hb = spPos.length / 3;
  spPos.push(-s0[4], s0[0], s0[1], s0[4], s0[0], s0[1], s0[4]*0.42, s0[0], s0[2], -s0[4]*0.42, s0[0], s0[2]);
  spUv.push(0, 0, 0.1, 0, 0.1, 0.2, 0, 0.2);
  spIdx.push(hb, hb + 1, hb + 2, hb, hb + 2, hb + 3);
  const spGeo = makeIndexedGeo(spPos, spUv, spIdx, false);
  b.add('DaoBep_BladeSpine', mSteel, spGeo);
  spGeo.dispose();

  // Forged steel bolster / finger guard
  const bolShape = new THREE.Shape();
  bolShape.moveTo(-0.017, 0.048);
  bolShape.lineTo(0.012, 0.048);
  bolShape.quadraticCurveTo(0.025, 0.056, 0.022, 0.068);
  bolShape.lineTo(-0.017, 0.068);
  bolShape.closePath();
  const bolGeo = boxProjectUV(new THREE.ExtrudeGeometry(bolShape, { depth: 0.014, bevelEnabled: true, bevelThickness: 0.004, bevelSize: 0.003, bevelSegments: 2 }), 0.08);
  // Extrude is in XY with depth +Z; rotY(-PI/2) maps +Z -> -X and +X -> +Z!
  b.add('DaoBep_Bolster', mBolster, bolGeo, { pos: [0.007, 0, 0], rot: [0, -Math.PI / 2, 0] });
  bolGeo.dispose();

  // Full tang steel strip
  const tangShape = new THREE.Shape();
  tangShape.moveTo(-0.0165, 0.050);
  tangShape.lineTo(0.0085, 0.050);
  tangShape.lineTo(0.0095, -0.048);
  tangShape.quadraticCurveTo(0.0145, -0.056, 0.004, -0.060);
  tangShape.lineTo(-0.0155, -0.058);
  tangShape.quadraticCurveTo(-0.0195, -0.025, -0.0165, 0.050);
  const tangGeo = boxProjectUV(new THREE.ExtrudeGeometry(tangShape, { depth: 0.0034, bevelEnabled: false }), 0.1);
  b.add('DaoBep_Tang', mBolster, tangGeo, { pos: [0.0017, 0, 0], rot: [0, -Math.PI / 2, 0] });
  tangGeo.dispose();

  // Contoured walnut handle scales (left & right with beveled outer swell)
  const hShape = new THREE.Shape();
  hShape.moveTo(-0.0165, 0.049);
  hShape.lineTo(0.0085, 0.049);
  hShape.quadraticCurveTo(0.0055, 0.012, 0.0098, -0.020);
  hShape.quadraticCurveTo(0.0148, -0.048, 0.0065, -0.0595);
  hShape.lineTo(-0.0155, -0.0575);
  hShape.quadraticCurveTo(-0.0198, -0.016, -0.0165, 0.049);
  for (const side of [-1, 1]) {
    const sc = boxProjectUV(new THREE.ExtrudeGeometry(hShape, { depth: 0.0042, bevelEnabled: true, bevelThickness: 0.0058, bevelSize: 0.0022, bevelSegments: 3 }), 0.12);
    const xOff = side > 0 ? 0.0058 : -0.0016;
    b.add('DaoBep_Handle', mWalnut, sc, { pos: [xOff, 0, 0], rot: [0, -Math.PI / 2, 0] });
    sc.dispose();
  }

  // 3 domed brass rivets passing cleanly through handle
  const rivY = [-0.036, 0.002, 0.034];
  const rivZ = [-0.004, -0.0045, -0.0035];
  const rivCyl = new THREE.CylinderGeometry(0.0028, 0.0028, 0.0235, 16);
  const rivCap = new THREE.SphereGeometry(0.0029, 12, 8, 0, Math.PI * 2, 0, Math.PI * 0.5);
  for (let i = 0; i < 3; i++) {
    b.add('DaoBep_Rivets', mBrass, rivCyl, { pos: [0, rivY[i], rivZ[i]], rot: [0, 0, Math.PI / 2] });
    b.add('DaoBep_Rivets', mBrass, rivCap, { pos: [0.0112, rivY[i], rivZ[i]], rot: [0, 0, -Math.PI / 2], scale: [1, 0.45, 1] });
    b.add('DaoBep_Rivets', mBrass, rivCap, { pos: [-0.0112, rivY[i], rivZ[i]], rot: [0, 0, Math.PI / 2], scale: [1, 0.45, 1] });
  }
  rivCyl.dispose(); rivCap.dispose();
  return b.build();
}

function buildChaoGang(texDir) {
  // L=0.42m (y: -0.105..+0.315), pan OD 0.24m (R=0.120 centered y=+0.195), bowl opening +Z, depth 0.052m (z: -0.026..+0.026)
  const b = new GLBAssetBuilder('ChaoGang', texDir);
  const mIron = b.mat('ChaoGang_Iron', { baseMap: 'iron_alb.png', mrMap: 'iron_mr.png', normalMap: 'iron_nrm.png', normalScale: 0.62 });
  const mSeasoned = b.mat('ChaoGang_Seasoned', { baseMap: 'iron_alb.png', mrMap: 'iron_mr.png', normalMap: 'iron_nrm.png', color: [1.0, 0.90, 0.80, 1], linear: true, normalScale: 0.45 });

  // Solid revolved skillet cross-section (flat bottom z=-0.026, rim z=+0.026)
  // Lathe revolves around Y; we rotate X +90° so +Y becomes +Z!
  const pts = [
    [0.0005, -0.024], [0.068, -0.024], [0.072, -0.026], [0.094, -0.026],
    [0.102, -0.022], [0.114, 0.002], [0.120, 0.022], [0.119, 0.026],
    [0.113, 0.026], [0.109, 0.019], [0.097, -0.014], [0.088, -0.019],
    [0.0005, -0.019],
  ];
  const panGeo = makeLathe(pts, 56);
  // Sculpt dual pour spouts at ±X (around lathe angle 0/PI after rotX(+90°) -> theta=±PI/2!)
  const p = panGeo.attributes.position;
  for (let i = 0; i < p.count; i++) {
    const x = p.getX(i), y = p.getY(i), z = p.getZ(i);
    const r = Math.hypot(x, z);
    if (y > 0.004 && r > 0.105) {
      const ang = Math.atan2(z, x);
      const spout = Math.pow(Math.max(0, Math.abs(Math.cos(ang))), 18);
      if (spout > 0.01) {
        const hF = Math.min(1, (y - 0.004) / 0.022);
        const flare = 0.013 * spout * hF;
        const dip = 0.005 * spout * hF;
        const sc = (r + flare) / r;
        p.setXYZ(i, x * sc, y - dip, z * sc);
      }
    }
  }
  panGeo.computeVertexNormals();
  // Rotate X +PI/2 so bowl opens +Z (lathe +Y -> +Z)
  b.add('ChaoGang_Bowl', mIron, boxProjectUV(panGeo.clone().rotateX(Math.PI / 2), 0.22), { pos: [0, 0.195, 0] });
  panGeo.dispose();

  // Seasoned bronze-tinted inner cooking surface disc sitting cleanly at z=-0.0185
  const disc = new THREE.CircleGeometry(0.089, 44);
  b.add('ChaoGang_InnerPatina', mSeasoned, disc, { pos: [0, 0.195, -0.0184], keepUv: false });
  disc.dispose();

  // Thumb-rest sloped cast-iron collar joining handle to skillet rim (y: 0.064..0.095)
  const collar = new RoundedBoxGeometry(0.044, 0.036, 0.018, 2, 0.004);
  b.add('ChaoGang_Collar', mIron, boxProjectUV(collar, 0.14), { pos: [0, 0.072, 0.010], rot: [0.30, 0, 0] });
  collar.dispose();

  // Tapered cast-iron handle with genuine pierced teardrop hanging hole!
  const hShape = new THREE.Shape();
  hShape.moveTo(-0.016, 0.082);
  hShape.lineTo(0.016, 0.082);
  hShape.lineTo(0.0125, -0.030);
  hShape.lineTo(0.0155, -0.082);
  hShape.quadraticCurveTo(0.016, -0.105, 0.0, -0.105);
  hShape.quadraticCurveTo(-0.016, -0.105, -0.0155, -0.082);
  hShape.lineTo(-0.0125, -0.030);
  hShape.closePath();
  // Pierced teardrop hanging hole
  const hole = new THREE.Path();
  hole.moveTo(0, -0.065);
  hole.quadraticCurveTo(0.0068, -0.074, 0.0065, -0.086);
  hole.quadraticCurveTo(0, -0.096, -0.0065, -0.086);
  hole.quadraticCurveTo(-0.0068, -0.074, 0, -0.065);
  hShape.holes.push(hole);
  const hGeo = boxProjectUV(new THREE.ExtrudeGeometry(hShape, { depth: 0.010, bevelEnabled: true, bevelThickness: 0.003, bevelSize: 0.0022, bevelSegments: 2 }), 0.14);
  b.add('ChaoGang_Handle', mIron, hGeo, { pos: [0, 0, 0.010], rot: [0.06, 0, 0] });
  hGeo.dispose();

  // Underside stiffening rib
  const rib = new RoundedBoxGeometry(0.012, 0.135, 0.008, 1, 0.003);
  b.add('ChaoGang_HandleRib', mIron, boxProjectUV(rib, 0.14), { pos: [0, 0.010, 0.004], rot: [0.06, 0, 0] });
  rib.dispose();

  return b.build();
}

function buildCayLauNha(texDir) {
  // L=1.32m (y: -0.420 endcap .. +0.900 mop strips), palm grip y=0
  const b = new GLBAssetBuilder('CayLauNha', texDir);
  const mAlu = b.mat('Mop_Aluminum', { baseMap: 'steel_alb.png', mrMap: 'steel_mr.png', normalMap: 'steel_nrm.png', color: [0.92, 0.94, 0.96, 1], normalScale: 0.45 });
  const mTeal = b.mat('Mop_TealPlastic', { color: [0.08, 0.50, 0.52, 1], metal: 0.0, rough: 0.36 });
  const mTealDark = b.mat('Mop_TealDark', { color: [0.05, 0.34, 0.37, 1], metal: 0.0, rough: 0.52 });
  const mGrip = b.mat('Mop_FoamGrip', { color: [0.16, 0.18, 0.20, 1], metal: 0.0, rough: 0.86 });
  const mMop = b.mat('Mop_Microfiber', { baseMap: 'mop_alb.png', mrMap: 'mop_mr.png', normalMap: 'mop_nrm.png', normalScale: 0.9, clamp: true });

  // Tubular aluminum/stainless pole (y=-0.35..+0.77, Ø 0.024m)
  const pole = new THREE.CylinderGeometry(0.012, 0.012, 1.12, 12);
  b.add('CayLauNha_Pole', mAlu, pole, { pos: [0, 0.21, 0], uvScale: [1, 4] });
  pole.dispose();

  // Ribbed dark foam grip around palm center y=0
  const grip = new THREE.CylinderGeometry(0.0142, 0.0142, 0.21, 12);
  b.add('CayLauNha_Grip', mGrip, grip, { pos: [0, 0.0, 0] });
  grip.dispose();
  const gRing = new THREE.TorusGeometry(0.0145, 0.0014, 5, 12);
  for (let i = -3; i <= 3; i++) {
    b.add('CayLauNha_Grip', mTealDark, gRing, { pos: [0, i * 0.026, 0], rot: [Math.PI / 2, 0, 0] });
  }
  gRing.dispose();

  // Mid-pole ribbed telescopic locking collar (y=+0.28)
  const lock = new THREE.CylinderGeometry(0.016, 0.016, 0.068, 20);
  b.add('CayLauNha_LockCollar', mTeal, lock, { pos: [0, 0.28, 0] });
  lock.dispose();
  const lRib = new THREE.BoxGeometry(0.004, 0.056, 0.035);
  for (let k = 0; k < 4; k++) {
    b.add('CayLauNha_LockCollar', mTealDark, lRib, { pos: [0, 0.28, 0], rot: [0, k * Math.PI / 4, 0] });
  }
  lRib.dispose();

  // Teal endcap + hanging loop (-0.420..-0.340)
  const cap = makeLathe([[0.0005, -0.052], [0.014, -0.050], [0.0165, -0.038], [0.0165, 0.005], [0.0135, 0.018], [0.0125, 0.024]], 20);
  b.add('CayLauNha_EndCap', mTeal, cap, { pos: [0, -0.352, 0] });
  cap.dispose();
  const loop = new THREE.TorusGeometry(0.013, 0.0036, 10, 22);
  b.add('CayLauNha_EndCap', mTealDark, loop, { pos: [0, -0.407, 0] });
  loop.dispose();

  // Teal swivel head socket & twin-jaw clamp (y=0.73..0.82)
  const neck = new THREE.CylinderGeometry(0.018, 0.014, 0.062, 20);
  b.add('CayLauNha_HeadClamp', mTeal, neck, { pos: [0, 0.748, 0] });
  neck.dispose();
  const yoke = new RoundedBoxGeometry(0.056, 0.038, 0.044, 2, 0.006);
  b.add('CayLauNha_HeadClamp', mTeal, yoke, { pos: [0, 0.785, 0] });
  yoke.dispose();
  const jaw = new RoundedBoxGeometry(0.242, 0.028, 0.062, 2, 0.006);
  b.add('CayLauNha_HeadClamp', mTeal, jaw, { pos: [0, 0.808, 0] });
  jaw.dispose();
  const pin = new THREE.CylinderGeometry(0.0055, 0.0055, 0.066, 14);
  b.add('CayLauNha_HeadPivot', mAlu, pin, { pos: [0, 0.785, 0], rot: [0, 0, Math.PI / 2] });
  pin.dispose();
  const releaseBtn = new RoundedBoxGeometry(0.036, 0.014, 0.014, 1, 0.003);
  b.add('CayLauNha_HeadClamp', mTealDark, releaseBtn, { pos: [0, 0.806, 0.034] });
  releaseBtn.dispose();

  // 48 layered fuller draped cream/grey microfiber strips (head W=0.28, D=0.095, tip +0.900)
  let seed = 4242;
  const rnd = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
  for (let i = 0; i < 24; i++) {
    const row = i % 4;
    const t = Math.floor(i / 4) / 11 - 0.5;
    const xBase = t * 0.228 + (rnd() - 0.5) * 0.010;
    const zBase = (row - 1.5) * 0.016 + (rnd() - 0.5) * 0.004;
    const xTip = xBase + t * 0.056 + (rnd() - 0.5) * 0.014;
    const zTip = zBase + (row - 1.5) * 0.018 + (rnd() - 0.5) * 0.012;
    const yTip = 0.878 + rnd() * 0.022;
    const yMid = 0.846 + rnd() * 0.012;
    const curve = new THREE.CatmullRomCurve3([
      new THREE.Vector3(xBase, 0.812, zBase),
      new THREE.Vector3((xBase + xTip) * 0.5 + (rnd() - 0.5) * 0.010, yMid, (zBase + zTip) * 0.5 + (rnd() - 0.5) * 0.010),
      new THREE.Vector3(xTip, yTip, zTip),
    ]);
    const tube = new THREE.TubeGeometry(curve, 4, 0.0085 + rnd() * 0.0024, 5, false);
    const uv = tube.attributes.uv;
    for (let v = 0; v < uv.count; v++) {
      uv.setXY(v, (uv.getY(v) * 2.0) % 1.0, uv.getX(v));
    }
    b.add('CayLauNha_MopStrips', mMop, tube);
    tube.dispose();
  }
  return b.build();
}

function buildXaBeng(texDir) {
  // L=0.78m (y: -0.240 chisel .. +0.540 J-claw arch bending +Z), octagonal bar Ø 0.022m
  const b = new GLBAssetBuilder('XaBeng', texDir);
  const mEnamel = b.mat('XaBeng_Enamel', { baseMap: 'enamel_alb.png', mrMap: 'enamel_mr.png', normalMap: 'enamel_nrm.png', normalScale: 1.0 });
  const mSteel = b.mat('XaBeng_ForgedSteel', { baseMap: 'steel_alb.png', mrMap: 'steel_mr.png', normalMap: 'steel_nrm.png', color: [0.54, 0.55, 0.58, 1], normalScale: 0.9 });
  const mEdge = b.mat('XaBeng_WornEdge', { color: [0.80, 0.82, 0.86, 1], metal: 0.94, rough: 0.25 });

  // Middle painted octagonal shaft (y=-0.135..+0.405)
  const shaft = new THREE.CylinderGeometry(0.0118, 0.0118, 0.54, 8, 1);
  b.add('XaBeng_Shaft', mEnamel, shaft.toNonIndexed(), { pos: [0, 0.135, 0], rot: [0, Math.PI / 8, 0], uvScale: [1, 3.5] });
  shaft.dispose();

  // Lower forged neck + angled flat pry chisel (-0.240..-0.135)
  const neckLo = new THREE.CylinderGeometry(0.0118, 0.0110, 0.045, 8);
  b.add('XaBeng_Chisel', mSteel, neckLo.toNonIndexed(), { pos: [0, -0.155, 0], rot: [0, Math.PI / 8, 0] });
  neckLo.dispose();
  // Flared chisel blade angled forward slightly toward +Z with V-notch slot
  const chShape = new THREE.Shape();
  chShape.moveTo(-0.011, 0.0);
  chShape.lineTo(0.011, 0.0);
  chShape.lineTo(0.0165, -0.068);
  chShape.lineTo(0.0042, -0.068);
  chShape.lineTo(0.0, -0.048);
  chShape.lineTo(-0.0042, -0.068);
  chShape.lineTo(-0.0165, -0.068);
  chShape.closePath();
  const chGeo = boxProjectUV(new THREE.ExtrudeGeometry(chShape, { depth: 0.006, bevelEnabled: true, bevelThickness: 0.0022, bevelSize: 0.001, bevelSegments: 1 }), 0.12);
  // Taper thickness sharply at bottom chisel tip
  const cp = chGeo.attributes.position;
  for (let i = 0; i < cp.count; i++) {
    const y = cp.getY(i);
    const t = Math.max(0.28, 1.0 + y / 0.088);
    cp.setZ(i, (cp.getZ(i) - 0.003) * t);
  }
  chGeo.computeVertexNormals();
  b.add('XaBeng_Chisel', mSteel, chGeo, { pos: [0, -0.172, 0.000], rot: [-0.26, 0, 0] });
  chGeo.dispose();

  // Bright worn bevel tips on chisel
  const bevelTip = new THREE.BoxGeometry(0.011, 0.007, 0.0032);
  b.add('XaBeng_WornEdges', mEdge, bevelTip, { pos: [-0.010, -0.236, 0.017], rot: [-0.26, 0, 0] });
  b.add('XaBeng_WornEdges', mEdge, bevelTip, { pos: [0.010, -0.236, 0.017], rot: [-0.26, 0, 0] });
  bevelTip.dispose();

  // Upper forged J-hook curve rising to y=+0.540 and bending toward +Z!
  const hookCurve = new THREE.CatmullRomCurve3([
    new THREE.Vector3(0, 0.398, 0.0),
    new THREE.Vector3(0, 0.468, 0.005),
    new THREE.Vector3(0, 0.520, 0.032),
    new THREE.Vector3(0, 0.530, 0.074),
    new THREE.Vector3(0, 0.502, 0.110),
    new THREE.Vector3(0, 0.462, 0.128),
  ]);
  const hook = new THREE.TubeGeometry(hookCurve, 26, 0.0112, 8, false);
  b.add('XaBeng_ClawHook', mSteel, hook.toNonIndexed(), { uvScale: [2.2, 1] });
  hook.dispose();

  // Split twin-prong forged nail claw extending down-forward from hook end
  for (const side of [-1, 1]) {
    const pShape = new THREE.Shape();
    pShape.moveTo(0, 0);
    pShape.lineTo(0.022, -0.002);
    pShape.lineTo(0.056, -0.022);
    pShape.lineTo(0.056, -0.028);
    pShape.lineTo(0.018, -0.020);
    pShape.lineTo(0, -0.016);
    pShape.closePath();
    const pg = boxProjectUV(new THREE.ExtrudeGeometry(pShape, { depth: 0.0068, bevelEnabled: true, bevelThickness: 0.0014, bevelSize: 0.0008, bevelSegments: 1 }), 0.1);
    // Rotate so curve plane extends in +Z/-Y, splayed slightly outside V-cleft
    b.add('XaBeng_ClawProngs', mSteel, pg, { pos: [side * 0.0058 + 0.0034, 0.470, 0.120], rot: [0.0, -Math.PI / 2 + side * -0.10, -0.25] });
    pg.dispose();
  }
  // Worn edge gleam at twin claw tips
  const tipL = new THREE.BoxGeometry(0.0055, 0.004, 0.012);
  b.add('XaBeng_WornEdges', mEdge, tipL, { pos: [-0.011, 0.432, 0.171], rot: [0.6, 0, 0] });
  b.add('XaBeng_WornEdges', mEdge, tipL, { pos: [0.011, 0.432, 0.171], rot: [0.6, 0, 0] });
  tipL.dispose();

  return b.build();
}

function buildBinhPCCC(texDir) {
  // H=0.48m (y: -0.380 rubber base .. +0.100 lever peak), tank Ø 0.135m (r=0.0675), nozzle +Z
  const b = new GLBAssetBuilder('BinhPCCC', texDir);
  const mRed = b.mat('PCCC_Crimson', { color: [0.73, 0.09, 0.09, 1], metal: 0.24, rough: 0.30 });
  const mLabel = b.mat('PCCC_Label', { baseMap: 'pccc_label.png', rough: 0.34, metal: 0.08, clamp: true });
  const mRubber = b.mat('PCCC_Rubber', { color: [0.09, 0.09, 0.10, 1], metal: 0.0, rough: 0.84 });
  const mValve = b.mat('PCCC_BlackMetal', { color: [0.12, 0.13, 0.14, 1], metal: 0.72, rough: 0.42 });
  const mBrass = b.mat('PCCC_Brass', { color: [0.82, 0.65, 0.24, 1], metal: 0.94, rough: 0.24 });
  const mPin = b.mat('PCCC_YellowPin', { color: [0.95, 0.80, 0.10, 1], metal: 0.12, rough: 0.36 });
  const mGauge = b.mat('PCCC_GaugeDial', { baseMap: 'pccc_gauge.png', rough: 0.24, metal: 0.0, clamp: true });
  const mGlass = b.mat('PCCC_GaugeGlass', { color: [0.92, 0.97, 1.0, 0.28], metal: 0.0, rough: 0.06, alphaMode: 'BLEND' });

  // Lathed crimson MFZ4 tank (y=-0.365..-0.015)
  const tankPts = [
    [0.001, -0.368], [0.056, -0.368], [0.065, -0.358], [0.0675, -0.344],
    [0.0675, -0.084], [0.064, -0.064], [0.050, -0.040], [0.026, -0.024],
    [0.018, -0.018], [0.018, -0.006],
  ];
  const tank = makeLathe(tankPts, 20);
  b.add('BinhPCCC_Tank', mRed, tank);
  tank.dispose();
  // Weld bead ring seams
  const seam = new THREE.TorusGeometry(0.0678, 0.0016, 6, 18);
  b.add('BinhPCCC_Tank', mRed, seam, { pos: [0, -0.084, 0], rot: [Math.PI / 2, 0, 0] });
  b.add('BinhPCCC_Tank', mRed, seam, { pos: [0, -0.320, 0], rot: [Math.PI / 2, 0, 0] });
  seam.dispose();

  // Crisp Vietnamese PCCC label wrap centered straight at +Z!
  addWrappedLabel(b, 'BinhPCCC_Label', mLabel, 0.0681, 0.206, -0.200, 48);

  // Rubber protective base boot (-0.380..-0.322)
  const boot = makeLathe([[0.001, -0.380], [0.0685, -0.380], [0.0715, -0.372], [0.0715, -0.324], [0.0676, -0.322]], 40);
  b.add('BinhPCCC_BaseBoot', mRubber, boot);
  boot.dispose();

  // Brass threaded collar nut & valve body
  const col = new THREE.CylinderGeometry(0.021, 0.022, 0.022, 6);
  b.add('BinhPCCC_Valve', mBrass, col.toNonIndexed(), { pos: [0, -0.005, 0] });
  col.dispose();
  const vHead = new RoundedBoxGeometry(0.036, 0.044, 0.048, 2, 0.006);
  b.add('BinhPCCC_Valve', mValve, vHead, { pos: [0, 0.022, -0.002] });
  vHead.dispose();

  // Fixed lower carry handle (palm grip!) & upper squeeze lever peaking at y=+0.100
  const loHandle = new RoundedBoxGeometry(0.022, 0.011, 0.118, 2, 0.003);
  b.add('BinhPCCC_Handles', mValve, loHandle, { pos: [0, 0.030, -0.056], rot: [0.16, 0, 0] });
  loHandle.dispose();
  const hiHandle = new RoundedBoxGeometry(0.024, 0.012, 0.132, 2, 0.003);
  b.add('BinhPCCC_Handles', mValve, hiHandle, { pos: [0, 0.074, -0.052], rot: [-0.36, 0, 0] });
  hiHandle.dispose();
  // Hinge post
  const post = new THREE.CylinderGeometry(0.005, 0.005, 0.038, 12);
  b.add('BinhPCCC_Handles', mBrass, post, { pos: [0, 0.048, 0.004], rot: [0, 0, Math.PI / 2] });
  post.dispose();

  // Yellow safety pull-pin & ring on +X
  const pinShaft = new THREE.CylinderGeometry(0.0022, 0.0022, 0.052, 10);
  b.add('BinhPCCC_SafetyPin', mPin, pinShaft, { pos: [0.006, 0.036, -0.008], rot: [0, 0, Math.PI / 2] });
  pinShaft.dispose();
  const pinRing = new THREE.TorusGeometry(0.015, 0.0026, 8, 22);
  b.add('BinhPCCC_SafetyPin', mPin, pinRing, { pos: [0.034, 0.036, -0.008], rot: [0, Math.PI / 2, 0] });
  pinRing.dispose();

  // Brass pressure gauge protruding toward +Z / right-front
  const gStem = new THREE.CylinderGeometry(0.006, 0.006, 0.020, 14);
  b.add('BinhPCCC_Gauge', mBrass, gStem, { pos: [0.014, 0.022, 0.020], rot: [Math.PI / 2, 0, -0.35] });
  gStem.dispose();
  const gCase = new THREE.CylinderGeometry(0.0185, 0.0185, 0.013, 28);
  b.add('BinhPCCC_Gauge', mBrass, gCase, { pos: [0.018, 0.022, 0.032], rot: [Math.PI / 2, 0, -0.35] });
  gCase.dispose();
  const gDial = new THREE.CircleGeometry(0.0155, 28);
  b.add('BinhPCCC_GaugeDial', mGauge, gDial, { pos: [0.0205, 0.022, 0.0388], rot: [0, 0.35, 0] });
  gDial.dispose();
  const gGlass = new THREE.CircleGeometry(0.0160, 28);
  b.add('BinhPCCC_GaugeGlass', mGlass, gGlass, { pos: [0.0212, 0.022, 0.0398], rot: [0, 0.35, 0] });
  gGlass.dispose();

  // Brass hose ferrule + rubber hose routed cleanly along -X side so front label is 100% unobstructed!
  const fer = new THREE.CylinderGeometry(0.0115, 0.0115, 0.022, 16);
  b.add('BinhPCCC_HoseFerrule', mBrass, fer, { pos: [-0.024, 0.020, 0.006], rot: [0, 0, Math.PI / 2] });
  fer.dispose();
  const hoseCurve = new THREE.CatmullRomCurve3([
    new THREE.Vector3(-0.028, 0.020, 0.006),
    new THREE.Vector3(-0.072, -0.010, 0.008),
    new THREE.Vector3(-0.095, -0.105, 0.014),
    new THREE.Vector3(-0.095, -0.220, 0.024),
    new THREE.Vector3(-0.088, -0.256, 0.052),
    new THREE.Vector3(-0.082, -0.228, 0.074),
    new THREE.Vector3(-0.080, -0.214, 0.082),
  ]);
  const hose = new THREE.TubeGeometry(hoseCurve, 16, 0.0090, 7, false);
  b.add('BinhPCCC_Hose', mRubber, hose);
  hose.dispose();
  // Flared ABS discharge horn mounted on -X side aimed straight +Z (label 100% visible!)
  const hornPts = [[0.0090, 0], [0.0118, 0.018], [0.019, 0.068], [0.023, 0.088], [0.020, 0.088], [0.0155, 0.065], [0.0078, 0.018]];
  const horn = makeLathe(hornPts, 24);
  b.add('BinhPCCC_NozzleHorn', mRubber, horn, { pos: [-0.080, -0.214, 0.078], rot: [Math.PI / 2, 0, 0] });
  horn.dispose();
  // Retaining plastic clip ring + side bracket holding horn neatly to left tank flank
  const clip = new THREE.TorusGeometry(0.0686, 0.0032, 5, 18);
  b.add('BinhPCCC_Clip', mRubber, clip, { pos: [0, -0.175, 0], rot: [Math.PI / 2, 0, 0] });
  clip.dispose();
  const sideTab = new RoundedBoxGeometry(0.028, 0.018, 0.020, 1, 0.003);
  b.add('BinhPCCC_Clip', mRubber, sideTab, { pos: [-0.075, -0.175, 0.016] });
  sideTab.dispose();

  return b.build();
}

function buildLonBia(texDir) {
  // H=0.122m (y: -0.061..+0.061), Ø 0.066m (r=0.033), label front +Z
  const b = new GLBAssetBuilder('LonBia', texDir);
  const mAlu = b.mat('LonBia_Aluminum', { color: [0.88, 0.90, 0.93, 1], metal: 0.95, rough: 0.22 });
  const mHole = b.mat('LonBia_DarkInside', { color: [0.05, 0.05, 0.06, 1], metal: 0.3, rough: 0.85 });
  const mLabel = b.mat('LonBia_Label', { baseMap: 'lonbia_label.png', mrMap: 'lonbia_mr.png', normalMap: 'lonbia_nrm.png', normalScale: 0.45, clamp: true });

  // Subdivide cylinder wall (16 rings!) so thumb dent matches label seamlessly with ZERO poke-through!
  const pts = [
    [0.0005, -0.051], [0.016, -0.053], [0.024, -0.058], [0.026, -0.061],
    [0.0285, -0.061], [0.030, -0.056],
  ];
  for (let i = 0; i <= 16; i++) {
    pts.push([0.03295, -0.046 + (i / 16) * 0.090]);
  }
  pts.push(
    [0.0295, 0.053], [0.0272, 0.0565], [0.0284, 0.0595], [0.0272, 0.061],
    [0.0256, 0.061], [0.0250, 0.057], [0.0005, 0.057],
  );
  const dentPull = (x, y, z) => {
    const d = Math.hypot(x - 0.018, (y - 0.006) * 0.9, z + 0.027);
    if (d >= 0.022) return 0;
    const k = Math.cos((d / 0.022) * Math.PI * 0.5);
    return 0.0038 * k * k;
  };
  const body = makeLathe(pts, 48);
  const bp = body.attributes.position;
  for (let i = 0; i < bp.count; i++) {
    const x = bp.getX(i), y = bp.getY(i), z = bp.getZ(i);
    const r = Math.hypot(x, z);
    if (r > 0.029 && y > -0.042 && y < 0.040) {
      const pull = dentPull(x, y, z);
      if (pull > 0) bp.setXYZ(i, x * ((r - pull) / r), y, z * ((r - pull) / r));
    }
  }
  body.computeVertexNormals();
  b.add('LonBia_Body', mAlu, body);
  body.dispose();

  // Wrapped emerald-gold metallic label (+Z front, identical 16-ring dent + 0.45mm clearance!)
  const lbl = new THREE.CylinderGeometry(0.0334, 0.0334, 0.088, 20, 1, true);
  lbl.rotateY(Math.PI);
  const lp = lbl.attributes.position;
  for (let i = 0; i < lp.count; i++) {
    const x = lp.getX(i), y = lp.getY(i), z = lp.getZ(i);
    const r = Math.hypot(x, z);
    const pull = dentPull(x, y - 0.001, z);
    if (pull > 0) lp.setXYZ(i, x * ((r - pull) / r), y, z * ((r - pull) / r));
  }
  lbl.computeVertexNormals();
  b.add('LonBia_Label', mLabel, lbl, { pos: [0, -0.001, 0] });
  lbl.dispose();

  // Opened dark drink aperture + lifted pull-tab on top lid (+Z forward)
  const hole = new THREE.CircleGeometry(0.0085, 16);
  b.add('LonBia_OpenHole', mHole, hole, { pos: [0, 0.0574, 0.010], rot: [-Math.PI / 2, 0, 0], scale: [0.85, 1.25, 1] });
  hole.dispose();
  const rivet = new THREE.CylinderGeometry(0.0024, 0.0024, 0.0025, 12);
  b.add('LonBia_PullTab', mAlu, rivet, { pos: [0, 0.0582, 0.0] });
  rivet.dispose();
  const tab = new RoundedBoxGeometry(0.013, 0.0012, 0.024, 1, 0.0005);
  b.add('LonBia_PullTab', mAlu, tab, { pos: [0, 0.0602, -0.006], rot: [0.22, 0, 0] });
  tab.dispose();

  return b.build();
}

function buildNuocUong(texDir) {
  // H=0.215m (y: -0.1075..+0.1075), Ø 0.065m (r=0.0325), translucent PET + 85% water column + blue cap
  const b = new GLBAssetBuilder('NuocUong', texDir);
  const mWater = b.mat('NuocUong_Water', { color: [0.56, 0.85, 0.96, 0.56], metal: 0.0, rough: 0.06, alphaMode: 'BLEND' });
  const mLabel = b.mat('NuocUong_Label', { baseMap: 'nuocuong_label.png', rough: 0.24, metal: 0.04, clamp: true });
  const mCap = b.mat('NuocUong_BlueCap', { color: [0.06, 0.36, 0.78, 1], metal: 0.0, rough: 0.34 });
  const mPet = b.mat('NuocUong_PET', { color: [0.82, 0.94, 0.99, 0.32], metal: 0.0, rough: 0.08, alphaMode: 'BLEND' });

  // Opaque label band & blue cap first
  addWrappedLabel(b, 'NuocUong_Label', mLabel, 0.0329, 0.068, -0.010, 48);

  // Ribbed cobalt-blue screw cap + tamper ring
  const cap = new THREE.CylinderGeometry(0.0156, 0.0156, 0.018, 16);
  b.add('NuocUong_Cap', mCap, cap, { pos: [0, 0.0985, 0] });
  cap.dispose();
  const capTop = new THREE.CylinderGeometry(0.0148, 0.0156, 0.002, 16);
  b.add('NuocUong_Cap', mCap, capTop, { pos: [0, 0.1065, 0] });
  capTop.dispose();
  const rib = new THREE.BoxGeometry(0.0014, 0.016, 0.0018);
  for (let i = 0; i < 20; i++) {
    const a = (i / 20) * Math.PI * 2;
    b.add('NuocUong_Cap', mCap, rib, { pos: [Math.sin(a) * 0.0156, 0.0985, Math.cos(a) * 0.0156], rot: [0, a, 0] });
  }
  rib.dispose();
  const tRing = new THREE.TorusGeometry(0.0154, 0.0018, 8, 28);
  b.add('NuocUong_Cap', mCap, tRing, { pos: [0, 0.0875, 0], rot: [Math.PI / 2, 0, 0] });
  tRing.dispose();

  // Inner water column at ~85% fill height (BEFORE outer PET shell for clean BLEND draw order!)
  const wPts = [
    [0.0005, -0.100], [0.025, -0.100], [0.0295, -0.092], [0.0295, -0.056],
    [0.0295, 0.032], [0.0290, 0.054], [0.0270, 0.056], [0.0005, 0.0548],
  ];
  const water = makeLathe(wPts, 36);
  b.add('NuocUong_Water', mWater, water);
  water.dispose();

  // Outer translucent glossy PET shell with molded horizontal grip ribs
  const pPts = [
    [0.0005, -0.102], [0.021, -0.1075], [0.0265, -0.1075], [0.0315, -0.098],
    [0.0325, -0.084], [0.0298, -0.077], [0.0325, -0.070], [0.0298, -0.063],
    [0.0325, -0.056], [0.0325, 0.028], [0.0302, 0.035], [0.0322, 0.042],
    [0.0302, 0.052], [0.0260, 0.068], [0.0175, 0.081], [0.0146, 0.084],
    [0.0146, 0.092],
  ];
  const pet = makeLathe(pPts, 48);
  b.add('NuocUong_PetShell', mPet, pet);
  pet.dispose();

  return b.build();
}

function buildDenPin(texDir) {
  // CRITICAL: +Z = lens/beam forward! L=0.175m (z: -0.080 tail .. +0.095 bezel), barrel Ø 0.032m, bezel Ø 0.048m
  const b = new GLBAssetBuilder('DenPin', texDir);
  const mBody = b.mat('DenPin_Anodized', { color: [0.11, 0.12, 0.14, 1], metal: 0.80, rough: 0.36 });
  const mKnurl = b.mat('DenPin_Knurl', { baseMap: 'knurl_alb.png', mrMap: 'knurl_mr.png', normalMap: 'knurl_nrm.png', normalScale: 1.2 });
  const mRedBtn = b.mat('DenPin_RedButton', { color: [0.82, 0.11, 0.13, 1], metal: 0.0, rough: 0.68 });
  const mRefl = b.mat('DenPin_Reflector', { color: [0.95, 0.96, 0.98, 1], metal: 0.98, rough: 0.08, doubleSided: true });
  // Emissive factor ONLY (ZERO KHR_materials_emissive_strength!)
  const mLed = b.mat('DenPin_LedDie', { color: [1.0, 0.97, 0.88, 1], metal: 0.0, rough: 0.15, emissive: [1.0, 0.94, 0.80] });
  const mGlass = b.mat('DenPin_LensGlass', { color: [0.92, 0.96, 1.0, 0.28], metal: 0.0, rough: 0.05, alphaMode: 'BLEND' });
  const mSteel = b.mat('DenPin_Steel', { color: [0.80, 0.82, 0.86, 1], metal: 0.92, rough: 0.26 });
  const mCord = b.mat('DenPin_Cord', { color: [0.09, 0.09, 0.11, 1], metal: 0.0, rough: 0.92 });

  // Lathed head bezel with deep cooling fins + rear tailcap (rotate X +90° so +Y -> +Z!)
  const bodyPts = [
    [0.0005, -0.078], [0.0145, -0.078], [0.0165, -0.074], [0.0165, -0.056],
    [0.0158, -0.054], [0.0158, 0.022], [0.0175, 0.024], [0.0175, 0.044],
    [0.0215, 0.050], [0.0240, 0.053], [0.0240, 0.057], [0.0202, 0.057],
    [0.0202, 0.060], [0.0240, 0.060], [0.0240, 0.064], [0.0202, 0.064],
    [0.0202, 0.067], [0.0240, 0.067], [0.0240, 0.071], [0.0202, 0.071],
    [0.0202, 0.074], [0.0240, 0.074], [0.0240, 0.095], [0.0212, 0.095],
    [0.0204, 0.088],
  ];
  const body = makeLathe(bodyPts, 18);
  b.add('DenPin_Body', mBody, body, { rot: [Math.PI / 2, 0, 0] });
  body.dispose();

  // Diamond-knurled grip sleeve along barrel (z: -0.052..+0.020)
  const knurl = new THREE.CylinderGeometry(0.0163, 0.0163, 0.072, 18, 1, true);
  b.add('DenPin_GripKnurl', mKnurl, knurl, { pos: [0, 0, -0.016], rot: [Math.PI / 2, 0, 0], uvScale: [2.0, 1.0] });
  knurl.dispose();

  // Raised switch boss + red rubber power button on +Y!
  const boss = new RoundedBoxGeometry(0.018, 0.008, 0.022, 2, 0.003);
  b.add('DenPin_SwitchBoss', mBody, boss, { pos: [0, 0.016, 0.034] });
  boss.dispose();
  const btn = new RoundedBoxGeometry(0.011, 0.0055, 0.015, 2, 0.0022);
  b.add('DenPin_PowerButton', mRedBtn, btn, { pos: [0, 0.0202, 0.034] });
  btn.dispose();

  // Recessed parabolic reflector + warm LED die + clear tempered glass lens
  const rPts = [[0.0055, 0.068], [0.0095, 0.071], [0.015, 0.077], [0.0196, 0.089]];
  const refl = makeLathe(rPts, 36);
  b.add('DenPin_Reflector', mRefl, refl, { rot: [Math.PI / 2, 0, 0] });
  refl.dispose();
  const led = new THREE.CylinderGeometry(0.0058, 0.0058, 0.002, 20);
  b.add('DenPin_LedDie', mLed, led, { pos: [0, 0, 0.068], rot: [Math.PI / 2, 0, 0] });
  led.dispose();
  const lens = new THREE.CircleGeometry(0.0208, 36);
  b.add('DenPin_LensGlass', mGlass, lens, { pos: [0, 0, 0.0895] });
  lens.dispose();

  // Tailcap lanyard boss, steel ring, and wrist cord loop + pocket clip
  const lLug = new RoundedBoxGeometry(0.012, 0.008, 0.006, 1, 0.002);
  b.add('DenPin_Lanyard', mBody, lLug, { pos: [0, 0.008, -0.079] });
  lLug.dispose();
  const ring = new THREE.TorusGeometry(0.0065, 0.0014, 8, 18);
  b.add('DenPin_Lanyard', mSteel, ring, { pos: [0, 0.009, -0.084], rot: [0, Math.PI / 2, 0] });
  ring.dispose();
  const cordTight = new THREE.CatmullRomCurve3([
    new THREE.Vector3(0, 0.009, -0.088),
    new THREE.Vector3(0.010, 0.010, -0.094),
    new THREE.Vector3(0.012, -0.006, -0.092),
    new THREE.Vector3(0.0, -0.010, -0.088),
    new THREE.Vector3(-0.010, 0.004, -0.093),
    new THREE.Vector3(0, 0.009, -0.088),
  ]);
  const cord = new THREE.TubeGeometry(cordTight, 20, 0.0016, 8, true);
  b.add('DenPin_Lanyard', mCord, cord);
  cord.dispose();

  // Stainless pocket clip along -X barrel side
  const clip = new RoundedBoxGeometry(0.0022, 0.006, 0.056, 1, 0.0008);
  b.add('DenPin_Clip', mSteel, clip, { pos: [-0.0185, 0, -0.010] });
  clip.dispose();
  const clipCollar = new THREE.TorusGeometry(0.0165, 0.0018, 6, 28);
  b.add('DenPin_Clip', mSteel, clipCollar, { pos: [0, 0, -0.042] });
  clipCollar.dispose();

  return b.build();
}

function buildHopSoCuu(texDir) {
  // 0.24 x 0.17 x 0.095m (W x H x D), center origin, cross & label front +Z, handle & red latches +Y
  const b = new GLBAssetBuilder('HopSoCuu', texDir);
  const mAbs = b.mat('FirstAid_ABS', { baseMap: 'abs_cream_alb.png', mrMap: 'abs_cream_mr.png', normalMap: 'abs_cream_nrm.png', normalScale: 0.45 });
  const mGasket = b.mat('FirstAid_Gasket', { color: [0.34, 0.36, 0.38, 1], metal: 0.0, rough: 0.72 });
  const mRed = b.mat('FirstAid_RedPlastic', { color: [0.78, 0.10, 0.10, 1], metal: 0.0, rough: 0.36 });
  const mFront = b.mat('FirstAid_FrontLabel', { baseMap: 'hopsocuu_front.png', rough: 0.30, metal: 0.0, clamp: true });

  // Body shell: h=0.148m (centered y=-0.011 so feet bottom=-0.085, top handle peak=+0.085 -> EXACT H=0.170m!)
  const yC = -0.009;
  const frontHalf = new RoundedBoxGeometry(0.240, 0.146, 0.046, 1, 0.012);
  b.add('HopSoCuu_CaseFront', mAbs, boxProjectUV(frontHalf, 0.24), { pos: [0, yC, 0.0245] });
  frontHalf.dispose();
  const backHalf = new RoundedBoxGeometry(0.240, 0.146, 0.046, 1, 0.012);
  b.add('HopSoCuu_CaseBack', mAbs, boxProjectUV(backHalf, 0.24), { pos: [0, yC, -0.0245] });
  backHalf.dispose();

  // Recessed rubber perimeter seam gasket
  const seam = new RoundedBoxGeometry(0.236, 0.142, 0.007, 2, 0.011);
  b.add('HopSoCuu_SeamGasket', mGasket, seam, { pos: [0, yC, 0] });
  seam.dispose();

  // Crisp Vietnamese front emblem label panel on +Z (flush +0.0008 outside box front)
  const label = new THREE.PlaneGeometry(0.200, 0.120);
  b.add('HopSoCuu_FrontLabel', mFront, label, { pos: [0, yC, 0.0482] });
  label.dispose();

  // Dual red snap-latch clips straddling top seam (+Y)
  for (const sx of [-0.074, 0.074]) {
    const latch = new RoundedBoxGeometry(0.032, 0.022, 0.032, 2, 0.004);
    b.add('HopSoCuu_Latches', mRed, latch, { pos: [sx, 0.064, 0.028] });
    latch.dispose();
    const lip = new RoundedBoxGeometry(0.032, 0.008, 0.012, 1, 0.002);
    b.add('HopSoCuu_Latches', mRed, lip, { pos: [sx, 0.056, 0.046] });
    lip.dispose();
  }

  // Ergonomic carry handle arch peaking at +0.085 (total H = 0.170m!)
  const hCurve = new THREE.CatmullRomCurve3([
    new THREE.Vector3(-0.046, 0.058, 0),
    new THREE.Vector3(-0.040, 0.079, 0),
    new THREE.Vector3(0.0, 0.081, 0),
    new THREE.Vector3(0.040, 0.079, 0),
    new THREE.Vector3(0.046, 0.058, 0),
  ]);
  const handle = new THREE.TubeGeometry(hCurve, 22, 0.0068, 12, false);
  b.add('HopSoCuu_Handle', mRed, handle);
  handle.dispose();

  // Rear hinges & 4 bottom rubber feet sitting at y=-0.085
  const hinge = new THREE.CylinderGeometry(0.005, 0.005, 0.028, 12);
  for (const sx of [-0.068, 0.068]) {
    b.add('HopSoCuu_Hinges', mGasket, hinge, { pos: [sx, -0.076, -0.038], rot: [0, 0, Math.PI / 2] });
  }
  hinge.dispose();
  const foot = new RoundedBoxGeometry(0.022, 0.006, 0.020, 1, 0.002);
  for (const sx of [-0.082, 0.082]) {
    for (const sz of [-0.026, 0.026]) {
      b.add('HopSoCuu_Feet', mGasket, foot, { pos: [sx, -0.082, sz] });
    }
  }
  foot.dispose();
  return b.build();
}

function buildCanXang(texDir) {
  // 0.24 x 0.34 x 0.16m (W x H x D), center origin, spout top-front (+Y, +Z), warning label +Z
  const b = new GLBAssetBuilder('CanXang', texDir);
  const mRed = b.mat('CanXang_HDPE', { baseMap: 'hdpe_red_alb.png', mrMap: 'hdpe_red_mr.png', normalMap: 'hdpe_red_nrm.png', normalScale: 0.25 });
  const mRedDark = b.mat('CanXang_RibShadow', { color: [0.55, 0.07, 0.06, 1], metal: 0.0, rough: 0.48 });
  const mYellow = b.mat('CanXang_YellowCap', { color: [0.90, 0.72, 0.05, 1], metal: 0.0, rough: 0.38 });
  const mLabel = b.mat('CanXang_Label', { baseMap: 'canxang_label.png', rough: 0.38, metal: 0.0, clamp: true });
  const mLevel = b.mat('CanXang_LevelStrip', { baseMap: 'canxang_level.png', rough: 0.32, metal: 0.0, clamp: true });

  // Main HDPE fuel body extruded with genuine cut-through top handle slot!
  const shape = new THREE.Shape();
  shape.moveTo(-0.105, -0.170);
  shape.lineTo(0.105, -0.170);
  shape.quadraticCurveTo(0.120, -0.170, 0.120, -0.152);
  shape.lineTo(0.120, 0.068);
  shape.quadraticCurveTo(0.120, 0.118, 0.072, 0.132);
  shape.lineTo(0.025, 0.145);
  shape.lineTo(0.025, 0.170); // handle bridge top
  shape.lineTo(-0.088, 0.170);
  shape.quadraticCurveTo(-0.112, 0.168, -0.116, 0.132);
  shape.lineTo(-0.120, 0.068);
  shape.lineTo(-0.120, -0.152);
  shape.quadraticCurveTo(-0.120, -0.170, -0.105, -0.170);

  // Genuine pierced carry handle slot!
  const slot = new THREE.Path();
  slot.moveTo(-0.076, 0.118);
  slot.lineTo(0.008, 0.118);
  slot.quadraticCurveTo(0.016, 0.118, 0.016, 0.132);
  slot.quadraticCurveTo(0.016, 0.146, 0.004, 0.146);
  slot.lineTo(-0.076, 0.146);
  slot.quadraticCurveTo(-0.088, 0.146, -0.088, 0.132);
  slot.quadraticCurveTo(-0.088, 0.118, -0.076, 0.118);
  shape.holes.push(slot);

  const body = boxProjectUV(new THREE.ExtrudeGeometry(shape, { depth: 0.136, bevelEnabled: true, bevelThickness: 0.012, bevelSize: 0.006, bevelSegments: 2 }), 0.30);
  b.add('CanXang_Body', mRed, body, { pos: [0, 0, -0.068] });
  body.dispose();

  // Structural embossed perimeter frame & dramatic X-ribs on BACK (-Z)
  const ribH = new THREE.BoxGeometry(0.168, 0.016, 0.008);
  const ribV = new THREE.BoxGeometry(0.016, 0.190, 0.008);
  for (const sz of [-0.080, 0.080]) {
    b.add('CanXang_Ribs', mRedDark, ribH, { pos: [0, 0.048, sz] });
    b.add('CanXang_Ribs', mRedDark, ribH, { pos: [0, -0.128, sz] });
    b.add('CanXang_Ribs', mRedDark, ribV, { pos: [-0.078, -0.040, sz] });
    b.add('CanXang_Ribs', mRedDark, ribV, { pos: [0.078, -0.040, sz] });
  }
  ribH.dispose(); ribV.dispose();
  const xRib = new RoundedBoxGeometry(0.175, 0.018, 0.010, 1, 0.003);
  b.add('CanXang_BackXRibs', mRed, xRib, { pos: [0, -0.040, -0.080], rot: [0, 0, 0.80] });
  b.add('CanXang_BackXRibs', mRed, xRib, { pos: [0, -0.040, -0.080], rot: [0, 0, -0.80] });
  xRib.dispose();

  // Front crisp warning label ("XĂNG · 5 LÍT · CẤM LỬA") centered inside front frame!
  const lbl = new THREE.PlaneGeometry(0.144, 0.096);
  b.add('CanXang_WarningLabel', mLabel, lbl, { pos: [0, -0.040, 0.0815] });
  lbl.dispose();

  // Fuel level sight strip recessed along +X side
  const strip = new THREE.PlaneGeometry(0.030, 0.210);
  b.add('CanXang_LevelStrip', mLevel, strip, { pos: [0.1268, -0.042, 0], rot: [0, Math.PI / 2, 0] });
  strip.dispose();

  // Angled yellow pour spout neck + fluted screw cap (top-front +X/+Y/+Z!)
  const neck = new THREE.CylinderGeometry(0.024, 0.028, 0.038, 24);
  b.add('CanXang_Spout', mRed, neck, { pos: [0.068, 0.132, 0.022], rot: [0.22, 0, -0.34] });
  neck.dispose();
  const cap = new THREE.CylinderGeometry(0.029, 0.029, 0.024, 24);
  b.add('CanXang_YellowCap', mYellow, cap, { pos: [0.077, 0.155, 0.028], rot: [0.22, 0, -0.34] });
  cap.dispose();
  const rib = new THREE.BoxGeometry(0.004, 0.022, 0.004);
  for (let i = 0; i < 12; i++) {
    const a = (i / 12) * Math.PI * 2;
    const rx = Math.sin(a) * 0.029, rz = Math.cos(a) * 0.029;
    b.add('CanXang_YellowCap', mYellow, rib, { pos: [0.077 + rx, 0.155, 0.028 + rz], rot: [0.22, a, -0.34] });
  }
  rib.dispose();
  // Small rear yellow vent cap
  const vent = new THREE.CylinderGeometry(0.011, 0.012, 0.016, 16);
  b.add('CanXang_VentCap', mYellow, vent, { pos: [-0.095, 0.168, -0.030] });
  vent.dispose();

  return b.build();
}

function buildOngHutXang(texDir) {
  // Coiled Ø 0.28m, thickness ~0.055m (tube Ø 0.016m), ~2.5 helical turns + red/blue squeeze bulb + brass barbs + zip tie
  const b = new GLBAssetBuilder('OngHutXang', texDir);
  const mRedBulb = b.mat('Siphon_RedBulb', { color: [0.76, 0.11, 0.11, 1], metal: 0.0, rough: 0.68 });
  const mBlueValve = b.mat('Siphon_BlueValve', { baseMap: 'siphon_collar.png', rough: 0.36, metal: 0.0, clamp: true });
  const mBrass = b.mat('Siphon_Brass', { color: [0.85, 0.66, 0.24, 1], metal: 0.94, rough: 0.24 });
  const mSteel = b.mat('Siphon_Clamp', { color: [0.80, 0.82, 0.86, 1], metal: 0.94, rough: 0.22 });
  const mTie = b.mat('Siphon_ZipTie', { color: [0.08, 0.08, 0.10, 1], metal: 0.0, rough: 0.62 });
  const mCore = b.mat('Siphon_InnerTint', { color: [0.68, 0.44, 0.06, 0.55], metal: 0.0, rough: 0.35, alphaMode: 'BLEND' });
  const mVinyl = b.mat('Siphon_AmberVinyl', { color: [0.92, 0.68, 0.15, 0.66], metal: 0.0, rough: 0.14, alphaMode: 'BLEND' });

  // Multi-loop helical coil routing smoothly into BOTH ends of top-front pump assembly (zero blunt gaps!)
  const px = 0.00, py = 0.124, pz = 0.020;
  const pts = [new THREE.Vector3(px - 0.070, py, pz)];
  const N = 120;
  const turns = 2.0;
  for (let i = 0; i <= N; i++) {
    const t = i / N;
    const ang = (Math.PI * 0.5 + 0.56) + t * (Math.PI * 2 * turns - 1.00);
    const r = 0.124 + Math.sin(t * Math.PI * 2) * 0.004;
    const z = pz * (1 - t * 2) + Math.sin(t * Math.PI * 2) * 0.014;
    pts.push(new THREE.Vector3(Math.cos(ang) * r, Math.sin(ang) * r, t === 0 ? pz : z));
  }
  pts.push(new THREE.Vector3(px + 0.044, py, pz));
  // Override final segment z smoothly into pz for flush brass barb connection
  for (let k = pts.length - 8; k < pts.length; k++) {
    const f = (k - (pts.length - 8)) / 7;
    pts[k].z = pts[k].z * (1 - f) + pz * f;
    pts[k].y = pts[k].y * (1 - f * 0.5) + py * (f * 0.5);
  }
  const coilCurve = new THREE.CatmullRomCurve3(pts);

  // Subtle inner tube refraction shadow first, then outer translucent amber vinyl
  // InnerCore removed for optimal tris
  const outer = new THREE.TubeGeometry(coilCurve, 56, 0.0080, 8, false);
  b.add('OngHutXang_VinylHose', mVinyl, outer);
  outer.dispose();

  // Mid-line hand squeeze bulb pump prominently seated along top-front arc (+Y, +Z)!
  const bulbPts = [
    [0.010, -0.042], [0.014, -0.036], [0.022, -0.024], [0.025, -0.014],
    [0.022, -0.010], [0.026, -0.003], [0.026, 0.003], [0.022, 0.010],
    [0.025, 0.014], [0.022, 0.024], [0.014, 0.036], [0.010, 0.042],
  ];
  const bulb = makeLathe(bulbPts, 28);
  b.add('OngHutXang_SqueezeBulb', mRedBulb, bulb, { pos: [px, py, pz], rot: [0, 0, Math.PI / 2] });
  bulb.dispose();

  // Blue directional flow check-valve collar on left side of bulb (-X)
  const valve = new THREE.CylinderGeometry(0.0138, 0.0138, 0.026, 24);
  b.add('OngHutXang_FlowValve', mBlueValve, valve, { pos: [px - 0.052, py, pz], rot: [0, 0, Math.PI / 2] });
  valve.dispose();

  // Machined brass barbs & stainless worm-gear clamps on both sides
  const barb = new THREE.CylinderGeometry(0.0108, 0.0108, 0.016, 18);
  const clampRing = new THREE.TorusGeometry(0.0124, 0.0022, 8, 22);
  const screwBox = new THREE.BoxGeometry(0.008, 0.007, 0.007);
  for (const dx of [-0.036, 0.044, -0.068]) {
    b.add('OngHutXang_BrassBarbs', mBrass, barb, { pos: [px + dx, py, pz], rot: [0, 0, Math.PI / 2] });
    b.add('OngHutXang_Clamps', mSteel, clampRing, { pos: [px + dx, py, pz], rot: [0, Math.PI / 2, 0] });
    b.add('OngHutXang_Clamps', mSteel, screwBox, { pos: [px + dx, py + 0.013, pz + 0.003] });
  }
  barb.dispose(); clampRing.dispose(); screwBox.dispose();

  // Black nylon zip-tie strap tightly bundling coil loops at bottom (y=-0.122)
  const tie = new THREE.TorusGeometry(0.028, 0.0032, 6, 24);
  b.add('OngHutXang_ZipTie', mTie, tie, { pos: [0, -0.124, 0], rot: [0, Math.PI / 2, 0], scale: [1.18, 0.72, 1] });
  tie.dispose();
  const lock = new THREE.BoxGeometry(0.010, 0.009, 0.010);
  b.add('OngHutXang_ZipTie', mTie, lock, { pos: [0, -0.145, 0.012] });
  lock.dispose();

  return b.build();
}

function buildChiaKhoa(texDir) {
  // ~0.095 x 0.140 x 0.018m cluster, split steel ring at (0,0,0), ZERO overlap & connected jump rings!
  const b = new GLBAssetBuilder('ChiaKhoa', texDir);
  const mSteel = b.mat('Keys_Steel', { color: [0.84, 0.86, 0.89, 1], metal: 0.96, rough: 0.22 });
  const mSteelDark = b.mat('Keys_TrimDark', { color: [0.34, 0.36, 0.40, 1], metal: 0.90, rough: 0.34 });
  const mBrass = b.mat('Keys_Brass', { color: [0.86, 0.67, 0.26, 1], metal: 0.94, rough: 0.26 });
  const mFobBody = b.mat('Keys_FobBody', { color: [0.10, 0.11, 0.13, 1], metal: 0.12, rough: 0.42 });
  const mFobFace = b.mat('Keys_FobFace', { baseMap: 'chiakhoa_fob.png', rough: 0.34, metal: 0.10, clamp: true });
  const mTagPlastic = b.mat('Keys_TagGreen', { color: [0.07, 0.48, 0.30, 1], metal: 0.0, rough: 0.36 });
  const mTagFace = b.mat('Keys_TagFace', { baseMap: 'chiakhoa_tag.png', rough: 0.32, metal: 0.0, clamp: true });

  // Double-loop stainless split keyring centered at (0, 0, 0)
  const rMain = new THREE.TorusGeometry(0.013, 0.0018, 10, 32);
  b.add('ChiaKhoa_SplitRing', mSteel, rMain, { pos: [0, 0, -0.0011] });
  b.add('ChiaKhoa_SplitRing', mSteel, rMain, { pos: [0, 0, 0.0011] });
  rMain.dispose();

  // Connecting jump rings & short center link wire dropping cleanly to ID tag
  const jRing = new THREE.TorusGeometry(0.0046, 0.0011, 8, 16);
  b.add('ChiaKhoa_JumpRings', mSteel, jRing, { pos: [-0.010, -0.015, 0.000], rot: [0, Math.PI / 2, 0.35] });
  b.add('ChiaKhoa_JumpRings', mSteel, jRing, { pos: [0.010, -0.015, 0.000], rot: [0, Math.PI / 2, -0.35] });
  b.add('ChiaKhoa_JumpRings', mSteel, jRing, { pos: [0.000, -0.016, 0.004], rot: [0, Math.PI / 2, 0] });
  jRing.dispose();
  const chainWire = new THREE.CylinderGeometry(0.0011, 0.0011, 0.072, 8);
  b.add('ChiaKhoa_TagChain', mSteel, chainWire, { pos: [0.000, -0.052, 0.005] });
  chainWire.dispose();
  const tagRing = new THREE.TorusGeometry(0.0038, 0.0010, 8, 14);
  b.add('ChiaKhoa_TagChain', mSteel, tagRing, { pos: [0.000, -0.088, 0.005], rot: [0, Math.PI / 2, 0] });
  tagRing.dispose();

  // Honda-style matte-black smartkey fob cleanly left (-X, -Y) with ZERO overlap!
  const fobGroup = { pos: [-0.025, -0.047, 0.000], rot: [0, 0.04, -0.14] };
  const fobShell = new RoundedBoxGeometry(0.032, 0.056, 0.013, 3, 0.008);
  b.add('ChiaKhoa_SmartKeyFob', mFobBody, fobShell, fobGroup);
  fobShell.dispose();
  const fobTrim = new RoundedBoxGeometry(0.034, 0.058, 0.0035, 2, 0.008);
  b.add('ChiaKhoa_SmartKeyTrim', mSteelDark, fobTrim, fobGroup);
  fobTrim.dispose();
  const fobFace = new THREE.PlaneGeometry(0.025, 0.044);
  const fMat = new THREE.Matrix4().compose(
    new THREE.Vector3(fobGroup.pos[0], fobGroup.pos[1], fobGroup.pos[2]),
    new THREE.Quaternion().setFromEuler(new THREE.Euler(fobGroup.rot[0], fobGroup.rot[1], fobGroup.rot[2], 'YXZ')),
    new THREE.Vector3(1, 1, 1),
  );
  const frontOff = new THREE.Vector3(0, 0, 0.0069).applyMatrix4(fMat);
  b.add('ChiaKhoa_SmartKeyFace', mFobFace, fobFace, { pos: [frontOff.x, frontOff.y, frontOff.z], rot: fobGroup.rot });
  fobFace.dispose();

  // Emerald/red ID tag ("0603 · H08") suspended cleanly below with ZERO overlap front or back!
  const tagPos = [0.000, -0.104, 0.005];
  const tagRot = [0, 0, 0.0];
  const tagBody = new RoundedBoxGeometry(0.052, 0.028, 0.0044, 2, 0.005);
  b.add('ChiaKhoa_IdTag', mTagPlastic, tagBody, { pos: tagPos, rot: tagRot });
  tagBody.dispose();
  const tagFace = new THREE.PlaneGeometry(0.047, 0.0235);
  b.add('ChiaKhoa_IdTagFront', mTagFace, tagFace, { pos: [tagPos[0], tagPos[1], tagPos[2] + 0.0025], rot: tagRot });
  b.add('ChiaKhoa_IdTagBack', mTagFace, tagFace, { pos: [tagPos[0], tagPos[1], tagPos[2] - 0.0025], rot: [0, Math.PI, 0.0] });
  tagFace.dispose();

  // 2 distinct notched brass apartment/padlock keys hanging cleanly right (tight compact width <= 0.095m!)
  const makeKey = (name, teeth, bowX, pos, rot) => {
    const s = new THREE.Shape();
    s.moveTo(-0.011, 0);
    s.quadraticCurveTo(-0.012, 0.013, 0, 0.014);
    s.quadraticCurveTo(0.012, 0.013, 0.011, 0);
    s.lineTo(0.0055, -0.012);
    s.lineTo(0.0055, -0.060);
    s.lineTo(0.001, -0.066);
    for (const [ty, depth] of teeth) {
      s.lineTo(-depth, ty);
    }
    s.lineTo(-0.0038, -0.012);
    s.closePath();
    const h = new THREE.Path();
    h.absellipse(bowX, 0.0035, 0.0035, 0.0035, 0, Math.PI * 2, false, 0);
    s.holes.push(h);
    const kg = boxProjectUV(new THREE.ExtrudeGeometry(s, { depth: 0.0026, bevelEnabled: true, bevelThickness: 0.0005, bevelSize: 0.0004, bevelSegments: 1 }), 0.08);
    b.add(name, mBrass, kg, { pos, rot });
    kg.dispose();
  };
  makeKey('ChiaKhoa_BrassKey1', [[-0.056, 0.0052], [-0.048, 0.0020], [-0.040, 0.0060], [-0.032, 0.0016], [-0.025, 0.0056], [-0.019, 0.0028]], 0, [0.016, -0.025, 0.001], [0, -0.05, 0.12]);
  makeKey('ChiaKhoa_BrassKey2', [[-0.055, 0.0058], [-0.046, 0.0018], [-0.038, 0.0050], [-0.029, 0.0022], [-0.021, 0.0058]], 0, [0.026, -0.024, -0.004], [0, -0.08, 0.28]);

  return b.build();
}

function buildBanDo(texDir) {
  // Folded 0.180 x 0.240 x 0.012m paper map of Cần Thơ route ("ĐỒN BỜ TÂY · TUẤT"), front +Z
  const b = new GLBAssetBuilder('BanDo', texDir);
  const mFront = b.mat('BanDo_Front', { baseMap: 'bando_front.png', normalMap: 'paper_nrm.png', normalScale: 0.55, rough: 0.90, metal: 0.0, clamp: true });
  const mBack = b.mat('BanDo_Back', { baseMap: 'bando_back.png', rough: 0.92, metal: 0.0, clamp: true });
  const mPaper = b.mat('BanDo_PaperEdge', { color: [0.89, 0.85, 0.76, 1], metal: 0.0, rough: 0.94 });

  // Accordion-creased front sheet (24 x 36 grid with crisp 3-panel Z-fold wave!)
  const nx = 24, ny = 36;
  const w = 0.180, h = 0.240;
  const fGeo = new THREE.PlaneGeometry(w, h, nx, ny);
  const pos = fGeo.attributes.position;
  for (let i = 0; i < pos.count; i++) {
    const x = pos.getX(i), y = pos.getY(i);
    const yn = (y / h) + 0.5; // 0..1 bottom->top
    // 3 horizontal accordion fold valleys at yn = 1/3, 2/3
    let z = 0.0034;
    if (yn < 1 / 3) z += (yn * 3) * 0.0022;
    else if (yn < 2 / 3) z += (1 - (yn - 1 / 3) * 3) * 0.0022;
    else z += ((yn - 2 / 3) * 3) * 0.0022;
    // Slight vertical center spine valley crease
    z -= Math.max(0, 1 - Math.abs(x) / 0.012) * 0.0014;
    // Gentle organic curl at corners
    z += Math.sin(x * 16.0) * 0.0005;
    pos.setZ(i, z);
  }
  fGeo.computeVertexNormals();
  b.add('BanDo_FrontSheet', mFront, fGeo);
  fGeo.dispose();

  // Stacked accordion rear paper layers so thickness hits ~0.012m from side angles!
  const mid = new RoundedBoxGeometry(0.178, 0.237, 0.0040, 1, 0.0012);
  b.add('BanDo_InnerFold', mPaper, mid, { pos: [0.0015, -0.0010, -0.0002], rot: [0.0, 0, -0.008] });
  mid.dispose();
  const rear = new RoundedBoxGeometry(0.177, 0.236, 0.0038, 1, 0.0012);
  b.add('BanDo_BackFold', mPaper, rear, { pos: [-0.0012, 0.0008, -0.0041], rot: [0, 0, 0.006] });
  rear.dispose();
  // Clean printed back panel facing -Z
  const bPlane = new THREE.PlaneGeometry(0.176, 0.235);
  b.add('BanDo_BackLabel', mBack, bPlane, { pos: [-0.0012, 0.0008, -0.0061], rot: [0, Math.PI, 0.006] });
  bPlane.dispose();

  return b.build();
}

function buildPinDuPhong(texDir) {
  // Twin taped AA cells (~0.032 x 0.052 x 0.016m), + copper-gold terminals +Y, label front +Z
  const b = new GLBAssetBuilder('PinDuPhong', texDir);
  const mCopper = b.mat('Pin_Copper', { color: [0.85, 0.56, 0.22, 1], metal: 0.94, rough: 0.22 });
  const mSilver = b.mat('Pin_Silver', { color: [0.86, 0.88, 0.91, 1], metal: 0.96, rough: 0.20 });
  const mLabel = b.mat('Pin_Label', { baseMap: 'pin_label.png', mrMap: 'pin_mr.png', clamp: true });
  const mBand = b.mat('Pin_BlueTapeBand', { color: [0.28, 0.68, 0.96, 0.30], metal: 0.0, rough: 0.14, alphaMode: 'BLEND' });

  // Build 2 AA cells side-by-side at x = ±0.0076m
  const cellR = 0.00725;
  const bodyPts = [
    [0.0005, -0.0252], [0.0056, -0.0252], [0.0072, -0.0238], [0.0072, 0.0226],
    [0.0060, 0.0238], [0.0005, 0.0238],
  ];
  const cellBody = makeLathe(bodyPts, 32);
  const nub = new THREE.CylinderGeometry(0.0028, 0.0028, 0.0024, 20);
  const negCap = new THREE.CircleGeometry(0.0058, 24);
  const posCap = new THREE.CylinderGeometry(0.0068, 0.0072, 0.0022, 28);

  for (const sx of [-0.0076, 0.0076]) {
    b.add('PinDuPhong_Body', mSilver, cellBody, { pos: [sx, 0, 0] });
    // Copper top collar & + button terminal (+Y!)
    b.add('PinDuPhong_PlusCap', mCopper, posCap, { pos: [sx, 0.0236, 0] });
    b.add('PinDuPhong_PlusNub', mCopper, nub, { pos: [sx, 0.0250, 0] });
    // Silver flat - base
    b.add('PinDuPhong_MinusBase', mSilver, negCap, { pos: [sx, -0.0253, 0], rot: [Math.PI / 2, 0, 0] });
    // Wrapped high-res label oriented with +Z forward!
    const lbl = new THREE.CylinderGeometry(cellR + 0.00018, cellR + 0.00018, 0.0445, 36, 1, true);
    b.add('PinDuPhong_Label', mLabel, lbl, { pos: [sx, -0.0008, 0], rot: [0, Math.PI, 0] });
    lbl.dispose();
  }
  cellBody.dispose(); nub.dispose(); negCap.dispose(); posCap.dispose();

  // Translucent blue-tinted wrap/tape band cinching the twin pack together
  const bShape = new THREE.Shape();
  const R = 0.00795;
  bShape.absarc(-0.0076, 0, R, Math.PI * 0.5, Math.PI * 1.5, false);
  bShape.lineTo(0.0076, -R);
  bShape.absarc(0.0076, 0, R, -Math.PI * 0.5, Math.PI * 0.5, false);
  bShape.closePath();
  // Create hollow band strip using ExtrudeGeometry of ring shape (outer minus inner!)
  const bHole = new THREE.Path();
  const Ri = 0.00755;
  bHole.absarc(-0.0076, 0, Ri, Math.PI * 0.5, Math.PI * 1.5, false);
  bHole.lineTo(0.0076, -Ri);
  bHole.absarc(0.0076, 0, Ri, -Math.PI * 0.5, Math.PI * 0.5, false);
  bHole.closePath();
  bShape.holes.push(bHole);
  const band = new THREE.ExtrudeGeometry(bShape, { depth: 0.015, bevelEnabled: false, curveSegments: 20 });
  b.add('PinDuPhong_TapeBand', mBand, band, { pos: [0, -0.014, 0], rot: [-Math.PI / 2, 0, 0] });
  band.dispose();

  return b.build();
}

// ---------------------------------------------------------------------------
// 4. Unity .meta generation with full-repo GUID collision check
// ---------------------------------------------------------------------------
function collectExistingGuids(dir, skipPrefix, set = new Set()) {
  if (!fs.existsSync(dir)) return set;
  for (const ent of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, ent.name);
    if (full === skipPrefix || full.startsWith(skipPrefix + path.sep)) continue;
    if (ent.isDirectory()) collectExistingGuids(full, skipPrefix, set);
    else if (ent.isFile() && ent.name.endsWith('.meta')) {
      const txt = fs.readFileSync(full, 'utf8');
      const m = txt.match(/^guid:\s*([0-9a-f]{32})/m);
      if (m) set.add(m[1]);
    }
  }
  return set;
}

function deterministicGuid(seedStr, usedGuids) {
  let nonce = 0;
  while (true) {
    const hex = crypto.createHash('sha256').update(`${seedStr}:${nonce}`).digest('hex').slice(0, 32);
    if (!usedGuids.has(hex)) {
      usedGuids.add(hex);
      return hex;
    }
    nonce++;
  }
}

function folderMetaYaml(guid) {
  return `fileFormatVersion: 2
guid: ${guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
`;
}

function glbMetaYaml(guid) {
  return `fileFormatVersion: 2
guid: ${guid}
ScriptedImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 2
  userData: 
  assetBundleName: 
  assetBundleVariant: 
  script: {fileID: 11500000, guid: ${GLTFAST_SCRIPT_GUID}, type: 3}
  editorImportSettings:
    generateSecondaryUVSet: 0
  importSettings:
    nodeNameMethod: 1
    animationMethod: 2
    generateMipMaps: 1
    texturesReadable: 0
    defaultMinFilterMode: 9729
    defaultMagFilterMode: 9729
    anisotropicFilterLevel: 4
  instantiationSettings:
    mask: -1
    layer: 0
    skinUpdateWhenOffscreen: 1
    lightIntensityFactor: 1
    sceneObjectCreation: 2
  assetDependencies: []
  reportItems: []
`;
}

// ---------------------------------------------------------------------------
// 5. Execute pipeline (always clean temp texture dir in finally!)
// ---------------------------------------------------------------------------
const ITEMS = [
  ['DaoBep', buildDaoBep],
  ['ChaoGang', buildChaoGang],
  ['CayLauNha', buildCayLauNha],
  ['XaBeng', buildXaBeng],
  ['BinhPCCC', buildBinhPCCC],
  ['LonBia', buildLonBia],
  ['NuocUong', buildNuocUong],
  ['DenPin', buildDenPin],
  ['HopSoCuu', buildHopSoCuu],
  ['CanXang', buildCanXang],
  ['OngHutXang', buildOngHutXang],
  ['ChiaKhoa', buildChiaKhoa],
  ['BanDo', buildBanDo],
  ['PinDuPhong', buildPinDuPhong],
];

const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'vcl-wpn-tex-'));
try {
  console.log('Generating high-res PBR textures & Vietnamese labels into temp dir...');
  const pyOut = execFileSync('python3', ['-c', PY_GEN_TEXTURES, tmpDir, FONT_PATH], { encoding: 'utf8' });
  console.log(pyOut.trim());

  fs.mkdirSync(OUT_DIR, { recursive: true });
  const usedGuids = collectExistingGuids(path.join(ROOT, 'Assets'), OUT_DIR);
  usedGuids.delete('placeholder');
  // Avoid collision with Weapons.meta itself if re-run
  if (fs.existsSync(OUT_DIR_META)) {
    const oldM = fs.readFileSync(OUT_DIR_META, 'utf8').match(/^guid:\s*([0-9a-f]{32})/m);
    if (oldM) usedGuids.delete(oldM[1]);
  }
  const folderGuid = deterministicGuid('vcl-weapons-folder-v1:Assets/VungCachLy/Art/Weapons', usedGuids);
  fs.writeFileSync(OUT_DIR_META, folderMetaYaml(folderGuid), 'utf8');
  console.log(`Weapons.meta -> ${folderGuid}`);

  for (const [name, builderFn] of ITEMS) {
    const { buffer, tris } = builderFn(tmpDir);
    const outGlb = path.join(OUT_DIR, `${name}.glb`);
    const outMeta = outGlb + '.meta';
    fs.writeFileSync(outGlb, buffer);
    const guid = deterministicGuid(`vcl-weapon-glb-v1:Assets/VungCachLy/Art/Weapons/${name}.glb`, usedGuids);
    fs.writeFileSync(outMeta, glbMetaYaml(guid), 'utf8');
    console.log(`OK ${name}.glb | ${buffer.length.toLocaleString()} B | ${Math.round(tris)} tris | guid=${guid}`);
  }
  console.log(`DONE: ${ITEMS.length} GLBs + 15 .meta files generated.`);
} finally {
  fs.rmSync(tmpDir, { recursive: true, force: true });
}
