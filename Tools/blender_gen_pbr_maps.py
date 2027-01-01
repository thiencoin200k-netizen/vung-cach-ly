#!/usr/bin/env python3
"""Generate Adobe-PBR-calibrated 1024px/512px textures for Blender characters & weapons.

Strictly adheres to AGENTS.md & .agents/skills/unity-game-art-pipeline:
- Dielectric Albedo clamped to sRGB [30..240] (zero #000 / #FFF)
- Metallic binary (0.0 dielectric/paint/rust, 1.0 raw metal)
- Raw metal reflectance Base Color [180..255 sRGB]
- Tangent-space Normal map neutral background = (128, 128, 255)
- Multi-layer roughness breakup (macro variation + weave/grain + localized contact grime)
- Khronos glTF 2.0 ORM packing: R=AO, G=Roughness, B=Metallic
"""
from __future__ import annotations

import math
import os
import sys
from pathlib import Path
from typing import Tuple

import numpy as np
from PIL import Image, ImageDraw, ImageFilter


def fbm(h: int, w: int, seed: int, octaves: int = 4, base_freq: int = 4) -> np.ndarray:
    rng = np.random.default_rng(seed)
    acc = np.zeros((h, w), dtype=np.float32)
    amp = 0.5
    norm = 0.0
    for o in range(octaves):
        fh = max(2, base_freq * (2 ** o))
        fw = max(2, base_freq * (2 ** o))
        grid = rng.random((fh, fw), dtype=np.float32)
        img = Image.fromarray((grid * 255.0).astype(np.uint8), mode="L").resize((w, h), resample=Image.BICUBIC)
        acc += (np.asarray(img, dtype=np.float32) / 255.0) * amp
        norm += amp
        amp *= 0.5
    return np.clip(acc / max(norm, 1e-6), 0.0, 1.0)


def height_to_normal(height: np.ndarray, strength: float = 2.0) -> np.ndarray:
    """Convert periodic [0..1] heightfield to tangent-space normal map with neutral (128,128,255)."""
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5 * strength
    nx = -dx
    ny = dy  # OpenGL tangent-space Y-up (+G = up)
    nz = np.ones_like(height, dtype=np.float32)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    nx *= inv_len
    ny *= inv_len
    nz *= inv_len
    rgb = np.stack([
        np.clip(np.rint(nx * 127.0 + 128.0), 0, 255),
        np.clip(np.rint(ny * 127.0 + 128.0), 0, 255),
        np.clip(np.rint(nz * 127.0 + 128.0), 0, 255),
    ], axis=-1).astype(np.uint8)
    return rgb


def save_pbr_set(out_dir: Path, name: str, albedo: np.ndarray, rough: np.ndarray, metal: np.ndarray, ao: np.ndarray, normal_rgb: np.ndarray, is_metal: bool = False) -> None:
    if is_metal:
        alb_u8 = np.clip(np.rint(albedo), 0, 255).astype(np.uint8)
    else:
        alb_u8 = np.clip(np.rint(albedo), 30, 240).astype(np.uint8)
    Image.fromarray(alb_u8, mode="RGB").save(out_dir / f"{name}_albedo.png")
    Image.fromarray(normal_rgb, mode="RGB").save(out_dir / f"{name}_normal.png")
    orm = np.stack([
        np.clip(np.rint(ao * 255.0), 0, 255),
        np.clip(np.rint(rough * 255.0), 0, 255),
        np.clip(np.rint(metal * 255.0), 0, 255),
    ], axis=-1).astype(np.uint8)
    Image.fromarray(orm, mode="RGB").save(out_dir / f"{name}_orm.png")


