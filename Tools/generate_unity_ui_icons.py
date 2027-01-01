#!/usr/bin/env python3
"""
Generate all 44 supersampled Vietnamese UI PNG assets for Vung Cach Ly (Unity 6)
into Assets/VungCachLy/Textures/UI/.

Pure Python 3.12 + Pillow (no numpy required).
Loads bundled OFL Vietnamese fonts from Assets/VungCachLy/Resources/Fonts/.
Never passes raw U+2192 arrow glyphs to BeVietnamPro/BarlowCondensed; arrows are drawn
as crisp vector polygons. Always spells "HIÊN NAM".

Usage:
    python3 Tools/generate_unity_ui_icons.py
"""

from __future__ import annotations

import math
import os
import random
from pathlib import Path
from typing import Callable, List, Optional, Sequence, Tuple

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

REPO_ROOT = Path(__file__).resolve().parent.parent
OUT_DIR = REPO_ROOT / "Assets" / "VungCachLy" / "Textures" / "UI"
FONTS_DIR = REPO_ROOT / "Assets" / "VungCachLy" / "Resources" / "Fonts"

# ---------------------------------------------------------------------------
# Official palette (Docs/thiet-ke/prompt-figma-ui.md + 3D scene accents)
# ---------------------------------------------------------------------------
BG_ENAMEL = (20, 36, 32, 255)        # #142420
BG_DARK = (12, 23, 20, 255)          # #0C1714
BG_MID = (30, 52, 46, 255)           # #1E342E
GRID_MINOR = (29, 52, 46, 255)       # #1D342E
GRID_MAJOR = (45, 76, 67, 255)       # #2D4C43
CREAM = (241, 230, 208, 255)         # #F1E6D0
CREAM_SOFT = (214, 202, 179, 255)    # #D6CAB3
CERAMIC = (120, 149, 138, 255)       # #78958A
CERAMIC_DARK = (69, 93, 84, 255)     # #455D54
CERAMIC_LIGHT = (158, 186, 175, 255) # #9EBAAF
BRASS = (202, 170, 112, 255)         # #CAAA70
BRASS_DARK = (138, 108, 62, 255)     # #8A6C3E
BRASS_LIGHT = (232, 206, 152, 255)   # #E8CE98
BRICK = (195, 90, 71, 255)           # #C35A47
BRICK_DARK = (136, 46, 35, 255)      # #882E23
BRICK_BRIGHT = (224, 114, 92, 255)   # #E0725C
EXIT_EMERALD = (16, 185, 129, 255)   # #10B981
EXIT_DARK = (10, 92, 65, 255)        # #0A5C41
IT_CYAN = (34, 211, 238, 255)        # #22D3EE
AMBER = (245, 158, 11, 255)          # #F59E0B
AMBER_DARK = (168, 96, 8, 255)       # #A86008
STEEL = (176, 184, 188, 255)
STEEL_LIGHT = (222, 228, 230, 255)
STEEL_DARK = (92, 102, 108, 255)
CHARCOAL = (44, 49, 52, 255)
WALNUT = (118, 76, 48, 255)
WALNUT_DARK = (74, 44, 26, 255)
WALNUT_LIGHT = (158, 108, 72, 255)
ALARM_BLUE = (59, 130, 246, 255)     # #3B82F6
OUTLINE = (10, 18, 16, 235)          # #0A1210 dark keyline


def rgba(hex_color: str, a: int = 255) -> Tuple[int, int, int, int]:
    h = hex_color.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def lerp_col(
    c1: Tuple[int, int, int, int],
    c2: Tuple[int, int, int, int],
    t: float,
) -> Tuple[int, int, int, int]:
    t = max(0.0, min(1.0, t))
    return (
        int(round(c1[0] + (c2[0] - c1[0]) * t)),
        int(round(c1[1] + (c2[1] - c1[1]) * t)),
        int(round(c1[2] + (c2[2] - c1[2]) * t)),
        int(round(c1[3] + (c2[3] - c1[3]) * t)),
    )


def load_font(filename: str, size: int) -> ImageFont.FreeTypeFont:
    path = FONTS_DIR / filename
    if not path.exists():
        raise FileNotFoundError(f"Missing required OFL font: {path}")
    return ImageFont.truetype(str(path), size=size)


def downsample_rgba(img: Image.Image, target_size: Tuple[int, int]) -> Image.Image:
    """Premultiplied-alpha LANCZOS resize to eliminate transparent edge fringing."""
    if img.size == target_size:
        return img.convert("RGBA")
    return img.convert("RGBa").resize(target_size, Image.Resampling.LANCZOS).convert("RGBA")


def save_png(img: Image.Image, name: str, opaque: bool = False) -> Path:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    out = OUT_DIR / name
    if opaque:
        rgb = img.convert("RGB")
        rgba_img = rgb.convert("RGBA")
        rgba_img.save(out, format="PNG", optimize=True)
    else:
        img.convert("RGBA").save(out, format="PNG", optimize=True)
    return out


def add_keyline(
    layer: Image.Image,
    radius: int = 12,
    color: Tuple[int, int, int, int] = OUTLINE,
    shadow_offset: Tuple[int, int] = (0, 10),
    shadow_alpha: int = 110,
) -> Image.Image:
    """Add crisp dark outline + subtle grounded drop shadow behind an RGBA icon layer."""
    alpha = layer.split()[3]
    k = radius * 2 + 1
    expanded = alpha.filter(ImageFilter.MaxFilter(k))
    # Smooth anti-aliased edge
    expanded = expanded.filter(ImageFilter.GaussianBlur(max(1.0, radius * 0.18)))
    # Boost core solidity slightly
    expanded = expanded.point(lambda v: min(255, int(v * 1.45)))

    outline_img = Image.new("RGBA", layer.size, (color[0], color[1], color[2], 0))
    outline_alpha = expanded.point(lambda v: int(v * (color[3] / 255.0)))
    outline_img.putalpha(outline_alpha)

    canvas = Image.new("RGBA", layer.size, (0, 0, 0, 0))
    if shadow_alpha > 0 and shadow_offset != (0, 0):
        sh_k = max(3, radius | 1)
        sh_a = alpha.filter(ImageFilter.MaxFilter(sh_k))
        sh_a = sh_a.filter(ImageFilter.GaussianBlur(radius * 0.9))
        sh_a = sh_a.point(lambda v: int(v * (shadow_alpha / 255.0)))
        sh_img = Image.new("RGBA", layer.size, (6, 12, 10, 0))
        sh_img.putalpha(sh_a)
        canvas.alpha_composite(sh_img, dest=shadow_offset)

    canvas.alpha_composite(outline_img)
    canvas.alpha_composite(layer)
    return canvas


def rotate_pts(
    pts: Sequence[Tuple[float, float]],
    cx: float,
    cy: float,
    angle_deg: float,
) -> List[Tuple[float, float]]:
    rad = math.radians(angle_deg)
    ca, sa = math.cos(rad), math.sin(rad)
    out = []
    for x, y in pts:
        dx, dy = x - cx, y - cy
        out.append((cx + dx * ca - dy * sa, cy + dx * sa + dy * ca))
    return out