def make_twill_fabric(out_dir: Path, name: str, base_rgb: Tuple[float, float, float], seed: int, size: int = 512, roughness_base: float = 0.84, grime_amount: float = 0.18, weave_scale: float = 1.0, rip_blood: bool = False) -> None:
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    freq = 64.0 * weave_scale
    twill = 0.5 + 0.5 * np.sin((xx + yy) * (2.0 * math.pi / (size / freq)))
    cross = 0.5 + 0.5 * np.sin((xx - yy * 0.25) * (2.0 * math.pi / (size / (freq * 1.1))))
    weave = 0.65 * twill + 0.35 * cross
    macro = fbm(size, size, seed, octaves=4, base_freq=4)
    micro = fbm(size, size, seed + 17, octaves=3, base_freq=24)
    crevice = fbm(size, size, seed + 33, octaves=5, base_freq=6)
    base = np.array(base_rgb, dtype=np.float32)[None, None, :]
    # Subtle fold shading breakup (not baked lighting, just material dye/wear variation)
    dye_var = 0.88 + 0.20 * macro + 0.06 * (weave - 0.5)
    dust = np.clip((crevice - 0.52) * 2.2, 0.0, 1.0) * grime_amount
    dust_col = np.array([115.0, 106.0, 94.0], dtype=np.float32)[None, None, :]
    albedo = base * dye_var[..., None] * (1.0 - dust[..., None]) + dust_col * dust[..., None]

    # Subtle edge fade / contact darkening on woven fibers
    ao = np.clip(0.86 + 0.14 * weave - 0.10 * dust, 0.55, 1.0)
    rough = np.clip(roughness_base + 0.08 * (macro - 0.5) - 0.06 * (1.0 - weave) + 0.06 * dust - 0.03 * micro, 0.58, 0.98)
    metal = np.zeros((size, size), dtype=np.float32)

    if rip_blood:
        stain_mask = np.clip((fbm(size, size, seed + 99, octaves=5, base_freq=5) - 0.58) * 3.8, 0.0, 1.0)
        grad_top = np.clip(1.0 - yy / (size * 0.72), 0.0, 1.0)
        blood = np.clip(stain_mask * grad_top * 1.6, 0.0, 0.92)
        blood_col = np.array([92.0, 34.0, 32.0], dtype=np.float32)[None, None, :]
        albedo = albedo * (1.0 - blood[..., None]) + blood_col * blood[..., None]
        # Fresh/dried blood has glossy-vs-matte contrast
        rough = rough * (1.0 - blood * 0.55) + 0.34 * blood * 0.55
        ao = np.clip(ao - 0.18 * blood, 0.45, 1.0)

    height = 0.55 * weave + 0.30 * micro + 0.15 * macro
    norm = height_to_normal(height, strength=3.4)
    save_pbr_set(out_dir, name, albedo, rough, metal, ao, norm)


def make_skin(out_dir: Path, name: str, base_rgb: Tuple[float, float, float], seed: int, size: int = 512, stubble: bool = False, infected: bool = False, aged: bool = False) -> None:
    macro = fbm(size, size, seed, octaves=4, base_freq=4)
    pores = fbm(size, size, seed + 11, octaves=4, base_freq=32)
    blush = fbm(size, size, seed + 23, octaves=3, base_freq=3)
    base = np.array(base_rgb, dtype=np.float32)[None, None, :]
    warm_shift = np.array([14.0, -4.0, -8.0], dtype=np.float32)[None, None, :]
    cool_shift = np.array([-8.0, 2.0, 6.0], dtype=np.float32)[None, None, :]
    albedo = base + (macro - 0.5)[..., None] * 18.0 + np.clip(blush - 0.48, 0.0, 0.5)[..., None] * warm_shift * 0.8 + (pores - 0.5)[..., None] * 5.0

    rough = np.clip(0.46 + 0.12 * (macro - 0.5) + 0.06 * (pores - 0.5), 0.34, 0.68)
    if stubble:
        s_noise = fbm(size, size, seed + 41, octaves=4, base_freq=48)
        albedo = albedo - (s_noise[..., None] * 6.5)
    if aged:
        wrinkles = np.abs(np.sin(np.linspace(0, 38 * math.pi, size)[:, None] + macro * 3.0))
        albedo = albedo * (0.94 + 0.06 * wrinkles[..., None]) + cool_shift * 0.4
        rough = np.clip(rough + 0.10, 0.42, 0.78)
    if infected:
        vein = fbm(size, size, seed + 77, octaves=5, base_freq=10)
        bruise = np.clip((vein - 0.55) * 2.8, 0.0, 0.85)
        bruise_col = np.array([76.0, 82.0, 74.0], dtype=np.float32)[None, None, :]
        albedo = albedo * (1.0 - bruise[..., None] * 0.6) + bruise_col * (bruise[..., None] * 0.6)
        rough = np.clip(rough - 0.08 * bruise + 0.05 * macro, 0.28, 0.72)

    ao = np.clip(0.92 + 0.08 * pores, 0.72, 1.0)
    metal = np.zeros((size, size), dtype=np.float32)
    height = 0.65 * pores + 0.35 * macro
    norm = height_to_normal(height, strength=1.5 if not aged else 2.2)
    save_pbr_set(out_dir, name, albedo, rough, metal, ao, norm)


def make_hair(out_dir: Path, name: str, base_rgb: Tuple[float, float, float], seed: int, size: int = 512) -> None:
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    # Anisotropic strand streaks along V
    noise_x = fbm(size, size, seed, octaves=4, base_freq=6)
    strands = 0.5 + 0.5 * np.sin((xx * 0.85 + noise_x * 6.0) * (2.0 * math.pi / 6.0))
    fine = fbm(size, size, seed + 5, octaves=3, base_freq=28)
    base = np.array(base_rgb, dtype=np.float32)[None, None, :]
    albedo = base * (0.76 + 0.42 * strands[..., None] + 0.12 * (fine[..., None] - 0.5))
    rough = np.clip(0.42 + 0.18 * (1.0 - strands) + 0.06 * (fine - 0.5), 0.28, 0.72)
    ao = np.clip(0.75 + 0.25 * strands, 0.55, 1.0)
    metal = np.zeros((size, size), dtype=np.float32)
    norm = height_to_normal(0.75 * strands + 0.25 * fine, strength=3.6)
    save_pbr_set(out_dir, name, albedo, rough, metal, ao, norm)


def make_floral_dobo(out_dir: Path, name: str, seed: int = 301, size: int = 512) -> None:
    """Traditional Southern Vietnamese muted plum patterned home blouse (đồ bộ)."""
    img = Image.new("RGB", (size, size), (94, 62, 74))
    draw = ImageDraw.Draw(img)
    rng = np.random.default_rng(seed)
    for _ in range(95):
        cx = int(rng.integers(0, size))
        cy = int(rng.integers(0, size))
        r = int(rng.integers(6, 13))
        petal_col = (146, 108, 118) if rng.random() > 0.35 else (126, 130, 108)
        for p in range(5):
            ang = p * 2.0 * math.pi / 5.0
            px = cx + int(math.cos(ang) * r * 0.75)
            py = cy + int(math.sin(ang) * r * 0.75)
            draw.ellipse([px - 4, py - 4, px + 4, py + 4], fill=petal_col)
        draw.ellipse([cx - 3, cy - 3, cx + 3, cy + 3], fill=(176, 154, 120))
    arr = np.asarray(img.filter(ImageFilter.GaussianBlur(radius=0.4)), dtype=np.float32)
    macro = fbm(size, size, seed + 9, octaves=4, base_freq=4)
    arr *= (0.90 + 0.16 * macro[..., None])
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    weave = 0.5 + 0.5 * np.sin(xx * 0.8) * np.sin(yy * 0.8)
    rough = np.clip(0.56 + 0.12 * (macro - 0.5), 0.42, 0.76)
    metal = np.zeros((size, size), dtype=np.float32)
    ao = np.clip(0.90 + 0.10 * weave, 0.75, 1.0)
    norm = height_to_normal(weave * 0.6 + macro * 0.4, strength=1.8)
    save_pbr_set(out_dir, name, arr, rough, metal, ao, norm)