def make_icon(
    name: str,
    draw_fn: Callable[[Image.Image, ImageDraw.ImageDraw], None],
    size: int = 256,
    scale: int = 4,
    keyline_r: int = 14,
    shadow_alpha: int = 95,
) -> None:
    hi = size * scale
    layer = Image.new("RGBA", (hi, hi), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    draw_fn(layer, d)
    if keyline_r > 0:
        layer = add_keyline(
            layer,
            radius=keyline_r,
            color=OUTLINE,
            shadow_offset=(0, max(4, keyline_r // 2)),
            shadow_alpha=shadow_alpha,
        )
    out = downsample_rgba(layer, (size, size))
    save_png(out, name)


def make_linear_gradient(
    size: Tuple[int, int],
    c1: Tuple[int, int, int, int],
    c2: Tuple[int, int, int, int],
    angle_deg: float = 90.0,
) -> Image.Image:
    """Fast gradient generator using a 256px ramp rotated/projected across size."""
    w, h = size
    ramp_len = 256
    rad = math.radians(angle_deg)
    dx, dy = math.cos(rad), math.sin(rad)
    # Use a 2D low-res buffer then bilinearly upscale for silky smoothness
    gw, gh = 64, 64
    buf = bytearray(gw * gh * 4)
    idx = 0
    for y in range(gh):
        ny = (y / (gh - 1)) - 0.5
        for x in range(gw):
            nx = (x / (gw - 1)) - 0.5
            t = (nx * dx + ny * dy) / (abs(dx) + abs(dy)) + 0.5
            c = lerp_col(c1, c2, t)
            buf[idx : idx + 4] = bytes(c)
            idx += 4
    grad = Image.frombytes("RGBA", (gw, gh), bytes(buf))
    return grad.resize((w, h), Image.Resampling.BILINEAR)


def draw_rounded_rect(
    d: ImageDraw.ImageDraw,
    box: Tuple[float, float, float, float],
    radius: float,
    fill=None,
    outline=None,
    width: int = 1,
) -> None:
    d.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def draw_thick_arc(
    d: ImageDraw.ImageDraw,
    box: Tuple[float, float, float, float],
    start: float,
    end: float,
    fill,
    width: int,
    round_caps: bool = True,
) -> None:
    d.arc(box, start=start, end=end, fill=fill, width=width)
    if round_caps:
        cx = (box[0] + box[2]) * 0.5
        cy = (box[1] + box[3]) * 0.5
        rx = (box[2] - box[0] - width) * 0.5
        ry = (box[3] - box[1] - width) * 0.5
        cr = width * 0.5
        for ang in (start, end):
            rad = math.radians(ang)
            px = cx + math.cos(rad) * rx
            py = cy + math.sin(rad) * ry
            d.ellipse((px - cr, py - cr, px + cr, py + cr), fill=fill)


# ---------------------------------------------------------------------------
# A. 6 WEAPON ICONS (256x256 RGBA, rendered at 1024x1024)
# ---------------------------------------------------------------------------

def draw_weapon_tay_khong(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Forearm + open pushing palm silhouette matching VCLWeaponId.TayKhong ("Đẩy ngã")
    skin = rgba("#C4875D")
    skin_hi = rgba("#E2A87C")
    skin_sh = rgba("#8E5A3C")

    # Forearm cuff (slate-navy Thiên sleeve)
    cuff = [(335, 895), (615, 895), (600, 745), (350, 745)]
    d.polygon(cuff, fill=rgba("#46485D"), outline=rgba("#2D2F3F"), width=10)
    d.line([(365, 772), (585, 772)], fill=BRASS, width=10)

    # Wrist / palm base
    d.polygon([(365, 748), (585, 748), (645, 555), (345, 540)], fill=skin)
    d.rounded_rectangle((330, 415, 650, 695), radius=95, fill=skin)
    # Subtle palm shadow plane
    d.rounded_rectangle((490, 445, 642, 680), radius=70, fill=skin_sh)
    # Fingers splayed slightly upward (firm shove pose)
    fingers = [
        ((336, 210, 412, 470), 38, skin_hi),   # index
        ((418, 160, 496, 455), 39, skin_hi),   # middle
        ((502, 195, 578, 465), 38, skin),      # ring
        ((582, 265, 648, 495), 33, skin_sh),   # pinky
    ]
    for box, rad, col in fingers:
        d.rounded_rectangle(box, radius=rad, fill=col)
        # knuckle crease
        mx = (box[0] + box[2]) * 0.5
        d.line([(mx - 16, box[3] - 90), (mx + 16, box[3] - 90)], fill=skin_sh, width=8)
    # Thumb out left
    thumb = rotate_pts([(218, 420), (305, 420), (332, 600), (248, 615)], 285, 520, -28)
    d.polygon(thumb, fill=skin_hi)
    # Cream palm crease + motion push arcs above fingertips
    d.arc((375, 475, 585, 645), start=205, end=330, fill=skin_sh, width=14)
    d.arc((365, 535, 525, 665), start=15, end=120, fill=skin_sh, width=12)
    # Brass push force arcs
    draw_thick_arc(d, (275, 110, 745, 410), 210, 330, BRASS, 18)
    draw_thick_arc(d, (210, 55, 810, 420), 228, 312, rgba("#F1E6D0", 200), 12)


def draw_weapon_dao_bep(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Vietnamese stainless kitchen cleaver/chef knife angled 45 deg, walnut handle
    tmp = Image.new("RGBA", img.size, (0, 0, 0, 0))
    td = ImageDraw.Draw(tmp)
    cx, cy = 512, 512
    # Handle (bottom-left before rotation -> horizontal along -X)
    td.rounded_rectangle((115, 470, 398, 560), radius=34, fill=WALNUT)
    td.rounded_rectangle((130, 476, 390, 510), radius=18, fill=WALNUT_LIGHT)
    td.rounded_rectangle((128, 532, 392, 556), radius=10, fill=WALNUT_DARK)
    # Brass bolster
    td.rounded_rectangle((388, 464, 428, 568), radius=10, fill=BRASS)
    td.line([(408, 468), (408, 564)], fill=BRASS_LIGHT, width=8)
    # Rivets
    for rx in (190, 268, 342):
        td.ellipse((rx - 14, 502, rx + 14, 530), fill=BRASS)
        td.ellipse((rx - 7, 509, rx + 7, 523), fill=BRASS_LIGHT)
    # Cleaver blade (characteristic Vietnamese square-nose kitchen knife)
    blade = [(426, 445), (898, 442), (915, 622), (870, 650), (426, 636)]
    td.polygon(blade, fill=STEEL)
    # Brushed upper spine bevel
    td.polygon([(426, 445), (898, 442), (900, 496), (426, 504)], fill=STEEL_DARK)
    # Satin mid sheen
    td.polygon([(426, 504), (900, 496), (906, 575), (426, 578)], fill=rgba("#B9C4C8"))
    # Sharp honed cream-white cutting edge
    td.polygon([(426, 610), (912, 598), (915, 622), (870, 650), (426, 636)], fill=CREAM)
    # Classic hanging hole near blade tip
    td.ellipse((818, 468, 858, 508), fill=(0, 0, 0, 0), outline=STEEL_DARK, width=8)
    # Subtle scuff glint lines
    td.line([(520, 520), (665, 590)], fill=rgba("#F1E6D0", 145), width=8)
    td.line([(610, 514), (710, 560)], fill=rgba("#F1E6D0", 105), width=6)

    rot = tmp.rotate(42, resample=Image.Resampling.BICUBIC, center=(cx, cy))
    img.alpha_composite(rot)


def draw_weapon_chao_gang(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Heavy matte cast-iron skillet angled 45 deg with brass rim highlight
    tmp = Image.new("RGBA", img.size, (0, 0, 0, 0))
    td = ImageDraw.Draw(tmp)
    # Handle extending bottom-left
    td.rounded_rectangle((110, 476, 415, 548), radius=30, fill=rgba("#2A2F32"))
    td.rounded_rectangle((128, 486, 405, 508), radius=14, fill=rgba("#475056"))
    # Hanging slot
    td.ellipse((142, 496, 188, 528), fill=(0, 0, 0, 0), outline=rgba("#5B656C"), width=8)
    # Side pour spouts
    td.polygon([(580, 290), (645, 232), (695, 292)], fill=rgba("#23282B"))
    td.polygon([(580, 734), (645, 792), (695, 732)], fill=rgba("#23282B"))
    # Pan body outer rim
    td.ellipse((368, 250, 892, 774), fill=rgba("#202528"))
    # Brass-warm highlight bevel on rim
    td.arc((378, 260, 882, 764), start=195, end=355, fill=BRASS, width=16)
    td.arc((386, 268, 874, 756), start=25, end=155, fill=rgba("#4A5358"), width=14)
    # Pan recessed inner bowl
    td.ellipse((414, 296, 846, 728), fill=rgba("#343B3F"))
    td.ellipse((448, 330, 812, 694), fill=rgba("#252B2E"))
    # Subtle oil/cast-iron sheen arc inside
    td.arc((476, 358, 784, 666), start=205, end=305, fill=rgba("#647077"), width=22)
    td.arc((506, 388, 754, 636), start=225, end=278, fill=rgba("#CAAA70", 120), width=12)
    # Handle join bracket & rivet
    td.rounded_rectangle((358, 464, 424, 560), radius=14, fill=rgba("#343B3F"))
    td.ellipse((380, 500, 404, 524), fill=BRASS)

    rot = tmp.rotate(42, resample=Image.Resampling.BICUBIC, center=(512, 512))
    img.alpha_composite(rot)


def draw_weapon_cay_lau_nha(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Long aluminum-pole Vietnamese mop with cream microfiber head
    tmp = Image.new("RGBA", img.size, (0, 0, 0, 0))
    td = ImageDraw.Draw(tmp)
    # Grip cap at left
    td.rounded_rectangle((96, 480, 260, 544), radius=28, fill=CERAMIC)
    td.line([(125, 495), (242, 495)], fill=CERAMIC_LIGHT, width=10)
    # Long aluminum shaft
    td.rounded_rectangle((245, 490, 745, 534), radius=12, fill=STEEL)
    td.line([(250, 502), (740, 502)], fill=CREAM, width=8)
    td.line([(250, 525), (740, 525)], fill=STEEL_DARK, width=8)
    # Twist-lock collar (brass accent)
    td.rounded_rectangle((465, 476, 532, 548), radius=14, fill=BRASS)
    td.rounded_rectangle((476, 482, 520, 502), radius=8, fill=BRASS_LIGHT)
    # Mop swivel socket & green plate
    td.rounded_rectangle((708, 472, 768, 552), radius=16, fill=CERAMIC_DARK)
    td.rounded_rectangle((748, 365, 804, 659), radius=22, fill=CERAMIC)
    # Thick microfiber fringes fanning right
    rng = random.Random(42)
    for i in range(13):
        y = 352 + i * 26.5
        length = 115 + rng.randint(-12, 22)
        thick = 18
        col = CREAM if i % 2 == 0 else CREAM_SOFT
        td.rounded_rectangle((782, y - thick * 0.5, 782 + length, y + thick * 0.5), radius=9, fill=col)
    # Subtle grime/shadow band near tips
    td.arc((780, 355, 920, 670), start=-60, end=60, fill=rgba("#B9A98C", 135), width=20)
    # Vertical binding stitch across head
    td.line([(816, 366), (816, 658)], fill=BRASS, width=10)

    rot = tmp.rotate(44, resample=Image.Resampling.BICUBIC, center=(512, 512))
    img.alpha_composite(rot)


def draw_weapon_xa_beng(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Steel hexagonal crowbar angled 45 deg, hooked forked tip & brick-red band
    tmp = Image.new("RGBA", img.size, (0, 0, 0, 0))
    td = ImageDraw.Draw(tmp)
    # Chisel flat tail (left)
    td.polygon([(118, 470), (255, 486), (255, 540), (118, 556)], fill=STEEL_DARK)
    td.polygon([(118, 470), (165, 476), (165, 550), (118, 556)], fill=CREAM)
    # Main hex shaft
    td.rectangle((245, 486, 765, 540), fill=STEEL_DARK)
    td.rectangle((245, 486, 765, 506), fill=STEEL_LIGHT)
    td.rectangle((245, 506, 765, 524), fill=STEEL)
    # Iconic brick-red oxide grip band
    td.rectangle((355, 483, 608, 543), fill=BRICK)
    td.rectangle((355, 483, 608, 504), fill=BRICK_BRIGHT)
    td.rectangle((355, 528, 608, 543), fill=BRICK_DARK)
    # Band bevel rings
    td.line([(355, 482), (355, 544)], fill=BRASS, width=10)
    td.line([(608, 482), (608, 544)], fill=BRASS, width=10)
    # Curved goose-neck hook (right)
    hook_outer = [
        (748, 486), (822, 466), (882, 405), (898, 330), (855, 255),
        (792, 224), (735, 260), (776, 286), (816, 305), (835, 348),
        (812, 398), (748, 434), (748, 540),
    ]
    # Use clean thick arc for hook geometry
    draw_thick_arc(td, (685, 266, 902, 540), -110, 90, STEEL_DARK, 54, round_caps=False)
    draw_thick_arc(td, (685, 266, 902, 540), -108, 86, STEEL, 36, round_caps=False)
    draw_thick_arc(td, (680, 260, 898, 536), -102, 60, STEEL_LIGHT, 14, round_caps=False)
    # Forked nail-puller claw tips
    td.polygon([(788, 252), (682, 294), (668, 262), (766, 212)], fill=STEEL_LIGHT)
    td.polygon([(786, 276), (696, 326), (710, 346), (802, 294)], fill=STEEL_DARK)
    # Gap notch highlight
    td.polygon([(712, 286), (674, 298), (692, 322), (724, 300)], fill=(0, 0, 0, 0))

    rot = tmp.rotate(42, resample=Image.Resampling.BICUBIC, center=(512, 512))
    img.alpha_composite(rot)


def draw_weapon_binh_pccc(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Red Vietnamese PCCC fire extinguisher cylinder + hose nozzle + white gauge
    # Cylinder body
    d.rounded_rectangle((312, 296, 650, 875), radius=104, fill=BRICK)
    # Cylindrical shading
    d.rounded_rectangle((334, 314, 430, 855), radius=52, fill=BRICK_BRIGHT)
    d.rounded_rectangle((535, 314, 636, 855), radius=52, fill=BRICK_DARK)
    # Enamel base rim
    d.rounded_rectangle((306, 822, 656, 886), radius=24, fill=CHARCOAL)
    # Label band ("PCCC")
    d.rectangle((312, 476, 650, 682), fill=CREAM)
    d.rectangle((312, 476, 650, 502), fill=BRASS)
    d.rectangle((312, 656, 650, 682), fill=BRASS)
    font = load_font("BarlowCondensed-ExtraBold.ttf", 122)
    d.text((481, 579), "PCCC", font=font, fill=BG_ENAMEL, anchor="mm")

    # Valve neck & brass fitting
    d.rounded_rectangle((432, 234, 530, 310), radius=16, fill=BRASS)
    d.rounded_rectangle((444, 198, 518, 250), radius=12, fill=CHARCOAL)
    # Squeeze levers (upper + lower)
    d.polygon([(466, 200), (632, 128), (650, 162), (484, 224)], fill=CHARCOAL)
    d.polygon([(488, 232), (650, 212), (652, 240), (490, 258)], fill=rgba("#4C5458"))
    # Yellow safety pull pin ring
    d.ellipse((392, 166, 456, 230), outline=AMBER, width=16)
    # Pressure gauge dial
    d.ellipse((388, 260, 488, 360), fill=CHARCOAL)
    d.ellipse((400, 272, 476, 348), fill=CREAM)
    d.arc((408, 280, 468, 340), start=190, end=270, fill=BRICK, width=10)
    d.arc((408, 280, 468, 340), start=270, end=350, fill=EXIT_EMERALD, width=10)
    d.line([(438, 310), (456, 286)], fill=CHARCOAL, width=8)
    # Curved black discharge hose & flare horn on right
    d.line([(526, 266), (696, 290), (748, 392), (734, 588)], fill=CHARCOAL, width=38, joint="curve")
    d.line([(526, 260), (696, 284), (742, 386), (728, 580)], fill=rgba("#525A5E"), width=10, joint="curve")
    # Flared horn nozzle
    d.polygon([(696, 560), (772, 560), (804, 720), (664, 720)], fill=CHARCOAL)
    d.polygon([(706, 570), (736, 570), (720, 710), (678, 710)], fill=rgba("#4A5256"))
    d.ellipse((664, 704, 804, 738), fill=rgba("#181C1E"))


# ---------------------------------------------------------------------------
# B. 11 ITEM ICONS (256x256 RGBA, rendered at 1024x1024)
# ---------------------------------------------------------------------------

def draw_item_lon_bia(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Slightly crushed Vietnamese aluminum beer can + sound wave rings (distraction)
    tmp = Image.new("RGBA", img.size, (0, 0, 0, 0))
    td = ImageDraw.Draw(tmp)
    # Can body with inward dent waist
    body = [
        (356, 265), (618, 265), (618, 430),
        (580, 505), (614, 588), (618, 775),
        (356, 775), (378, 592), (402, 512), (356, 425),
    ]
    td.polygon(body, fill=STEEL)
    # Characteristic Vietnamese lager emerald-green & brass diagonal label band
    band = [
        (366, 378), (616, 344), (602, 608), (376, 636),
    ]
    td.polygon(band, fill=CERAMIC_DARK)
    td.polygon([(366, 378), (616, 344), (616, 384), (366, 418)], fill=BRASS)
    td.polygon([(376, 596), (602, 568), (602, 608), (376, 636)], fill=BRASS)
    # Star/diamond crest in center
    td.polygon([(492, 438), (538, 492), (492, 546), (446, 492)], fill=BRICK)
    td.ellipse((474, 474, 510, 510), fill=CREAM)
    # Top silver rim & pull tab
    td.ellipse((356, 224, 618, 306), fill=STEEL_LIGHT)
    td.ellipse((376, 240, 598, 290), fill=STEEL_DARK)
    td.ellipse((430, 248, 502, 280), fill=rgba("#2A3032"))
    td.rounded_rectangle((492, 248, 556, 276), radius=10, fill=CREAM)
    # Bottom rim
    td.ellipse((356, 738, 618, 812), fill=STEEL_DARK)
    td.arc((368, 748, 606, 804), start=15, end=165, fill=STEEL_LIGHT, width=10)
    # Vertical highlight sheen
    td.line([(416, 315), (416, 735)], fill=rgba("#FFFFFF", 130), width=16)

    rot = tmp.rotate(-16, resample=Image.Resampling.BICUBIC, center=(488, 520))
    img.alpha_composite(rot)

    # Acoustic distraction rings on right-top (AMBER / BRASS)
    draw_thick_arc(d, (550, 180, 770, 400), -55, 45, BRASS, 22)
    draw_thick_arc(d, (595, 130, 865, 430), -60, 48, AMBER, 20)
    draw_thick_arc(d, (645, 92, 922, 455), -58, 42, rgba("#F59E0B", 180), 14)


def draw_item_hop_so_cuu(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Cream hard-plastic first aid kit box with brick-red cross
    # Carry handle
    draw_thick_arc(d, (392, 168, 632, 372), 185, 355, BRICK_DARK, 38)
    # Latches
    d.rounded_rectangle((248, 282, 336, 336), radius=12, fill=BRASS)
    d.rounded_rectangle((688, 282, 776, 336), radius=12, fill=BRASS)
    # Case body
    d.rounded_rectangle((128, 306, 896, 828), radius=64, fill=CREAM)
    # Side depth shade
    d.rounded_rectangle((128, 742, 896, 828), radius=48, fill=rgba("#C8B99D"))
    # Lid seam
    d.line([(132, 432), (892, 432)], fill=rgba("#B2A285"), width=14)
    # Corner bumpers (ceramic/charcoal)
    d.rounded_rectangle((158, 336, 866, 798), radius=46, outline=rgba("#D5C7AE"), width=10)
    # Raised central badge & bold brick-red cross
    d.ellipse((326, 442, 698, 814), fill=rgba("#FFFFFF"), outline=BRICK, width=18)
    d.rounded_rectangle((468, 504, 556, 752), radius=18, fill=BRICK)
    d.rounded_rectangle((388, 584, 636, 672), radius=18, fill=BRICK)
    # Subtle sheen on cross
    d.rounded_rectangle((476, 514, 502, 742), radius=8, fill=BRICK_BRIGHT)


def draw_item_nuoc_uong(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Clear 500 mL plastic water bottle with cool cyan label band
    # Cap
    d.rounded_rectangle((432, 118, 592, 206), radius=18, fill=IT_CYAN)
    for x in range(454, 578, 22):
        d.line([(x, 128), (x, 194)], fill=rgba("#0E8EA3"), width=8)
    # Neck collar
    d.rounded_rectangle((422, 198, 602, 232), radius=10, fill=rgba("#0E8EA3"))
    # Bottle body
    d.rounded_rectangle((334, 308, 690, 882), radius=68, fill=rgba("#D6F4FA", 230))
    # Shoulders
    d.polygon([(354, 355), (434, 228), (590, 228), (670, 355)], fill=rgba("#D6F4FA", 230))
    # Water fill inside lower 75%
    d.rounded_rectangle((356, 386, 668, 858), radius=52, fill=rgba("#69CAE0", 215))
    d.ellipse((356, 360, 668, 412), fill=rgba("#A6E8F5", 220))
    # Molded grip ribs
    for y in (720, 770, 816):
        d.arc((352, y - 16, 672, y + 36), start=12, end=168, fill=rgba("#FFFFFF", 160), width=10)
    # Cyan label wrap
    d.rectangle((334, 466, 690, 664), fill=rgba("#0D697C", 240))
    d.rectangle((334, 466, 690, 492), fill=IT_CYAN)
    d.rectangle((334, 638, 690, 664), fill=IT_CYAN)
    # Water drop emblem on label
    drop = [(512, 514), (558, 586), (512, 622), (466, 586)]
    d.polygon(drop, fill=CREAM)
    d.ellipse((466, 560, 558, 624), fill=CREAM)
    d.arc((482, 572, 542, 614), start=120, end=215, fill=IT_CYAN, width=10)
    # Vertical specular glass streaks
    d.rounded_rectangle((376, 342, 412, 822), radius=18, fill=rgba("#FFFFFF", 145))


def draw_item_den_pin_du_phong(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Compact tactical black metal flashlight with warm brass beam cone hint
    # Soft warm beam cone pointing upper-right
    cone = Image.new("RGBA", img.size, (0, 0, 0, 0))
    cd = ImageDraw.Draw(cone)
    cd.polygon([(588, 304), (924, 108), (938, 502), (690, 414)], fill=rgba("#E8CE98", 115))
    cd.polygon([(598, 316), (918, 178), (924, 434), (682, 404)], fill=rgba("#FFF2CF", 130))
    cone = cone.filter(ImageFilter.GaussianBlur(10))
    img.alpha_composite(cone)

    tmp = Image.new("RGBA", img.size, (0, 0, 0, 0))
    td = ImageDraw.Draw(tmp)
    # Body tube
    td.rounded_rectangle((132, 444, 585, 580), radius=34, fill=CHARCOAL)
    # Knurled grip grooves
    for gx in range(256, 496, 34):
        td.line([(gx, 452), (gx, 572)], fill=rgba("#181C1E"), width=12)
        td.line([(gx + 10, 452), (gx + 10, 572)], fill=rgba("#4C565C"), width=6)
    # Brass switch button
    td.rounded_rectangle((496, 416, 560, 456), radius=12, fill=BRASS)
    # Wrist lanyard loop at tail
    draw_thick_arc(td, (76, 476, 152, 548), 90, 270, BRASS_DARK, 16)
    # Flared head housing
    td.polygon([(574, 444), (690, 386), (762, 386), (762, 638), (690, 638), (574, 580)], fill=rgba("#374046"))
    td.rounded_rectangle((684, 376, 774, 648), radius=20, fill=CHARCOAL)
    # Brass bezel ring
    td.rounded_rectangle((746, 384, 782, 640), radius=12, fill=BRASS)
    # Warm glowing lens ellipse
    td.ellipse((748, 392, 804, 632), fill=rgba("#FFF1C2"))
    td.ellipse((760, 434, 796, 590), fill=rgba("#FFFFFF"))
    # Top body specular highlight
    td.line([(160, 464), (566, 464)], fill=rgba("#78868E"), width=14)

    rot = tmp.rotate(38, resample=Image.Resampling.BICUBIC, center=(468, 512))
    img.alpha_composite(rot)


def draw_item_chia_khoa_xe_0603(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Scooter ignition key on small enamel keyfob tag engraved "0603"
    # Keyring
    d.ellipse((340, 232, 516, 408), outline=STEEL_LIGHT, width=30)
    d.arc((340, 232, 516, 408), start=20, end=155, fill=STEEL_DARK, width=18)

    # Scooter key angled bottom-left
    tmp_k = Image.new("RGBA", img.size, (0, 0, 0, 0))
    kd = ImageDraw.Draw(tmp_k)
    # Black plastic scooter head
    kd.polygon([(220, 430), (390, 412), (432, 508), (370, 588), (220, 560)], fill=CHARCOAL)
    kd.ellipse((342, 474, 388, 520), fill=(0, 0, 0, 0), outline=STEEL, width=8)
    # Brass emblem dot
    kd.ellipse((276, 472, 326, 522), fill=BRASS)
    # Cut metal blade extending right
    blade = [(412, 480), (775, 480), (795, 506), (768, 540), (706, 540), (682, 518), (656, 540), (602, 540), (576, 522), (552, 540), (412, 540)]
    kd.polygon(blade, fill=STEEL_LIGHT)
    kd.line([(422, 496), (776, 496)], fill=STEEL_DARK, width=12)
    rot_k = tmp_k.rotate(-54, resample=Image.Resampling.BICUBIC, center=(428, 396))
    img.alpha_composite(rot_k)

    # Cream/enamel keyfob tag angled right bearing crisp "0603"
    tmp_t = Image.new("RGBA", img.size, (0, 0, 0, 0))
    td = ImageDraw.Draw(tmp_t)
    td.rounded_rectangle((468, 328, 868, 548), radius=42, fill=BG_ENAMEL, outline=BRASS, width=22)
    td.rounded_rectangle((494, 354, 842, 522), radius=24, outline=rgba("#CAAA70", 140), width=6)
    td.ellipse((492, 412, 544, 464), fill=(0, 0, 0, 0), outline=BRASS, width=10)
    f = load_font("BarlowCondensed-ExtraBold.ttf", 140)
    td.text((692, 438), "0603", font=f, fill=CREAM, anchor="mm")
    rot_t = tmp_t.rotate(-22, resample=Image.Resampling.BICUBIC, center=(486, 360))
    img.alpha_composite(rot_t)


def draw_item_ban_do_don_bo_tay(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Folded 3-panel cream paper map of Can Tho route with dashed line & red pin
    p1 = [(116, 268), (366, 206), (366, 796), (116, 858)]
    p2 = [(366, 206), (656, 268), (656, 858), (366, 796)]
    p3 = [(656, 268), (908, 208), (908, 798), (656, 858)]
    d.polygon(p1, fill=CREAM)
    d.polygon(p2, fill=rgba("#DCCCB0"))
    d.polygon(p3, fill=CREAM)
    # River Hau curve band (muted ceramic cyan)
    d.line([(130, 690), (366, 560), (656, 610), (894, 430)], fill=CERAMIC, width=54, joint="curve")
    d.line([(130, 690), (366, 560), (656, 610), (894, 430)], fill=rgba("#527A75"), width=20, joint="curve")
    # Faint street grid lines
    d.line([(208, 250), (208, 830)], fill=rgba("#B9A98C"), width=8)
    d.line([(510, 238), (510, 826)], fill=rgba("#A99778"), width=8)
    d.line([(790, 236), (790, 824)], fill=rgba("#B9A98C"), width=8)
    d.line([(120, 456), (902, 404)], fill=rgba("#B9A98C"), width=8)
    # Fold creases & border
    d.line([(366, 206), (366, 796)], fill=rgba("#8F7F64"), width=12)
    d.line([(656, 268), (656, 858)], fill=rgba("#8F7F64"), width=12)
    # Dashed red route path from 0603 start dot to destination pin
    route_pts = [(220, 610), (315, 515), (430, 480), (545, 452), (695, 392)]
    for i in range(len(route_pts) - 1):
        x1, y1 = route_pts[i]
        x2, y2 = route_pts[i + 1]
        for s in (0.0, 0.52):
            sx = x1 + (x2 - x1) * s
            sy = y1 + (y2 - y1) * s
            ex = x1 + (x2 - x1) * min(0.88, s + 0.34)
            ey = y1 + (y2 - y1) * min(0.88, s + 0.34)
            d.line([(sx, sy), (ex, ey)], fill=BRICK, width=20)
    # Start ring (Hiên Nam)
    d.ellipse((190, 580, 250, 640), fill=BG_ENAMEL, outline=BRASS, width=12)
    # Destination red map pin
    px, py = 720, 386
    d.polygon([(px, py + 24), (px - 72, py - 102), (px + 72, py - 102)], fill=BRICK)
    d.ellipse((px - 76, py - 196, px + 76, py - 44), fill=BRICK, outline=BRICK_DARK, width=10)
    d.ellipse((px - 32, py - 152, px + 32, py - 88), fill=CREAM)


def _draw_jerrycan_base(d: ImageDraw.ImageDraw, filled: bool) -> None:
    body_col = BRICK if filled else rgba("#3A2522", 230)
    hi_col = BRICK_BRIGHT if filled else rgba("#6A4038", 230)
    sh_col = BRICK_DARK if filled else rgba("#221412", 240)
    # Top integrated handle cutout
    d.rounded_rectangle((222, 168, 768, 882), radius=74, fill=body_col, outline=hi_col if not filled else BRICK_DARK, width=16)
    # Main side depth bevel
    if filled:
        d.rounded_rectangle((242, 200, 336, 862), radius=40, fill=hi_col)
        d.rounded_rectangle((660, 200, 750, 862), radius=40, fill=sh_col)
    # Recessed handle hole
    d.rounded_rectangle((298, 224, 578, 330), radius=34, fill=(0, 0, 0, 0), outline=hi_col if not filled else BRICK_DARK, width=12)
    # Pour spout collar & amber cap
    d.polygon([(632, 178), (748, 128), (796, 232), (696, 272)], fill=AMBER_DARK)
    d.polygon([(668, 134), (772, 88), (826, 202), (722, 248)], fill=AMBER)
    # Classic embossed X-rib stamp
    x_col = BRICK_DARK if filled else rgba("#8A4E44", 190)
    d.line([(336, 444), (656, 764)], fill=x_col, width=32)
    d.line([(656, 444), (336, 764)], fill=x_col, width=32)
    d.rounded_rectangle((306, 412, 686, 796), radius=38, outline=x_col, width=22)

    if filled:
        # Glowing amber full fuel level gauge window + droplet
        d.rounded_rectangle((702, 420, 742, 780), radius=14, fill=BG_DARK)
        d.rounded_rectangle((708, 434, 736, 772), radius=10, fill=AMBER)
        # Fuel droplet badge
        d.ellipse((426, 520, 566, 682), fill=BG_ENAMEL, outline=BRASS, width=12)
        d.polygon([(496, 540), (542, 610), (450, 610)], fill=AMBER)
        d.ellipse((450, 586, 542, 660), fill=AMBER)
        d.arc((468, 598, 524, 646), start=125, end=215, fill=CREAM, width=10)
    else:
        # Dashed empty level near bottom + hollow amber droplet outline
        for dx in range(256, 728, 62):
            d.line([(dx, 778), (dx + 38, 778)], fill=AMBER, width=16)
        d.ellipse((426, 520, 566, 682), fill=BG_DARK, outline=CREAM_SOFT, width=10)
        d.line([(496, 544), (536, 614)], fill=rgba("#F59E0B", 185), width=12)
        d.line([(496, 544), (456, 614)], fill=rgba("#F59E0B", 185), width=12)
        d.arc((456, 586, 536, 658), start=0, end=180, fill=rgba("#F59E0B", 185), width=12)


def draw_item_can_xang_rong(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    _draw_jerrycan_base(d, filled=False)


def draw_item_can_xang_day(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    _draw_jerrycan_base(d, filled=True)


def draw_item_chia_khoa_kho_b1(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Brass padlock key with ceramic-green enamel tag marked "B1"
    # Brass key angled slightly top-left
    tmp_k = Image.new("RGBA", img.size, (0, 0, 0, 0))
    kd = ImageDraw.Draw(tmp_k)
    # Ornate round brass bow
    kd.ellipse((150, 390, 390, 630), fill=BRASS, outline=BRASS_DARK, width=14)
    kd.ellipse((212, 452, 328, 568), fill=(0, 0, 0, 0), outline=BRASS_DARK, width=10)
    # Brass shaft & teeth
    kd.rounded_rectangle((366, 480, 818, 540), radius=20, fill=BRASS)
    kd.line([(380, 496), (806, 496)], fill=BRASS_LIGHT, width=10)
    kd.rectangle((632, 532, 682, 622), fill=BRASS)
    kd.rectangle((724, 532, 774, 608), fill=BRASS)
    kd.rectangle((682, 532, 724, 578), fill=BRASS_DARK)
    rot_k = tmp_k.rotate(38, resample=Image.Resampling.BICUBIC, center=(468, 510))
    img.alpha_composite(rot_k)

    # Ring link
    d.ellipse((248, 340, 396, 488), outline=STEEL_LIGHT, width=22)

    # Ceramic green tag "B1"
    tmp_t = Image.new("RGBA", img.size, (0, 0, 0, 0))
    td = ImageDraw.Draw(tmp_t)
    td.rounded_rectangle((468, 520, 858, 760), radius=46, fill=CERAMIC, outline=BRASS, width=20)
    td.rounded_rectangle((496, 548, 830, 732), radius=28, outline=BG_ENAMEL, width=8)
    td.ellipse((492, 616, 542, 666), fill=(0, 0, 0, 0), outline=BG_ENAMEL, width=10)
    f = load_font("BarlowCondensed-ExtraBold.ttf", 160)
    td.text((692, 640), "B1", font=f, fill=BG_ENAMEL, anchor="mm")
    rot_t = tmp_t.rotate(14, resample=Image.Resampling.BICUBIC, center=(600, 640))
    img.alpha_composite(rot_t)


def draw_item_ong_hut_xang(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Coiled translucent amber rubber siphon hose with dark hand squeeze bulb
    # Back coil loop
    d.ellipse((196, 204, 780, 740), outline=AMBER_DARK, width=68)
    d.ellipse((196, 204, 780, 740), outline=AMBER, width=44)
    d.ellipse((196, 204, 780, 740), outline=rgba("#FCD34D", 190), width=14)
    # Inner coil loop
    d.ellipse((276, 280, 700, 664), outline=AMBER_DARK, width=60)
    d.ellipse((276, 280, 700, 664), outline=rgba("#F59E0B", 220), width=36)
    d.ellipse((276, 280, 700, 664), outline=rgba("#FEF08A", 170), width=10)
    # Bottom loose tail extending right-down
    d.line([(662, 650), (835, 765), (890, 825)], fill=AMBER_DARK, width=54, joint="curve")
    d.line([(662, 650), (835, 765), (890, 825)], fill=AMBER, width=34, joint="curve")
    d.ellipse((866, 800, 916, 850), fill=BG_DARK, outline=STEEL, width=10)
    # Hand squeeze bulb (brick-red rubber + brass check valves) prominently at front-bottom
    tmp_b = Image.new("RGBA", img.size, (0, 0, 0, 0))
    bd = ImageDraw.Draw(tmp_b)
    bd.rounded_rectangle((318, 636, 400, 738), radius=14, fill=BRASS)
    bd.rounded_rectangle((616, 636, 698, 738), radius=14, fill=BRASS)
    bd.ellipse((372, 594, 646, 782), fill=BRICK)
    bd.arc((398, 616, 620, 756), start=200, end=330, fill=BRICK_BRIGHT, width=22)
    # Ribbed squeeze rings
    for rx in (456, 508, 560):
        bd.line([(rx, 612), (rx, 764)], fill=BRICK_DARK, width=10)
    rot_b = tmp_b.rotate(-12, resample=Image.Resampling.BICUBIC, center=(508, 688))
    img.alpha_composite(rot_b)
    # Intake dip nozzle upper-left
    d.line([(212, 396), (138, 224)], fill=AMBER, width=38)
    d.rounded_rectangle((100, 146, 174, 244), radius=16, fill=STEEL, outline=STEEL_DARK, width=8)


def draw_item_pin_du_phong(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Pair of AA batteries: brass-gold copper top, matte enamel body, cream bolt & plus glyph
    def draw_aa(ox: float, oy: float, tilt: float) -> Image.Image:
        t = Image.new("RGBA", img.size, (0, 0, 0, 0))
        td = ImageDraw.Draw(t)
        # Positive nub
        td.rounded_rectangle((ox + 82, oy - 38, ox + 178, oy + 20), radius=14, fill=STEEL_LIGHT)
        # Copper-brass top third
        td.rounded_rectangle((ox, oy, ox + 260, oy + 620), radius=34, fill=BG_ENAMEL)
        td.rounded_rectangle((ox, oy, ox + 260, oy + 225), radius=34, fill=BRASS)
        td.rectangle((ox, oy + 190, ox + 260, oy + 228), fill=BRASS)
        # Specular stripe
        td.rounded_rectangle((ox + 28, oy + 22, ox + 66, oy + 598), radius=14, fill=rgba("#FFFFFF", 65))
        # Subtle brass bottom cap
        td.rounded_rectangle((ox, oy + 574, ox + 260, oy + 620), radius=18, fill=STEEL)
        # Bold "+" on brass top
        cx = ox + 130
        td.rounded_rectangle((cx - 14, oy + 66, cx + 14, oy + 162), radius=6, fill=BG_ENAMEL)
        td.rounded_rectangle((cx - 48, oy + 100, cx + 48, oy + 128), radius=6, fill=BG_ENAMEL)
        # Cream lightning bolt on dark body
        bolt = [
            (cx + 22, oy + 286), (cx - 56, oy + 422), (cx + 2, oy + 422),
            (cx - 24, oy + 538), (cx + 62, oy + 388), (cx + 4, oy + 388),
        ]
        td.polygon(bolt, fill=CREAM)
        return t.rotate(tilt, resample=Image.Resampling.BICUBIC, center=(ox + 130, oy + 310))

    img.alpha_composite(draw_aa(476, 200, 12))
    img.alpha_composite(draw_aa(228, 224, -10))


# ---------------------------------------------------------------------------
# C. 18 HUD / MENU / UTILITY GLYPHS (256x256 RGBA, rendered at 1024x1024)
# ---------------------------------------------------------------------------

def draw_hud_hp(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Bold enamel heart with clean pulse-line cutout
    d.ellipse((150, 210, 540, 600), fill=CREAM)
    d.ellipse((484, 210, 874, 600), fill=CREAM)
    d.polygon([(182, 488), (512, 858), (842, 488), (512, 330)], fill=CREAM)
    # Subtle brick-red ECG pulse line inside
    pulse = [(240, 520), (390, 520), (446, 392), (514, 646), (578, 466), (626, 520), (784, 520)]
    d.line(pulse, fill=BRICK, width=38, joint="curve")


def draw_hud_stamina(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Crisp dynamic lightning bolt glyph
    bolt = [
        (598, 124), (254, 558), (484, 558),
        (414, 900), (776, 444), (534, 444),
    ]
    d.polygon(bolt, fill=CREAM)
    d.polygon([(598, 124), (496, 444), (534, 444)], fill=BRASS)


def draw_hud_flashlight(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    tmp = Image.new("RGBA", img.size, (0, 0, 0, 0))
    td = ImageDraw.Draw(tmp)
    # Body + flared head
    td.rounded_rectangle((128, 434, 486, 590), radius=34, fill=CREAM)
    td.rounded_rectangle((280, 404, 356, 444), radius=12, fill=BRASS)
    td.polygon([(476, 434), (624, 344), (624, 680), (476, 590)], fill=CREAM)
    # Lens slit gap
    td.rectangle((476, 434, 502, 590), fill=(0, 0, 0, 0))
    # 3 crisp rays
    td.line([(690, 424), (892, 314)], fill=BRASS, width=42)
    td.line([(698, 512), (918, 512)], fill=CREAM, width=42)
    td.line([(690, 600), (892, 710)], fill=BRASS, width=42)
    img.alpha_composite(tmp.rotate(32, resample=Image.Resampling.BICUBIC, center=(512, 512)))


def draw_hud_stealth_hidden(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Closed calm drooping eye with unmistakable downward eyelashes (stealth crouched/hidden)
    # Upper curved closed lid
    draw_thick_arc(d, (132, 228, 892, 650), 18, 162, CREAM, 58)
    # Soft brow/shadow arc above lid
    draw_thick_arc(d, (196, 178, 828, 520), 205, 335, rgba("#78958A", 220), 28)
    # 5 crisp downward eyelashes along the closed curve
    for ang, ln in ((38, 128), (64, 150), (90, 165), (116, 150), (142, 128)):
        rad = math.radians(ang)
        cx_e, cy_e, rx, ry = 512, 439, 355, 195
        x1 = cx_e + math.cos(rad) * rx
        y1 = cy_e + math.sin(rad) * ry
        # Radiate slightly outward downward
        dx = math.cos(rad) * 0.45
        dy = math.sin(rad) * 0.95 + 0.15
        dlen = math.hypot(dx, dy)
        x2 = x1 + (dx / dlen) * ln
        y2 = y1 + (dy / dlen) * ln
        d.line([(x1, y1), (x2, y2)], fill=CREAM, width=40)
        cr = 20
        d.ellipse((x2 - cr, y2 - cr, x2 + cr, y2 + cr), fill=CREAM)


def draw_hud_stealth_detected(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Wide alert eye with sharp diamond brick-red pupil
    # Upper + lower eyelid curves
    draw_thick_arc(d, (112, 232, 912, 820), 205, 335, CREAM, 54)
    draw_thick_arc(d, (112, 204, 912, 792), 25, 155, CREAM, 54)
    # Iris ring
    d.ellipse((362, 362, 662, 662), fill=BRICK)
    d.ellipse((392, 392, 632, 632), outline=CREAM, width=18)
    # Sharp vertical diamond pupil
    d.polygon([(512, 404), (564, 512), (512, 620), (460, 512)], fill=BG_DARK)
    # Alert glint spark
    d.ellipse((544, 412, 594, 462), fill=CREAM)


def draw_hud_noise(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Concentric sound-wave emitter glyph
    d.ellipse((450, 450, 574, 574), fill=CREAM)
    for r, col in ((190, CREAM), (305, BRASS), (410, CREAM_SOFT)):
        draw_thick_arc(d, (512 - r, 512 - r, 512 + r, 512 + r), -48, 48, col, 40)
        draw_thick_arc(d, (512 - r, 512 - r, 512 + r, 512 + r), 132, 228, col, 40)


def draw_hud_ping(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Tactical diamond waypoint pin with inner dot & bottom stem
    outer = [(512, 134), (828, 450), (512, 766), (196, 450)]
    d.polygon(outer, fill=CREAM)
    inner = [(512, 228), (734, 450), (512, 672), (290, 450)]
    d.polygon(inner, fill=BG_ENAMEL)
    d.polygon([(512, 366), (596, 450), (512, 534), (428, 450)], fill=BRASS)
    d.polygon([(466, 738), (558, 738), (512, 902)], fill=CREAM)


def draw_hud_revive(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Helping cross circle + cupped hand silhouette below
    d.ellipse((282, 146, 742, 606), outline=CREAM, width=44)
    d.rounded_rectangle((468, 240, 556, 512), radius=18, fill=EXIT_EMERALD)
    d.rounded_rectangle((376, 332, 648, 420), radius=18, fill=EXIT_EMERALD)
    # Supporting cupped hands left & right
    left_hand = [(142, 610), (264, 578), (470, 742), (470, 862), (236, 770)]
    right_hand = [(882, 610), (760, 578), (554, 742), (554, 862), (788, 770)]
    d.polygon(left_hand, fill=CREAM)
    d.polygon(right_hand, fill=CREAM)


def draw_hud_coop(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Two stylized silhouettes: tall Thiên (1.77 m) & shorter Mỹ (1.53 m)
    # Mỹ (right, ~0.865 scale)
    d.ellipse((556, 316, 760, 520), fill=CERAMIC_LIGHT)
    d.rounded_rectangle((488, 548, 844, 876), radius=146, fill=CERAMIC_LIGHT)
    # Thiên (left, taller foreground)
    d.ellipse((238, 178, 474, 414), fill=CREAM)
    d.rounded_rectangle((146, 444, 566, 876), radius=166, fill=CREAM)
    # Subtle cut separator between figures
    d.arc((134, 432, 578, 888), start=270, end=360, fill=BG_DARK, width=26)


def draw_hud_solo(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Single stylized player bust
    d.ellipse((362, 162, 662, 462), fill=CREAM)
    d.rounded_rectangle((224, 504, 800, 878), radius=196, fill=CREAM)
    d.line([(446, 520), (512, 612), (578, 520)], fill=BG_ENAMEL, width=28)


def draw_hud_settings(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Clean 8-tooth industrial gear glyph
    cx, cy = 512, 512
    for i in range(8):
        ang = i * 45
        tooth = rotate_pts([(442, 118), (582, 118), (602, 240), (422, 240)], cx, cy, ang)
        d.polygon(tooth, fill=CREAM)
    d.ellipse((212, 212, 812, 812), fill=CREAM)
    d.ellipse((364, 364, 660, 660), fill=(0, 0, 0, 0))
    d.ellipse((356, 356, 668, 668), outline=BRASS, width=24)


def draw_hud_journal(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Spiral field notebook with lines
    d.rounded_rectangle((222, 152, 822, 876), radius=46, fill=CREAM)
    d.rounded_rectangle((222, 152, 314, 876), radius=24, fill=CERAMIC)
    # Spiral binding rings
    for y in (248, 380, 512, 644, 776):
        d.rounded_rectangle((156, y - 22, 286, y + 22), radius=22, fill=BRASS)
    # Entry text lines
    d.rounded_rectangle((378, 286, 738, 336), radius=14, fill=BG_ENAMEL)
    for y, ex in ((428, 742), (528, 688), (628, 742), (728, 624)):
        d.rounded_rectangle((378, y, ex, y + 36), radius=12, fill=rgba("#647870"))


def draw_hud_map(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Tri-fold map icon with location dot
    p1 = [(126, 266), (376, 178), (376, 776), (126, 864)]
    p2 = [(376, 178), (648, 266), (648, 864), (376, 776)]
    p3 = [(648, 266), (898, 178), (898, 776), (648, 864)]
    d.polygon(p1, fill=CREAM)
    d.polygon(p2, fill=CREAM_SOFT)
    d.polygon(p3, fill=CREAM)
    d.line([(376, 178), (376, 776)], fill=BG_ENAMEL, width=24)
    d.line([(648, 266), (648, 864)], fill=BG_ENAMEL, width=24)
    # Location dot & pin
    d.ellipse((446, 444, 578, 576), fill=BRICK)
    d.ellipse((486, 484, 538, 536), fill=CREAM)


def draw_hud_audio(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Speaker cone + 2 crisp wave arcs
    d.rounded_rectangle((138, 376, 304, 648), radius=26, fill=CREAM)
    d.polygon([(272, 376), (512, 188), (512, 836), (272, 648)], fill=CREAM)
    draw_thick_arc(d, (466, 324, 704, 700), -52, 52, BRASS, 50)
    draw_thick_arc(d, (496, 188, 882, 836), -54, 54, CREAM, 50)


def draw_hud_arrow_right(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Clean bold vector right arrow (replaces missing U+2192 glyph in OFL fonts!)
    shaft_tip = [
        (140, 448), (576, 448), (576, 264),
        (896, 512), (576, 760), (576, 576), (140, 576),
    ]
    d.polygon(shaft_tip, fill=CREAM)


def draw_hud_lock(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Brass-trimmed padlock glyph
    draw_thick_arc(d, (318, 154, 706, 560), 180, 360, CREAM, 74)
    d.rounded_rectangle((226, 424, 798, 868), radius=64, fill=CREAM)
    d.rounded_rectangle((226, 424, 798, 494), radius=28, fill=BRASS)
    d.ellipse((456, 558, 568, 670), fill=BG_ENAMEL)
    d.polygon([(478, 648), (546, 648), (566, 774), (458, 774)], fill=BG_ENAMEL)


def draw_hud_exit(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Emerald PCCC-inspired exit doorway + running arrow
    d.rounded_rectangle((140, 140, 884, 884), radius=64, fill=EXIT_EMERALD)
    # Door frame opening
    d.rounded_rectangle((236, 232, 608, 884), radius=18, fill=BG_ENAMEL)
    # Slightly ajar door panel
    d.polygon([(236, 232), (470, 276), (470, 838), (236, 884)], fill=CREAM)
    d.ellipse((414, 536, 446, 568), fill=BG_ENAMEL)
    # Crisp right exit arrow breaking out
    arrow = [(488, 492), (690, 492), (690, 396), (848, 540), (690, 684), (690, 588), (488, 588)]
    d.polygon(arrow, fill=CREAM)


def draw_hud_key_e(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Enamel brass-bordered [E] interaction keycap
    d.rounded_rectangle((144, 156, 880, 892), radius=128, fill=BRASS_DARK)
    d.rounded_rectangle((144, 128, 880, 840), radius=128, fill=BG_ENAMEL, outline=BRASS, width=42)
    f = load_font("BarlowCondensed-ExtraBold.ttf", 480)
    d.text((512, 474), "E", font=f, fill=CREAM, anchor="mm")


# ---------------------------------------------------------------------------
# D. RETICLE & HOLD RING (256x256 RGBA, rendered at 1024x1024)
# ---------------------------------------------------------------------------

def draw_reticle_crosshair(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Minimalist crisp dot + 4 tiny hairline ticks with dark outer halo
    # Dark outer halo first
    d.ellipse((480, 480, 544, 544), fill=rgba("#0A1210", 210))
    ticks = [
        ((512, 290), (512, 408)),
        ((512, 616), (512, 734)),
        ((290, 512), (408, 512)),
        ((616, 512), (734, 512)),
    ]
    for p1, p2 in ticks:
        d.line([p1, p2], fill=rgba("#0A1210", 205), width=32)
    # Crisp warm cream core
    d.ellipse((492, 492, 532, 532), fill=CREAM)
    for p1, p2 in ticks:
        d.line([p1, p2], fill=CREAM, width=14)


def draw_ring_hold_progress(img: Image.Image, d: ImageDraw.ImageDraw) -> None:
    # Pure white radial progress ring for Unity Image.Type.Filled Radial360 (tinted #CAAA70)
    # Outer diameter ~210px at 256 -> ~840px at 1024; stroke ~18px at 256 -> ~72px at 1024
    pad = (1024 - 840) // 2
    d.ellipse((pad, pad, 1024 - pad, 1024 - pad), outline=(255, 255, 255, 255), width=72)


# ---------------------------------------------------------------------------
# E. STYLIZED PORTRAITS (512x512 RGBA, rendered at 1024x1024)
# ---------------------------------------------------------------------------

def _draw_enamel_portrait_frame(
    canvas: Image.Image,
    accent: Tuple[int, int, int, int],
    key_glow: Tuple[int, int, int, int],
) -> Image.Image:
    w, h = canvas.size
    bg = make_linear_gradient((w, h), rgba("#1E3630"), rgba("#0B1613"), angle_deg=135)
    # Warm key glow off top-left + subtle enamel accent rim bottom-right
    glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow, "RGBA")
    gd.ellipse((-180, -140, 740, 740), fill=(key_glow[0], key_glow[1], key_glow[2], 82))
    gd.ellipse((460, 320, 1200, 1080), fill=(accent[0], accent[1], accent[2], 58))
    glow = glow.filter(ImageFilter.GaussianBlur(105))
    bg.alpha_composite(glow)

    # Very subtle soft atmospheric rain bokeh lines (properly alpha-composited!)
    tex = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    td = ImageDraw.Draw(tex, "RGBA")
    rng = random.Random(2030)
    for _ in range(28):
        rx = rng.randint(40, w - 40)
        ry = rng.randint(-60, h - 180)
        rl = rng.randint(90, 260)
        td.line([(rx, ry), (rx + 18, ry + rl)], fill=(241, 230, 208, rng.randint(10, 24)), width=2)
    tex = tex.filter(ImageFilter.GaussianBlur(1.4))
    bg.alpha_composite(tex)
    return bg


def _finalize_portrait_card(composed: Image.Image, size: int = 512) -> Image.Image:
    w, h = composed.size
    mask = Image.new("L", (w, h), 0)
    md = ImageDraw.Draw(mask)
    md.rounded_rectangle((20, 20, w - 20, h - 20), radius=68, fill=255)

    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    out.paste(composed, (0, 0), mask)

    border = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    od = ImageDraw.Draw(border, "RGBA")
    od.rounded_rectangle((24, 24, w - 24, h - 24), radius=64, outline=BRASS, width=16)
    od.rounded_rectangle((46, 46, w - 46, h - 46), radius=46, outline=(241, 230, 208, 72), width=4)
    out.alpha_composite(border)
    return downsample_rgba(out, (size, size))


def _soft_shade_on_mask(
    target: Image.Image,
    mask_poly: Sequence[Tuple[float, float]],
    draw_fn: Callable[[ImageDraw.ImageDraw], None],
    blur: float = 34.0,
) -> None:
    """Paint soft blurred shading strictly clipped to mask_poly onto target RGBA layer."""
    m = Image.new("L", target.size, 0)
    ImageDraw.Draw(m).polygon(list(mask_poly), fill=255)
    sh = Image.new("RGBA", target.size, (0, 0, 0, 0))
    draw_fn(ImageDraw.Draw(sh, "RGBA"))
    if blur > 0:
        sh = sh.filter(ImageFilter.GaussianBlur(blur))
    clipped = Image.new("RGBA", target.size, (0, 0, 0, 0))
    clipped.paste(sh, (0, 0), m)
    target.alpha_composite(clipped)


def generate_portrait_thien() -> None:
    """
    Thiên (22yo Vietnamese IT engineer, 1.77m) matching Thien-v3-SoftMotion.glb:
    swept espresso hair #282225, graphite rectangular glasses #2C2B2E,
    warm golden-tan skin #C4875D, slate-navy crewneck tee #46485D.
    """
    w = h = 1024
    bg = _draw_enamel_portrait_frame(
        Image.new("RGBA", (w, h), (0, 0, 0, 0)),
        accent=CERAMIC,
        key_glow=BRASS,
    )
    fg = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(fg, "RGBA")

    skin = rgba("#C4875D")
    skin_hi = rgba("#E2A476")
    skin_mid = rgba("#B5774F")
    skin_sh = rgba("#885234")
    hair_dark = rgba("#1C171A")
    hair_mid = rgba("#2A2326")
    hair_hi = rgba("#4E4446")
    glasses = rgba("#2C2B2E")
    shirt = rgba("#46485D")
    shirt_hi = rgba("#626682")
    shirt_sh = rgba("#2B2C3B")

    # Back hair volume
    d.ellipse((288, 170, 738, 548), fill=hair_dark)

    # Shoulders & slate-navy crewneck T-shirt
    torso = [(72, 1024), (106, 822), (218, 728), (392, 684), (632, 684), (806, 728), (918, 822), (952, 1024)]
    d.polygon(torso, fill=shirt)
    _soft_shade_on_mask(
        fg,
        torso,
        lambda sd: (
            sd.ellipse((20, 620, 560, 1140), fill=(shirt_hi[0], shirt_hi[1], shirt_hi[2], 185)),
            sd.ellipse((540, 640, 1060, 1160), fill=(shirt_sh[0], shirt_sh[1], shirt_sh[2], 210)),
            sd.line([(230, 770), (320, 990)], fill=(30, 32, 44, 150), width=26),
            sd.line([(790, 775), (710, 995)], fill=(20, 21, 30, 165), width=28),
        ),
        blur=38,
    )
    d = ImageDraw.Draw(fg, "RGBA")
    # Ribbed crewneck collar
    d.pieslice((338, 636, 686, 804), start=0, end=180, fill=skin_mid)
    d.arc((324, 632, 700, 816), start=8, end=172, fill=rgba("#343648"), width=38)
    d.arc((332, 640, 692, 808), start=12, end=168, fill=rgba("#52556E", 160), width=10)

    # Neck + soft cast shadow from jaw
    neck = [(422, 600), (602, 600), (622, 724), (512, 772), (402, 724)]
    d.polygon(neck, fill=skin_mid)
    _soft_shade_on_mask(
        fg,
        neck,
        lambda sd: sd.ellipse((392, 560, 632, 694), fill=(116, 68, 42, 220)),
        blur=20,
    )
    d = ImageDraw.Draw(fg, "RGBA")

    # Ears
    d.ellipse((288, 412, 356, 540), fill=skin)
    d.ellipse((306, 436, 344, 514), fill=skin_sh)
    d.ellipse((668, 412, 736, 540), fill=skin_mid)
    d.ellipse((680, 436, 718, 514), fill=skin_sh)

    # Head base (smooth natural young male jawline)
    head = [
        (328, 360), (344, 272), (416, 226), (512, 214), (608, 226), (680, 272), (696, 360),
        (692, 476), (674, 562), (636, 622), (566, 672), (512, 684), (458, 672),
        (388, 622), (350, 562), (332, 476),
    ]
    d.polygon(head, fill=skin)
    # Soft directional modeling (warm left key light, gentle cool-brown right cheek shadow — NO hard split!)
    _soft_shade_on_mask(
        fg,
        head,
        lambda sd: (
            sd.ellipse((250, 210, 570, 650), fill=(skin_hi[0], skin_hi[1], skin_hi[2], 150)),
            sd.ellipse((520, 230, 790, 710), fill=(skin_sh[0], skin_sh[1], skin_sh[2], 155)),
            sd.ellipse((356, 492, 464, 566), fill=(238, 168, 128, 72)),
            sd.ellipse((568, 548, 712, 690), fill=(116, 68, 42, 130)),
            # Brow socket subtle recess
            sd.ellipse((358, 396, 486, 462), fill=(138, 84, 54, 85)),
            sd.ellipse((538, 396, 666, 462), fill=(120, 72, 44, 100)),
        ),
        blur=34,
    )
    d = ImageDraw.Draw(fg, "RGBA")

    # Nose (subtle painterly bridge, tip highlight & soft nostrils)
    ns = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    nsd = ImageDraw.Draw(ns, "RGBA")
    nsd.polygon([(508, 412), (496, 514), (484, 536), (512, 544)], fill=(238, 184, 144, 135))
    nsd.polygon([(516, 412), (534, 514), (542, 536), (512, 544)], fill=(128, 76, 48, 135))
    nsd.ellipse((492, 514, 532, 542), fill=(238, 182, 140, 120))
    fg.alpha_composite(ns.filter(ImageFilter.GaussianBlur(7)))
    d = ImageDraw.Draw(fg, "RGBA")
    d.ellipse((480, 536, 502, 549), fill=rgba("#6E3E26", 220))
    d.ellipse((522, 536, 544, 549), fill=rgba("#6E3E26", 220))

    # Eyebrows (focused alert expression)
    d.polygon([(368, 404), (456, 386), (476, 408), (376, 422)], fill=hair_dark)
    d.polygon([(656, 404), (568, 386), (548, 408), (648, 422)], fill=hair_dark)

    # Eyes
    for cx, look in ((426, -2), (598, -2)):
        d.ellipse((cx - 38, 434, cx + 38, 476), fill=rgba("#EDE4D8"))
        d.ellipse((cx - 21 + look, 436, cx + 21 + look, 476), fill=rgba("#2A2120"))
        d.ellipse((cx - 10 + look, 446, cx + 10 + look, 466), fill=rgba("#120E0E"))
        d.ellipse((cx + 4 + look, 441, cx + 14 + look, 451), fill=rgba("#FFFFFF"))
        d.arc((cx - 42, 428, cx + 42, 478), start=192, end=348, fill=hair_dark, width=10)

    # Signature thin rectangular graphite glasses (#2C2B2E) — properly alpha-composited lenses!
    lens_layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ld = ImageDraw.Draw(lens_layer, "RGBA")
    ld.rounded_rectangle((352, 412, 492, 498), radius=14, fill=(192, 232, 240, 34))
    ld.rounded_rectangle((532, 412, 672, 498), radius=14, fill=(192, 232, 240, 34))
    ld.polygon([(366, 422), (402, 422), (376, 488), (358, 488)], fill=(235, 249, 252, 74))
    ld.polygon([(548, 422), (584, 422), (558, 488), (540, 488)], fill=(235, 249, 252, 62))
    fg.alpha_composite(lens_layer)

    d = ImageDraw.Draw(fg, "RGBA")
    d.rounded_rectangle((350, 410, 494, 500), radius=14, outline=glasses, width=16)
    d.rounded_rectangle((530, 410, 674, 500), radius=14, outline=glasses, width=16)
    d.line([(492, 446), (532, 446)], fill=glasses, width=14)
    d.line([(322, 434), (352, 440)], fill=glasses, width=14)
    d.line([(672, 440), (702, 434)], fill=glasses, width=14)

    # Mouth (determined calm expression)
    d.polygon([(466, 594), (558, 594), (542, 614), (482, 614)], fill=rgba("#9B5E4A"))
    d.line([(460, 596), (512, 593), (564, 596)], fill=rgba("#6B3B2B"), width=7)
    d.line([(492, 622), (532, 622)], fill=(136, 82, 52, 130), width=6)

    # Swept espresso hair crown (smooth curved volume matching GLB swept fringe)
    crown = [
        (306, 434), (290, 344), (308, 258), (362, 192), (458, 148), (576, 144),
        (672, 188), (728, 272), (736, 366), (710, 438), (686, 412), (680, 326),
        (626, 286), (532, 278), (446, 314), (382, 304), (344, 346), (332, 412),
    ]
    d.polygon(crown, fill=hair_mid)
    # Soft directional fringe waves & warm sheen (NO blocky rectangles!)
    _soft_shade_on_mask(
        fg,
        crown,
        lambda sd: (
            sd.ellipse((328, 140, 620, 290), fill=(96, 84, 86, 165)),
            sd.ellipse((360, 152, 540, 240), fill=(202, 170, 112, 72)),
            sd.ellipse((520, 200, 740, 380), fill=(20, 16, 18, 170)),
        ),
        blur=22,
    )
    d = ImageDraw.Draw(fg, "RGBA")
    # Crisp swept hair fringe locks
    d.polygon([(416, 248), (538, 250), (476, 336), (414, 348)], fill=hair_dark)
    d.polygon([(508, 242), (636, 260), (596, 326), (518, 302)], fill=hair_dark)
    d.polygon([(332, 268), (434, 214), (442, 290), (350, 326)], fill=hair_hi)

    # Subtle warm rim highlight on left jaw & shoulder
    rim = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    rd = ImageDraw.Draw(rim, "RGBA")
    rd.line([(334, 376), (336, 480), (362, 578), (402, 636)], fill=(241, 215, 176, 145), width=10)
    rd.line([(116, 822), (222, 730), (344, 692)], fill=(202, 170, 112, 155), width=12)
    fg.alpha_composite(rim.filter(ImageFilter.GaussianBlur(2.5)))

    bg.alpha_composite(fg)
    vign = make_linear_gradient((w, h), (10, 20, 17, 0), (10, 20, 17, 130), angle_deg=90)
    bg.alpha_composite(vign)
    save_png(_finalize_portrait_card(bg, 512), "portrait_thien.png")


def generate_portrait_my() -> None:
    """
    Mỹ (22yo Vietnamese woman, 1.53m, e-commerce):
    neat black shoulder-length bob hair, warm tan skin #C9926A,
    ceramic-teal #78958A casual top, no glasses, calm alert expression.
    """
    w = h = 1024
    bg = _draw_enamel_portrait_frame(
        Image.new("RGBA", (w, h), (0, 0, 0, 0)),
        accent=BRICK,
        key_glow=CREAM,
    )
    fg = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(fg, "RGBA")

    skin = rgba("#C9926A")
    skin_hi = rgba("#E9B790")
    skin_mid = rgba("#B77F58")
    skin_sh = rgba("#8B5A3B")
    hair_dark = rgba("#181518")
    hair_mid = rgba("#242025")
    hair_hi = rgba("#544C54")
    top_main = CERAMIC
    top_hi = CERAMIC_LIGHT
    top_sh = CERAMIC_DARK

    # Smooth rounded back bob hair silhouette
    back_hair = [
        (252, 468), (266, 336), (314, 232), (408, 166), (512, 148),
        (616, 166), (710, 232), (758, 336), (772, 468),
        (786, 616), (748, 694), (664, 722), (360, 722), (276, 694), (238, 616),
    ]
    d.polygon(back_hair, fill=hair_dark)

    # Shoulders & ceramic-teal casual crewneck top (distinct from Thiên's slate-navy)
    torso = [(118, 1024), (150, 840), (254, 742), (402, 696), (622, 696), (770, 742), (874, 840), (906, 1024)]
    d.polygon(torso, fill=top_main)
    _soft_shade_on_mask(
        fg,
        torso,
        lambda sd: (
            sd.ellipse((60, 620, 560, 1140), fill=(top_hi[0], top_hi[1], top_hi[2], 185)),
            sd.ellipse((530, 640, 1020, 1140), fill=(top_sh[0], top_sh[1], top_sh[2], 200)),
        ),
        blur=38,
    )
    d = ImageDraw.Draw(fg, "RGBA")
    # Clean neckline opening + cream trim + continuous brass necklace
    d.pieslice((374, 642, 650, 808), start=0, end=180, fill=skin_mid)
    d.arc((362, 636, 662, 818), start=8, end=172, fill=CREAM_SOFT, width=22)
    # Necklace
    d.arc((412, 644, 612, 822), start=22, end=158, fill=BRASS, width=7)
    d.ellipse((496, 806, 528, 838), fill=BRASS_LIGHT, outline=BRASS_DARK, width=3)

    # Neck
    neck = [(436, 600), (588, 600), (602, 728), (512, 782), (422, 728)]
    d.polygon(neck, fill=skin_mid)
    _soft_shade_on_mask(
        fg,
        neck,
        lambda sd: sd.ellipse((410, 562, 614, 690), fill=(116, 70, 44, 210)),
        blur=20,
    )
    d = ImageDraw.Draw(fg, "RGBA")

    # Head base (soft oval-heart Vietnamese female face)
    head = [
        (338, 382), (356, 290), (424, 240), (512, 228), (600, 240), (668, 290), (686, 382),
        (676, 488), (654, 562), (618, 618), (558, 662), (512, 676), (466, 662),
        (406, 618), (370, 562), (348, 488),
    ]
    d.polygon(head, fill=skin)
    # Smooth directional modeling + natural soft warm cheek blush (NO harsh circles!)
    _soft_shade_on_mask(
        fg,
        head,
        lambda sd: (
            sd.ellipse((268, 222, 566, 648), fill=(skin_hi[0], skin_hi[1], skin_hi[2], 155)),
            sd.ellipse((528, 242, 784, 700), fill=(skin_sh[0], skin_sh[1], skin_sh[2], 140)),
            sd.ellipse((356, 492, 464, 568), fill=(224, 126, 108, 102)),
            sd.ellipse((560, 492, 668, 568), fill=(214, 118, 100, 88)),
        ),
        blur=34,
    )
    d = ImageDraw.Draw(fg, "RGBA")

    # Nose (delicate soft bridge & highlight)
    ns = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    nsd = ImageDraw.Draw(ns, "RGBA")
    nsd.polygon([(509, 420), (498, 514), (488, 534), (512, 542)], fill=(246, 200, 166, 130))
    nsd.polygon([(515, 420), (530, 514), (536, 534), (512, 542)], fill=(128, 78, 52, 115))
    nsd.ellipse((494, 514, 530, 538), fill=(246, 200, 166, 115))
    fg.alpha_composite(ns.filter(ImageFilter.GaussianBlur(7)))
    d = ImageDraw.Draw(fg, "RGBA")
    d.ellipse((486, 534, 503, 545), fill=rgba("#7A4A30", 215))
    d.ellipse((521, 534, 538, 545), fill=rgba("#7A4A30", 215))

    # Eyebrows (neat natural arc, calm alert)
    d.polygon([(374, 412), (444, 392), (474, 408), (382, 424)], fill=hair_dark)
    d.polygon([(650, 412), (580, 392), (550, 408), (642, 424)], fill=hair_dark)

    # Expressive bright eyes (NO glasses)
    for cx in (428, 596):
        d.ellipse((cx - 42, 434, cx + 42, 486), fill=rgba("#F4ECE0"))
        d.ellipse((cx - 24, 436, cx + 24, 486), fill=rgba("#241B19"))
        d.ellipse((cx - 12, 448, cx + 12, 472), fill=rgba("#0E0B0B"))
        d.ellipse((cx + 5, 441, cx + 18, 454), fill=rgba("#FFFFFF"))
        d.ellipse((cx - 13, 464, cx - 5, 472), fill=rgba("#FFFFFF", 190))
        d.arc((cx - 48, 428, cx + 48, 490), start=188, end=352, fill=hair_dark, width=14)
        d.arc((cx - 38, 442, cx + 38, 492), start=25, end=155, fill=(122, 77, 54, 120), width=5)

    # Calm resolute lips
    d.polygon([(466, 588), (498, 578), (512, 584), (526, 578), (558, 588), (542, 616), (482, 616)], fill=rgba("#B96B5D"))
    d.polygon([(484, 596), (540, 596), (528, 612), (496, 612)], fill=rgba("#CE8374"))
    d.line([(466, 588), (512, 593), (558, 588)], fill=rgba("#743B32"), width=7)

    # Smooth curved side-parted front bob locks framing face
    left_bob = [
        (264, 446), (278, 326), (336, 224), (424, 174), (506, 166), (456, 268),
        (382, 344), (350, 444), (356, 582), (386, 690), (306, 672), (258, 576),
    ]
    right_bob = [
        (760, 446), (746, 326), (688, 224), (600, 174), (506, 166), (566, 268),
        (642, 344), (674, 444), (668, 582), (638, 690), (718, 672), (766, 576),
    ]
    d.polygon(left_bob, fill=hair_mid)
    d.polygon(right_bob, fill=hair_mid)
    # Soft glossy silk hair sheen (blurred highlight band across crown)
    _soft_shade_on_mask(
        fg,
        back_hair,
        lambda sd: (
            sd.arc((316, 198, 708, 392), start=200, end=338, fill=(138, 128, 134, 175), width=32),
            sd.arc((352, 218, 636, 376), start=206, end=274, fill=(238, 228, 214, 120), width=14),
        ),
        blur=12,
    )
    d = ImageDraw.Draw(fg, "RGBA")
    # Small brass hairpin on her right (viewer's left)
    d.line([(334, 348), (386, 324)], fill=BRASS, width=13)
    d.line([(336, 345), (384, 322)], fill=BRASS_LIGHT, width=4)

    # Soft rim highlights
    rim = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    rd = ImageDraw.Draw(rim, "RGBA")
    rd.line([(160, 840), (260, 744), (370, 708)], fill=(232, 214, 181, 140), width=10)
    rd.line([(268, 424), (278, 594), (308, 668)], fill=(158, 186, 175, 135), width=8)
    fg.alpha_composite(rim.filter(ImageFilter.GaussianBlur(2.5)))

    bg.alpha_composite(fg)
    vign = make_linear_gradient((w, h), (10, 20, 17, 0), (10, 20, 17, 130), angle_deg=90)
    bg.alpha_composite(vign)
    save_png(_finalize_portrait_card(bg, 512), "portrait_my.png")


# ---------------------------------------------------------------------------
# F. FULL-SCREEN HORROR MASKS (1024x1024 RGBA, STRICT alpha == 0 center!)
# ---------------------------------------------------------------------------

def generate_mask_peephole_fisheye() -> None:
    """
    Door peephole mask (1024x1024 RGBA):
    opaque #000000 outside ~42% radius (r_norm > 0.84), brushed-brass inner rim
    around r_norm in [0.78, 0.85], subtle chromatic glass-edge ring, and STRICT
    alpha == 0 clear center for r_norm < 0.62!
    """
    size = 1024
    buf = bytearray(size * size * 4)
    half = (size - 1) * 0.5
    inv_half = 1.0 / half
    idx = 0
    for y in range(size):
        ny = (y - half) * inv_half
        ny2 = ny * ny
        ang_y = ny
        for x in range(size):
            nx = (x - half) * inv_half
            r = math.sqrt(nx * nx + ny2)
            if r < 0.62:
                # Strictly transparent center
                buf[idx : idx + 4] = b"\x00\x00\x00\x00"
            elif r >= 0.87:
                # Heavy blackened door exterior
                buf[idx : idx + 4] = b"\x00\x00\x00\xff"
            else:
                # Soft glass vignette from 0.62 -> 0.78
                if r < 0.785:
                    t = (r - 0.62) / (0.785 - 0.62)
                    a = int(round(205 * (t ** 2.35)))
                    # Subtle chromatic aberration fringe near inner rim
                    c_t = max(0.0, (r - 0.72) / 0.065)
                    # Slight red-outer / cyan-inner directional hint
                    rc = int(min(255, 22 * c_t))
                    gc = int(min(255, 16 * c_t * (1.0 - abs(nx))))
                    bc = int(min(255, 32 * c_t * (0.6 + 0.4 * max(0.0, -nx))))
                    buf[idx] = rc
                    buf[idx + 1] = gc
                    buf[idx + 2] = bc
                    buf[idx + 3] = a
                elif r < 0.848:
                    # Brushed-brass circular eyepiece rim (#6B5836 .. #CAAA70)
                    u = (r - 0.785) / (0.848 - 0.785)
                    bevel = math.sin(u * math.pi)
                    ang = math.atan2(ang_y, nx)
                    # Directional lighting from upper-left (-0.75 * pi)
                    spec = 0.55 + 0.45 * math.cos(ang + 2.25)
                    # Faint circular lathe brush rings
                    brush = 0.90 + 0.10 * math.sin(r * 420.0 + ang * 2.0)
                    lum = bevel * spec * brush
                    # Darken outer seam into door black
                    if u < 0.16:
                        lum *= 0.45 + 0.55 * (u / 0.16)
                    if u > 0.84:
                        lum *= 0.25 + 0.75 * ((1.0 - u) / 0.16)
                    rr = int(min(255, 24 + 178 * lum))
                    gg = int(min(255, 18 + 145 * lum))
                    bb = int(min(255, 10 + 90 * lum))
                    buf[idx] = rr
                    buf[idx + 1] = gg
                    buf[idx + 2] = bb
                    buf[idx + 3] = 255
                else:
                    # Smooth anti-aliased edge transition into solid black
                    u = (r - 0.848) / (0.87 - 0.848)
                    rr = int(20 * (1.0 - u))
                    gg = int(16 * (1.0 - u))
                    bb = int(10 * (1.0 - u))
                    buf[idx] = rr
                    buf[idx + 1] = gg
                    buf[idx + 2] = bb
                    buf[idx + 3] = 255
            idx += 4

    img = Image.frombytes("RGBA", (size, size), bytes(buf))
    save_png(img, "mask_peephole_fisheye.png")


def generate_vignette_blood() -> None:
    """
    Organic crimson capillary/splatter vignette (1024x1024 RGBA):
    layered venous wash + smooth curved tapered capillaries + fine edge mist,
    with STRICT alpha == 0 center (inner ~56% diameter).
    """
    size = 1024
    half = (size - 1) * 0.5
    # Organic multi-harmonic crimson bloom field at 512 then bicubic upscale
    w = h = 512
    buf = bytearray(w * h * 4)
    wh = (w - 1) * 0.5
    idx = 0
    for y in range(h):
        ny = (y - wh) / wh
        for x in range(w):
            nx = (x - wh) / wh
            r = math.sqrt(nx * nx * 0.92 + ny * ny * 1.06)
            ang = math.atan2(ny, nx)
            wave = (
                0.085 * math.sin(ang * 5.0 + 0.7)
                + 0.055 * math.cos(ang * 8.0 - 1.1)
                + 0.036 * math.sin(ang * 13.0 + 2.3)
                + 0.022 * math.cos(ang * 19.0 + 0.4)
                + 0.015 * math.sin(ang * 29.0 - 0.8)
            )
            r_eff = r + wave
            if r_eff < 0.72:
                buf[idx : idx + 4] = b"\x00\x00\x00\x00"
            else:
                t = min(1.0, (r_eff - 0.72) / 0.58)
                a = int(round(244 * (t ** 1.45)))
                # Brick-crimson mid fading into deep dark arterial blood at outer corners
                rr = int(176 - 104 * (t ** 0.85))
                gg = int(38 - 30 * t)
                bb = int(30 - 24 * t)
                buf[idx] = rr
                buf[idx + 1] = gg
                buf[idx + 2] = bb
                buf[idx + 3] = a
            idx += 4

    base = Image.frombytes("RGBA", (w, h), bytes(buf)).resize((size, size), Image.Resampling.BICUBIC)
    base = base.filter(ImageFilter.GaussianBlur(14))

    # Smooth tapered organic capillary tendrils (NO flat straight line segments or polka dots!)
    cap_soft = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    cap_core = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    sd = ImageDraw.Draw(cap_soft, "RGBA")
    cd = ImageDraw.Draw(cap_core, "RGBA")
    rng = random.Random(2030)

    def trace_vein(ang0: float, r0: float, r1: float, w0: float, depth: int) -> None:
        steps = 22 if depth == 0 else 12
        ang = ang0
        vel = rng.uniform(-0.04, 0.04)
        px = half + math.cos(ang) * r0 * half
        py = half + math.sin(ang) * r0 * half
        for s in range(1, steps + 1):
            frac = s / steps
            r_cur = r0 + (r1 - r0) * frac
            vel = vel * 0.72 + rng.uniform(-0.065, 0.065)
            ang += vel
            nx = half + math.cos(ang) * r_cur * half
            ny = half + math.sin(ang) * r_cur * half
            rad = max(0.8, w0 * ((1.0 - frac) ** 1.35))
            # Outer soft blush halo around capillary
            a_soft = int(max(12, (118 if depth == 0 else 72) * (1.0 - frac * 0.72)))
            sr = rad * 2.2
            sd.ellipse((nx - sr, ny - sr, nx + sr, ny + sr), fill=(138, 22, 20, a_soft))
            # Dark venous tapered core
            a_core = int(max(20, (195 if depth == 0 else 135) * (1.0 - frac * 0.65)))
            cd.line([(px, py), (nx, ny)], fill=(86, 10, 12, a_core), width=max(1, int(round(rad * 1.4))))
            cd.ellipse((nx - rad * 0.7, ny - rad * 0.7, nx + rad * 0.7, ny + rad * 0.7), fill=(86, 10, 12, a_core))
            # Spawn fine organic side branches
            if depth < 2 and s in (5, 9, 14) and rng.random() > 0.25:
                sign = rng.choice((-1.0, 1.0))
                b_ang = ang + sign * rng.uniform(0.28, 0.58)
                b_end = max(0.66, r_cur - rng.uniform(0.08, 0.20))
                trace_vein(b_ang, r_cur, b_end, max(1.8, rad * 0.75), depth + 1)
            px, py = nx, ny

    for i in range(28):
        a = (i / 28.0) * math.tau + rng.uniform(-0.08, 0.08)
        r_start = rng.uniform(1.18, 1.38)
        r_end = rng.uniform(0.68, 0.88)
        trace_vein(a, r_start, r_end, rng.uniform(6.5, 11.5), 0)

    # Fine micro-spray mist droplets strictly clustered near outer edge (r >= 0.84)
    mist = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    md = ImageDraw.Draw(mist, "RGBA")
    for _ in range(18):
        ang = rng.uniform(0, math.tau)
        cdist = rng.uniform(0.90, 1.28)
        cx_s = half + math.cos(ang) * cdist * half
        cy_s = half + math.sin(ang) * cdist * half
        for _ in range(rng.randint(8, 18)):
            dx = rng.gauss(0, 48)
            dy = rng.gauss(0, 48)
            sx, sy = cx_s + dx, cy_s + dy
            rr = rng.uniform(1.5, 7.5)
            col = rng.choice([(102, 14, 14, 130), (146, 26, 22, 108), (185, 52, 42, 85)])
            md.ellipse((sx - rr, sy - rr, sx + rr, sy + rr), fill=col)

    base.alpha_composite(cap_soft.filter(ImageFilter.GaussianBlur(7)))
    base.alpha_composite(cap_core.filter(ImageFilter.GaussianBlur(1.4)))
    base.alpha_composite(mist.filter(ImageFilter.GaussianBlur(1.1)))

    # Hard-guarantee strictly alpha == 0 inside inner circle r_norm < 0.56!
    px_data = base.load()
    clear_r = 0.56 * half
    clear_r2 = clear_r * clear_r
    soft_r = 0.66 * half
    for y in range(size):
        dy = y - half
        dy2 = dy * dy
        if dy2 >= soft_r * soft_r:
            continue
        for x in range(size):
            dx = x - half
            d2 = dx * dx + dy2
            if d2 < clear_r2:
                px_data[x, y] = (0, 0, 0, 0)
            elif d2 < soft_r * soft_r:
                r = math.sqrt(d2)
                fade = ((r - clear_r) / (soft_r - clear_r)) ** 1.4
                pr, pg, pb, pa = px_data[x, y]
                px_data[x, y] = (pr, pg, pb, int(pa * fade))

    save_png(base, "vignette_blood.png")


# ---------------------------------------------------------------------------
# G. BRAND LOCKUP (1024x256 RGBA transparent, rendered at 2048x512)
# ---------------------------------------------------------------------------

def generate_logo_vung_cach_ly() -> None:
    """
    Distressed Vietnamese enamel-signage title lockup (1024x256 RGBA transparent):
    'VÙNG CÁCH LY' + 'CẦN THƠ · 2030 · HIÊN NAM 0603' (always HIÊN NAM!).
    """
    w, h = 2048, 512
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # Subtle outer enamel plaque centered with transparent padding for clean menu compositing
    plaque_box = (84, 34, w - 84, h - 34)
    # Soft drop shadow
    sh = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(sh).rounded_rectangle(
        (plaque_box[0] + 6, plaque_box[1] + 12, plaque_box[2] + 6, plaque_box[3] + 12),
        radius=28,
        fill=(0, 0, 0, 145),
    )
    img.alpha_composite(sh.filter(ImageFilter.GaussianBlur(14)))

    # Main enamel plate
    d.rounded_rectangle(plaque_box, radius=24, fill=(18, 34, 30, 240))
    # Subtle inner horizontal sheen gradient
    grad = make_linear_gradient((w, h), (42, 74, 65, 95), (10, 18, 16, 130), angle_deg=90)
    pmask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(pmask).rounded_rectangle(plaque_box, radius=24, fill=255)
    img.paste(Image.alpha_composite(img, grad), (0, 0), pmask)

    d = ImageDraw.Draw(img, "RGBA")
    # Subtle weathered enamel patina & edge rust (composited cleanly with alpha — NO snowy white dots!)
    wear = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    wd = ImageDraw.Draw(wear, "RGBA")
    rng = random.Random(603)
    for _ in range(260):
        # Concentrate rust & scuffs along plate perimeter edges/corners
        edge_side = rng.randint(0, 3)
        if edge_side == 0:
            sx = rng.randint(plaque_box[0] + 10, plaque_box[2] - 10)
            sy = rng.randint(plaque_box[1] + 10, plaque_box[1] + 82)
        elif edge_side == 1:
            sx = rng.randint(plaque_box[0] + 10, plaque_box[2] - 10)
            sy = rng.randint(plaque_box[3] - 82, plaque_box[3] - 10)
        elif edge_side == 2:
            sx = rng.randint(plaque_box[0] + 10, plaque_box[0] + 140)
            sy = rng.randint(plaque_box[1] + 10, plaque_box[3] - 10)
        else:
            sx = rng.randint(plaque_box[2] - 140, plaque_box[2] - 10)
            sy = rng.randint(plaque_box[1] + 10, plaque_box[3] - 10)
        rad = rng.randint(2, 9)
        if rng.random() < 0.58:
            col = (146, 62, 46, rng.randint(14, 34))
        else:
            col = (241, 230, 208, rng.randint(6, 15))
        wd.ellipse((sx - rad, sy - rad, sx + rad, sy + rad), fill=col)
    # Clip subtle wear strictly inside plaque
    img.paste(Image.alpha_composite(img, wear.filter(ImageFilter.GaussianBlur(2.5))), (0, 0), pmask)

    d = ImageDraw.Draw(img, "RGBA")
    # Double brass enamel border
    d.rounded_rectangle(plaque_box, radius=24, outline=BRASS, width=10)
    d.rounded_rectangle(
        (plaque_box[0] + 22, plaque_box[1] + 20, plaque_box[2] - 22, plaque_box[3] - 20),
        radius=12,
        outline=(202, 170, 112, 165),
        width=4,
    )
    # 4 corner brass rivets
    for rx in (plaque_box[0] + 46, plaque_box[2] - 46):
        for ry in (plaque_box[1] + 44, plaque_box[3] - 44):
            d.ellipse((rx - 12, ry - 12, rx + 12, ry + 12), fill=BRASS_DARK)
            d.ellipse((rx - 8, ry - 8, rx + 8, ry + 8), fill=BRASS)
            d.ellipse((rx - 4, ry - 5, rx + 1, ry), fill=BRASS_LIGHT)

    # Main Title: "VÙNG CÁCH LY" — check bbox carefully so Ù/Á never clip!
    title_font = load_font("BarlowCondensed-ExtraBold.ttf", 232)
    title_text = "VÙNG CÁCH LY"
    # Render with subtle tracking
    track = 18
    widths = [d.textlength(ch, font=title_font) for ch in title_text]
    total_w = sum(widths) + track * (len(title_text) - 1)
    tb = d.textbbox((0, 0), title_text, font=title_font)
    title_center_y = 208
    tx = (w - total_w) * 0.5
    ty = title_center_y - (tb[1] + tb[3]) * 0.5

    sh_txt = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh_txt, "RGBA")
    cx = tx
    for ch, cw in zip(title_text, widths):
        sd.text((cx + 4, ty + 8), ch, font=title_font, fill=(0, 0, 0, 190))
        cx += cw + track
    img.alpha_composite(sh_txt.filter(ImageFilter.GaussianBlur(7)))

    d = ImageDraw.Draw(img, "RGBA")
    cx = tx
    for ch, cw in zip(title_text, widths):
        d.text((cx, ty), ch, font=title_font, fill=CREAM)
        cx += cw + track

    # Brass divider rule with brick-red center diamond pip
    div_y = 338
    d.line([(236, div_y), (w // 2 - 42, div_y)], fill=BRASS, width=5)
    d.line([(w // 2 + 42, div_y), (w - 236, div_y)], fill=BRASS, width=5)
    d.polygon([(w // 2, div_y - 16), (w // 2 + 18, div_y), (w // 2, div_y + 16), (w // 2 - 18, div_y)], fill=BRICK, outline=BRASS, width=3)

    # Subtitle: "CẦN THƠ · 2030 · HIÊN NAM 0603" (STRICT: HIÊN NAM!)
    sub_font = load_font("BeVietnamPro-SemiBold.ttf", 56)
    sub_text = "CẦN THƠ · 2030 · HIÊN NAM 0603"
    assert "HIÊN NAM" in sub_text and "HIỂN" not in sub_text
    sb = d.textbbox((0, 0), sub_text, font=sub_font)
    sw = sb[2] - sb[0]
    sub_center_y = 406
    sx = (w - sw) * 0.5 - sb[0]
    sy = sub_center_y - (sb[1] + sb[3]) * 0.5
    d.text((sx + 2, sy + 3), sub_text, font=sub_font, fill=(0, 0, 0, 155))
    d.text((sx, sy), sub_text, font=sub_font, fill=BRASS_LIGHT)

    save_png(downsample_rgba(img, (1024, 256)), "logo_vung_cach_ly.png")


# ---------------------------------------------------------------------------
# H. ACCURATE TOP-DOWN BLUEPRINT MAPS (1024x1024 opaque, rendered at 2048x2048)
# ---------------------------------------------------------------------------

def _draw_dashed_line(
    d: ImageDraw.ImageDraw,
    p1: Tuple[float, float],
    p2: Tuple[float, float],
    fill,
    width: int,
    dash: float = 20.0,
    gap: float = 14.0,
) -> None:
    dx, dy = p2[0] - p1[0], p2[1] - p1[1]
    dist = math.hypot(dx, dy)
    if dist < 1e-3:
        return
    ux, uy = dx / dist, dy / dist
    pos = 0.0
    while pos < dist:
        end = min(dist, pos + dash)
        d.line(
            [(p1[0] + ux * pos, p1[1] + uy * pos), (p1[0] + ux * end, p1[1] + uy * end)],
            fill=fill,
            width=width,
        )
        pos += dash + gap


def _draw_vector_arrow(
    d: ImageDraw.ImageDraw,
    p1: Tuple[float, float],
    p2: Tuple[float, float],
    fill,
    width: int = 5,
    head_len: float = 20.0,
    head_w: float = 13.0,
) -> None:
    dx, dy = p2[0] - p1[0], p2[1] - p1[1]
    dist = math.hypot(dx, dy)
    if dist < 1e-3:
        return
    ux, uy = dx / dist, dy / dist
    nx, ny = -uy, ux
    base_x, base_y = p2[0] - ux * head_len, p2[1] - uy * head_len
    d.line([p1, (base_x, base_y)], fill=fill, width=width)
    d.polygon(
        [p2, (base_x + nx * head_w, base_y + ny * head_w), (base_x - nx * head_w, base_y - ny * head_w)],
        fill=fill,
    )


def _draw_compass_rose(
    d: ImageDraw.ImageDraw,
    cx: float,
    cy: float,
    r: float,
    font_sm: ImageFont.FreeTypeFont,
) -> None:
    d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(12, 23, 20, 225), outline=BRASS, width=4)
    d.ellipse((cx - r * 0.78, cy - r * 0.78, cx + r * 0.78, cy + r * 0.78), outline=(202, 170, 112, 110), width=2)
    # North (+Z up) pointer
    d.polygon([(cx, cy - r * 0.72), (cx - r * 0.22, cy), (cx, cy - r * 0.14)], fill=CREAM)
    d.polygon([(cx, cy - r * 0.72), (cx + r * 0.22, cy), (cx, cy - r * 0.14)], fill=BRASS)
    # South pointer
    d.polygon([(cx, cy + r * 0.72), (cx - r * 0.18, cy), (cx + r * 0.18, cy)], fill=CERAMIC_DARK)
    # East/West ticks
    d.line([(cx - r * 0.65, cy), (cx + r * 0.65, cy)], fill=CERAMIC, width=3)
    d.polygon([(cx + r * 0.72, cy), (cx + r * 0.42, cy - r * 0.14), (cx + r * 0.42, cy + r * 0.14)], fill=IT_CYAN)
    d.text((cx, cy - r - 20), "BẮC (+Z)", font=font_sm, fill=CREAM, anchor="mm")
    d.text((cx + r + 14, cy), "+X", font=font_sm, fill=IT_CYAN, anchor="lm")


def _draw_exit_badge(
    d: ImageDraw.ImageDraw,
    x: float,
    y: float,
    w: float,
    h: float,
    font: ImageFont.FreeTypeFont,
) -> None:
    d.rounded_rectangle((x - w * 0.5, y - h * 0.5, x + w * 0.5, y + h * 0.5), radius=6, fill=EXIT_DARK, outline=EXIT_EMERALD, width=4)
    d.text((x, y), "EXIT", font=font, fill=CREAM, anchor="mm")


def _draw_rotated_box(
    d: ImageDraw.ImageDraw,
    map_pt: Callable[[float, float], Tuple[float, float]],
    cx: float,
    cz: float,
    width_x: float,
    length_z: float,
    yaw_rad: float,
    fill,
    outline=None,
    width: int = 3,
) -> List[Tuple[float, float]]:
    """
    Unity yaw: +Y out of screen (+X right, +Z up).
    x' = x*cos(yaw) + z*sin(yaw), z' = -x*sin(yaw) + z*cos(yaw).
    """
    hx, hz = width_x * 0.5, length_z * 0.5
    ca, sa = math.cos(yaw_rad), math.sin(yaw_rad)
    corners = [(-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz)]
    pts = []
    for lx, lz in corners:
        wx = cx + lx * ca + lz * sa
        wz = cz - lx * sa + lz * ca
        pts.append(map_pt(wx, wz))
    d.polygon(pts, fill=fill, outline=outline, width=width)
    return pts


def _draw_label_pill(
    d: ImageDraw.ImageDraw,
    x: float,
    y: float,
    text: str,
    font: ImageFont.FreeTypeFont,
    fg=CREAM,
    bg=(12, 23, 20, 215),
    border=None,
    pad_x: int = 12,
    pad_y: int = 5,
    anchor: str = "mm",
) -> None:
    bb = d.textbbox((x, y), text, font=font, anchor=anchor)
    d.rounded_rectangle((bb[0] - pad_x, bb[1] - pad_y, bb[2] + pad_x, bb[3] + pad_y), radius=6, fill=bg, outline=border, width=2 if border else 0)
    d.text((x, y), text, font=font, fill=fg, anchor=anchor)


def generate_map_floor6() -> None:
    """
    Exact L-shaped Floor 6 blueprint from Hien-Nam-Optimized.glb & Home0603-layout.json.
    Full bbox: X in [-11.0, 26.0], Z in [-11.0, 26.0] (37 m x 37 m).
    Zoomed 0603 inset sits cleanly inside empty courtyard quadrant (X > 2.2, Z > 2.0).
    """
    S = 2048
    img = Image.new("RGBA", (S, S), BG_ENAMEL)
    d = ImageDraw.Draw(img, "RGBA")

    # Fonts
    f_title = load_font("BarlowCondensed-ExtraBold.ttf", 74)
    f_sub = load_font("BeVietnamPro-SemiBold.ttf", 28)
    f_hdr = load_font("BarlowCondensed-Bold.ttf", 38)
    f_lbl = load_font("BeVietnamPro-SemiBold.ttf", 24)
    f_lbl_sm = load_font("BeVietnamPro-Medium.ttf", 21)
    f_exit = load_font("BarlowCondensed-ExtraBold.ttf", 22)
    f_num = load_font("BarlowCondensed-Bold.ttf", 28)

    # World -> pixel (main L-wing map)
    def wp(ux: float, uz: float) -> Tuple[float, float]:
        return ((ux + 11.0) / 37.0 * S, (26.0 - uz) / 37.0 * S)

    def wr(x0: float, z0: float, x1: float, z1: float) -> Tuple[float, float, float, float]:
        p0 = wp(min(x0, x1), max(z0, z1))
        p1 = wp(max(x0, x1), min(z0, z1))
        return (p0[0], p0[1], p1[0], p1[1])

    # Blueprint grid
    for m in range(-11, 27):
        col = GRID_MAJOR if m % 5 == 0 else GRID_MINOR
        lw = 3 if m % 5 == 0 else 1
        d.line([wp(m, -11), wp(m, 26)], fill=col, width=lw)
        d.line([wp(-11, m), wp(26, m)], fill=col, width=lw)

    # Outer blueprint frame
    d.rectangle((22, 22, S - 22, S - 22), outline=BRASS, width=6)
    d.rectangle((36, 36, S - 36, S - 36), outline=(202, 170, 112, 120), width=2)

    # --- Ground / Floor Slabs ---
    d.rectangle(wr(-9.00, 0.00, 0.00, 24.00), fill=rgba("#1F3831"))   # +Z wing
    d.rectangle(wr(0.00, -9.00, 24.00, 0.00), fill=rgba("#1F3831"))   # +X wing
    d.rectangle(wr(-9.00, -9.00, 0.00, 0.00), fill=rgba("#243E37"))   # core slab

    # Highlight 0603 unit footprint + balcony on full L-wing
    d.rectangle(wr(-6.60, 16.00, 0.00, 24.00), fill=rgba("#364D3E"))
    d.rectangle(wr(-0.07, 16.02, 1.42, 23.95), fill=rgba("#2B443E"), outline=BRASS, width=4)

    # Other 5 apartment neighbor slabs (subdued)
    for box in (
        (-6.60, 8.00, 0.00, 16.00),
        (-6.60, 0.00, 0.00, 8.00),
        (0.00, -6.60, 8.00, 0.00),
        (8.00, -6.60, 16.00, 0.00),
        (16.00, -6.60, 24.00, 0.00),
    ):
        d.rectangle(wr(*box), fill=rgba("#182C27"))

    # Corridor walk strips (clearly legible brighter ceramic floor)
    d.rectangle(wr(-8.90, -1.59, -6.69, 24.00), fill=rgba("#3A584F"))
    d.rectangle(wr(-4.39, -8.90, 24.00, -6.68), fill=rgba("#3A584F"))
    # Lobby junction tile area
    d.rectangle(wr(-8.90, -8.90, -4.39, -6.68), fill=rgba("#3A584F"))

    # Stair A flights + landing
    d.rectangle(wr(-8.30, -6.69, -4.50, -5.37), fill=rgba("#28423B"), outline=CERAMIC, width=3)  # mid-landing
    d.rectangle(wr(-8.28, -5.37, -4.52, -2.00), fill=rgba("#1E332D"), outline=CERAMIC, width=4)  # stair shaft
    # Draw individual steps (2 side-by-side runs)
    for i in range(9):
        sz = -5.20 + i * 0.34
        d.line([wp(-8.24, sz), wp(-6.48, sz)], fill=CREAM_SOFT, width=3)
        d.line([wp(-6.32, sz), wp(-4.56, sz)], fill=CREAM_SOFT, width=3)
    d.line([wp(-6.40, -5.37), wp(-6.40, -2.00)], fill=CERAMIC, width=5)

    # Elevators 1 & 2 (out of order during blackout)
    for ez0, ez1, lbl in ((-8.22, -6.67, "TM1"), (-6.57, -5.02, "TM2")):
        ex0, ey0, ex1, ey1 = wr(-4.38, ez0, -2.65, ez1)
        d.rectangle((ex0, ey0, ex1, ey1), fill=rgba("#12211D"), outline=CERAMIC, width=4)
        d.line([(ex0, ey0), (ex1, ey1)], fill=rgba("#C35A47", 155), width=3)
        d.line([(ex1, ey0), (ex0, ey1)], fill=rgba("#C35A47", 155), width=3)
        _draw_label_pill(d, (ex0 + ex1) * 0.5, (ey0 + ey1) * 0.5, lbl, f_lbl_sm, fg=CREAM, bg=(12, 23, 20, 215), pad_x=5, pad_y=2)
    # Elevator wall & call button
    d.rectangle(wr(-4.53, -8.91, -4.39, -1.59), fill=CREAM)
    cx, cy = wp(-4.15, -6.62)
    d.ellipse((cx - 8, cy - 8, cx + 8, cy + 8), fill=AMBER)

    # Outer building walls
    wall_w = 10
    d.rectangle(wr(-9.10, -9.10, -8.90, 24.00), fill=CREAM)    # West exterior
    d.rectangle(wr(-9.10, -9.10, 24.00, -8.90), fill=CREAM)    # South exterior
    d.rectangle(wr(-9.10, 23.85, 0.00, 24.05), fill=CREAM)     # North 0603 cap
    d.rectangle(wr(23.85, -9.10, 24.05, 0.00), fill=CREAM)     # East +X cap
    d.line([wp(0.00, 24.00), wp(0.00, 0.00)], fill=CERAMIC, width=6)
    d.line([wp(0.00, 0.00), wp(24.00, 0.00)], fill=CERAMIC, width=6)

    # Apartment partition walls
    d.line([wp(-6.60, 16.00), wp(0.00, 16.00)], fill=BRASS, width=7)
    d.line([wp(-6.60, 8.00), wp(0.00, 8.00)], fill=CREAM_SOFT, width=6)
    d.line([wp(0.00, 0.00), wp(0.00, -6.60)], fill=CREAM_SOFT, width=6)
    d.line([wp(8.00, 0.00), wp(8.00, -6.60)], fill=CREAM_SOFT, width=6)
    d.line([wp(16.00, 0.00), wp(16.00, -6.60)], fill=CREAM_SOFT, width=6)

    # Hallway inner walls with door gaps
    d.line([wp(-6.60, 24.00), wp(-6.60, 21.79)], fill=CREAM, width=8)
    d.line([wp(-6.60, 20.71), wp(-6.60, 13.76)], fill=CREAM, width=8)
    d.line([wp(-6.60, 12.74), wp(-6.60, 5.76)], fill=CREAM, width=8)
    d.line([wp(-6.60, 4.74), wp(-6.60, 0.00)], fill=CREAM, width=8)
    d.line([wp(0.00, -6.60), wp(2.25, -6.60)], fill=CREAM, width=8)
    d.line([wp(3.25, -6.60), wp(10.25, -6.60)], fill=CREAM, width=8)
    d.line([wp(11.25, -6.60), wp(18.25, -6.60)], fill=CREAM, width=8)
    d.line([wp(19.25, -6.60), wp(24.00, -6.60)], fill=CREAM, width=8)
    # Stair doorway wall
    d.line([wp(-8.90, -1.66), wp(-8.20, -1.66)], fill=CREAM, width=7)
    d.line([wp(-5.84, -1.66), wp(-4.46, -1.66)], fill=CREAM, width=7)

    # Highlight 0603 door leaf & swing arc
    d.line([wp(-6.60, 20.71), wp(-5.60, 20.71)], fill=BRASS, width=9)
    dx, dy = wp(-6.60, 20.71)
    r_d = (1.0 / 37.0) * S
    d.arc((dx - r_d, dy - r_d, dx + r_d, dy + r_d), start=270, end=360, fill=BRASS_LIGHT, width=3)

    # 5 Neighbor doors (muted brass/ceramic markers)
    for z0, z1 in ((12.74, 13.76), (4.74, 5.76)):
        d.line([wp(-6.60, z0), wp(-6.60, z1)], fill=CERAMIC_LIGHT, width=10)
    for x0, x1 in ((2.25, 3.25), (10.25, 11.25), (18.25, 19.25)):
        d.line([wp(x0, -6.60), wp(x1, -6.60)], fill=CERAMIC_LIGHT, width=10)

    # PCCC red fire cabinet
    d.rectangle(wr(-8.68, 1.08, -8.43, 2.31), fill=BRICK, outline=CREAM, width=3)
    _draw_label_pill(d, *wp(-7.68, 1.70), "PCCC", f_lbl_sm, fg=BRICK_BRIGHT, bg=(12, 23, 20, 225), border=BRICK, pad_x=6, pad_y=2)

    # Hallway EXIT signs (emerald badges)
    for ex, ez in ((-7.69, 16.50), (-7.69, 4.20), (-6.40, -1.62), (-4.40, -4.45)):
        px, py = wp(ex, ez)
        _draw_exit_badge(d, px, py, 64, 28, f_exit)

    # Hallway chaos props (subtle amber dots)
    px, py = wp(-7.32, 14.40)
    d.rectangle((px - 9, py - 9, px + 9, py + 9), fill=AMBER, outline=BG_DARK, width=2)

    # Player spawns on full map
    for sx, sz, col in ((-4.95, 20.52, IT_CYAN), (-4.15, 20.52, CERAMIC_LIGHT)):
        px, py = wp(sx, sz)
        d.ellipse((px - 10, py - 10, px + 10, py + 10), fill=col, outline=BG_DARK, width=3)

    # Clean labels on L-wing
    _draw_label_pill(d, *wp(-3.2, 20.1), "0603 (NHÀ)", f_lbl, fg=BG_ENAMEL, bg=BRASS, pad_x=10, pad_y=4)
    for lx, lz in ((-3.2, 12.0), (-3.2, 4.0), (4.0, -3.3), (12.0, -3.3), (20.0, -3.3)):
        d.text(wp(lx, lz), "Căn hộ khác", font=f_lbl_sm, fill=rgba("#8FA89F"), anchor="mm")
    _draw_label_pill(d, *wp(-6.40, -3.70), "THANG A", f_lbl, fg=CREAM, bg=(12, 23, 20, 218), pad_x=8, pad_y=3)
    d.text(wp(-6.40, -6.03), "Chiếu nghỉ", font=f_lbl_sm, fill=CERAMIC_LIGHT, anchor="mm")
    d.text(wp(9.5, -7.80), "HÀNH LANG ĐÔNG (+X)", font=f_lbl_sm, fill=CREAM, anchor="mm")
    # Vertical route arrow indicator along +Z hallway toward Stair A
    _draw_vector_arrow(d, wp(-7.80, 19.6), wp(-7.80, 6.2), BRASS, width=5, head_len=24, head_w=13)
    _draw_vector_arrow(d, wp(-7.80, 2.8), wp(-7.80, -1.0), BRASS, width=5, head_len=20, head_w=11)

    # Balcony vista note on east side of 0603
    _draw_vector_arrow(d, wp(1.55, 20.0), wp(2.95, 20.0), IT_CYAN, width=4, head_len=18, head_w=10)

    # --- COURTYARD EMPTY QUADRANT (px in [730, 2000], py in [45, 1410]): Title + Zoomed 0603 Inset + Legend ---
    # Header Block (dynamic textlength spacing — zero overlap possible!)
    d.text((772, 108), "HIÊN NAM · TẦNG 6", font=f_title, fill=CREAM, anchor="lm")
    sub1 = "MẶT BẰNG KIẾN TRÚC L-WING"
    d.text((774, 174), sub1, font=f_sub, fill=BRASS, anchor="lm")
    ax0 = 774 + d.textlength(sub1, font=f_sub) + 18
    _draw_vector_arrow(d, (ax0, 174), (ax0 + 52, 174), BRASS, width=4, head_len=16, head_w=9)
    d.text((ax0 + 68, 174), "CĂN 0603 RA THANG A", font=f_sub, fill=CREAM_SOFT, anchor="lm")

    # Compass Rose top-right corner
    _draw_compass_rose(d, 1848, 152, 68, f_lbl_sm)

    # Zoomed 0603 Inset Panel
    ix0, iy0, iw, ih = 788, 224, 1020, 1020
    # Leader lines connecting real 0603 east corners to zoomed inset
    _draw_dashed_line(d, wp(1.42, 23.95), (ix0, iy0 + 10), (202, 170, 112, 180), width=4, dash=18, gap=12)
    _draw_dashed_line(d, wp(1.42, 16.02), (ix0, iy0 + ih - 10), (202, 170, 112, 180), width=4, dash=18, gap=12)

    d.rounded_rectangle((ix0, iy0, ix0 + iw, iy0 + ih), radius=16, fill=rgba("#0E1A17"), outline=BRASS, width=7)
    # Inset header bar
    d.rounded_rectangle((ix0, iy0, ix0 + iw, iy0 + 62), radius=16, fill=rgba("#1D332D"))
    d.rectangle((ix0, iy0 + 36, ix0 + iw, iy0 + 62), fill=rgba("#1D332D"))
    d.line([(ix0, iy0 + 62), (ix0 + iw, iy0 + 62)], fill=BRASS, width=3)
    d.text((ix0 + 26, iy0 + 31), "PHÓNG TO CĂN HỘ 0603 (6.50 × 7.88 m + BAN CÔNG)", font=f_hdr, fill=CREAM, anchor="lm")

    # Inner crop inside inset below header
    in_pad = 32
    in_x0 = ix0 + in_pad
    in_y0 = iy0 + 62 + 18
    in_size = iw - in_pad * 2  # ~956? Wait: keep square inside remaining 926px height!
    in_size = min(iw - in_pad * 2, ih - 62 - 44)  # 914 px
    in_x0 = ix0 + (iw - in_size) * 0.5
    in_y0 = iy0 + 62 + 22

    # Tight bbox: X[-7.2, 2.0], Z[15.4, 24.6] (9.2m x 9.2m)
    def ip(ux: float, uz: float) -> Tuple[float, float]:
        return (in_x0 + (ux + 7.2) / 9.2 * in_size, in_y0 + (24.6 - uz) / 9.2 * in_size)

    def ir(x0: float, z0: float, x1: float, z1: float) -> Tuple[float, float, float, float]:
        p0 = ip(min(x0, x1), max(z0, z1))
        p1 = ip(max(x0, x1), min(z0, z1))
        return (p0[0], p0[1], p1[0], p1[1])

    # Inset subtle 1m grid
    for gx in range(-7, 3):
        d.line([ip(gx, 15.4), ip(gx, 24.6)], fill=GRID_MINOR, width=2)
    for gz in range(16, 25):
        d.line([ip(-7.2, gz), ip(2.0, gz)], fill=GRID_MINOR, width=2)

    # Interior floor regions
    d.rectangle(ir(-6.55, 16.06, -0.05, 23.94), fill=rgba("#243E37"))     # main floor
    d.rectangle(ir(-6.52, 22.02, -4.28, 23.94), fill=rgba("#2B484B"))     # WC porcelain tile
    d.rectangle(ir(-2.92, 16.08, -0.08, 19.36), fill=rgba("#2B3D32"))     # Bedroom
    d.rectangle(ir(-0.07, 16.02, 1.42, 23.95), fill=rgba("#1F393D"), outline=CERAMIC_LIGHT, width=4)  # Balcony
    # Rug
    d.rectangle(ir(-6.16, 17.26, -3.41, 19.78), fill=rgba("#3C4842"), outline=rgba("#78958A", 140), width=2)

    # Furniture footprints (exact post-rotation Unity XZ bounds!)
    # IT Corner
    d.rectangle(ir(-5.99, 16.14, -4.12, 16.90), fill=WALNUT, outline=CREAM_SOFT, width=2)  # Desk
    d.ellipse(ir(-5.32, 16.98, -4.80, 17.46), fill=CHARCOAL, outline=IT_CYAN, width=3)     # Chair
    d.rectangle(ir(-4.00, 16.30, -3.72, 16.66), fill=CHARCOAL, outline=IT_CYAN, width=2)   # PC Tower
    d.rectangle(ir(-5.42, 16.34, -4.48, 16.62), fill=rgba("#0E1D24"), outline=IT_CYAN, width=3)  # Monitors
    # Living room
    d.rectangle(ir(-6.49, 17.40, -5.60, 19.64), fill=CERAMIC_DARK, outline=CREAM_SOFT, width=3)  # Sofa
    d.rectangle(ir(-5.06, 17.95, -4.35, 19.09), fill=WALNUT, outline=BRASS, width=2)             # Coffee table
    d.rectangle(ir(-3.51, 16.70, -3.04, 18.54), fill=WALNUT_DARK, outline=CREAM_SOFT, width=2)   # TV Stand
    d.rectangle(ir(-3.32, 16.99, -3.24, 18.29), fill=IT_CYAN)                                     # TV screen
    # Entry
    d.rectangle(ir(-6.51, 19.18, -6.03, 20.32), fill=WALNUT, outline=CREAM_SOFT, width=2)        # Shoe cab
    d.rectangle(ir(-6.41, 20.77, -5.82, 21.73), fill=rgba("#6E5840"), outline=BRASS, width=2)    # Doormat
    # Bedroom
    d.rectangle(ir(-1.99, 16.15, -0.48, 18.25), fill=rgba("#52646E"), outline=CREAM, width=3)    # Bed
    d.rectangle(ir(-1.90, 16.22, -0.57, 16.70), fill=CREAM_SOFT)                                  # Pillows
    d.rectangle(ir(-2.54, 16.18, -2.10, 16.69), fill=WALNUT, outline=CREAM_SOFT, width=2)        # Nightstand
    fx, fy = ip(-2.22, 16.58)
    d.ellipse((fx - 10, fy - 10, fx + 10, fy + 10), fill=AMBER)                                   # Flashlight
    d.rectangle(ir(-1.56, 18.80, -0.09, 19.35), fill=WALNUT_DARK, outline=CREAM_SOFT, width=2)   # Wardrobe
    # Kitchen & Dining
    d.rectangle(ir(-4.08, 23.20, -0.72, 23.90), fill=rgba("#4B5956"), outline=CREAM_SOFT, width=2)  # Counter N
    d.rectangle(ir(-4.08, 22.32, -3.48, 23.24), fill=rgba("#4B5956"), outline=CREAM_SOFT, width=2)  # Counter W
    d.rectangle(ir(-4.12, 21.64, -3.44, 22.31), fill=STEEL, outline=CREAM, width=3)                 # Fridge
    d.ellipse(ir(-3.06, 23.22, -2.64, 23.60), fill=CHARCOAL, outline=BRICK, width=3)                # Hob/Pan
    d.rectangle(ir(-1.82, 23.40, -1.34, 23.82), fill=STEEL_LIGHT, outline=IT_CYAN, width=2)         # Sink/Tap
    d.rectangle(ir(-2.43, 20.99, -1.67, 22.43), fill=WALNUT, outline=CREAM_SOFT, width=2)           # Dining table
    # WC
    d.rectangle(ir(-6.26, 23.09, -5.66, 23.55), fill=CREAM, outline=CERAMIC_DARK, width=2)          # Toilet
    d.rectangle(ir(-6.42, 22.12, -6.00, 22.82), fill=CREAM, outline=CERAMIC_DARK, width=2)          # Lavabo
    d.line([ip(-5.22, 23.25), ip(-5.22, 23.88)], fill=IT_CYAN, width=5)                             # Shower glass
    sx, sy = ip(-4.63, 23.56)
    d.ellipse((sx - 12, sy - 12, sx + 12, sy + 12), fill=rgba("#38BDF8", 120), outline=IT_CYAN, width=3)
    # Balcony
    d.rectangle(ir(0.17, 16.29, 0.93, 16.63), fill=STEEL_LIGHT, outline=CERAMIC, width=2)           # AC
    for px_w, pz_w in ((0.86, 23.28), (0.84, 19.72)):
        px, py = ip(px_w, pz_w)
        d.ellipse((px - 18, py - 18, px + 18, py + 18), fill=EXIT_DARK, outline=EXIT_EMERALD, width=3)
    px, py = ip(0.68, 21.85)
    d.ellipse((px - 14, py - 14, px + 14, py + 14), fill=WALNUT, outline=CREAM_SOFT, width=2)

    # Interior Structural Walls (thick cream)
    w_t = 12
    # West wall with 0603 door opening Z[20.71,21.79]
    d.line([ip(-6.60, 16.00), ip(-6.60, 20.71)], fill=CREAM, width=w_t)
    d.line([ip(-6.60, 21.79), ip(-6.60, 24.00)], fill=CREAM, width=w_t)
    d.line([ip(-6.60, 20.71), ip(-5.60, 20.71)], fill=BRASS, width=10)  # door leaf
    # South + North exterior
    d.line([ip(-6.60, 16.00), ip(0.00, 16.00)], fill=CREAM, width=w_t)
    d.line([ip(-6.60, 23.95), ip(0.00, 23.95)], fill=CREAM, width=w_t)
    # East glazing line
    d.line([ip(0.00, 16.00), ip(0.00, 17.02)], fill=CREAM, width=w_t)
    d.line([ip(0.00, 17.02), ip(0.00, 19.30)], fill=IT_CYAN, width=6)   # Bedroom window
    d.line([ip(0.00, 19.30), ip(0.00, 19.59)], fill=CREAM, width=w_t)
    _draw_dashed_line(d, ip(0.00, 19.59), ip(0.00, 21.22), BRASS_LIGHT, width=6, dash=14, gap=8)  # Sliding door
    d.line([ip(0.00, 21.22), ip(0.00, 22.89)], fill=IT_CYAN, width=6)   # Fixed glass
    d.line([ip(0.00, 22.89), ip(0.00, 23.95)], fill=CREAM, width=w_t)
    # Bedroom partition
    d.line([ip(-2.98, 16.01), ip(-2.98, 19.49)], fill=CREAM, width=9)
    d.line([ip(-2.98, 19.43), ip(-2.67, 19.43)], fill=CREAM, width=9)
    d.line([ip(-1.75, 19.43), ip(0.01, 19.43)], fill=CREAM, width=9)
    d.line([ip(-2.66, 19.42), ip(-1.78, 19.42)], fill=BRASS, width=7)  # Bedroom door
    # WC walls
    d.line([ip(-4.19, 21.95), ip(-4.19, 24.00)], fill=CREAM, width=9)
    d.line([ip(-6.58, 21.95), ip(-5.69, 21.95)], fill=CREAM, width=9)
    d.line([ip(-4.77, 21.95), ip(-4.19, 21.95)], fill=CREAM, width=9)
    d.line([ip(-5.66, 21.95), ip(-5.66, 22.80)], fill=BRASS, width=7)  # WC hinged door

    # Peephole & LightSwitch cues (nudged cleanly onto exact door jamb line)
    px, py = ip(-6.58, 21.25)
    d.ellipse((px - 10, py - 10, px + 10, py + 10), fill=AMBER, outline=BG_DARK, width=2)
    # Spawns inside inset
    for sx, sz, col, tag in ((-4.95, 20.52, IT_CYAN, "Thiên"), (-4.15, 20.52, CERAMIC_LIGHT, "Mỹ")):
        px, py = ip(sx, sz)
        d.ellipse((px - 18, py - 18, px + 18, py + 18), fill=col, outline=BG_DARK, width=4)
        d.text((px, py - 30 if tag == "Thiên" else py + 32), tag, font=f_lbl_sm, fill=col, anchor="mm")

    # Crisp non-overlapping room labels inside inset
    _draw_label_pill(d, *ip(-4.65, 18.55), "P. KHÁCH", f_lbl, fg=CREAM, bg=(12, 23, 20, 205))
    _draw_label_pill(d, *ip(-5.05, 16.52), "GÓC IT", f_lbl_sm, fg=IT_CYAN, bg=(12, 23, 20, 220))
    _draw_label_pill(d, *ip(-1.45, 17.30), "P. NGỦ", f_lbl, fg=CREAM, bg=(12, 23, 20, 210))
    _draw_label_pill(d, *ip(-2.05, 22.70), "BẾP & ĂN", f_lbl, fg=CREAM, bg=(12, 23, 20, 205))
    _draw_label_pill(d, *ip(-5.45, 22.90), "WC", f_lbl, fg=CREAM, bg=(12, 23, 20, 210))
    d.text(ip(0.70, 20.75), "BAN\nCÔNG", font=f_lbl_sm, fill=CREAM_SOFT, anchor="mm")
    _draw_label_pill(d, *ip(-5.90, 21.25), "0603", f_lbl_sm, fg=BG_ENAMEL, bg=BRASS, pad_x=7, pad_y=2)

    # Bottom Courtyard Legend Bar + Scale Bar (below inset, py ~ 1266..1420, strictly above +X wing py=1440)
    leg_y = 1272
    d.rounded_rectangle((788, leg_y, 1986, leg_y + 132), radius=12, fill=(12, 23, 20, 225), outline=BRASS_DARK, width=3)
    items = [
        (820, leg_y + 38, BRASS, "rect", "Cửa 0603 / Đường đi chính"),
        (1240, leg_y + 38, EXIT_EMERALD, "rect", "Biển EXIT thoát hiểm"),
        (1640, leg_y + 38, BRICK, "rect", "Tủ chữa cháy PCCC"),
        (820, leg_y + 92, IT_CYAN, "dot", "Vị trí Thiên (-4.95, 20.52)"),
        (1240, leg_y + 92, CERAMIC_LIGHT, "dot", "Vị trí Mỹ (-4.15, 20.52)"),
        (1640, leg_y + 92, AMBER, "dot", "Đèn pin / Mắt thần"),
    ]
    for lx, ly, col, kind, txt in items:
        if kind == "rect":
            d.rectangle((lx, ly - 10, lx + 26, ly + 10), fill=col, outline=CREAM, width=2)
        else:
            d.ellipse((lx + 3, ly - 10, lx + 23, ly + 10), fill=col, outline=BG_DARK, width=2)
        d.text((lx + 38, ly), txt, font=f_lbl_sm, fill=CREAM, anchor="lm")

    # Scale bar bottom-left in clear empty corner below stair wall (actually at X[0..5], Z[-10.1])
    sb_x0, sb_y = wp(0.0, -10.15)
    sb_x1, _ = wp(5.0, -10.15)
    d.line([(sb_x0, sb_y), (sb_x1, sb_y)], fill=CREAM, width=6)
    d.line([(sb_x0, sb_y - 12), (sb_x0, sb_y + 12)], fill=CREAM, width=5)
    d.line([(sb_x1, sb_y - 12), (sb_x1, sb_y + 12)], fill=CREAM, width=5)
    d.text(((sb_x0 + sb_x1) * 0.5, sb_y - 26), "5 m (mặt bằng chính)", font=f_lbl_sm, fill=CREAM_SOFT, anchor="mm")

    # Subtle bottom-right architectural stamp (clean inside inner brass frame)
    d.text((1988, 1988), "BẢN VẼ KỸ THUẬT · VÙNG CÁCH LY · 2030", font=f_num, fill=(158, 186, 175, 190), anchor="rb")

    save_png(downsample_rgba(img, (1024, 1024)), "map_floor6.png", opaque=True)


def generate_map_basement_b1() -> None:
    """
    Exact Basement B1 blueprint from Chapter1-BasementB1.glb & VCLChapter1VerticalSlice.cs.
    Padded bbox: X in [-16.0, 22.0], Z in [-18.0, 20.0] (38 m x 38 m).
    Header cleanly occupies py < 310; Legend cleanly occupies py > 1740.
    """
    S = 2048
    img = Image.new("RGBA", (S, S), BG_ENAMEL)
    d = ImageDraw.Draw(img, "RGBA")

    f_title = load_font("BarlowCondensed-ExtraBold.ttf", 80)
    f_sub = load_font("BeVietnamPro-SemiBold.ttf", 28)
    f_lbl = load_font("BeVietnamPro-SemiBold.ttf", 24)
    f_lbl_sm = load_font("BeVietnamPro-Medium.ttf", 21)
    f_pillar = load_font("BarlowCondensed-ExtraBold.ttf", 28)
    f_exit = load_font("BarlowCondensed-ExtraBold.ttf", 22)

    def wp(ux: float, uz: float) -> Tuple[float, float]:
        return ((ux + 16.0) / 38.0 * S, (20.0 - uz) / 38.0 * S)

    def wr(x0: float, z0: float, x1: float, z1: float) -> Tuple[float, float, float, float]:
        p0 = wp(min(x0, x1), max(z0, z1))
        p1 = wp(max(x0, x1), min(z0, z1))
        return (p0[0], p0[1], p1[0], p1[1])

    # Blueprint grid
    for m in range(-16, 23):
        col = GRID_MAJOR if m % 5 == 0 else GRID_MINOR
        lw = 3 if m % 5 == 0 else 1
        d.line([wp(m, -18), wp(m, 20)], fill=col, width=lw)
        d.line([wp(-16, m), wp(22, m)], fill=col, width=lw)

    # Outer enamel border
    d.rectangle((22, 22, S - 22, S - 22), outline=BRASS, width=6)
    d.rectangle((36, 36, S - 36, S - 36), outline=(202, 170, 112, 120), width=2)

    # --- Top Header (strictly inside py = 46..270, zero overlap with garage at py=316!) ---
    d.text((74, 108), "HẦM ĐỖ XE B1 · Y = -3.40 m", font=f_title, fill=CREAM, anchor="lm")
    seg1 = "CHUNG CƯ HIÊN NAM · LẤY XĂNG TẠI KHO"
    seg2 = "NẠP H08"
    seg3 = "DỐC LỐI RA PHÍA ĐÔNG"
    cx_h = 76.0
    d.text((cx_h, 178), seg1, font=f_sub, fill=BRASS, anchor="lm")
    cx_h += d.textlength(seg1, font=f_sub) + 18
    _draw_vector_arrow(d, (cx_h, 178), (cx_h + 48, 178), BRASS, width=4, head_len=15, head_w=9)
    cx_h += 64
    d.text((cx_h, 178), seg2, font=f_sub, fill=CREAM_SOFT, anchor="lm")
    cx_h += d.textlength(seg2, font=f_sub) + 18
    _draw_vector_arrow(d, (cx_h, 178), (cx_h + 48, 178), BRASS, width=4, head_len=15, head_w=9)
    cx_h += 64
    d.text((cx_h, 178), seg3, font=f_sub, fill=EXIT_EMERALD, anchor="lm")

    # Scale bar near top-right beside compass
    sb_x0, sb_y = 1430, 168
    sb_x1 = sb_x0 + 5.0 / 38.0 * S
    d.line([(sb_x0, sb_y), (sb_x1, sb_y)], fill=CREAM, width=6)
    d.line([(sb_x0, sb_y - 12), (sb_x0, sb_y + 12)], fill=CREAM, width=5)
    d.line([(sb_x1, sb_y - 12), (sb_x1, sb_y + 12)], fill=CREAM, width=5)
    d.text(((sb_x0 + sb_x1) * 0.5, sb_y - 26), "5 m", font=f_lbl_sm, fill=CREAM_SOFT, anchor="mm")
    _draw_compass_rose(d, 1872, 152, 66, f_lbl_sm)

    # --- Garage Floor Shell ---
    d.rectangle(wr(-14.00, -12.00, 16.00, 14.00), fill=rgba("#20342F"))

    # Drive aisle dashed yellow line Z = -1.80, X[-7.70, 11.70]
    _draw_dashed_line(d, wp(-7.70, -1.80), wp(11.70, -1.80), rgba("#E0A82E", 190), width=6, dash=28, gap=22)

    # Hero Bay H08 Floor Box
    d.rectangle(wr(1.90, 1.00, 4.50, 4.00), fill=rgba("#2B483E"), outline=BRASS, width=5)
    # Other parking bay lines
    for bx in (-2.4, 0.2, 5.2, 7.8, 10.4):
        d.line([wp(bx, -8.10), wp(bx, -3.50)], fill=rgba("#D8CEBC", 145), width=4)

    # --- 6 Wet Puddles ---
    puddles = [
        (-6.2, -0.8, 2.8, 1.9),
        (-2.4, 5.4, 3.2, 2.1),
        (3.8, -1.2, 2.6, 1.8),
        (7.2, -4.6, 2.2, 1.6),
        (1.8, 8.8, 3.0, 2.2),
        (11.4, -2.0, 2.5, 2.4),
    ]
    for px_w, pz_w, pw, pl in puddles:
        d.ellipse(wr(px_w - pw * 0.5, pz_w - pl * 0.5, px_w + pw * 0.5, pz_w + pl * 0.5), fill=rgba("#2D5866", 155), outline=rgba("#5BA6BE", 120), width=3)

    # --- Generator Room ---
    d.rectangle(wr(-13.85, 4.69, -8.95, 10.51), fill=rgba("#283934"))
    # Concrete N/S walls
    d.line([wp(-13.85, 4.80), wp(-8.95, 4.80)], fill=CREAM, width=10)
    d.line([wp(-13.85, 10.40), wp(-8.95, 10.40)], fill=CREAM, width=10)
    # Wire-mesh east wall (dashed steel)
    _draw_dashed_line(d, wp(-9.00, 4.80), wp(-9.00, 6.62), CERAMIC_LIGHT, width=8, dash=14, gap=10)
    _draw_dashed_line(d, wp(-9.00, 7.98), wp(-9.00, 10.40), CERAMIC_LIGHT, width=8, dash=14, gap=10)
    # Wire-mesh Generator Door + padlock dot
    d.line([wp(-9.00, 6.62), wp(-9.00, 7.98)], fill=BRASS, width=12)
    plx, ply = wp(-8.92, 7.82)
    d.ellipse((plx - 9, ply - 9, plx + 9, ply + 9), fill=BRICK, outline=CREAM, width=2)
    # Diesel generator unit inside
    d.rectangle(wr(-13.23, 6.28, -11.38, 8.82), fill=rgba("#4C5452"), outline=CREAM_SOFT, width=4)
    d.text(wp(-12.30, 7.55), "MÁY\nPHÁT", font=f_lbl_sm, fill=CREAM, anchor="mm")
    # Supply shelf + loot items
    d.rectangle(wr(-10.89, 8.63, -10.21, 10.28), fill=WALNUT, outline=CREAM_SOFT, width=3)
    for lx, lz, col in ((-10.52, 9.02, BRICK), (-10.48, 9.65, AMBER), (-10.52, 10.05, EXIT_EMERALD)):
        ix, iy = wp(lx, lz)
        d.ellipse((ix - 11, iy - 11, ix + 11, iy + 11), fill=col, outline=BG_DARK, width=2)
    # Clear callout label above Gen Room inside shell margin
    _draw_label_pill(d, *wp(-11.4, 11.7), "KHO MÁY PHÁT B1", f_lbl, fg=BRASS_LIGHT, bg=(12, 23, 20, 225), border=BRASS)
    _draw_label_pill(d, *wp(-10.8, 3.65), "Can / Ống / Sơ cứu (kệ)", f_lbl_sm, fg=AMBER, bg=(12, 23, 20, 215))

    # --- Stair Entry B1_StairEntry ---
    d.rectangle(wr(-12.50, -10.61, -10.30, -5.79), fill=rgba("#2D483F"), outline=CERAMIC, width=5)
    for i in range(12):
        sz = -10.40 + i * 0.39
        d.line([wp(-12.42, sz), wp(-10.38, sz)], fill=CREAM_SOFT, width=3)
    d.line([wp(-12.50, -5.85), wp(-10.30, -5.85)], fill=BRASS, width=9)
    _draw_label_pill(d, *wp(-11.40, -11.35), "THANG TỪ TẦNG 1", f_lbl_sm, fg=CREAM, bg=(12, 23, 20, 225))

    # --- Exit Ramp B1_ExitRamp ---
    d.rectangle(wr(14.90, -4.50, 20.70, 0.50), fill=rgba("#183E33"), outline=EXIT_EMERALD, width=5)
    # Daylight east edge glow
    d.rectangle(wr(20.15, -4.45, 20.70, 0.45), fill=rgba("#B9EAE0", 170))
    # Boom barrier bar
    d.line([wp(14.90, -4.15), wp(14.90, 0.41)], fill=BRICK, width=10)
    _draw_dashed_line(d, wp(14.90, -4.15), wp(14.90, 0.41), CREAM, width=6, dash=16, gap=16)
    # Up-ramp chevrons heading East (+X)
    for cx_r in (16.4, 17.8, 19.2):
        px1, py1 = wp(cx_r - 0.5, -0.7)
        px2, py2 = wp(cx_r + 0.5, -2.0)
        px3, py3 = wp(cx_r - 0.5, -3.3)
        d.line([(px1, py1), (px2, py2), (px3, py3)], fill=EXIT_EMERALD, width=7, joint="curve")
    _draw_label_pill(d, *wp(17.8, 1.55), "DỐC LỐI RA XE", f_lbl, fg=CREAM, bg=EXIT_DARK, border=EXIT_EMERALD)

    # --- Shell Outer Walls (split east around ramp gap Z[-4.50, 0.50]) ---
    wt = 14
    d.line([wp(-14.00, -12.00), wp(-14.00, 14.00)], fill=CREAM, width=wt)
    d.line([wp(-14.00, -12.00), wp(16.00, -12.00)], fill=CREAM, width=wt)
    d.line([wp(-14.00, 14.00), wp(16.00, 14.00)], fill=CREAM, width=wt)
    d.line([wp(16.00, -12.00), wp(16.00, -4.50)], fill=CREAM, width=wt)
    d.line([wp(16.00, 0.50), wp(16.00, 14.00)], fill=CREAM, width=wt)

    # --- 4 Parked Sedans (1.82m x 4.32m, exact yaw) ---
    sedans = [
        (-0.8, -5.6, math.pi * 0.5, rgba("#334155")),   # Navy
        (6.4, 5.2, 0.06, rgba("#94A3B8")),              # Silver
        (11.8, 1.5, math.pi * 0.5, rgba("#CBD5E1")),    # Pearl
        (-7.6, -8.0, -0.05, rgba("#475569")),           # Graphite
    ]
    for sx, sz, yaw, col in sedans:
        _draw_rotated_box(d, wp, sx, sz, 1.82, 4.32, yaw, fill=col, outline=CREAM_SOFT, width=4)
        # Windshield/roof cabin detail
        _draw_rotated_box(d, wp, sx, sz, 1.44, 2.25, yaw, fill=rgba("#0F172A", 145), outline=rgba("#F1E6D0", 90), width=2)

    # --- 4 Motorbikes ---
    # 1. Hero bike H08 (teal scooter, empty)
    hx, hy = wp(3.2, 2.5)
    d.ellipse((hx - 54, hy - 54, hx + 54, hy + 54), outline=BRASS, width=4)
    _draw_rotated_box(d, wp, 3.2, 2.5, 0.68, 1.94, math.pi * 0.5, fill=IT_CYAN, outline=CREAM, width=4)
    _draw_label_pill(d, *wp(3.2, 4.55), "XE H08 (NHÀ)", f_lbl_sm, fg=BG_ENAMEL, bg=BRASS, pad_x=8, pad_y=3)

    # 2. Alarm bike near H07/G07 (blue + dashed horn radius hint)
    ax, ay = wp(-4.5, 6.2)
    for rr in (78, 128):
        d.ellipse((ax - rr, ay - rr, ax + rr, ay + rr), outline=rgba("#3B82F6", 120), width=3)
    _draw_rotated_box(d, wp, -4.5, 6.2, 0.68, 1.94, -0.55, fill=ALARM_BLUE, outline=CREAM, width=4)
    _draw_label_pill(d, *wp(-2.2, 5.9), "CÒI XE", f_lbl_sm, fg=CREAM, bg=(30, 58, 138, 232), border=ALARM_BLUE, pad_x=7, pad_y=2)

    # 3. Siphon donor bike 1 (red)
    _draw_rotated_box(d, wp, 8.5, -3.2, 0.68, 1.94, 0.35, fill=BRICK, outline=AMBER, width=4)
    _draw_label_pill(d, *wp(8.5, -5.05), "Hút xăng #1", f_lbl_sm, fg=AMBER, bg=(12, 23, 20, 228), pad_x=7, pad_y=2)

    # 4. Siphon donor bike 2 (silver)
    _draw_rotated_box(d, wp, -1.2, 10.0, 0.68, 1.94, -1.15, fill=STEEL_LIGHT, outline=AMBER, width=4)
    _draw_label_pill(d, *wp(-1.2, 11.45), "Hút xăng #2", f_lbl_sm, fg=AMBER, bg=(12, 23, 20, 228), pad_x=7, pad_y=2)

    # --- All 8 Pillars (0.62m x 0.62m + hazard collar) ---
    pillars = [
        ("H08", 1.5, 1.2, True, (0, -48)),
        ("H07", -4.8, 1.2, True, (0, -46)),
        ("I07", -4.8, -5.8, False, (0, 44)),
        ("I08", 1.5, -5.8, False, (56, 0)),
        ("G07", -4.8, 7.6, True, (-14, -46)),
        ("G08", 1.5, 7.6, False, (56, 0)),
        ("H09", 8.4, 1.2, False, (0, -46)),
        ("G09", 8.4, 7.6, False, (0, -46)),
    ]
    for label, ux, uz, has_pccc, (ox, oy) in pillars:
        d.rectangle(wr(ux - 0.36, uz - 0.36, ux + 0.36, uz + 0.36), fill=AMBER, outline=BG_DARK, width=3)
        d.rectangle(wr(ux - 0.28, uz - 0.28, ux + 0.28, uz + 0.28), fill=CREAM)
        if has_pccc:
            px, py = wp(ux, uz - 0.55)
            d.ellipse((px - 8, py - 8, px + 8, py + 8), fill=BRICK, outline=CREAM, width=2)
        px, py = wp(ux, uz)
        _draw_label_pill(
            d, px + ox, py + oy, label, f_pillar,
            fg=BRASS_LIGHT if label == "H08" else CREAM,
            bg=(12, 23, 20, 235),
            border=BRASS if label == "H08" else None,
            pad_x=6, pad_y=2,
        )

    # --- Hanging Green EXIT Signs ---
    for ex, ez in ((-1.5, -1.9), (6.2, -1.9), (13.8, -2.0), (-11.4, -5.70)):
        px, py = wp(ex, ez)
        _draw_exit_badge(d, px, py, 64, 28, f_exit)

    # --- Bottom Legend Bar (strictly inside py = 1756..1992, zero overlap with garage py=1725) ---
    ly0 = 1762
    d.rounded_rectangle((66, ly0, S - 66, ly0 + 210), radius=14, fill=(12, 23, 20, 235), outline=BRASS, width=4)
    legend_rows = [
        (106, ly0 + 54, IT_CYAN, "rect", "Xe máy H08 (Thiên & Mỹ)"),
        (610, ly0 + 54, ALARM_BLUE, "rect", "Xe còi báo động (mồi)"),
        (1110, ly0 + 54, BRICK, "rect", "Xe hiến xăng / PCCC"),
        (1580, ly0 + 54, STEEL_LIGHT, "rect", "Xe sedan (che chắn)"),
        (106, ly0 + 114, AMBER, "sq", "Cột trụ (H07–I08, G09)"),
        (610, ly0 + 114, EXIT_EMERALD, "rect", "Biển EXIT / Dốc thoát"),
        (1110, ly0 + 114, rgba("#38BDF8"), "ellipse", "Vũng nước đọng"),
        (1580, ly0 + 114, BRASS, "dot", "Khoá / Vật phẩm kệ B1"),
    ]
    for lx, ly, col, kind, txt in legend_rows:
        if kind == "rect":
            d.rectangle((lx, ly - 11, lx + 30, ly + 11), fill=col, outline=CREAM, width=2)
        elif kind == "sq":
            d.rectangle((lx + 4, ly - 11, lx + 26, ly + 11), fill=col, outline=BG_DARK, width=2)
        elif kind == "ellipse":
            d.ellipse((lx, ly - 11, lx + 32, ly + 11), fill=rgba("#2D5866"), outline=col, width=3)
        else:
            d.ellipse((lx + 5, ly - 10, lx + 25, ly + 10), fill=col, outline=BG_DARK, width=2)
        d.text((lx + 44, ly), txt, font=f_lbl_sm, fill=CREAM, anchor="lm")

    d.text((S * 0.5, ly0 + 174), "Ghi chú: Tọa độ thực từ Chapter1-BasementB1.glb (Bắc +Z · Đông +X) — VÙNG CÁCH LY 2030", font=f_lbl_sm, fill=CERAMIC_LIGHT, anchor="mm")

    save_png(downsample_rgba(img, (1024, 1024)), "map_basement_b1.png", opaque=True)


# ---------------------------------------------------------------------------
# MAIN BUILD ENTRYPOINT
# ---------------------------------------------------------------------------

def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    # A. 6 Weapon Icons
    weapons = [
        ("icon_weapon_tay_khong.png", draw_weapon_tay_khong),
        ("icon_weapon_dao_bep.png", draw_weapon_dao_bep),
        ("icon_weapon_chao_gang.png", draw_weapon_chao_gang),
        ("icon_weapon_cay_lau_nha.png", draw_weapon_cay_lau_nha),
        ("icon_weapon_xa_beng.png", draw_weapon_xa_beng),
        ("icon_weapon_binh_pccc.png", draw_weapon_binh_pccc),
    ]
    for name, fn in weapons:
        make_icon(name, fn, size=256, scale=4, keyline_r=14, shadow_alpha=95)

    # B. 11 Item Icons
    items = [
        ("icon_item_lon_bia.png", draw_item_lon_bia),
        ("icon_item_hop_so_cuu.png", draw_item_hop_so_cuu),
        ("icon_item_nuoc_uong.png", draw_item_nuoc_uong),
        ("icon_item_den_pin_du_phong.png", draw_item_den_pin_du_phong),
        ("icon_item_chia_khoa_xe_0603.png", draw_item_chia_khoa_xe_0603),
        ("icon_item_ban_do_don_bo_tay.png", draw_item_ban_do_don_bo_tay),
        ("icon_item_can_xang_rong.png", draw_item_can_xang_rong),
        ("icon_item_can_xang_day.png", draw_item_can_xang_day),
        ("icon_item_chia_khoa_kho_b1.png", draw_item_chia_khoa_kho_b1),
        ("icon_item_ong_hut_xang.png", draw_item_ong_hut_xang),
        ("icon_item_pin_du_phong.png", draw_item_pin_du_phong),
    ]
    for name, fn in items:
        make_icon(name, fn, size=256, scale=4, keyline_r=14, shadow_alpha=95)

    # C. 18 HUD / Menu / Utility Glyphs
    hud = [
        ("icon_hud_hp.png", draw_hud_hp),
        ("icon_hud_stamina.png", draw_hud_stamina),
        ("icon_hud_flashlight.png", draw_hud_flashlight),
        ("icon_hud_stealth_hidden.png", draw_hud_stealth_hidden),
        ("icon_hud_stealth_detected.png", draw_hud_stealth_detected),
        ("icon_hud_noise.png", draw_hud_noise),
        ("icon_hud_ping.png", draw_hud_ping),
        ("icon_hud_revive.png", draw_hud_revive),
        ("icon_hud_coop.png", draw_hud_coop),
        ("icon_hud_solo.png", draw_hud_solo),
        ("icon_hud_settings.png", draw_hud_settings),
        ("icon_hud_journal.png", draw_hud_journal),
        ("icon_hud_map.png", draw_hud_map),
        ("icon_hud_audio.png", draw_hud_audio),
        ("icon_hud_arrow_right.png", draw_hud_arrow_right),
        ("icon_hud_lock.png", draw_hud_lock),
        ("icon_hud_exit.png", draw_hud_exit),
        ("icon_hud_key_e.png", draw_hud_key_e),
    ]
    for name, fn in hud:
        make_icon(name, fn, size=256, scale=4, keyline_r=10, shadow_alpha=65)

    # D. 2 Reticle & Hold Ring
    make_icon("reticle_crosshair.png", draw_reticle_crosshair, size=256, scale=4, keyline_r=0, shadow_alpha=0)
    make_icon("ring_hold_progress.png", draw_ring_hold_progress, size=256, scale=4, keyline_r=0, shadow_alpha=0)

    # E. 2 Stylized Portraits (512x512 RGBA)
    generate_portrait_thien()
    generate_portrait_my()

    # F. 2 Full-Screen Horror Masks (1024x1024 RGBA)
    generate_mask_peephole_fisheye()
    generate_vignette_blood()

    # G. 1 Brand Lockup (1024x256 RGBA transparent)
    generate_logo_vung_cach_ly()

    # H. 2 Blueprint Maps (1024x1024 opaque)
    generate_map_floor6()
    generate_map_basement_b1()

    pngs = sorted(p.name for p in OUT_DIR.glob("*.png"))
    print(f"Generated {len(pngs)} PNG assets in {OUT_DIR}")
    assert len(pngs) == 44, f"Expected 44 PNGs, got {len(pngs)}: {pngs}"


if __name__ == "__main__":
    main()