def make_metal(out_dir: Path, name: str, base_rgb: Tuple[float, float, float], seed: int, size: int = 512, roughness_base: float = 0.32, brushed: bool = True, grime: float = 0.12) -> None:
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    macro = fbm(size, size, seed, octaves=4, base_freq=5)
    scratches = fbm(size, size, seed + 13, octaves=3, base_freq=24)
    if brushed:
        streak = fbm(size // 8, size, seed + 29, octaves=3, base_freq=4)
        streak_img = Image.fromarray((streak * 255).astype(np.uint8), mode="L").resize((size, size), Image.BILINEAR)
        brush = np.asarray(streak_img, dtype=np.float32) / 255.0
    else:
        brush = macro
    base = np.array(base_rgb, dtype=np.float32)[None, None, :]
    albedo = base * (0.90 + 0.16 * brush[..., None] + 0.05 * (scratches[..., None] - 0.5))
    grime_mask = np.clip((macro - 0.62) * 2.5, 0.0, 1.0) * grime
    # Where grime covers metal, reduce BOTH metallic and base color reflectance to avoid white-edge fringe
    albedo = albedo * (1.0 - grime_mask[..., None] * 0.45) + np.array([72.0, 66.0, 58.0])[None, None, :] * (grime_mask[..., None] * 0.45)
    metal = np.where(grime_mask > 0.38, 0.0, 1.0).astype(np.float32)
    rough = np.clip(roughness_base + 0.16 * (brush - 0.5) + 0.25 * grime_mask + 0.08 * (scratches - 0.5), 0.14, 0.85)
    ao = np.clip(0.90 + 0.10 * scratches - 0.18 * grime_mask, 0.55, 1.0)
    norm = height_to_normal(0.65 * brush + 0.35 * scratches, strength=1.9)
    save_pbr_set(out_dir, name, albedo, rough, metal, ao, norm, is_metal=True)


def make_painted_prop(out_dir: Path, name: str, base_rgb: Tuple[float, float, float], seed: int, size: int = 512, roughness_base: float = 0.46, chip_amount: float = 0.12, grime_amount: float = 0.20, label_text: str = "") -> None:
    macro = fbm(size, size, seed, octaves=4, base_freq=4)
    micro = fbm(size, size, seed + 19, octaves=4, base_freq=18)
    grime = np.clip((fbm(size, size, seed + 37, octaves=5, base_freq=6) - 0.50) * 2.2, 0.0, 1.0) * grime_amount
    base = np.array(base_rgb, dtype=np.float32)[None, None, :]
    albedo = base * (0.90 + 0.16 * macro[..., None] + 0.05 * (micro[..., None] - 0.5))
    # Oil / dust grime contrast: dusty matte patches mixed with subtle darker grease
    grease_col = np.array([58.0, 50.0, 44.0], dtype=np.float32)[None, None, :]
    albedo = albedo * (1.0 - grime[..., None]) + grease_col * grime[..., None]

    # Subtle edge paint chips exposing darker substrate
    chips = np.clip((micro - (0.86 - chip_amount * 0.25)) * 12.0, 0.0, 1.0)
    albedo = albedo * (1.0 - chips[..., None] * 0.6) + np.array([148.0, 146.0, 142.0])[None, None, :] * (chips[..., None] * 0.6)
    metal = (chips > 0.6).astype(np.float32) * (1.0 if "can" not in name.lower() else 0.0)
    rough = np.clip(roughness_base + 0.14 * (macro - 0.5) + 0.22 * grime - 0.12 * chips, 0.22, 0.90)
    ao = np.clip(0.88 + 0.12 * micro - 0.22 * grime, 0.50, 1.0)

    if label_text:
        img = Image.fromarray(np.clip(np.rint(albedo), 30, 240).astype(np.uint8), mode="RGB")
        draw = ImageDraw.Draw(img)
        if label_text == "MEDKIT":
            cx, cy = size // 2, size // 2
            draw.rectangle([cx - 64, cy - 22, cx + 64, cy + 22], fill=(178, 48, 44))
            draw.rectangle([cx - 22, cy - 64, cx + 22, cy + 64], fill=(178, 48, 44))
        elif label_text == "BEER":
            draw.rectangle([0, size // 3, size, 2 * size // 3], fill=(42, 92, 66))
            draw.rectangle([0, size // 3 + 12, size, size // 3 + 22], fill=(198, 168, 92))
            draw.rectangle([0, 2 * size // 3 - 22, size, 2 * size // 3 - 12], fill=(198, 168, 92))
        elif label_text == "WATER":
            draw.rectangle([0, int(size * 0.36), size, int(size * 0.64)], fill=(52, 118, 172))
            draw.rectangle([0, int(size * 0.60), size, int(size * 0.64)], fill=(214, 224, 232))
        elif label_text == "PCCC":
            draw.rectangle([size // 6, int(size * 0.35), 5 * size // 6, int(size * 0.68)], fill=(212, 206, 192))
            draw.rectangle([size // 6 + 14, int(size * 0.39), 5 * size // 6 - 14, int(size * 0.46)], fill=(166, 46, 42))
            draw.rectangle([size // 6 + 18, int(size * 0.50), 5 * size // 6 - 48, int(size * 0.53)], fill=(56, 56, 58))
            draw.rectangle([size // 6 + 18, int(size * 0.56), 5 * size // 6 - 24, int(size * 0.59)], fill=(56, 56, 58))
        elif label_text == "MAP":
            draw.rectangle([0, 0, size, size], fill=(208, 198, 174))
            for k in range(1, 8):
                draw.line([(0, k * size // 8), (size, k * size // 8)], fill=(168, 160, 140), width=2)
                draw.line([(k * size // 8, 0), (k * size // 8, size)], fill=(168, 160, 140), width=2)
            # River & arterial roads hint
            draw.polygon([(0, int(size * 0.72)), (size, int(size * 0.54)), (size, int(size * 0.66)), (0, int(size * 0.84))], fill=(104, 134, 148))
            draw.line([(int(size * 0.14), int(size * 0.18)), (int(size * 0.52), int(size * 0.46)), (int(size * 0.84), int(size * 0.28))], fill=(168, 66, 54), width=5)
            draw.ellipse([int(size * 0.50) - 9, int(size * 0.44) - 9, int(size * 0.50) + 9, int(size * 0.44) + 9], outline=(168, 48, 42), width=3)
        albedo = np.asarray(img, dtype=np.float32)

    norm = height_to_normal(0.55 * micro + 0.30 * macro - 0.15 * chips, strength=2.2)
    save_pbr_set(out_dir, name, albedo, rough, metal, ao, norm)


def make_leather_rubber(out_dir: Path, name: str, base_rgb: Tuple[float, float, float], seed: int, size: int = 512, roughness_base: float = 0.64, tread: bool = False) -> None:
    macro = fbm(size, size, seed, octaves=4, base_freq=5)
    grain = fbm(size, size, seed + 21, octaves=4, base_freq=28)
    base = np.array(base_rgb, dtype=np.float32)[None, None, :]
    albedo = base * (0.86 + 0.24 * macro[..., None] + 0.06 * (grain[..., None] - 0.5))
    rough = np.clip(roughness_base + 0.16 * (macro - 0.5) + 0.08 * (grain - 0.5), 0.38, 0.94)
    ao = np.clip(0.84 + 0.16 * grain, 0.55, 1.0)
    h = 0.6 * grain + 0.4 * macro
    if tread:
        yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
        ribs = np.where((np.sin(yy * 2.0 * math.pi / 24.0) > 0.0), 1.0, 0.25)
        h = 0.7 * ribs + 0.3 * grain
        ao = np.clip(ao * (0.72 + 0.28 * ribs), 0.45, 1.0)
    metal = np.zeros((size, size), dtype=np.float32)
    norm = height_to_normal(h, strength=3.0 if tread else 2.0)
    save_pbr_set(out_dir, name, albedo, rough, metal, ao, norm)


def make_wood_grain(out_dir: Path, name: str, base_rgb: Tuple[float, float, float], seed: int, size: int = 512) -> None:
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    warp = fbm(size, size, seed, octaves=4, base_freq=4)
    rings = 0.5 + 0.5 * np.sin((xx * 0.18 + warp * 9.0) * 2.0 * math.pi / 8.0)
    fine = fbm(size, size, seed + 7, octaves=3, base_freq=24)
    base = np.array(base_rgb, dtype=np.float32)[None, None, :]
    albedo = base * (0.80 + 0.32 * rings[..., None] + 0.08 * (fine[..., None] - 0.5))
    rough = np.clip(0.58 + 0.16 * (1.0 - rings) + 0.06 * (fine - 0.5), 0.38, 0.85)
    ao = np.clip(0.86 + 0.14 * rings, 0.60, 1.0)
    metal = np.zeros((size, size), dtype=np.float32)
    norm = height_to_normal(0.65 * rings + 0.35 * fine, strength=2.4)
    save_pbr_set(out_dir, name, albedo, rough, metal, ao, norm)


def generate_all(out_dir: Path) -> None:
    out_dir.mkdir(parents=True, exist_ok=True)
    # Character skins
    make_skin(out_dir, "skin_thien", (192, 146, 118), seed=101, stubble=True)
    make_skin(out_dir, "skin_my", (206, 162, 134), seed=102)
    make_skin(out_dir, "skin_basau", (184, 144, 118), seed=103, aged=True)
    make_skin(out_dir, "skin_infected", (134, 138, 126), seed=104, infected=True)
    make_skin(out_dir, "skin_infected_dark", (118, 122, 110), seed=105, infected=True)

    # Hair
    make_hair(out_dir, "hair_dark", (44, 40, 38), seed=111)
    make_hair(out_dir, "hair_silver", (166, 164, 160), seed=112)
    make_hair(out_dir, "hair_infected", (56, 52, 48), seed=113)

    # Thiên fabrics
    make_twill_fabric(out_dir, "fabric_olive_shirt", (92, 92, 74), seed=201, roughness_base=0.86, grime_amount=0.22)
    make_twill_fabric(out_dir, "fabric_charcoal_tee", (68, 70, 68), seed=202, roughness_base=0.90, grime_amount=0.16, weave_scale=1.4)
    make_twill_fabric(out_dir, "fabric_cargo_pants", (54, 56, 52), seed=203, roughness_base=0.86, grime_amount=0.24)
    make_twill_fabric(out_dir, "fabric_canvas_dark", (58, 62, 68), seed=204, roughness_base=0.88, grime_amount=0.30, weave_scale=0.85)

    # Mỹ fabrics
    make_twill_fabric(out_dir, "fabric_terracotta", (142, 86, 68), seed=211, roughness_base=0.84, grime_amount=0.24)
    make_twill_fabric(out_dir, "fabric_olive_tee", (128, 128, 108), seed=212, roughness_base=0.88, grime_amount=0.18, weave_scale=1.4)
    make_twill_fabric(out_dir, "fabric_canvas_olive", (104, 96, 78), seed=213, roughness_base=0.88, grime_amount=0.28, weave_scale=0.85)
    make_twill_fabric(out_dir, "fabric_slim_pants", (56, 58, 62), seed=214, roughness_base=0.84, grime_amount=0.20)

    # Bà Sáu fabrics
    make_floral_dobo(out_dir, "fabric_basau_dobo", seed=301)
    make_twill_fabric(out_dir, "fabric_silk_black", (42, 42, 46), seed=302, roughness_base=0.58, grime_amount=0.06, weave_scale=1.6)

    # Infected outfits
    make_twill_fabric(out_dir, "fabric_office_shirt", (146, 162, 178), seed=311, roughness_base=0.84, grime_amount=0.28, rip_blood=True)
    make_twill_fabric(out_dir, "fabric_tie_red", (118, 48, 48), seed=312, roughness_base=0.66, grime_amount=0.22, rip_blood=True)
    make_twill_fabric(out_dir, "fabric_resident_tee", (134, 126, 114), seed=313, roughness_base=0.88, grime_amount=0.32, rip_blood=True)
    make_twill_fabric(out_dir, "fabric_worker_vest", (184, 146, 48), seed=314, roughness_base=0.72, grime_amount=0.35, rip_blood=True)
    make_twill_fabric(out_dir, "fabric_worker_navy", (54, 68, 88), seed=315, roughness_base=0.86, grime_amount=0.34, rip_blood=True)

    # Leather, rubber, metals
    make_leather_rubber(out_dir, "leather_boot_dark", (58, 52, 48), seed=401, roughness_base=0.56)
    make_leather_rubber(out_dir, "rubber_sole", (44, 44, 46), seed=402, roughness_base=0.86, tread=True)
    make_leather_rubber(out_dir, "rubber_hose", (46, 46, 48), seed=403, roughness_base=0.76)
    make_metal(out_dir, "metal_steel_brushed", (206, 208, 212), seed=501, roughness_base=0.26, brushed=True, grime=0.14)
    make_metal(out_dir, "metal_dark_gunmetal", (182, 184, 188), seed=502, roughness_base=0.40, brushed=True, grime=0.22)
    make_metal(out_dir, "metal_brass", (214, 186, 122), seed=503, roughness_base=0.30, brushed=False, grime=0.18)

    # Weapons & props (Adobe calibrated!)
    make_painted_prop(out_dir, "prop_canxang_red", (166, 52, 44), seed=601, roughness_base=0.52, chip_amount=0.14, grime_amount=0.26)
    make_painted_prop(out_dir, "prop_pccc_red", (158, 44, 40), seed=602, roughness_base=0.36, chip_amount=0.16, grime_amount=0.18, label_text="PCCC")
    make_painted_prop(out_dir, "prop_medkit_white", (208, 204, 196), seed=603, roughness_base=0.44, chip_amount=0.10, grime_amount=0.14, label_text="MEDKIT")
    make_painted_prop(out_dir, "prop_beer_can", (192, 194, 196), seed=604, roughness_base=0.26, chip_amount=0.05, grime_amount=0.12, label_text="BEER")
    make_painted_prop(out_dir, "prop_water_label", (188, 208, 224), seed=605, roughness_base=0.34, chip_amount=0.04, grime_amount=0.08, label_text="WATER")
    make_painted_prop(out_dir, "prop_crowbar_blue", (62, 82, 112), seed=606, roughness_base=0.46, chip_amount=0.38, grime_amount=0.28)
    make_painted_prop(out_dir, "prop_castiron", (54, 54, 56), seed=607, roughness_base=0.42, chip_amount=0.08, grime_amount=0.32)
    make_painted_prop(out_dir, "prop_map_paper", (208, 198, 174), seed=608, roughness_base=0.88, chip_amount=0.0, grime_amount=0.14, label_text="MAP")
    make_painted_prop(out_dir, "prop_flashlight_body", (56, 58, 60), seed=609, roughness_base=0.38, chip_amount=0.18, grime_amount=0.16)
    make_painted_prop(out_dir, "prop_mop_head", (194, 186, 170), seed=610, roughness_base=0.92, chip_amount=0.0, grime_amount=0.28)
    make_twill_fabric(out_dir, "prop_bandage_gauze", (218, 212, 200), seed=611, roughness_base=0.90, grime_amount=0.06, weave_scale=1.8)
    make_wood_grain(out_dir, "prop_wood_handle", (112, 74, 48), seed=612)
    print(f"Generated PBR sets in {out_dir}")


if __name__ == "__main__":
    target = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/vcl_pbr_tex")
    generate_all(target)
