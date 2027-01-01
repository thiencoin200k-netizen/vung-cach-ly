#!/usr/bin/env node
/**
 * Build all 6 articulated 40-joint skinned character GLBs + glTFast .meta files
 * into Assets/VungCachLy/Art/Characters/ for Unity 6 (glTFast 6.21.0, Legacy Animation).
 *
 * Characters generated:
 *   1. My-v1-SoftMotion.glb   (1.53 m, 6 clips: Idle/Walk/Run/CrouchIdle/CrouchWalk/Jump)
 *   2. My-FPS-Arms.glb        (eye origin, Root.T=(0,-1.420,-0.040), 5 clips: FP_Idle/FP_Walk/FP_Run/FP_Hold/FP_Push)
 *   3. Zombie-Office.glb      (1.75 m, Day 1-2 VN office worker, 6 clips: Idle/Shamble/Chase/Attack/Stagger/Down)
 *   4. Zombie-Worker.glb      (1.78 m, Day 1-2 VN security/maintenance, 6 clips: Idle/Shamble/Chase/Attack/Stagger/Down)
 *   5. Zombie-Resident.glb    (1.58 m, Day 1-2 VN resident, 6 clips: Idle/Shamble/Chase/Attack/Stagger/Down)
 *   6. BaSau-Silhouette.glb   (1.50 m, elderly VN woman, no glasses, 2 clips: Idle/Knock)
 *
 * Pipeline:
 *   - Inline Python 3 + Pillow generates procedural painterly PBR PNG textures into os.tmpdir().
 *   - Raw PNG bytes are embedded directly into GLB BIN chunks (zero external URIs).
 *   - Temp PNG directory is always removed in a finally block.
 *   - Run with THREE_NM or NODE_PATH pointing to the external node_modules containing three@0.170.0.
 *
 * Coordinate convention (matching Thien-v3-SoftMotion.glb & Thien-FPS-Arms.glb):
 *   - Character faces glTF +Z (Unity +Z).
 *   - glTF +X = character Left (.L); glTF -X = character Right (.R).
 *   - Y = 0 at sole bottom for full-body characters; eye origin (0,0,0) for My-FPS-Arms.
 *   - Plane/canvas UV flip: v_gltf = 1 - v_math so image top row (y=0) maps to v=0.
 */

import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import crypto from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { createRequire } from 'node:module';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const ROOT = path.resolve(__dirname, '..');
const OUT_DIR = path.join(ROOT, 'Assets/VungCachLy/Art/Characters');
const OUT_DIR_META = OUT_DIR + '.meta';
const GLTFAST_IMPORTER_GUID = '715df9372183c47e389bb6e19fbc3b52';

const require = createRequire(import.meta.url);
function resolveThreePath() {
  if (process.env.THREE_NM) return path.join(process.env.THREE_NM, 'three/build/three.module.js');
  try {
    return require.resolve('three/build/three.module.js');
  } catch {
    if (process.env.NODE_PATH) {
      for (const p of process.env.NODE_PATH.split(path.delimiter)) {
        const cand = path.join(p, 'three/build/three.module.js');
        if (fs.existsSync(cand)) return cand;
      }
    }
    throw new Error('Could not resolve three/build/three.module.js. Set NODE_PATH or THREE_NM.');
  }
}
const THREE = await import(pathToFileURL(resolveThreePath()).href);

// ============================================================================
// 1. Exact 40-joint contract matching Thien-v3-SoftMotion.glb [0..39]
// ============================================================================
const JOINT_NAMES = [
  'Root',        // 0
  'Hips',        // 1
  'Spine',       // 2
  'Chest',       // 3
  'Clavicle.L',  // 4
  'UpperArm.L',  // 5
  'Forearm.L',   // 6
  'Hand.L',      // 7
  'Finger101.L', // 8
  'Finger102.L', // 9
  'Finger201.L', // 10
  'Finger202.L', // 11
  'Finger301.L', // 12
  'Finger302.L', // 13
  'Finger401.L', // 14
  'Finger402.L', // 15
  'Thumb01.L',   // 16
  'Thumb02.L',   // 17
  'Clavicle.R',  // 18
  'UpperArm.R',  // 19
  'Forearm.R',   // 20
  'Hand.R',      // 21
  'Finger101.R', // 22
  'Finger102.R', // 23
  'Finger201.R', // 24
  'Finger202.R', // 25
  'Finger301.R', // 26
  'Finger302.R', // 27
  'Finger401.R', // 28
  'Finger402.R', // 29
  'Thumb01.R',   // 30
  'Thumb02.R',   // 31
  'Neck',        // 32
  'Head',        // 33
  'Thigh.L',     // 34
  'Shin.L',      // 35
  'Foot.L',      // 36
  'Thigh.R',     // 37
  'Shin.R',      // 38
  'Foot.R',      // 39
];

const J = Object.fromEntries(JOINT_NAMES.map((n, i) => [n, i]));

const JOINT_PARENT = [
  -1, // 0 Root
  0,  // 1 Hips
  1,  // 2 Spine
  2,  // 3 Chest
  3,  // 4 Clavicle.L
  4,  // 5 UpperArm.L
  5,  // 6 Forearm.L
  6,  // 7 Hand.L
  7,  // 8 Finger101.L
  8,  // 9 Finger102.L
  7,  // 10 Finger201.L
  10, // 11 Finger202.L
  7,  // 12 Finger301.L
  12, // 13 Finger302.L
  7,  // 14 Finger401.L
  14, // 15 Finger402.L
  7,  // 16 Thumb01.L
  16, // 17 Thumb02.L
  3,  // 18 Clavicle.R
  18, // 19 UpperArm.R
  19, // 20 Forearm.R
  20, // 21 Hand.R
  21, // 22 Finger101.R
  22, // 23 Finger102.R
  21, // 24 Finger201.R
  24, // 25 Finger202.R
  21, // 26 Finger301.R
  26, // 27 Finger302.R
  21, // 28 Finger401.R
  28, // 29 Finger402.R
  21, // 30 Thumb01.R
  30, // 31 Thumb02.R
  3,  // 32 Neck
  32, // 33 Head
  1,  // 34 Thigh.L
  34, // 35 Shin.L
  35, // 36 Foot.L
  1,  // 37 Thigh.R
  37, // 38 Shin.R
  38, // 39 Foot.R
];

// ============================================================================
// 2. Inline Python Pillow Procedural Painterly PBR Texture Generator
// ============================================================================
const PYTHON_TEX_SCRIPT = String.raw`
import os, sys, math, random
from PIL import Image, ImageDraw, ImageFilter

out = sys.argv[1]
os.makedirs(out, exist_ok=True)

def clamp8(v):
    return 0 if v < 0 else (255 if v > 255 else int(v))

def lerp(a, b, t):
    return a + (b - a) * t

def lerp_rgb(c1, c2, t):
    return (clamp8(lerp(c1[0], c2[0], t)), clamp8(lerp(c1[1], c2[1], t)), clamp8(lerp(c1[2], c2[2], t)))

def hash2(x, y, seed):
    n = (x * 374761393 + y * 668265263 + seed * 1442695041) & 0xFFFFFFFF
    n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((n ^ (n >> 16)) & 0xFFFF) / 65535.0

def make_noise(w, h, seed, scale=1, amp=1.0):
    gw = max(2, w // scale)
    gh = max(2, h // scale)
    grid = Image.new('L', (gw, gh))
    px = grid.load()
    for y in range(gh):
        for x in range(gw):
            px[x, y] = clamp8(128 + (hash2(x, y, seed) - 0.5) * 255 * amp)
    return grid.resize((w, h), Image.BILINEAR)

def add_grain(img, seed, strength=8, scale=2):
    n = make_noise(img.width, img.height, seed, scale=scale, amp=1.0)
    ip = img.load()
    np = n.load()
    for y in range(img.height):
        for x in range(img.width):
            r, g, b = ip[x, y]
            d = (np[x, y] - 128) / 128.0 * strength
            ip[x, y] = (clamp8(r + d), clamp8(g + d), clamp8(b + d))
    return img

def draw_blood_splatter(draw, mr_draw, rng, cx, cy, size, drips=3, alpha_dark=1.0):
    # Outer brownish-crimson smear
    for _ in range(int(6 + size * 0.14)):
        ox = rng.uniform(-size * 0.7, size * 0.7)
        oy = rng.uniform(-size * 0.55, size * 0.55)
        rx = rng.uniform(size * 0.12, size * 0.52)
        ry = rng.uniform(size * 0.12, size * 0.44)
        col = (clamp8(rng.randint(82, 118) * alpha_dark), clamp8(rng.randint(10, 22) * alpha_dark), clamp8(rng.randint(12, 24) * alpha_dark), rng.randint(115, 200))
        draw.ellipse((cx + ox - rx, cy + oy - ry, cx + ox + rx, cy + oy + ry), fill=col)
        if mr_draw:
            mr_draw.ellipse((cx + ox - rx*0.8, cy + oy - ry*0.8, cx + ox + rx*0.8, cy + oy + ry*0.8), fill=(0, 82, 0, 180))
    # Darker coagulated wet core
    for _ in range(4):
        ox = rng.uniform(-size * 0.35, size * 0.35)
        oy = rng.uniform(-size * 0.3, size * 0.3)
        rx = rng.uniform(size * 0.14, size * 0.32)
        ry = rng.uniform(size * 0.12, size * 0.28)
        col = (clamp8(rng.randint(48, 72) * alpha_dark), clamp8(rng.randint(6, 12) * alpha_dark), clamp8(rng.randint(8, 14) * alpha_dark), rng.randint(180, 235))
        draw.ellipse((cx + ox - rx, cy + oy - ry, cx + ox + rx, cy + oy + ry), fill=col)
        if mr_draw:
            mr_draw.ellipse((cx + ox - rx, cy + oy - ry, cx + ox + rx, cy + oy + ry), fill=(0, 62, 0, 220))
    # Gravity drips
    for _ in range(drips):
        dx = cx + rng.uniform(-size * 0.45, size * 0.45)
        dy0 = cy + rng.uniform(0, size * 0.25)
        length = rng.uniform(size * 0.45, size * 1.65)
        w = rng.uniform(2.0, max(3.5, size * 0.14))
        col = (clamp8(rng.randint(60, 96) * alpha_dark), rng.randint(7, 15), rng.randint(9, 17), rng.randint(155, 225))
        draw.rounded_rectangle((dx - w/2, dy0, dx + w/2, dy0 + length), radius=w/2, fill=col)
        if mr_draw:
            mr_draw.rounded_rectangle((dx - w/2, dy0, dx + w/2, dy0 + length), radius=w/2, fill=(0, 68, 0, 200))

def make_face_atlas(name, base_rgb, shadow_rgb, hi_rgb, hair_edge_rgb, style):
    W, H = 512, 512
    img = Image.new('RGB', (W, H), base_rgb)
    px = img.load()
    # Base cylindrical shading matching Thien painterly style:
    # u = 0.5 is front (+Z nose), u=0.25 left ear, u=0.75 right ear, u=0/1 back
    for y in range(H):
        v = y / (H - 1)
        for x in range(W):
            u = x / (W - 1)
            front = max(0.0, math.cos((u - 0.5) * math.tau))
            side = abs(math.sin((u - 0.5) * math.tau))
            # Soft painterly top-front key, jaw/under-chin AO
            shade = 0.35 + 0.55 * front - 0.22 * side
            if v > 0.78:
                shade -= (v - 0.78) * 1.6
            if v < 0.22:
                shade -= (0.22 - v) * 0.5
            # Slight warm forehead/cheekbone lift
            cheek = math.exp(-((v - 0.55)/0.14)**2) * (math.exp(-((u - 0.43)/0.055)**2) + math.exp(-((u - 0.57)/0.055)**2))
            if shade >= 0.5:
                col = lerp_rgb(base_rgb, hi_rgb, min(1.0, (shade - 0.5) * 1.4))
            else:
                col = lerp_rgb(shadow_rgb, base_rgb, max(0.0, shade * 2.0))
            if style == 'my' and cheek > 0.05:
                col = lerp_rgb(col, (226, 134, 118), cheek * 0.28)
            elif style in ('z_office', 'z_worker', 'z_res') and cheek > 0.05:
                col = lerp_rgb(col, (104, 88, 96), cheek * 0.38)
            elif style == 'basau' and cheek > 0.05:
                col = lerp_rgb(col, (192, 134, 122), cheek * 0.16)
            px[x, y] = col

    img = add_grain(img, seed=hash(name) & 0xFFFF, strength=7 if 'z_' in style else 5, scale=3)
    overlay = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(overlay)
    mr = Image.new('RGB', (W, H), (0, 185, 0))
    mrd = ImageDraw.Draw(mr)
    rng = random.Random(hash(name) & 0xFFFF)

    # Subtle hairline & back-of-head hair blending behind ears
    d.rectangle((0, 0, W, int(H * 0.24)), fill=hair_edge_rgb + (235,))
    d.rectangle((0, 0, int(W * 0.24), int(H * 0.68)), fill=hair_edge_rgb + (215,))
    d.rectangle((int(W * 0.76), 0, W, int(H * 0.68)), fill=hair_edge_rgb + (215,))
    # Smooth sideburn taper
    d.polygon([(0, H*0.64), (W*0.24, H*0.64), (W*0.27, H*0.76), (0, H*0.76)], fill=hair_edge_rgb + (185,))
    d.polygon([(W, H*0.64), (W*0.76, H*0.64), (W*0.73, H*0.76), (W, H*0.76)], fill=hair_edge_rgb + (185,))
    # Forehead hairline arc
    d.chord((W*0.20, -H*0.02, W*0.80, H*0.34), start=0, end=180, fill=hair_edge_rgb + (230,))

    # Soft painterly facial contour (nose bridge, eye sockets, jaw shadow)
    cx = W * 0.50
    eye_y = H * 0.49
    eye_dx = W * 0.068
    is_z = style.startswith('z_')

    # Eye socket shading
    sock_col = (58, 44, 52, 130) if is_z else ((124, 86, 72, 68) if style == 'basau' else (152, 102, 82, 42))
    for s in (-1, 1):
        ex = cx + s * eye_dx
        d.ellipse((ex - 26, eye_y - 18, ex + 26, eye_y + (24 if is_z else 15)), fill=sock_col)
        if is_z:
            # Bruised sunken eye bags
            d.arc((ex - 24, eye_y - 6, ex + 24, eye_y + 26), 10, 170, fill=(44, 30, 38, 175), width=4)
            d.ellipse((ex - 18, eye_y + 6, ex + 18, eye_y + 20), fill=(68, 48, 56, 120))

    # Nose bridge shadow & tip highlight + nostrils
    n_shad = lerp_rgb(shadow_rgb, (60, 40, 35), 0.35) + (110,)
    d.line((cx - 10, eye_y - 6, cx - 8, H * 0.62), fill=n_shad, width=5)
    d.line((cx + 10, eye_y - 6, cx + 8, H * 0.62), fill=n_shad, width=4)
    d.ellipse((cx - 7, H * 0.51, cx + 7, H * 0.60), fill=hi_rgb + (100,))
    d.ellipse((cx - 9, H * 0.62, cx + 9, H * 0.648), fill=n_shad)
    d.ellipse((cx - 11, H * 0.628, cx - 3, H * 0.644), fill=(52, 34, 30, 185))
    d.ellipse((cx + 3, H * 0.628, cx + 11, H * 0.644), fill=(52, 34, 30, 185))

    # Subtle cheekbone & jaw shading
    d.polygon([(W*0.29, H*0.64), (cx - 42, H*0.76), (cx, H*0.81), (cx + 42, H*0.76), (W*0.71, H*0.64), (W*0.71, H*0.86), (W*0.29, H*0.86)], fill=shadow_rgb + (62,))
    d.arc((cx - 26, H*0.76, cx + 26, H*0.82), 195, 345, fill=shadow_rgb + (115,), width=3)

    # Eyes
    for s in (-1, 1):
        ex = cx + s * eye_dx
        ew = 17 if style == 'my' else (15 if style == 'basau' else 16)
        eh = 10.5 if style == 'my' else (7.5 if style == 'basau' else 9.5)
        sclera = (212, 204, 186, 250) if is_z else (238, 232, 224, 255)
        d.ellipse((ex - ew, eye_y - eh, ex + ew, eye_y + eh), fill=sclera)
        if is_z:
            # Bloodshot tiny corner veins
            d.line((ex - ew + 1, eye_y, ex - 6, eye_y + 1), fill=(158, 36, 36, 175), width=1)
            d.line((ex + ew - 1, eye_y - 1, ex + 6, eye_y + 1), fill=(158, 36, 36, 175), width=1)
        iris_col = (186, 178, 162, 255) if is_z else ((42, 28, 22, 255) if style == 'my' else (48, 36, 30, 255))
        ir = 8.5 if style == 'my' else 7.2
        d.ellipse((ex - ir, eye_y - ir, ex + ir, eye_y + ir), fill=iris_col)
        pupil_r = 3.2 if is_z else 4.2
        d.ellipse((ex - pupil_r, eye_y - pupil_r, ex + pupil_r, eye_y + pupil_r), fill=(18, 12, 12, 255))
        if not is_z:
            d.ellipse((ex - 3.5, eye_y - 4.2, ex - 0.5, eye_y - 1.2), fill=(250, 248, 245, 235))
        # Upper lash / eyelid crease
        d.arc((ex - ew - 2, eye_y - eh - 2, ex + ew + 2, eye_y + eh + 2), 185, 355, fill=(24, 18, 18, 255), width=4 if style == 'my' else 3)
        d.arc((ex - ew - 1, eye_y - eh - 8, ex + ew + 1, eye_y + eh - 2), 195, 345, fill=shadow_rgb + (155,), width=2)
        if style == 'basau':
            # Gentle crow's feet lines
            d.line((ex + s*(ew+2), eye_y - 3, ex + s*(ew+11), eye_y - 7), fill=shadow_rgb + (135,), width=2)
            d.line((ex + s*(ew+2), eye_y + 2, ex + s*(ew+12), eye_y + 4), fill=shadow_rgb + (120,), width=2)

    # Eyebrows (expressive!)
    brow_col = (148, 146, 150, 235) if style == 'basau' else ((34, 24, 22, 245) if style == 'my' else (28, 22, 22, 235))
    brow_w = 5 if style == 'z_worker' else 4
    for s in (-1, 1):
        ex = cx + s * eye_dx
        if style == 'my':
            pts = [(ex - s*19, eye_y - 23), (ex + s*2, eye_y - 27), (ex + s*21, eye_y - 20)]
        elif style == 'basau':
            # Worried inner-raised brows
            pts = [(ex - s*18, eye_y - 26), (ex + s*2, eye_y - 21), (ex + s*20, eye_y - 16)]
        else:
            # Tense/furrowed zombie brows
            pts = [(ex - s*18, eye_y - 16), (ex + s*2, eye_y - 22), (ex + s*21, eye_y - 25)]
        d.line(pts, fill=brow_col, width=brow_w, joint='curve')

    # Mouth / Lips
    my = H * 0.708
    if style == 'my':
        d.polygon([(cx - 19, my), (cx - 7, my - 5), (cx, my - 3), (cx + 7, my - 5), (cx + 19, my), (cx + 8, my + 7), (cx - 8, my + 7)], fill=(176, 98, 92, 235))
        d.line((cx - 19, my, cx, my + 1, cx + 19, my), fill=(98, 48, 46, 220), width=2)
        d.ellipse((cx - 6, my + 2, cx + 6, my + 5), fill=(214, 138, 128, 150))
    elif style == 'basau':
        d.polygon([(cx - 18, my + 1), (cx - 6, my - 3), (cx + 6, my - 3), (cx + 18, my + 1), (cx + 7, my + 6), (cx - 7, my + 6)], fill=(144, 98, 96, 210))
        d.line((cx - 19, my + 2, cx, my - 1, cx + 19, my + 2), fill=(86, 54, 52, 220), width=2)
        # Forehead worry lines + nasolabial folds + neck lines
        for yy in (H*0.34, H*0.375):
            d.arc((cx - 34, yy - 6, cx + 34, yy + 10), 200, 340, fill=shadow_rgb + (125,), width=2)
        d.line((cx - 18, H*0.60, cx - 28, H*0.73), fill=shadow_rgb + (120,), width=2)
        d.line((cx + 18, H*0.60, cx + 28, H*0.73), fill=shadow_rgb + (120,), width=2)
    else:
        # Parted bruised snarling zombie mouth
        d.ellipse((cx - 21, my - 7, cx + 21, my + 11), fill=(76, 36, 40, 235))
        d.ellipse((cx - 17, my - 3, cx + 17, my + 7), fill=(28, 10, 12, 250))
        # Subtle off-white upper teeth hint
        d.rectangle((cx - 12, my - 3, cx + 12, my + 1), fill=(198, 186, 162, 225))
        for tx in (-8, -4, 0, 4, 8):
            d.line((cx + tx, my - 3, cx + tx, my + 1), fill=(52, 34, 30, 180), width=1)
        if style == 'z_worker':
            # Heavy jawline stubble
            for _ in range(950):
                sx = rng.uniform(cx - 56, cx + 56)
                sy = rng.uniform(H * 0.63, H * 0.85)
                if ((sx - cx)/56)**2 + ((sy - H*0.71)/(0.14*H))**2 < 1.0:
                    d.point((sx, sy), fill=(48, 42, 38, rng.randint(60, 130)))
        # Fresh dark crimson blood smears around mouth, chin, and neck!
        draw_blood_splatter(d, mrd, rng, cx + 2, my + 10, 20, drips=4)
        draw_blood_splatter(d, mrd, rng, cx - 18, my + 4, 11, drips=2)
        draw_blood_splatter(d, mrd, rng, cx + 14, H * 0.84, 15, drips=3)
        # Cheek scratch
        d.line((cx - 32, eye_y + 18, cx - 14, eye_y + 38), fill=(108, 22, 24, 215), width=2)
        d.line((cx - 28, eye_y + 20, cx - 12, eye_y + 36), fill=(62, 12, 14, 185), width=1)

    comp = Image.alpha_composite(img.convert('RGBA'), overlay).convert('RGB')
    comp = comp.filter(ImageFilter.SMOOTH_MORE) if style == 'my' else comp
    # Restore sharp eyes/brows by blending half original sharp overlay
    sharp = Image.alpha_composite(img.convert('RGBA'), overlay).convert('RGB')
    final = Image.blend(comp, sharp, 0.72)
    final.save(os.path.join(out, f'face_{name}.png'))
    mr.save(os.path.join(out, f'face_{name}_mr.png'))

def make_skin_tex(name, base_rgb, dark_rgb, blood=False, seed=1):
    W, H = 256, 256
    img = Image.new('RGB', (W, H), base_rgb)
    px = img.load()
    for y in range(H):
        t = y / (H - 1)
        for x in range(W):
            w = 0.5 + 0.5 * math.sin(x * 0.045 + y * 0.025)
            px[x, y] = lerp_rgb(dark_rgb, base_rgb, 0.45 + 0.45 * (1 - abs(t - 0.45)) * (0.8 + 0.2 * w))
    img = add_grain(img, seed, strength=6 if not blood else 10, scale=4)
    mr = Image.new('RGB', (W, H), (0, 178 if not blood else 148, 0))
    if blood:
        ov = Image.new('RGBA', (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(ov)
        mrd = ImageDraw.Draw(mr)
        rng = random.Random(seed + 77)
        draw_blood_splatter(d, mrd, rng, W*0.5, H*0.78, 36, drips=4)
        draw_blood_splatter(d, mrd, rng, W*0.25, H*0.52, 20, drips=2)
        draw_blood_splatter(d, mrd, rng, W*0.76, H*0.66, 22, drips=2)
        img = Image.alpha_composite(img.convert('RGBA'), ov).convert('RGB')
    img.save(os.path.join(out, f'skin_{name}.png'))
    mr.save(os.path.join(out, f'skin_{name}_mr.png'))

def make_cloth_tex(name, base_rgb, shade_rgb, seed=10, weave=True, details=None):
    W, H = 512, 512
    img = Image.new('RGB', (W, H), base_rgb)
    px = img.load()
    # Directional painterly fold gradients matching Thien's cloth look
    for y in range(H):
        v = y / (H - 1)
        for x in range(W):
            u = x / (W - 1)
            fold = 0.5 + 0.28 * math.sin(u * math.tau * 3.0 + v * 2.2) + 0.22 * math.sin(v * math.tau * 2.5 - u * 4.0)
            ao = 1.0 - 0.18 * (v ** 1.8) - 0.10 * ((1.0 - v) ** 3.0)
            wv = 0.0
            if weave:
                wv = ((x % 4 == 0) + (y % 4 == 0) - 1.0) * 0.03
            t = max(0.0, min(1.0, fold * 0.65 + ao * 0.45 - 0.25 + wv))
            px[x, y] = lerp_rgb(shade_rgb, base_rgb, t)
    img = add_grain(img, seed, strength=7, scale=2)
    mr = Image.new('RGB', (W, H), (0, 218, 0))
    ov = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(ov)
    mrd = ImageDraw.Draw(mr)
    rng = random.Random(seed + 131)

    if details == 'my_tee':
        # Subtle knit collar rib & soft coral highlights, tiny hem stitch
        d.line((0, H-18, W, H-18), fill=shade_rgb + (150,), width=3)
        d.line((0, 14, W, 14), fill=(214, 128, 114, 110), width=4)
        # Painterly subtle diagonal creases
        d.polygon([(W*0.18, H*0.62), (W*0.42, H*0.74), (W*0.24, H*0.82)], fill=shade_rgb + (62,))
        d.polygon([(W*0.58, H*0.48), (W*0.82, H*0.68), (W*0.66, H*0.76)], fill=(214, 126, 112, 48))
    elif details == 'z_office_shirt':
        # Pale blue dress shirt pinstripe + buttons + collar dirt + heavy fresh crimson blood
        for x in range(0, W, 16):
            d.line((x, 0, x, H), fill=(176, 194, 210, 52), width=1)
        # Front center placket around u=0.5
        d.rectangle((W*0.482, 0, W*0.518, H), fill=(182, 196, 208, 180))
        for by in (H*0.24, H*0.38, H*0.52, H*0.66, H*0.80):
            d.ellipse((W*0.5 - 5, by - 5, W*0.5 + 5, by + 5), fill=(224, 224, 218, 240))
        # Subtle sweat/grime marks
        d.ellipse((W*0.30, H*0.14, W*0.44, H*0.32), fill=(120, 118, 98, 55))
        d.ellipse((W*0.56, H*0.14, W*0.70, H*0.32), fill=(120, 118, 98, 55))
        # Fresh dark crimson blood smears on chest, collar & lower hem
        draw_blood_splatter(d, mrd, rng, W*0.50, H*0.20, 56, drips=7)
        draw_blood_splatter(d, mrd, rng, W*0.40, H*0.42, 48, drips=6)
        draw_blood_splatter(d, mrd, rng, W*0.62, H*0.55, 36, drips=4)
        draw_blood_splatter(d, mrd, rng, W*0.12, H*0.65, 28, drips=3)
        draw_blood_splatter(d, mrd, rng, W*0.88, H*0.36, 30, drips=3)
    elif details == 'z_worker_shirt':
        # Navy/teal security shirt + yellow-reflective safety strips + chest pocket + oil & blood
        d.rectangle((0, int(H*0.44), W, int(H*0.50)), fill=(214, 196, 46, 242))
        d.rectangle((0, int(H*0.455), W, int(H*0.485)), fill=(238, 236, 178, 235))
        mrd.rectangle((0, int(H*0.44), W, int(H*0.50)), fill=(24, 82, 0))
        # Lower waist reflective band
        d.rectangle((0, int(H*0.76), W, int(H*0.80)), fill=(204, 186, 44, 220))
        mrd.rectangle((0, int(H*0.76), W, int(H*0.80)), fill=(24, 88, 0))
        # Chest pocket flap on left side (u=0.40) + tiny name patch on right (u=0.59)
        d.rounded_rectangle((W*0.36, H*0.28, W*0.45, H*0.40), radius=4, fill=(24, 52, 68, 245), outline=(14, 30, 40, 255), width=2)
        d.rectangle((W*0.55, H*0.30, W*0.64, H*0.35), fill=(210, 212, 200, 225))
        d.line((W*0.565, H*0.325, W*0.625, H*0.325), fill=(36, 42, 48, 210), width=3)
        # Black oil smears
        for _ in range(5):
            ox, oy = rng.uniform(W*0.15, W*0.85), rng.uniform(H*0.25, H*0.85)
            d.ellipse((ox-26, oy-18, ox+26, oy+18), fill=(18, 18, 20, 125))
            mrd.ellipse((ox-22, oy-14, ox+22, oy+14), fill=(0, 108, 0))
        # Fresh dark blood streaks
        draw_blood_splatter(d, mrd, rng, W*0.48, H*0.22, 44, drips=5)
        draw_blood_splatter(d, mrd, rng, W*0.64, H*0.58, 42, drips=5)
        draw_blood_splatter(d, mrd, rng, W*0.28, H*0.62, 34, drips=4)
    elif details == 'z_res_floral':
        # Muted sage VN homewear (do bo) subtle floral motif + fresh blood smears
        for _ in range(95):
            fx, fy = rng.uniform(0, W), rng.uniform(0, H)
            r = rng.uniform(6, 11)
            pet = (196, 204, 178, 145) if rng.random() > 0.35 else (206, 184, 176, 130)
            for k in range(5):
                ang = k * math.tau / 5.0
                d.ellipse((fx + math.cos(ang)*r*0.7 - r*0.45, fy + math.sin(ang)*r*0.7 - r*0.45,
                           fx + math.cos(ang)*r*0.7 + r*0.45, fy + math.sin(ang)*r*0.7 + r*0.45), fill=pet)
            d.ellipse((fx - 3, fy - 3, fx + 3, fy + 3), fill=(154, 126, 98, 170))
        # Placket buttons
        d.rectangle((W*0.486, 0, W*0.514, H*0.52), fill=(104, 122, 102, 200))
        for by in (H*0.18, H*0.30, H*0.42):
            d.ellipse((W*0.5 - 4, by - 4, W*0.5 + 4, by + 4), fill=(214, 212, 198, 240))
        # Fresh blood smears
        draw_blood_splatter(d, mrd, rng, W*0.50, H*0.25, 58, drips=6)
        draw_blood_splatter(d, mrd, rng, W*0.36, H*0.54, 42, drips=5)
        draw_blood_splatter(d, mrd, rng, W*0.64, H*0.72, 34, drips=4)
    elif details == 'basau_ba_ba':
        # Traditional dusty-mauve/plum ao ba ba subtle tonal diamond/botanical weave + vertical center button placket
        for y in range(24, H, 48):
            for x in range(24, W, 48):
                ox = x + (24 if (y // 48) % 2 else 0)
                d.ellipse((ox-6, y-3, ox+6, y+3), fill=(138, 100, 122, 92))
                d.ellipse((ox-3, y-6, ox+3, y+6), fill=(138, 100, 122, 78))
        # Front seam + 5 covered plum buttons
        d.line((W*0.5, 0, W*0.5, H), fill=shade_rgb + (180,), width=3)
        for by in (H*0.14, H*0.28, H*0.42, H*0.56, H*0.70):
            d.ellipse((W*0.5 - 6, by - 6, W*0.5 + 6, by + 6), fill=(86, 56, 74, 245), outline=(188, 164, 178, 190), width=1)
        # Side hem trim & tiny hip pocket flap
        d.rounded_rectangle((W*0.34, H*0.62, W*0.44, H*0.74), radius=4, outline=shade_rgb + (165,), width=2)
        d.rounded_rectangle((W*0.56, H*0.62, W*0.66, H*0.74), radius=4, outline=shade_rgb + (165,), width=2)
    elif details == 'z_blood_pants':
        # Subtle dirt/dust near bottom hems + splatter droplets
        d.rectangle((0, int(H*0.80), W, H), fill=(36, 32, 28, 110))
        draw_blood_splatter(d, mrd, rng, W*0.45, H*0.28, 22, drips=3)
        draw_blood_splatter(d, mrd, rng, W*0.68, H*0.60, 18, drips=2)

    comp = Image.alpha_composite(img.convert('RGBA'), ov).convert('RGB')
    comp.save(os.path.join(out, f'cloth_{name}.png'))
    mr.save(os.path.join(out, f'cloth_{name}_mr.png'))

# --- MY ---
make_face_atlas('my', (214, 166, 134), (168, 116, 88), (234, 194, 164), (36, 26, 24), 'my')
make_skin_tex('my', (212, 164, 132), (174, 126, 98), blood=False, seed=11)
make_cloth_tex('my_tee', (184, 92, 78), (132, 58, 48), seed=21, details='my_tee')
make_cloth_tex('my_pants', (52, 58, 54), (34, 38, 36), seed=22)

# --- ZOMBIE OFFICE ---
make_face_atlas('z_office', (158, 156, 142), (104, 102, 92), (180, 176, 162), (24, 20, 20), 'z_office')
make_skin_tex('z_office', (156, 154, 140), (112, 108, 98), blood=True, seed=31)
make_cloth_tex('z_office_shirt', (188, 206, 220), (126, 142, 156), seed=32, details='z_office_shirt')
make_cloth_tex('z_office_pants', (54, 56, 62), (34, 36, 40), seed=33, details='z_blood_pants')

# --- ZOMBIE WORKER ---
make_face_atlas('z_worker', (148, 144, 128), (94, 88, 78), (168, 162, 146), (26, 22, 20), 'z_worker')
make_skin_tex('z_worker', (146, 142, 126), (102, 96, 84), blood=True, seed=41)
make_cloth_tex('z_worker_shirt', (36, 74, 94), (20, 42, 56), seed=42, details='z_worker_shirt')
make_cloth_tex('z_worker_pants', (48, 54, 58), (28, 32, 36), seed=43, details='z_blood_pants')

# --- ZOMBIE RESIDENT ---
make_face_atlas('z_res', (154, 158, 134), (102, 106, 86), (176, 180, 156), (28, 22, 22), 'z_res')
make_skin_tex('z_res', (152, 156, 132), (108, 110, 90), blood=True, seed=51)
make_cloth_tex('z_res_shirt', (126, 144, 122), (82, 98, 80), seed=52, details='z_res_floral')
make_cloth_tex('z_res_pants', (42, 52, 74), (26, 32, 48), seed=53, details='z_blood_pants')

# --- BA SAU ---
make_face_atlas('basau', (198, 158, 130), (150, 112, 86), (218, 180, 152), (156, 154, 158), 'basau')
make_skin_tex('basau', (196, 156, 128), (158, 120, 94), blood=False, seed=61)
make_cloth_tex('basau_top', (112, 76, 98), (74, 48, 64), seed=62, details='basau_ba_ba')
make_cloth_tex('basau_pants', (38, 36, 44), (22, 20, 26), seed=63)

print('Generated all procedural character PNG textures into', out)
`;

// ============================================================================
// 3. Vector / Quaternion / Matrix Math Helpers
// ============================================================================
const v3 = (x, y, z) => new THREE.Vector3(x, y, z);
const quat = (x = 0, y = 0, z = 0, w = 1) => new THREE.Quaternion(x, y, z, w);

function makeBoneFrame(pos, yDir, zHint) {
  const y = yDir.clone().normalize();
  // Project zHint orthogonal to y
  const z = zHint.clone().addScaledVector(y, -zHint.dot(y));
  if (z.lengthSq() < 1e-8) z.set(0, 0, 1);
  z.normalize();
  const x = new THREE.Vector3().crossVectors(y, z).normalize();
  const zOrtho = new THREE.Vector3().crossVectors(x, y).normalize();
  const m = new THREE.Matrix4().makeBasis(x, y, zOrtho);
  const q = new THREE.Quaternion().setFromRotationMatrix(m).normalize();
  return { pos: pos.clone(), q };
}

function buildSkeleton(spec) {
  const H = spec.height;
  const s = H / 1.76; // reference scale only for initial anatomical proportions (overridden per-part!)
  const hipY = spec.hipY;
  const shW = spec.shoulderW; // clavicle->upperArm lateral reach
  const hipW = spec.hipW;
  const stoop = spec.stoop ?? 0; // forward lean radians in torso/neck
  const asym = spec.asym ?? 0;   // subtle asymmetric shoulder drop for zombies

  const spineLen = spec.spineLen;
  const chestLen = spec.chestLen;
  const neckLen = spec.neckLen;
  const upperArmLen = spec.upperArmLen;
  const forearmLen = spec.forearmLen;
  const handLen = spec.handLen;
  const thighLen = spec.thighLen;
  const shinLen = spec.shinLen;
  const footFwd = spec.footFwd;

  const sinS = Math.sin(stoop), cosS = Math.cos(stoop);

  const world = new Array(40);
  const pRoot = v3(0, 0, 0);
  world[J.Root] = { pos: pRoot, q: quat() };

  const pHips = v3(0, hipY, spec.hipsZ ?? -0.006);
  const pSpine = pHips.clone().add(v3(0, spineLen * cosS, spineLen * sinS));
  const pChest = pSpine.clone().add(v3(0, chestLen * Math.cos(stoop * 1.15), chestLen * Math.sin(stoop * 1.15)));
  const pNeck = pChest.clone().add(v3(0, (spec.chestToNeck ?? chestLen * 1.25) * Math.cos(stoop * 1.3), (spec.chestToNeck ?? chestLen * 1.25) * Math.sin(stoop * 1.3)));
  const pHead = pNeck.clone().add(v3(0, neckLen * Math.cos(stoop * 1.4), neckLen * Math.sin(stoop * 1.4)));

  world[J.Hips] = makeBoneFrame(pHips, pSpine.clone().sub(pHips), v3(0, 0, 1));
  world[J.Spine] = makeBoneFrame(pSpine, pChest.clone().sub(pSpine), v3(0, 0, 1));
  world[J.Chest] = makeBoneFrame(pChest, pNeck.clone().sub(pChest), v3(0, 0, 1));
  world[J.Neck] = makeBoneFrame(pNeck, pHead.clone().sub(pNeck), v3(0, 0, 1));
  world[J.Head] = makeBoneFrame(pHead, v3(0, 1, stoop * 0.25), v3(0, 0, 1));

  // Legs (match Thien: +Y down along leg, +Z backward, +X right/left-axis)
  for (const side of ['L', 'R']) {
    const sx = side === 'L' ? 1 : -1;
    const kneeOut = spec.kneeOut ?? 0.022;
    const ankleOut = spec.ankleOut ?? 0.026;
    const pThigh = pHips.clone().add(v3(sx * hipW, -0.004, -0.004));
    const pShin = v3(sx * (hipW + kneeOut), hipY - thighLen, 0.015 + (spec.kneeFwd ?? 0));
    const pFoot = v3(sx * (hipW + kneeOut + ankleOut), spec.ankleY ?? 0.072, -0.012);
    const pToe = v3(sx * (hipW + kneeOut + ankleOut), 0.024, footFwd);

    world[J[`Thigh.${side}`]] = makeBoneFrame(pThigh, pShin.clone().sub(pThigh), v3(0, 0, -1));
    world[J[`Shin.${side}`]] = makeBoneFrame(pShin, pFoot.clone().sub(pShin), v3(0, 0, -1));
    world[J[`Foot.${side}`]] = makeBoneFrame(pFoot, pToe.clone().sub(pFoot), v3(0, -1, -0.22));
  }

  // Arms (match Thien: +Y down/distal along arm, +Z backward, +X outward/right)
  const clavY = spec.clavY ?? (spec.chestToNeck ?? chestLen * 1.25) * 0.87;
  const clavZ = Math.sin(stoop * 1.3) * clavY;
  for (const side of ['L', 'R']) {
    const sx = side === 'L' ? 1 : -1;
    const drop = side === 'R' ? asym : -asym * 0.3;
    const pClav = pChest.clone().add(v3(sx * 0.022, clavY * Math.cos(stoop * 1.3) + drop * 0.3, clavZ));
    const pUpper = pClav.clone().add(v3(sx * shW, -0.036 + drop, -0.002 + (stoop * 0.06)));
    const elbowOut = spec.elbowOut ?? 0.056;
    const pFore = pUpper.clone().add(v3(sx * elbowOut, -upperArmLen, 0.016 + stoop * 0.08));
    const pHand = pFore.clone().add(v3(sx * (spec.wristOut ?? 0.052), -forearmLen, 0.042));

    world[J[`Clavicle.${side}`]] = makeBoneFrame(pClav, pUpper.clone().sub(pClav), v3(0, 1, 0));
    world[J[`UpperArm.${side}`]] = makeBoneFrame(pUpper, pFore.clone().sub(pUpper), v3(0, 0, -1));
    world[J[`Forearm.${side}`]] = makeBoneFrame(pFore, pHand.clone().sub(pFore), v3(0, 0, -1));
    const handDir = v3(sx * 0.14, -1.0, 0.04).normalize();
    world[J[`Hand.${side}`]] = makeBoneFrame(pHand, handDir, v3(0, 0, -1));

    // Fingers (1=Index, 2=Middle, 3=Ring, 4=Pinky, Thumb) in Hand local frame
    const handM = new THREE.Matrix4().compose(pHand, world[J[`Hand.${side}`]].q, v3(1, 1, 1));
    const fS = handLen / 0.082;
    const fingerSpecs = [
      ['Finger1', 0.008 * sx, 0.080 * fS, -0.0155 * fS, 0.056 * fS],
      ['Finger2', 0.009 * sx, 0.081 * fS, -0.0045 * fS, 0.062 * fS],
      ['Finger3', 0.0095 * sx, 0.080 * fS,  0.0068 * fS, 0.056 * fS],
      ['Finger4', 0.0105 * sx, 0.078 * fS,  0.0160 * fS, 0.046 * fS],
    ];
    for (const [fn, lx, ly, lz, l2] of fingerSpecs) {
      const p1 = v3(lx, ly, lz).applyMatrix4(handM);
      const p2 = p1.clone().add(v3(sx * -0.003, -l2 * 0.88, 0.002));
      const p3 = p2.clone().add(v3(sx * -0.008, -l2 * 0.72, 0.002));
      world[J[`${fn}01.${side}`]] = makeBoneFrame(p1, p2.clone().sub(p1), v3(0, 0, -1));
      world[J[`${fn}02.${side}`]] = makeBoneFrame(p2, p3.clone().sub(p2), v3(0, 0, -1));
    }
    const pt1 = v3(0.002 * sx, 0.028 * fS, -0.019 * fS).applyMatrix4(handM);
    const pt2 = pt1.clone().add(v3(sx * -0.013, -0.042 * fS, 0.011 * fS));
    const pt3 = pt2.clone().add(v3(sx * -0.005, -0.036 * fS, 0.010 * fS));
    world[J[`Thumb01.${side}`]] = makeBoneFrame(pt1, pt2.clone().sub(pt1), v3(0, 0, -1));
    world[J[`Thumb02.${side}`]] = makeBoneFrame(pt2, pt3.clone().sub(pt2), v3(0, 0, -1));
  }

  // Optional global offset for FPS arms (Root.T = [0, -1.420, -0.040])
  if (spec.rootOffset) {
    const off = v3(spec.rootOffset[0], spec.rootOffset[1], spec.rootOffset[2]);
    for (let i = 0; i < 40; i++) world[i].pos.add(off);
  }

  // Compute local T, R relative to parent
  const localT = new Array(40);
  const localR = new Array(40);
  const ibm = new Array(40);
  for (let i = 0; i < 40; i++) {
    const pi = JOINT_PARENT[i];
    if (pi < 0) {
      localT[i] = world[i].pos.clone();
      localR[i] = world[i].q.clone();
    } else {
      const invP = world[pi].q.clone().invert();
      localT[i] = world[i].pos.clone().sub(world[pi].pos).applyQuaternion(invP);
      localR[i] = invP.multiply(world[i].q).normalize();
    }
    const matW = new THREE.Matrix4().compose(world[i].pos, world[i].q, v3(1, 1, 1));
    ibm[i] = matW.clone().invert();
  }

  return { spec, world, localT, localR, ibm };
}

// ============================================================================
// 4. Mid-Poly Organic Lofted & Skinning Geometry Builder
// ============================================================================
class SkinnedMeshPart {
  constructor(name, matName) {
    this.name = name;
    this.matName = matName;
    this.pos = [];
    this.nrm = [];
    this.uv = [];
    this.joints = [];
    this.weights = [];
    this.indices = [];
  }

  addVert(x, y, z, nx, ny, nz, u, v, jw) {
    const idx = this.pos.length / 3;
    this.pos.push(x, y, z);
    const l = Math.hypot(nx, ny, nz) || 1;
    this.nrm.push(nx / l, ny / l, nz / l);
    this.uv.push(u, v);
    // Normalize 4 bone weights strictly to sum == 1.0
    const pairs = [];
    for (let k = 0; k < jw.length; k += 2) {
      const ji = jw[k], w = jw[k + 1];
      if (w > 1e-6) pairs.push([ji, w]);
    }
    if (pairs.length === 0) pairs.push([0, 1]);
    pairs.sort((a, b) => b[1] - a[1]);
    const top = pairs.slice(0, 4);
    const sum = top.reduce((s, p) => s + p[1], 0) || 1;
    while (top.length < 4) top.push([top[0][0], 0]);
    this.joints.push(top[0][0], top[1][0], top[2][0], top[3][0]);
    const ws = top.map((p) => p[1] / sum);
    // Exact sum snap on largest weight
    ws[0] += 1.0 - (ws[0] + ws[1] + ws[2] + ws[3]);
    this.weights.push(ws[0], ws[1], ws[2], ws[3]);
    return idx;
  }

  /**
   * Loft a sequence of cross-section rings into an outward-facing indexed skinned tube.
   * Each ring is { pts: [[x,y,z],...], v: 0..1, jw?: [...] } (all rings same length N).
   * Automatically verifies outward triangle winding against ring centroids!
   */
  loft(rings, opts = {}) {
    const N = rings[0].pts.length;
    const M = rings.length;
    const closeU = opts.closeU !== false;
    const cols = closeU ? N + 1 : N; // duplicate seam column for crisp UV wrap!
    const uMin = opts.uMin ?? 0, uMax = opts.uMax ?? 1;
    const vMin = opts.vMin ?? 0, vMax = opts.vMax ?? 1;
    const skinFn = opts.skinFn || (() => [J.Hips, 1]);

    const centers = rings.map((r) => {
      let cx = 0, cy = 0, cz = 0;
      for (const p of r.pts) { cx += p[0]; cy += p[1]; cz += p[2]; }
      return [cx / N, cy / N, cz / N];
    });

    // Build grid of vertices & compute smooth area-weighted normals
    const baseIdx = this.pos.length / 3;
    const gridIdx = [];
    const rawPts = [];
    for (let m = 0; m < M; m++) {
      const r = rings[m];
      const vv = r.v !== undefined ? r.v : (M > 1 ? m / (M - 1) : 0);
      const vg = opts.flipV ? (1 - vv) : vv;
      const vFinal = vMin + vg * (vMax - vMin);
      const row = [];
      for (let c = 0; c < cols; c++) {
        const ni = c % N;
        const p = r.pts[ni];
        const uu = closeU ? c / N : (N > 1 ? c / (N - 1) : 0);
        const uFinal = uMin + uu * (uMax - uMin);
        const jw = r.jw ? (typeof r.jw === 'function' ? r.jw(p[0], p[1], p[2], uu, vv, m) : r.jw) : skinFn(p[0], p[1], p[2], uu, vv, m);
        rawPts.push(p);
        row.push(this.addVert(p[0], p[1], p[2], 0, 1, 0, uFinal, vFinal, jw));
      }
      gridIdx.push(row);
    }

    // Check winding direction on middle segment vs radial outward vector
    let dotSum = 0;
    const a = v3(0, 0, 0), b = v3(0, 0, 0), c = v3(0, 0, 0), e1 = v3(0, 0, 0), e2 = v3(0, 0, 0), fn = v3(0, 0, 0);
    for (let m = 0; m < M - 1; m++) {
      const ctr = centers[m];
      for (let k = 0; k < cols - 1; k++) {
        const i00 = gridIdx[m][k], i10 = gridIdx[m][k + 1], i01 = gridIdx[m + 1][k];
        a.set(this.pos[i00 * 3], this.pos[i00 * 3 + 1], this.pos[i00 * 3 + 2]);
        b.set(this.pos[i10 * 3], this.pos[i10 * 3 + 1], this.pos[i10 * 3 + 2]);
        c.set(this.pos[i01 * 3], this.pos[i01 * 3 + 1], this.pos[i01 * 3 + 2]);
        e1.subVectors(b, a);
        e2.subVectors(c, a);
        fn.crossVectors(e1, e2);
        const radX = a.x - ctr[0], radY = a.y - ctr[1], radZ = a.z - ctr[2];
        dotSum += fn.x * radX + fn.y * radY + fn.z * radZ;
      }
    }
    const flip = opts.invert ? dotSum > 0 : dotSum < 0;

    // Emit triangles
    const triStart = this.indices.length;
    for (let m = 0; m < M - 1; m++) {
      for (let k = 0; k < cols - 1; k++) {
        const i00 = gridIdx[m][k], i10 = gridIdx[m][k + 1];
        const i01 = gridIdx[m + 1][k], i11 = gridIdx[m + 1][k + 1];
        if (!flip) {
          this.indices.push(i00, i10, i11, i00, i11, i01);
        } else {
          this.indices.push(i00, i11, i10, i00, i01, i11);
        }
      }
    }

    // Recompute smooth vertex normals across this loft (averaging seam column too!)
    const totalV = this.pos.length / 3;
    const accN = new Float32Array((totalV - baseIdx) * 3);
    for (let t = triStart; t < this.indices.length; t += 3) {
      const i0 = this.indices[t], i1 = this.indices[t + 1], i2 = this.indices[t + 2];
      a.set(this.pos[i0 * 3], this.pos[i0 * 3 + 1], this.pos[i0 * 3 + 2]);
      b.set(this.pos[i1 * 3], this.pos[i1 * 3 + 1], this.pos[i1 * 3 + 2]);
      c.set(this.pos[i2 * 3], this.pos[i2 * 3 + 1], this.pos[i2 * 3 + 2]);
      e1.subVectors(b, a); e2.subVectors(c, a);
      fn.crossVectors(e1, e2); // area-weighted!
      for (const ii of [i0, i1, i2]) {
        const li = (ii - baseIdx) * 3;
        accN[li] += fn.x; accN[li + 1] += fn.y; accN[li + 2] += fn.z;
      }
    }
    if (closeU) {
      for (let m = 0; m < M; m++) {
        const iFirst = (gridIdx[m][0] - baseIdx) * 3;
        const iLast = (gridIdx[m][cols - 1] - baseIdx) * 3;
        const sx = accN[iFirst] + accN[iLast], sy = accN[iFirst + 1] + accN[iLast + 1], sz = accN[iFirst + 2] + accN[iLast + 2];
        accN[iFirst] = accN[iLast] = sx;
        accN[iFirst + 1] = accN[iLast + 1] = sy;
        accN[iFirst + 2] = accN[iLast + 2] = sz;
      }
    }
    for (let i = baseIdx; i < totalV; i++) {
      const li = (i - baseIdx) * 3;
      const nx = accN[li], ny = accN[li + 1], nz = accN[li + 2];
      const len = Math.hypot(nx, ny, nz);
      if (len > 1e-8) {
        this.nrm[i * 3] = nx / len;
        this.nrm[i * 3 + 1] = ny / len;
        this.nrm[i * 3 + 2] = nz / len;
      }
    }

    // Optional flat end caps with outward normals
    if (opts.capStart) this._addCap(rings[0], centers[0], rings[1], skinFn, 0, true);
    if (opts.capEnd) this._addCap(rings[M - 1], centers[M - 1], rings[M - 2], skinFn, M - 1, false);
  }

  _addCap(ring, ctr, neighbor, skinFn, mIdx, isStart) {
    const N = ring.pts.length;
    // Direction pointing outward along cap normal
    let nx = ctr[0] - neighbor.pts.reduce((s, p) => s + p[0], 0) / N;
    let ny = ctr[1] - neighbor.pts.reduce((s, p) => s + p[1], 0) / N;
    let nz = ctr[2] - neighbor.pts.reduce((s, p) => s + p[2], 0) / N;
    const nl = Math.hypot(nx, ny, nz) || 1;
    nx /= nl; ny /= nl; nz /= nl;
    const cjw = ring.jw ? (typeof ring.jw === 'function' ? ring.jw(ctr[0], ctr[1], ctr[2], 0.5, isStart ? 0 : 1, mIdx) : ring.jw) : skinFn(ctr[0], ctr[1], ctr[2], 0.5, isStart ? 0 : 1, mIdx);
    const ci = this.addVert(ctr[0], ctr[1], ctr[2], nx, ny, nz, 0.5, 0.5, cjw);
    const ris = ring.pts.map((p, k) => {
      const uu = k / N;
      const jw = ring.jw ? (typeof ring.jw === 'function' ? ring.jw(p[0], p[1], p[2], uu, isStart ? 0 : 1, mIdx) : ring.jw) : skinFn(p[0], p[1], p[2], uu, isStart ? 0 : 1, mIdx);
      return this.addVert(p[0], p[1], p[2], nx, ny, nz, 0.5 + 0.1 * Math.cos(uu * Math.PI * 2), 0.5 + 0.1 * Math.sin(uu * Math.PI * 2), jw);
    });
    const a = v3(ctr[0], ctr[1], ctr[2]);
    for (let k = 0; k < N; k++) {
      const k2 = (k + 1) % N;
      const p1 = ring.pts[k], p2 = ring.pts[k2];
      const cr = v3(p1[0] - a.x, p1[1] - a.y, p1[2] - a.z).cross(v3(p2[0] - a.x, p2[1] - a.y, p2[2] - a.z));
      if (cr.x * nx + cr.y * ny + cr.z * nz >= 0) this.indices.push(ci, ris[k], ris[k2]);
      else this.indices.push(ci, ris[k2], ris[k]);
    }
  }

  /**
   * Append a rigid or smoothly skinned ellipsoid (e.g. bun, ears, rivets, pouch).
   */
  ellipsoid(cx, cy, cz, rx, ry, rz, segU, segV, jw, rot = null) {
    const q = rot ? new THREE.Quaternion().setFromEuler(new THREE.Euler(rot[0], rot[1], rot[2], 'YXZ')) : null;
    const rings = [];
    for (let iv = 0; iv <= segV; iv++) {
      const t = iv / segV;
      const phi = (t - 0.5) * Math.PI;
      const c = Math.max(0.03, Math.cos(phi));
      const sy = Math.sin(phi) * ry;
      const pts = [];
      for (let iu = 0; iu < segU; iu++) {
        const th = (iu / segU) * Math.PI * 2;
        const p = v3(Math.sin(th) * c * rx, sy, Math.cos(th) * c * rz);
        if (q) p.applyQuaternion(q);
        pts.push([cx + p.x, cy + p.y, cz + p.z]);
      }
      rings.push({ pts, v: 1 - t });
    }
    this.loft(rings, { skinFn: () => jw, closeU: true });
  }

  /**
   * Append a tapered ribbon lock (hair strand, lanyard strap, crossbody strap) with thickness.
   */
  ribbon(spinePts, widths, thickness, skinFn, segRound = 6) {
    const rings = [];
    for (let i = 0; i < spinePts.length; i++) {
      const p = v3(...spinePts[i]);
      const pPrev = v3(...spinePts[Math.max(0, i - 1)]);
      const pNext = v3(...spinePts[Math.min(spinePts.length - 1, i + 1)]);
      const tan = pNext.sub(pPrev).normalize();
      // Pick side vector perpendicular to tan & radial Z/outward hint
      let side = new THREE.Vector3().crossVectors(tan, v3(0, 0, 1));
      if (side.lengthSq() < 0.08) side = new THREE.Vector3().crossVectors(tan, v3(1, 0, 0));
      side.normalize();
      const norm = new THREE.Vector3().crossVectors(side, tan).normalize();
      const w = widths[i], th = typeof thickness === 'number' ? thickness : thickness[i];
      const pts = [];
      for (let k = 0; k < segRound; k++) {
        const ang = (k / segRound) * Math.PI * 2;
        const px = p.x + side.x * Math.cos(ang) * w * 0.5 + norm.x * Math.sin(ang) * th * 0.5;
        const py = p.y + side.y * Math.cos(ang) * w * 0.5 + norm.y * Math.sin(ang) * th * 0.5;
        const pz = p.z + side.z * Math.cos(ang) * w * 0.5 + norm.z * Math.sin(ang) * th * 0.5;
        pts.push([px, py, pz]);
      }
      rings.push({ pts, v: i / (spinePts.length - 1) });
    }
    this.loft(rings, { skinFn, capStart: true, capEnd: true });
  }

  /**
   * Append a tube swept along an articulated bone path with joint-smooth weights.
   */
  boneTube(samples, seg = 12, capStart = true, capEnd = true, uvFlip = true) {
    const rings = [];
    for (let i = 0; i < samples.length; i++) {
      const s = samples[i];
      const p = v3(...s.p);
      const pPrev = v3(...samples[Math.max(0, i - 1)].p);
      const pNext = v3(...samples[Math.min(samples.length - 1, i + 1)].p);
      const tan = pNext.sub(pPrev).normalize();
      const zHint = s.zHint ? v3(...s.zHint) : v3(0, 0, 1);
      const right = new THREE.Vector3().crossVectors(tan, zHint);
      if (right.lengthSq() < 0.01) right.set(1, 0, 0);
      right.normalize();
      const fwd = new THREE.Vector3().crossVectors(right, tan).normalize();
      const rx = s.rx ?? s.r;
      const rz = s.rz ?? s.r;
      const pts = [];
      for (let k = 0; k < seg; k++) {
        const ang = (k / seg) * Math.PI * 2;
        const c = Math.cos(ang), sn = Math.sin(ang);
        pts.push([
          p.x + right.x * c * rx + fwd.x * sn * rz,
          p.y + right.y * c * rx + fwd.y * sn * rz,
          p.z + right.z * c * rx + fwd.z * sn * rz,
        ]);
      }
      rings.push({ pts, v: s.v !== undefined ? s.v : i / (samples.length - 1), jw: s.jw });
    }
    this.loft(rings, { closeU: true, capStart, capEnd, flipV: uvFlip });
  }

  triCount() { return this.indices.length / 3; }
}

function ovalRing(cx, cy, cz, rx, rz, seg, modFn = null) {
  const pts = [];
  for (let i = 0; i < seg; i++) {
    // theta=0 at -Z (back seam!), theta=PI at +Z (front face u=0.5!)
    const th = (i / seg) * Math.PI * 2;
    let dx = -Math.sin(th) * rx;
    let dz = -Math.cos(th) * rz;
    if (modFn) [dx, dz] = modFn(dx, dz, th, i);
    pts.push([cx + dx, cy, cz + dz]);
  }
  return pts;
}

// ============================================================================
// 5. High-Craft Anatomical Builders (Head, Hair, Torso, Legs, Arms, Shoes)
// ============================================================================
function buildSculptedHead(parts, skel, cfg) {
  const pHead = skel.world[J.Head].pos;
  const cx = pHead.x, cz = pHead.z + (cfg.headFwd ?? 0.008);
  const hw = cfg.headW ?? 0.073;
  const hd = cfg.headD ?? 0.088;
  const hh = cfg.headH ?? 0.215; // chin to crown
  const yBase = pHead.y - 0.012;
  const seg = 28;
  // Sculpted head cross-sections from chin/jaw base (v=0.88 bottom) to crown (v=0.05 top)
  const slices = [
    [0.00, 0.34, 0.36, 0.016, 'chin'],
    [0.09, 0.62, 0.68, 0.022, 'jaw'],
    [0.21, 0.80, 0.84, 0.014, 'mouth'],
    [0.34, 0.90, 0.92, 0.010, 'nose'],
    [0.46, 0.94, 0.94, 0.006, 'cheek'],
    [0.57, 0.93, 0.92, 0.005, 'eye'],
    [0.68, 0.96, 0.96, 0.004, 'brow'],
    [0.80, 0.92, 0.94, -0.002, 'forehead'],
    [0.91, 0.72, 0.76, -0.008, 'upper'],
    [0.98, 0.36, 0.40, -0.010, 'crown'],
  ];
  const face = new SkinnedMeshPart('SM_Face', cfg.faceMat);
  const rings = [];
  for (const [tf, sx, sz, zShift, tag] of slices) {
    const yy = yBase + tf * hh;
    const pts = ovalRing(cx, yy, cz + zShift, hw * sx, hd * sz, seg, (dx, dz, th) => {
      // Front is th near PI -> cos(th) = -1, sin(th) = 0
      const front = Math.max(0, -Math.cos(th));
      const side = Math.abs(Math.sin(th));
      // Flatten back of jaw slightly & sharpen chin
      if (tag === 'chin') {
        dz *= front > 0.3 ? 1.12 : 0.70;
        dx *= cfg.softJaw ? 0.92 : 0.98;
      } else if (tag === 'jaw') {
        if (dz > 0) dz += Math.pow(front, 4) * 0.016;
        else dz *= 0.80;
      } else if (tag === 'mouth') {
        dz += Math.pow(front, 5) * 0.014; // subtle muzzle/lips projection
        if (side > 0.7) dx *= 0.95;
      } else if (tag === 'nose') {
        dz += Math.pow(front, 12) * 0.020; // crisp sculpted nose tip!
        dz += Math.pow(front, 3) * 0.006;
      } else if (tag === 'cheek') {
        dx *= 1.0 + Math.pow(side, 2) * (cfg.gaunt ? -0.06 : 0.03);
        dz += Math.pow(front, 10) * 0.014; // nose bridge
      } else if (tag === 'eye') {
        // Subtle recessed eye sockets so lighting hits brow & cheekbones!
        const eyeSock = Math.exp(-(((th - (Math.PI - 0.34)) / 0.22) ** 2)) + Math.exp(-(((th - (Math.PI + 0.34)) / 0.22) ** 2));
        dz -= eyeSock * (cfg.gaunt ? 0.0085 : 0.005);
        dz += Math.pow(front, 14) * 0.012; // nasal bridge
      } else if (tag === 'brow') {
        dz += Math.pow(front, 4) * (cfg.browHeavy ? 0.011 : 0.006);
      }
      return [dx, dz];
    });
    // Map v=0 top of texture -> crown, v=1 bottom -> chin/neck (glTF top-left origin!)
    const vTex = 0.88 - tf * 0.82;
    const jw = tf < 0.08 ? [J.Head, 0.82, J.Neck, 0.18] : [J.Head, 1.0];
    rings.push({ pts, v: vTex, jw });
  }
  face.loft(rings, { closeU: true, capStart: true, capEnd: true, uMin: 0, uMax: 1 });
  parts.push(face);

  // Sculpted ears
  for (const side of ['L', 'R']) {
    const sx = side === 'L' ? 1 : -1;
    const ear = new SkinnedMeshPart(`SM_Ear ${side}`, cfg.skinMat);
    ear.ellipsoid(cx + sx * hw * 0.94, yBase + hh * 0.50, cz - 0.008, 0.012, 0.025, 0.018, 8, 6, [J.Head, 1], [0, sx * 0.15, sx * -0.1]);
    parts.push(ear);
  }

  // Hair cap + layered sculpted strands
  const hairCap = new SkinnedMeshPart('SM_Hair • cap', cfg.hairMat);
  const capSlices = [
    [0.24, 0.90, 0.92, -0.026],
    [0.44, 0.99, 1.00, -0.018],
    [0.64, 1.06, 1.07, -0.010],
    [0.81, 1.04, 1.07, -0.006],
    [0.94, 0.86, 0.90, -0.008],
    [1.03, 0.42, 0.48, -0.010],
  ];
  const capRings = [];
  for (const [tf, sx, sz, zShift] of capSlices) {
    const yy = yBase + tf * hh + 0.004;
    const pts = ovalRing(cx, yy, cz + zShift, hw * sx * 1.03, hd * sz * 1.02, 22, (dx, dz, th) => {
      // Push forehead hairline back slightly so face/brows read completely unobstructed!
      const front = Math.max(0, -Math.cos(th));
      if (tf < 0.72) dz -= front * (cfg.hairStyle === 'bun_elder' ? 0.046 : 0.042);
      else if (tf < 0.86) dz -= front * 0.014;
      return [dx, dz];
    });
    capRings.push({ pts, v: 1 - tf, jw: [J.Head, 1] });
  }
  hairCap.loft(capRings, { closeU: true, capEnd: true });
  parts.push(hairCap);

  const hairLock = new SkinnedMeshPart('SM_Hair • locks', cfg.hairMat2 || cfg.hairMat);
  const lockSkin = (x, y, z) => (y < yBase ? [J.Head, 0.65, J.Neck, 0.25, J.Chest, 0.10] : [J.Head, 1]);

  if (cfg.hairStyle === 'my_ponytail') {
    // Parted soft front fringe sweeping left & right past temples
    hairLock.ribbon([
      [cx - 0.006, yBase + hh * 0.94, cz + 0.044],
      [cx - 0.036, yBase + hh * 0.82, cz + 0.082],
      [cx - 0.062, yBase + hh * 0.64, cz + 0.066],
      [cx - 0.074, yBase + hh * 0.44, cz + 0.038],
    ], [0.030, 0.038, 0.028, 0.010], 0.016, () => [J.Head, 1], 6);
    hairLock.ribbon([
      [cx + 0.004, yBase + hh * 0.94, cz + 0.044],
      [cx + 0.038, yBase + hh * 0.80, cz + 0.084],
      [cx + 0.064, yBase + hh * 0.62, cz + 0.066],
      [cx + 0.074, yBase + hh * 0.42, cz + 0.038],
    ], [0.032, 0.040, 0.030, 0.010], 0.016, () => [J.Head, 1], 6);
    // Side wispy temple locks framing jaw
    for (const s of [-1, 1]) {
      hairLock.ribbon([
        [cx + s * 0.068, yBase + hh * 0.62, cz + 0.026],
        [cx + s * 0.078, yBase + hh * 0.40, cz + 0.032],
        [cx + s * 0.064, yBase + hh * 0.16, cz + 0.022],
      ], [0.024, 0.020, 0.008], 0.010, () => [J.Head, 1], 5);
    }
    // Scrunchie + neat low ponytail (distinct TPS silhouette vs Thien!)
    const scrun = new SkinnedMeshPart('SM_Hair • scrunchie', cfg.scrunchieMat || cfg.hairMat);
    scrun.ellipsoid(cx, yBase + hh * 0.34, cz - hd * 1.02, 0.028, 0.024, 0.024, 10, 6, [J.Head, 1]);
    parts.push(scrun);
    const pony = new SkinnedMeshPart('SM_Hair • ponytail', cfg.hairMat);
    pony.boneTube([
      { p: [cx, yBase + hh * 0.33, cz - hd * 1.05], r: 0.020, jw: [J.Head, 1] },
      { p: [cx, yBase + hh * 0.14, cz - hd * 1.44], r: 0.036, jw: [J.Head, 0.90, J.Neck, 0.10] },
      { p: [cx, yBase - 0.055, cz - hd * 1.56], r: 0.032, jw: [J.Head, 0.72, J.Neck, 0.28] },
      { p: [cx, yBase - 0.155, cz - hd * 1.46], r: 0.012, jw: [J.Head, 0.60, J.Neck, 0.40] },
    ], 10, true, true);
    parts.push(pony);
  } else if (cfg.hairStyle === 'bun_elder') {
    // Soft swept-back silver-grey hair + neat traditional low bun (bui toc) — ZERO glasses!
    for (const s of [-1, 1]) {
      hairLock.ribbon([
        [cx + s * 0.014, yBase + hh * 0.94, cz + 0.042],
        [cx + s * 0.052, yBase + hh * 0.80, cz + 0.062],
        [cx + s * 0.074, yBase + hh * 0.56, cz + 0.010],
        [cx + s * 0.044, yBase + hh * 0.36, cz - hd * 0.95],
      ], [0.036, 0.038, 0.030, 0.020], 0.015, () => [J.Head, 1], 6);
    }
    const bun = new SkinnedMeshPart('SM_Hair • bun', cfg.hairMat);
    bun.ellipsoid(cx, yBase + hh * 0.36, cz - hd * 1.18, 0.044, 0.038, 0.038, 12, 8, [J.Head, 1]);
    parts.push(bun);
    const pin = new SkinnedMeshPart('SM_Hair • hairpin', cfg.pinMat || cfg.hairMat);
    pin.boneTube([
      { p: [cx - 0.058, yBase + hh * 0.32, cz - hd * 1.18], r: 0.004, jw: [J.Head, 1] },
      { p: [cx + 0.062, yBase + hh * 0.42, cz - hd * 1.18], r: 0.003, jw: [J.Head, 1] },
    ], 6, true, true);
    parts.push(pin);
  } else if (cfg.hairStyle === 'messy_office') {
    // Disheveled spiky office locks falling unevenly onto forehead
    const tuftSpecs = [
      [[-0.04, 0.92, 0.03], [-0.05, 0.78, 0.088], [-0.032, 0.61, 0.094]],
      [[-0.01, 0.96, 0.035], [0.01, 0.84, 0.096], [0.026, 0.68, 0.092]],
      [[0.032, 0.92, 0.025], [0.064, 0.79, 0.072], [0.072, 0.62, 0.056]],
      [[-0.05, 0.95, -0.02], [-0.084, 0.90, -0.04], [-0.092, 0.76, -0.05]],
      [[0.02, 1.00, -0.01], [0.038, 1.07, -0.05], [0.044, 0.99, -0.09]],
      [[-0.02, 0.99, -0.03], [-0.018, 1.06, -0.08], [0.004, 0.96, -0.10]],
    ];
    for (const ts of tuftSpecs) {
      hairLock.ribbon(ts.map(([dx, dy, dz]) => [cx + dx, yBase + hh * dy, cz + dz]), [0.036, 0.026, 0.008], 0.014, () => [J.Head, 1], 5);
    }
  } else if (cfg.hairStyle === 'crew_worker') {
    // Short crew cut with disheveled front crest
    for (const dx of [-0.036, 0, 0.036]) {
      hairLock.ribbon([
        [cx + dx, yBase + hh * 0.96, cz + 0.015],
        [cx + dx * 1.1, yBase + hh * 0.90, cz + 0.074],
        [cx + dx * 0.9, yBase + hh * 0.80, cz + 0.080],
      ], [0.034, 0.028, 0.012], 0.013, () => [J.Head, 1], 5);
    }
  } else if (cfg.hairStyle === 'res_shaggy') {
    // Disheveled shoulder-length dark curtains framing face & drifting across jaw
    const drapeAngles = [-2.6, -2.0, -1.45, -0.95, -0.45, 0.0, 0.45, 0.95, 1.45, 2.0, 2.6];
    for (let i = 0; i < drapeAngles.length; i++) {
      const ang = drapeAngles[i];
      const ox = Math.sin(ang) * hw * 1.04;
      const oz = -Math.cos(ang) * hd * 1.04;
      // Leave narrow front face slit slightly clear except dramatic crooked left strand!
      if (Math.abs(ang) > 2.35) continue;
      const len = 0.25 + (i % 3) * 0.035;
      hairLock.ribbon([
        [cx + ox * 0.72, yBase + hh * 0.84, cz + oz * 0.72],
        [cx + ox * 1.12, yBase + hh * 0.42, cz + oz * 1.10],
        [cx + ox * 1.24, yBase + hh * 0.05, cz + oz * 1.16],
        [cx + ox * 1.32, yBase + hh * 0.05 - len * 0.55, cz + oz * 1.10],
      ], [0.044, 0.048, 0.042, 0.016], 0.018, lockSkin, 5);
    }
    // Dramatic messy bangs across brow/left eye
    hairLock.ribbon([
      [cx + 0.012, yBase + hh * 0.92, cz + 0.044],
      [cx + 0.046, yBase + hh * 0.72, cz + 0.088],
      [cx + 0.056, yBase + hh * 0.46, cz + 0.086],
      [cx + 0.052, yBase + hh * 0.24, cz + 0.068],
    ], [0.032, 0.028, 0.020, 0.008], 0.012, () => [J.Head, 1], 5);
    hairLock.ribbon([
      [cx - 0.010, yBase + hh * 0.94, cz + 0.042],
      [cx - 0.046, yBase + hh * 0.78, cz + 0.086],
      [cx - 0.064, yBase + hh * 0.54, cz + 0.078],
    ], [0.032, 0.024, 0.010], 0.012, () => [J.Head, 1], 5);
  }
  if (hairLock.triCount() > 0) parts.push(hairLock);

  // Tapered organic neck
  const neck = new SkinnedMeshPart('SM_Neck', cfg.skinMat);
  const pNeck = skel.world[J.Neck].pos;
  const pChest = skel.world[J.Chest].pos;
  const nr = cfg.neckR ?? 0.046;
  neck.boneTube([
    { p: [pChest.x, pNeck.y - 0.052, pChest.z + (pNeck.z - pChest.z) * 0.6], rx: nr * 1.18, rz: nr * 1.14, jw: [J.Chest, 0.70, J.Neck, 0.30] },
    { p: [pNeck.x, pNeck.y, pNeck.z], rx: nr, rz: nr * 1.02, jw: [J.Neck, 0.75, J.Chest, 0.15, J.Head, 0.10] },
    { p: [pHead.x, pHead.y + 0.024, pHead.z - 0.004], rx: nr * 0.94, rz: nr * 0.98, jw: [J.Head, 0.65, J.Neck, 0.35] },
  ], 14, true, true);
  parts.push(neck);
}

function buildTorsoAndOutfit(parts, skel, cfg) {
  const pHips = skel.world[J.Hips].pos;
  const pSpine = skel.world[J.Spine].pos;
  const pChest = skel.world[J.Chest].pos;
  const pNeck = skel.world[J.Neck].pos;
  const pUpL = skel.world[J['UpperArm.L']].pos;
  const pUpR = skel.world[J['UpperArm.R']].pos;

  const torsoW = cfg.torsoW; // half-width at chest
  const waistW = cfg.waistW;
  const hipHalfW = cfg.pelvisW;
  const torsoD = cfg.torsoD;
  const bust = cfg.bust ?? 0;
  const seg = 28;

  const hemY = pHips.y - (cfg.tunicHem ?? 0.035);
  const topY = (pUpL.y + pUpR.y) * 0.5 + 0.052;

  const torso = new SkinnedMeshPart(cfg.torsoMeshName || 'SM_Tee • torso', cfg.topMat);
  const rings = [];
  const levels = [
    [0.00, hipHalfW * (cfg.hemFlare ?? 1.03), torsoD * 0.96, pHips.z],
    [0.14, hipHalfW * 0.98, torsoD * 0.92, pHips.z],
    [0.30, waistW, torsoD * 0.84, pSpine.z + 0.004],
    [0.48, (waistW + torsoW) * 0.5, torsoD * 0.90, (pSpine.z + pChest.z) * 0.5],
    [0.68, torsoW, torsoD * 1.02 + bust * 0.65, pChest.z + 0.008],
    [0.83, torsoW * 1.05, torsoD * 0.95 + bust * 0.3, (pChest.z + pNeck.z) * 0.5 + 0.004],
    [0.94, torsoW * 0.72, torsoD * 0.78, pNeck.z],
    [1.00, (cfg.neckR ?? 0.046) * 1.55, (cfg.neckR ?? 0.046) * 1.48, pNeck.z],
  ];
  for (let i = 0; i < levels.length; i++) {
    const [tf, rx, rz, cz] = levels[i];
    const yy = hemY + tf * (topY - hemY);
    const pts = ovalRing(0, yy, cz, rx, rz, seg, (dx, dz, th) => {
      const front = Math.max(0, -Math.cos(th));
      // Subtle pectoral/bust contour on front chest
      if (tf >= 0.55 && tf <= 0.80 && dz > 0) {
        dz += bust * Math.sin((tf - 0.55) / 0.25 * Math.PI) * Math.pow(front, 2.2) * (0.65 + 0.35 * Math.sin(Math.abs(dx / (rx || 1)) * Math.PI));
      }
      // Subtle flattened back & shoulder blade shape
      if (dz < 0) dz *= 0.88;
      // Gently square shoulders slightly around armpit/deltoid height
      if (tf >= 0.78 && tf <= 0.92) dx *= 1.0 + Math.abs(Math.sin(th)) * 0.06;
      // Subtle drape ripple along bottom hem
      if (tf <= 0.14) {
        const wave = Math.sin(th * 5.0) * 0.004;
        dx += Math.sin(th) * wave;
        dz += Math.cos(th) * wave;
      }
      return [dx, dz];
    });
    const jw = (x, y, z) => {
      if (y < pSpine.y - 0.04) return [J.Hips, 0.75, J.Spine, 0.25];
      if (y < pChest.y - 0.04) {
        const t = Math.max(0, Math.min(1, (y - (pSpine.y - 0.04)) / Math.max(0.05, pChest.y - pSpine.y)));
        return [J.Spine, 1 - t, J.Chest, t];
      }
      const wArmL = x > torsoW * 0.68 ? Math.min(0.32, (x - torsoW * 0.68) * 3.0) : 0;
      const wArmR = x < -torsoW * 0.68 ? Math.min(0.32, (-x - torsoW * 0.68) * 3.0) : 0;
      const rem = 1 - wArmL - wArmR;
      const wN = y > topY - 0.05 ? 0.22 : 0;
      return [J.Chest, rem * (1 - wN), J.Neck, rem * wN, J['UpperArm.L'], wArmL, J['UpperArm.R'], wArmR];
    };
    rings.push({ pts, v: 1 - tf, jw });
  }
  torso.loft(rings, { closeU: true, capStart: true, capEnd: true });
  parts.push(torso);

  // Raised collar rib / shirt collar lapels
  const collar = new SkinnedMeshPart('SM_Tee • collar', cfg.collarMat || cfg.topMat);
  const cR = (cfg.neckR ?? 0.046) * 1.48;
  collar.loft([
    { pts: ovalRing(0, topY - 0.010, pNeck.z + 0.004, cR * 1.06, cR * 1.02, 22), v: 0.2, jw: [J.Chest, 0.75, J.Neck, 0.25] },
    { pts: ovalRing(0, topY + 0.014, pNeck.z + 0.002, cR * 0.96, cR * 0.92, 22, (dx, dz, th) => [dx, dz + (dz > 0 && cfg.openCollar ? 0.012 : 0)]), v: 0.5, jw: [J.Chest, 0.55, J.Neck, 0.45] },
    { pts: ovalRing(0, topY + 0.010, pNeck.z + 0.002, cR * 0.84, cR * 0.80, 22), v: 0.8, jw: [J.Chest, 0.50, J.Neck, 0.50] },
  ], { closeU: true });
  parts.push(collar);

  // Character-specific outfit storytelling details!
  if (cfg.outfit === 'my') {
    // Slim crossbody strap + mini phone pouch on right hip
    const strap = new SkinnedMeshPart('SM_Pouch • strap', cfg.strapMat);
    strap.ribbon([
      [-0.088, topY - 0.006, pNeck.z + 0.005],
      [-0.068, pChest.y + 0.08, pChest.z + torsoD * 1.02 + bust],
      [0.024, pChest.y - 0.02, pChest.z + torsoD * 1.05 + bust * 0.5],
      [hipHalfW * 0.98, pHips.y + 0.03, pHips.z + 0.05],
      [hipHalfW * 1.02, pHips.y + 0.02, pHips.z - 0.03],
      [0.02, pChest.y - 0.02, pChest.z - torsoD * 0.92],
      [-0.088, topY - 0.006, pNeck.z - 0.02],
    ], [0.014, 0.014, 0.014, 0.014, 0.014, 0.014, 0.014], 0.005, (x, y) => (y < pSpine.y ? [J.Hips, 0.8, J.Spine, 0.2] : [J.Chest, 0.85, J.Spine, 0.15]), 5);
    parts.push(strap);
    const pouch = new SkinnedMeshPart('SM_Pouch • bag', cfg.strapMat);
    pouch.ellipsoid(hipHalfW * 1.06, pHips.y + 0.00, pHips.z + 0.01, 0.022, 0.054, 0.044, 10, 8, [J.Hips, 1]);
    parts.push(pouch);
  } else if (cfg.outfit === 'z_office') {
    // Dark office lanyard strap + crooked ID badge card + leather belt & buckle
    const lan = new SkinnedMeshPart('SM_Lanyard', cfg.strapMat);
    lan.ribbon([
      [-0.046, topY + 0.006, pNeck.z - 0.010],
      [-0.048, pChest.y + 0.10, pChest.z + torsoD * 1.01],
      [-0.004, pChest.y - 0.04, pChest.z + torsoD * 1.08],
      [0.048, pChest.y + 0.10, pChest.z + torsoD * 1.01],
      [0.046, topY + 0.006, pNeck.z - 0.010],
    ], [0.014, 0.014, 0.014, 0.014, 0.014], 0.004, () => [J.Chest, 1], 4);
    parts.push(lan);
    const badge = new SkinnedMeshPart('SM_IDBadge', cfg.badgeMat);
    badge.ellipsoid(0.008, pChest.y - 0.088, pChest.z + torsoD * 1.11, 0.032, 0.044, 0.004, 8, 4, [J.Chest, 1], [0.08, 0.05, 0.18]);
    parts.push(badge);
    buildBelt(parts, pHips.y + 0.015, pHips.z, hipHalfW * 1.02, torsoD * 0.96, cfg.beltMat, cfg.metalMat);
  } else if (cfg.outfit === 'z_worker') {
    // Heavy utility belt + radio pouch + buckle
    buildBelt(parts, pHips.y + 0.018, pHips.z, hipHalfW * 1.04, torsoD * 0.98, cfg.beltMat, cfg.metalMat);
    const rp = new SkinnedMeshPart('SM_UtilityPouch', cfg.beltMat);
    rp.ellipsoid(-hipHalfW * 1.08, pHips.y + 0.00, pHips.z + 0.02, 0.028, 0.058, 0.042, 8, 6, [J.Hips, 1]);
    rp.ellipsoid(hipHalfW * 1.06, pHips.y + 0.00, pHips.z - 0.02, 0.026, 0.050, 0.052, 8, 6, [J.Hips, 1]);
    parts.push(rp);
  }
}

function buildBelt(parts, y, z, rx, rz, beltMat, metalMat) {
  const belt = new SkinnedMeshPart('SM_Belt', beltMat);
  belt.loft([
    { pts: ovalRing(0, y - 0.018, z, rx * 1.02, rz * 1.02, 20), v: 0, jw: [J.Hips, 0.85, J.Spine, 0.15] },
    { pts: ovalRing(0, y + 0.018, z, rx * 1.02, rz * 1.02, 20), v: 1, jw: [J.Hips, 0.85, J.Spine, 0.15] },
  ], { closeU: true });
  parts.push(belt);
  const bkl = new SkinnedMeshPart('SM_Belt • buckle', metalMat);
  bkl.ellipsoid(0, y, z + rz * 1.04, 0.026, 0.022, 0.008, 8, 4, [J.Hips, 0.85, J.Spine, 0.15]);
  parts.push(bkl);
}

function buildLegsAndShoes(parts, skel, cfg) {
  const pHips = skel.world[J.Hips].pos;
  const hipHalfW = cfg.pelvisW;
  const torsoD = cfg.torsoD;

  // Trousers mesh (MUST be named SM_Trousers for VCLPlayer.UpdateVisibility!)
  const trousers = new SkinnedMeshPart('SM_Trousers', cfg.pantsMat);

  // Pelvis / seat block lofted smoothly down to thigh split
  trousers.loft([
    { pts: ovalRing(0, pHips.y - 0.095, pHips.z, hipHalfW * 1.02, torsoD * 0.96, 18), v: 0.25, jw: [J.Hips, 0.72, J['Thigh.L'], 0.14, J['Thigh.R'], 0.14] },
    { pts: ovalRing(0, pHips.y - 0.015, pHips.z, hipHalfW * 1.04, torsoD * 0.98, 18), v: 0.12, jw: [J.Hips, 0.90, J.Spine, 0.10] },
    { pts: ovalRing(0, pHips.y + 0.055, pHips.z, hipHalfW * 0.97, torsoD * 0.92, 18), v: 0.02, jw: [J.Hips, 0.80, J.Spine, 0.20] },
  ], { closeU: true, capStart: true, capEnd: true });

  for (const side of ['L', 'R']) {
    const sx = side === 'L' ? 1 : -1;
    const jTh = J[`Thigh.${side}`], jSh = J[`Shin.${side}`], jFt = J[`Foot.${side}`];
    const pTh = skel.world[jTh].pos;
    const pSh = skel.world[jSh].pos;
    const pFt = skel.world[jFt].pos;
    const lerpPt = (a, b, t) => [a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t];

    const rTh = cfg.thighR;
    const rKn = cfg.kneeR;
    const rCf = cfg.calfR;
    const rAnk = cfg.ankleHemR;
    const cuffY = pFt.y + (cfg.cuffAboveAnkle ?? 0.032);
    const legTop = [pTh.x * 0.86, pTh.y + 0.018, pTh.z];
    const cuffPt = lerpPt(pSh, pFt, Math.min(0.95, (pSh.y - cuffY) / Math.max(0.05, pSh.y - pFt.y)));

    // High ring density around knee so bending stays crisp and organic!
    trousers.boneTube([
      { p: legTop, rx: rTh * 1.06, rz: rTh * 1.08, v: 0.10, jw: [J.Hips, 0.55, jTh, 0.45] },
      { p: lerpPt(pTh, pSh, 0.22), rx: rTh * 1.00, rz: rTh * 1.02, v: 0.24, jw: [J.Hips, 0.16, jTh, 0.84] },
      { p: lerpPt(pTh, pSh, 0.52), rx: rTh * 0.90, rz: rTh * 0.93, v: 0.40, jw: [jTh, 0.96, jSh, 0.04] },
      { p: lerpPt(pTh, pSh, 0.84), rx: rKn * 1.06, rz: rKn * 1.08, v: 0.52, jw: [jTh, 0.72, jSh, 0.28] },
      { p: [pSh.x, pSh.y, pSh.z], rx: rKn, rz: rKn * 1.02, v: 0.56, jw: [jTh, 0.48, jSh, 0.52] },
      { p: lerpPt(pSh, pFt, 0.14), rx: rKn * 1.04, rz: rKn * 1.06, v: 0.62, jw: [jTh, 0.18, jSh, 0.82] },
      { p: lerpPt(pSh, pFt, 0.34), rx: rCf, rz: rCf * 1.05, v: 0.74, jw: [jSh, 1.0] },
      { p: lerpPt(pSh, pFt, 0.72), rx: rAnk * 1.12, rz: rAnk * 1.12, v: 0.88, jw: [jSh, 0.94, jFt, 0.06] },
      { p: cuffPt, rx: rAnk, rz: rAnk, v: 0.98, jw: [jSh, 0.86, jFt, 0.14] },
    ], 20, true, true, false);

    // Optional cargo thigh pockets on Zombie-Worker
    if (cfg.cargoPockets) {
      const mp = lerpPt(pTh, pSh, 0.44);
      trousers.ellipsoid(mp[0] + sx * rTh * 0.96, mp[1], mp[2] + 0.01, 0.022, 0.072, 0.056, 8, 6, [jTh, 1]);
    }

    // Bare ankle skin visible above slip-ons / sandals
    const ankle = new SkinnedMeshPart(`SM_Ankle ${side}`, cfg.skinMat);
    ankle.boneTube([
      { p: [pFt.x, cuffY + 0.018, pFt.z], r: cfg.bareAnkleR ?? 0.036, jw: [jSh, 0.70, jFt, 0.30] },
      { p: [pFt.x, pFt.y - 0.014, pFt.z + 0.008], r: (cfg.bareAnkleR ?? 0.036) * 0.96, jw: [jSh, 0.25, jFt, 0.75] },
    ], 12, false, false);
    parts.push(ankle);

    // Shoes or house sandals grounded cleanly at Y = 0!
    const soleH = cfg.soleH ?? 0.022;
    const shoeW = cfg.shoeW ?? 0.044;
    const heelZ = pFt.z - 0.054;
    const toeZ = skel.spec.footFwd + 0.012;
    const footCx = pFt.x;

    // SM_Slip-on • sole L/R (matches VCLPlayer.UpdateVisibility "sole"!)
    const sole = new SkinnedMeshPart(`SM_Slip-on • sole ${side}`, cfg.soleMat);
    const sPts = (yy, scale = 1.0) => [
      [footCx - shoeW * 0.78 * scale, yy, heelZ + 0.008],
      [footCx - shoeW * 0.94 * scale, yy, heelZ + (toeZ - heelZ) * 0.32],
      [footCx - shoeW * 1.04 * scale, yy, heelZ + (toeZ - heelZ) * 0.68],
      [footCx - shoeW * 0.80 * scale, yy, toeZ - 0.014],
      [footCx, yy, toeZ],
      [footCx + shoeW * 0.80 * scale, yy, toeZ - 0.014],
      [footCx + shoeW * 1.04 * scale, yy, heelZ + (toeZ - heelZ) * 0.68],
      [footCx + shoeW * 0.94 * scale, yy, heelZ + (toeZ - heelZ) * 0.32],
      [footCx + shoeW * 0.78 * scale, yy, heelZ + 0.008],
      [footCx, yy, heelZ],
    ];
    sole.loft([
      { pts: sPts(0.0, 0.96), v: 0, jw: [jFt, 1] },
      { pts: sPts(soleH * 0.55, 1.02), v: 0.5, jw: [jFt, 1] },
      { pts: sPts(soleH, 1.00), v: 1.0, jw: [jFt, 1] },
    ], { closeU: true, capStart: true, capEnd: true });
    parts.push(sole);

    if (cfg.sandal) {
      // Bare foot resting on EVA sandal sole + arched top strap
      const ft = new SkinnedMeshPart(`SM_Foot ${side}`, cfg.skinMat);
      ft.loft([
        { pts: sPts(soleH, 0.86), v: 0, jw: [jFt, 1] },
        { pts: sPts(soleH + 0.022, 0.78).map(([x, y, z]) => [x, z < pFt.z + 0.05 ? y + 0.024 : y - 0.002, z]), v: 0.7, jw: [jFt, 1] },
        { pts: sPts(soleH + 0.036, 0.45).map(([x, y, z]) => [x, z < pFt.z + 0.05 ? y + 0.020 : y - 0.012, z]), v: 1.0, jw: [jFt, 1] },
      ], { closeU: true, capStart: false, capEnd: true });
      parts.push(ft);
      const strap = new SkinnedMeshPart(`SM_Slip-on • upper ${side}`, cfg.shoeMat);
      const stZ = heelZ + (toeZ - heelZ) * 0.60;
      strap.loft([
        { pts: ovalRing(footCx, soleH + 0.024, stZ - 0.028, shoeW * 0.96, 0.026, 12), v: 0, jw: [jFt, 1] },
        { pts: ovalRing(footCx, soleH + 0.044, stZ + 0.028, shoeW * 0.94, 0.024, 12), v: 1, jw: [jFt, 1] },
      ], { closeU: true });
      parts.push(strap);
    } else {
      // Closed sneaker / leather shoe / work boot upper
      const upper = new SkinnedMeshPart(`SM_Slip-on • upper ${side}`, cfg.shoeMat);
      const upH = cfg.boot ? 0.118 : 0.058;
      upper.loft([
        { pts: sPts(soleH - 0.001, 0.98), v: 0, jw: [jFt, 1] },
        { pts: sPts(soleH + 0.028, 0.94).map(([x, y, z]) => [x, z < pFt.z + 0.05 ? y + 0.014 : y - 0.002, z]), v: 0.45, jw: [jFt, 1] },
        { pts: sPts(soleH + 0.046, 0.68).map(([x, y, z]) => [x, z < pFt.z + 0.055 ? soleH + upH * 0.85 : soleH + 0.036, Math.min(z, pFt.z + 0.095)]), v: 0.85, jw: cfg.boot ? [jFt, 0.55, jSh, 0.45] : [jFt, 1] },
        { pts: ovalRing(footCx, soleH + upH, pFt.z, shoeW * 0.86, 0.048, 10), v: 1.0, jw: cfg.boot ? [jSh, 0.72, jFt, 0.28] : [jFt, 1] },
      ], { closeU: true, capEnd: true });
      parts.push(upper);
    }
  }
  parts.push(trousers);
}

function buildArmsAndHands(parts, skel, cfg, fpsOnly = false) {
  const segArm = fpsOnly ? 16 : 16;
  const segFinger = fpsOnly ? 9 : 9;
  const lerpPt = (a, b, t) => [a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t];

  for (const side of ['L', 'R']) {
    const sx = side === 'L' ? 1 : -1;
    const jUp = J[`UpperArm.${side}`], jFo = J[`Forearm.${side}`], jHa = J[`Hand.${side}`];
    const pUp = skel.world[jUp].pos;
    const pFo = skel.world[jFo].pos;
    const pHa = skel.world[jHa].pos;

    const rBi = cfg.bicepR;
    const rEl = cfg.elbowR;
    const rWr = cfg.wristR;
    const isLong = cfg.longSleeve;
    const isThreeQuarter = cfg.threeQuarterSleeve;

    // Sleeve (short tee, 3/4 ao ba ba, or rolled dress shirt)
    const sleeveEndT = isLong ? 0.90 : (isThreeQuarter ? 0.45 : 0.60);
    const sleeveEndPt = isLong || isThreeQuarter
      ? lerpPt(pFo, pHa, isLong ? 0.88 : 0.36)
      : lerpPt(pUp, pFo, sleeveEndT);
    const sleeveMat = cfg.topMat;
    const sleeve = new SkinnedMeshPart(`SM_Tee • sleeve ${side}`, sleeveMat);

    const sSamples = [
      { p: [pUp.x - sx * 0.028, pUp.y + 0.016, pUp.z], r: rBi * 1.38, v: 0.20, jw: [J.Chest, 0.42, jUp, 0.58] },
      { p: lerpPt(pUp, pFo, 0.14), r: rBi * 1.28, v: 0.32, jw: [J.Chest, 0.18, jUp, 0.82] },
      { p: lerpPt(pUp, pFo, 0.42), r: rBi * 1.22, v: 0.48, jw: [jUp, 1] },
    ];
    if (isLong || isThreeQuarter) {
      sSamples.push({ p: lerpPt(pUp, pFo, 0.88), r: rEl * 1.34, v: 0.62, jw: [jUp, 0.68, jFo, 0.32] });
      sSamples.push({ p: [pFo.x, pFo.y, pFo.z], r: rEl * 1.28, v: 0.68, jw: [jUp, 0.48, jFo, 0.52] });
      sSamples.push({ p: sleeveEndPt, r: (isLong ? rWr : rEl) * 1.32, v: 0.92, jw: [jFo, 1] });
    } else {
      sSamples.push({ p: sleeveEndPt, r: rBi * 1.20, v: 0.72, jw: [jUp, 0.95, jFo, 0.05] });
    }
    sleeve.boneTube(sSamples, fpsOnly ? 16 : 16, true, true, false);
    parts.push(sleeve);

    // Arm skin tube (from inside sleeve down to wrist)
    const arm = new SkinnedMeshPart(`SM_Arm ${side}`, cfg.skinMat);
    const armStart = isLong ? lerpPt(pFo, pHa, 0.74) : (isThreeQuarter ? lerpPt(pFo, pHa, 0.25) : lerpPt(pUp, pFo, 0.40));
    const aSamples = [];
    if (!isLong && !isThreeQuarter) {
      aSamples.push({ p: armStart, r: rBi * 0.98, jw: [jUp, 1] });
      aSamples.push({ p: lerpPt(pUp, pFo, 0.80), r: rEl * 1.08, jw: [jUp, 0.82, jFo, 0.18] });
      aSamples.push({ p: [pFo.x, pFo.y, pFo.z], r: rEl, jw: [jUp, 0.48, jFo, 0.52] });
      aSamples.push({ p: lerpPt(pFo, pHa, 0.20), r: rEl * 1.02, jw: [jUp, 0.16, jFo, 0.84] });
    } else {
      aSamples.push({ p: armStart, r: isLong ? rWr * 1.06 : rEl * 0.98, jw: [jFo, 1] });
    }
    aSamples.push({ p: lerpPt(pFo, pHa, 0.65), r: rWr * 1.18, jw: [jFo, 0.96, jHa, 0.04] });
    aSamples.push({ p: lerpPt(pFo, pHa, 0.92), r: rWr * 1.02, jw: [jFo, 0.55, jHa, 0.45] });
    aSamples.push({ p: [pHa.x, pHa.y, pHa.z], r: rWr * 0.96, jw: [jFo, 0.22, jHa, 0.78] });
    arm.boneTube(aSamples, segArm, true, true);
    parts.push(arm);

    // Silver watch/bracelet on left wrist for My (and My-FPS-Arms!)
    if (cfg.hasWatch && side === 'L') {
      const watch = new SkinnedMeshPart('SM_Watch • L', cfg.metalMat);
      const wp = lerpPt(pFo, pHa, 0.86);
      watch.boneTube([
        { p: lerpPt(pFo, pHa, 0.82), r: rWr * 1.13, jw: [jFo, 0.65, jHa, 0.35] },
        { p: lerpPt(pFo, pHa, 0.91), r: rWr * 1.11, jw: [jFo, 0.55, jHa, 0.45] },
      ], 14, true, true);
      watch.ellipsoid(wp[0] + 0.022, wp[1], wp[2] - 0.004, 0.008, 0.015, 0.014, 10, 6, [jFo, 0.6, jHa, 0.4]);
      parts.push(watch);
    }

    // Palm (sculpted flattened wedge along Hand bone!)
    const hM = new THREE.Matrix4().compose(pHa, skel.world[jHa].q, v3(1, 1, 1));
    const hS = cfg.handLen / 0.082;
    const palm = new SkinnedMeshPart(`SM_Hand • palm ${side}`, cfg.skinMat);
    const hPt = (lx, ly, lz) => {
      const p = v3(lx * hS, ly * hS, lz * hS).applyMatrix4(hM);
      return [p.x, p.y, p.z];
    };
    palm.boneTube([
      { p: hPt(0, -0.002, 0), rx: 0.014 * hS, rz: 0.022 * hS, jw: [jFo, 0.25, jHa, 0.75] },
      { p: hPt(0.004 * sx, 0.036, 0.001), rx: 0.014 * hS, rz: 0.032 * hS, jw: [jHa, 1] },
      { p: hPt(0.008 * sx, 0.080, 0.001), rx: 0.011 * hS, rz: 0.033 * hS, jw: [jHa, 0.90] },
    ], fpsOnly ? 12 : 10, true, true);
    parts.push(palm);

    // 4 Articulated Fingers (Finger 1..4 L/R)
    const fNames = ['Finger1', 'Finger2', 'Finger3', 'Finger4'];
    const fRad = [0.0076, 0.0080, 0.0075, 0.0066];
    for (let fi = 0; fi < 4; fi++) {
      const fn = fNames[fi];
      const j1 = J[`${fn}01.${side}`], j2 = J[`${fn}02.${side}`];
      const p1 = skel.world[j1].pos;
      const p2 = skel.world[j2].pos;
      const dir = p2.clone().sub(p1).normalize();
      const pTip = p2.clone().addScaledVector(dir, (fi === 1 ? 0.034 : fi === 3 ? 0.024 : 0.030) * hS);
      const fr = fRad[fi] * hS;
      const fMesh = new SkinnedMeshPart(`SM_Finger ${fi + 1} ${side}`, cfg.skinMat);
      fMesh.boneTube([
        { p: [p1.x, p1.y + 0.008, p1.z], r: fr * 1.05, jw: [jHa, 0.45, j1, 0.55] },
        { p: [p1.x, p1.y, p1.z], r: fr, jw: [j1, 0.92, jHa, 0.08] },
        { p: [p2.x, p2.y, p2.z], r: fr * 0.88, jw: [j1, 0.45, j2, 0.55] },
        { p: [pTip.x, pTip.y, pTip.z], r: fr * 0.62, jw: [j2, 1] },
      ], segFinger, true, true);
      parts.push(fMesh);
    }

    // Opposable Thumb
    const jt1 = J[`Thumb01.${side}`], jt2 = J[`Thumb02.${side}`];
    const pt1 = skel.world[jt1].pos, pt2 = skel.world[jt2].pos;
    const tdir = pt2.clone().sub(pt1).normalize();
    const pTTip = pt2.clone().addScaledVector(tdir, 0.029 * hS);
    const thR = 0.0096 * hS;
    const thumb = new SkinnedMeshPart(`SM_Thumb ${side}`, cfg.skinMat);
    thumb.boneTube([
      { p: [pt1.x, pt1.y + 0.012, pt1.z], r: thR * 1.25, jw: [jHa, 0.55, jt1, 0.45] },
      { p: [pt1.x, pt1.y, pt1.z], r: thR * 1.05, jw: [jt1, 0.92, jHa, 0.08] },
      { p: [pt2.x, pt2.y, pt2.z], r: thR * 0.92, jw: [jt1, 0.45, jt2, 0.55] },
      { p: [pTTip.x, pTTip.y, pTTip.z], r: thR * 0.68, jw: [jt2, 1] },
    ], segFinger, true, true);
    parts.push(thumb);
  }
}

// ============================================================================
// 6. Character-Space Pose & Baked 30 FPS Animation Builder
// ============================================================================
/**
 * Build a full-skeleton pose by applying intuitive character-space Euler XYZ (degrees)
 * deltas on top of each bone's rest world orientation!
 * Right-hand rule in glTF (+X left, +Y up, +Z forward):
 *   - Around +X: negative angle swings hanging limbs (-Y) FORWARD (+Z); positive swings torso (+Y) FORWARD (+Z)!
 *   - Around +Y: positive turns toward +X (left).
 *   - Around +Z: positive tilts +X upward / torso left->upward.
 */
function evalPose(skel, deltasDeg = {}, hipsOffset = [0, 0, 0]) {
  const localT = skel.localT.map((t) => t.clone());
  const localR = skel.localR.map((r) => r.clone());
  localT[J.Hips].add(v3(hipsOffset[0], hipsOffset[1], hipsOffset[2]));

  // Walk joints in parent-before-child topological order computing new world orientations
  const worldR = new Array(40);
  const worldP = new Array(40);
  for (let i = 0; i < 40; i++) {
    const pi = JOINT_PARENT[i];
    const name = JOINT_NAMES[i];
    const parentWR = pi >= 0 ? worldR[pi] : quat();
    const parentWP = pi >= 0 ? worldP[pi] : v3(0, 0, 0);

    const restParentWR = pi >= 0 ? skel.world[pi].q : quat();
    const restWR = skel.world[i].q;
    const d = deltasDeg[name];
    if (d) {
      const dq = new THREE.Quaternion().setFromEuler(
        new THREE.Euler(
          (d[0] || 0) * Math.PI / 180,
          (d[1] || 0) * Math.PI / 180,
          (d[2] || 0) * Math.PI / 180,
          'YXZ',
        ),
      );
      // Express character-space delta in parent's rest frame so FK inherits all ancestor rotations!
      localR[i] = restParentWR.clone().invert().multiply(dq).multiply(restWR).normalize();
    }
    worldR[i] = parentWR.clone().multiply(localR[i]).normalize();
    worldP[i] = localT[i].clone().applyQuaternion(parentWR).add(parentWP);
  }
  return { localT, localR, worldP, worldR };
}

function bakeClip(name, duration, fps, skel, poseFn) {
  const count = Math.max(2, Math.round(duration * fps) + 1);
  const times = new Float32Array(count);
  const rotTracks = Array.from({ length: 40 }, () => new Float32Array(count * 4));
  const posTracks = Array.from({ length: 40 }, () => new Float32Array(count * 3));
  const prevQ = new Array(40).fill(null);

  for (let k = 0; k < count; k++) {
    const u = k / (count - 1);
    times[k] = Number((u * duration).toFixed(6));
    const { deltas, hips } = poseFn(u, duration);
    const pose = evalPose(skel, deltas, hips || [0, 0, 0]);
    for (let i = 0; i < 40; i++) {
      let q = pose.localR[i];
      // Continuous quaternion hemisphere sign flip avoidance!
      if (prevQ[i] && prevQ[i].dot(q) < 0) q = quat(-q.x, -q.y, -q.z, -q.w);
      prevQ[i] = q.clone();
      rotTracks[i][k * 4 + 0] = q.x;
      rotTracks[i][k * 4 + 1] = q.y;
      rotTracks[i][k * 4 + 2] = q.z;
      rotTracks[i][k * 4 + 3] = q.w;
      const t = pose.localT[i];
      posTracks[i][k * 3 + 0] = t.x;
      posTracks[i][k * 3 + 1] = t.y;
      posTracks[i][k * 3 + 2] = t.z;
    }
  }
  return { name, duration, times, rotTracks, posTracks };
}

function fingerCurl(amtL, amtR) {
  const d = {};
  for (const [side, a] of [['L', amtL], ['R', amtR]]) {
    const sx = side === 'L' ? 1 : -1;
    for (const f of ['Finger1', 'Finger2', 'Finger3', 'Finger4']) {
      d[`${f}01.${side}`] = [0, 0, sx * -a * 0.8];
      d[`${f}02.${side}`] = [0, 0, sx * -a * 1.1];
    }
    d[`Thumb01.${side}`] = [-a * 0.25, 0, sx * -a * 0.4];
    d[`Thumb02.${side}`] = [-a * 0.2, 0, sx * -a * 0.45];
  }
  return d;
}

const S2 = (u) => Math.sin(u * Math.PI * 2);
const C2 = (u) => Math.cos(u * Math.PI * 2);
const smoothstep = (e0, e1, x) => {
  const t = Math.max(0, Math.min(1, (x - e0) / (e1 - e0)));
  return t * t * (3 - 2 * t);
};

// Shared full-body player locomotion clips (for My-v1-SoftMotion.glb)
function makePlayerClips(skel) {
  const clips = [];
  clips.push(bakeClip('Idle', 3.033333, 30, skel, (u) => {
    const br = S2(u);
    return {
      hips: [0.004 * S2(u), 0.004 * C2(u * 2), 0],
      deltas: {
        Hips: [0, 2 * S2(u), 1.5 * S2(u)],
        Spine: [1.5 + 1.4 * br, -1.5 * S2(u), -1.0 * S2(u)],
        Chest: [1.2 + 2.0 * br, 0, 0],
        Neck: [-1.0 * br, 2.5 * S2(u), 0],
        Head: [-1.0 - 0.8 * br, -2.0 * S2(u), 1.2 * C2(u)],
        'UpperArm.L': [-4 + 2.5 * br, 0, 7 + 1.5 * br],
        'UpperArm.R': [-4 + 2.5 * br, 0, -7 - 1.5 * br],
        'Forearm.L': [-14 - 3 * br, 0, 0],
        'Forearm.R': [-14 - 3 * br, 0, 0],
        'Thigh.L': [-2, 0, 2],
        'Thigh.R': [1, 0, -2],
        'Shin.L': [4, 0, 0],
        'Shin.R': [2, 0, 0],
        ...fingerCurl(18, 18),
      },
    };
  }));

  clips.push(bakeClip('Walk', 1.033333, 30, skel, (u) => {
    const p = S2(u);
    const bob = -0.022 + 0.026 * Math.abs(C2(u));
    const thL = -26 * p - 6, thR = 26 * p - 6;
    const knL = Math.max(4, 34 * Math.max(0, C2(u) + 0.15) + 6 * Math.max(0, -p));
    const knR = Math.max(4, 34 * Math.max(0, -C2(u) + 0.15) + 6 * Math.max(0, p));
    return {
      hips: [0.012 * p, bob, 0],
      deltas: {
        Hips: [3, -6 * p, 3 * p],
        Spine: [3, 8 * p, -2 * p],
        Chest: [2, 5 * p, -1 * p],
        Head: [-3, -4 * p, 0],
        'Thigh.L': [thL, 0, 2],
        'Shin.L': [knL, 0, 0],
        'Foot.L': [-knL * 0.4 - 6 * p, 0, 0],
        'Thigh.R': [thR, 0, -2],
        'Shin.R': [knR, 0, 0],
        'Foot.R': [-knR * 0.4 + 6 * p, 0, 0],
        'UpperArm.L': [24 * p - 4, 0, 6],
        'Forearm.L': [-22 - 12 * Math.max(0, -p), 0, 0],
        'UpperArm.R': [-24 * p - 4, 0, -6],
        'Forearm.R': [-22 - 12 * Math.max(0, p), 0, 0],
        ...fingerCurl(24, 24),
      },
    };
  }));

  clips.push(bakeClip('Run', 0.733333, 30, skel, (u) => {
    const p = S2(u);
    const bob = -0.055 + 0.052 * Math.abs(S2(u));
    const thL = -46 * p - 14, thR = 46 * p - 14;
    const knL = 16 + 68 * Math.max(0, -C2(u) * 0.7 + 0.35);
    const knR = 16 + 68 * Math.max(0, C2(u) * 0.7 + 0.35);
    return {
      hips: [0.015 * p, bob, 0.02],
      deltas: {
        Hips: [10, -10 * p, 4 * p],
        Spine: [10, 12 * p, -3 * p],
        Chest: [6, 8 * p, 0],
        Head: [-16, -6 * p, 0],
        'Thigh.L': [thL, 0, 3],
        'Shin.L': [knL, 0, 0],
        'Foot.L': [-knL * 0.32 + 12 * p, 0, 0],
        'Thigh.R': [thR, 0, -3],
        'Shin.R': [knR, 0, 0],
        'Foot.R': [-knR * 0.32 - 12 * p, 0, 0],
        'UpperArm.L': [46 * p - 8, 0, 9],
        'Forearm.L': [-74 - 16 * Math.max(0, -p), 0, 0],
        'UpperArm.R': [-46 * p - 8, 0, -9],
        'Forearm.R': [-74 - 16 * Math.max(0, p), 0, 0],
        ...fingerCurl(48, 48),
      },
    };
  }));

  clips.push(bakeClip('CrouchIdle', 2.166667, 30, skel, (u) => {
    const br = S2(u);
    return {
      hips: [0, -0.25 + 0.008 * br, -0.09],
      deltas: {
        Hips: [18, 0, 0],
        Spine: [14 + 2 * br, 0, 0],
        Chest: [12 + 2.5 * br, 0, 0],
        Head: [-28 - 2 * br, 3 * br, 0],
        'Thigh.L': [-64, 0, 7],
        'Shin.L': [84, 0, 0],
        'Foot.L': [-22, 0, 0],
        'Thigh.R': [-58, 0, -7],
        'Shin.R': [78, 0, 0],
        'Foot.R': [-20, 0, 0],
        'UpperArm.L': [-34, 0, 11],
        'Forearm.L': [-46 + 4 * br, 0, 0],
        'UpperArm.R': [-34, 0, -11],
        'Forearm.R': [-46 + 4 * br, 0, 0],
        ...fingerCurl(28, 28),
      },
    };
  }));

  clips.push(bakeClip('CrouchWalk', 1.433333, 30, skel, (u) => {
    const p = S2(u);
    const bob = -0.26 + 0.022 * Math.abs(C2(u));
    return {
      hips: [0.012 * p, bob, -0.09],
      deltas: {
        Hips: [20, -6 * p, 3 * p],
        Spine: [15, 7 * p, 0],
        Chest: [10, 4 * p, 0],
        Head: [-30, -3 * p, 0],
        'Thigh.L': [-62 - 22 * p, 0, 7],
        'Shin.L': [82 + 22 * Math.max(0, C2(u)), 0, 0],
        'Foot.L': [-24 - 10 * p, 0, 0],
        'Thigh.R': [-62 + 22 * p, 0, -7],
        'Shin.R': [82 + 22 * Math.max(0, -C2(u)), 0, 0],
        'Foot.R': [-24 + 10 * p, 0, 0],
        'UpperArm.L': [-28 + 16 * p, 0, 12],
        'Forearm.L': [-52, 0, 0],
        'UpperArm.R': [-28 - 16 * p, 0, -12],
        'Forearm.R': [-52, 0, 0],
        ...fingerCurl(34, 34),
      },
    };
  }));

  clips.push(bakeClip('Jump', 1.300000, 30, skel, (u) => {
    // Anticipation crouch -> explosive leap apex -> tuck -> cushion landing -> recover
    let y = 0, thigh = 0, shin = 0, spine = 0, arm = 0;
    if (u < 0.22) {
      const t = smoothstep(0, 0.22, u);
      y = -0.18 * t; thigh = -44 * t; shin = 58 * t; spine = 18 * t; arm = 30 * t;
    } else if (u < 0.52) {
      const t = (u - 0.22) / 0.30;
      y = -0.18 + 0.44 * Math.sin(t * Math.PI * 0.5);
      thigh = -44 + 28 * t; shin = 58 - 22 * t; spine = 18 - 26 * t; arm = 30 - 110 * t;
    } else if (u < 0.78) {
      const t = (u - 0.52) / 0.26;
      y = 0.26 * (1 - t * t) - 0.14 * t;
      thigh = -16 - 24 * t; shin = 36 + 22 * t; spine = -8 + 20 * t; arm = -80 + 50 * t;
    } else {
      const t = smoothstep(0.78, 1.0, u);
      y = -0.14 * (1 - t); thigh = -40 * (1 - t); shin = 58 * (1 - t); spine = 12 * (1 - t); arm = -30 * (1 - t);
    }
    return {
      hips: [0, y, -0.02],
      deltas: {
        Spine: [spine, 0, 0],
        Chest: [spine * 0.5, 0, 0],
        Head: [-spine * 0.8, 0, 0],
        'Thigh.L': [thigh, 0, 4],
        'Shin.L': [shin, 0, 0],
        'Foot.L': [-shin * 0.35, 0, 0],
        'Thigh.R': [thigh + 6, 0, -4],
        'Shin.R': [shin - 4, 0, 0],
        'Foot.R': [-shin * 0.30, 0, 0],
        'UpperArm.L': [arm, 0, 14],
        'Forearm.L': [-48, 0, 0],
        'UpperArm.R': [arm, 0, -14],
        'Forearm.R': [-48, 0, 0],
        ...fingerCurl(36, 36),
      },
    };
  }));

  return clips;
}

// FPS Arms clips for My-FPS-Arms.glb (matches Thien-FPS-Arms Hand.R grip convention: -Z UP, +Y forward-inward!)
function makeFpsArmClips(skel) {
  const clips = [];
  clips.push(bakeClip('FP_Idle', 3.033333, 30, skel, (u) => {
    const br = S2(u);
    return {
      deltas: {
        'UpperArm.L': [-22 + 2.0 * br, -8, 12],
        'Forearm.L': [-42 + 2.5 * br, 6, 0],
        'Hand.L': [-6, 4, -8],
        'UpperArm.R': [-24 + 2.0 * br, 8, -12],
        'Forearm.R': [-44 + 2.5 * br, -6, 0],
        'Hand.R': [-6, -4, 8],
        ...fingerCurl(26, 26),
      },
    };
  }));

  clips.push(bakeClip('FP_Walk', 1.033333, 30, skel, (u) => {
    const p = S2(u);
    const b = C2(u * 2);
    return {
      deltas: {
        'UpperArm.L': [-36 + 10 * p, -10, 14],
        'Forearm.L': [-52 + 8 * b, 8, 0],
        'Hand.L': [-6, 6, -10],
        'UpperArm.R': [-36 - 10 * p, 10, -14],
        'Forearm.R': [-52 - 8 * b, -8, 0],
        'Hand.R': [-6, -6, 10],
        ...fingerCurl(32, 32),
      },
    };
  }));

  clips.push(bakeClip('FP_Run', 0.733333, 30, skel, (u) => {
    const p = S2(u);
    return {
      deltas: {
        'UpperArm.L': [-58 + 18 * p, -14, 16],
        'Forearm.L': [-84 - 10 * p, 10, -4],
        'Hand.L': [-12, 10, -10],
        'UpperArm.R': [-58 - 18 * p, 14, -16],
        'Forearm.R': [-84 + 10 * p, -10, 4],
        'Hand.R': [-12, -10, 10],
        ...fingerCurl(58, 58),
      },
    };
  }));

  // CRITICAL: FP_Hold raises Hand.R so Hand.R local -Z points ~UP (+Y world) and +Y points ~FORWARD-INWARD (+Z, +X)!
  // Exact match to Thien-FPS-Arms.glb grip convention for HeldItemSocket = Euler(-90, 0, 0).
  clips.push(bakeClip('FP_Hold', 3.033333, 30, skel, (u) => {
    const br = S2(u);
    return {
      deltas: {
        'UpperArm.L': [-22 + 1.5 * br, -8, 12],
        'Forearm.L': [-46 + 1.8 * br, 6, 0],
        'Hand.L': [-4, 4, -8],
        // Right arm lifted forward & bent ~90° so forearm/hand point forward (+Z) with thumb on top (-Z up!)
        'UpperArm.R': [-36 + 1.2 * br, 16, -2],
        'Forearm.R': [-56 + 1.4 * br, 8, -4],
        'Hand.R': [0, 18, 0], // subtle inward grip yaw matching Thien!
        ...fingerCurl(28, 72), // curled right fist holding weapon handle!
      },
    };
  }));

  clips.push(bakeClip('FP_Push', 0.633333, 30, skel, (u) => {
    // Crisp two-handed horror shove forward -> recoil back
    const push = u < 0.42 ? smoothstep(0.05, 0.42, u) : (1 - smoothstep(0.45, 0.96, u));
    return {
      deltas: {
        'UpperArm.L': [-34 - 58 * push, -14 + 10 * push, 14],
        'Forearm.L': [-64 + 54 * push, 8, 0],
        'Hand.L': [-20 - 30 * push, 0, -6],
        'UpperArm.R': [-34 - 58 * push, 14 - 10 * push, -14],
        'Forearm.R': [-64 + 54 * push, -8, 0],
        'Hand.R': [-20 - 30 * push, 0, 6],
        ...fingerCurl(18 * (1 - push), 18 * (1 - push)),
      },
    };
  }));

  return clips;
}

// Zombie clips: EXACT names Idle, Shamble, Chase, Attack, Stagger, Down
function makeZombieClips(skel, variant = 0) {
  const clips = [];
  const off = variant * 12;

  clips.push(bakeClip('Idle', 2.400000, 30, skel, (u) => {
    const sw = S2(u);
    const tw = Math.pow(Math.max(0, Math.sin(u * Math.PI * 6)), 8); // eerie erratic twitch!
    return {
      hips: [0.014 * sw, -0.025 + 0.006 * C2(u * 2), 0.01],
      deltas: {
        Hips: [6, 3 * sw, -3 * sw],
        Spine: [10 + 2 * tw, -4 * sw, 5 + 3 * sw],
        Chest: [12, 3 * tw, 4],
        Neck: [8, 6 * sw, -6],
        Head: [-14 + 6 * tw, 12 * sw + 10 * tw, 8 * C2(u)],
        'UpperArm.L': [-24 + 5 * sw, -6, 12 + 4 * tw],
        'Forearm.L': [-38, 0, 0],
        'UpperArm.R': [-18 - 4 * sw, 6, -14],
        'Forearm.R': [-52 + 8 * tw, 0, 0],
        'Thigh.L': [-12, 0, 5],
        'Shin.L': [20, 0, 0],
        'Thigh.R': [-6, 0, -5],
        'Shin.R': [10, 0, 0],
        ...fingerCurl(42, 46),
      },
    };
  }));

  clips.push(bakeClip('Shamble', 1.300000, 30, skel, (u) => {
    // Asymmetric dragging limp! Left leg steps, right leg drags slightly stiff
    const p = S2(u);
    const limp = Math.sin((u - 0.15) * Math.PI * 2);
    return {
      hips: [0.032 * limp, -0.045 - 0.034 * Math.max(0, -p), 0.02],
      deltas: {
        Hips: [8, -10 * p, 7 + 6 * limp],
        Spine: [14, 10 * p, -6 - 4 * limp],
        Chest: [12, 6 * p, 5],
        Head: [-14 + 5 * p, -8 * p, 12 * limp],
        'Thigh.L': [-24 * p - 16, 0, 5],
        'Shin.L': [28 + 32 * Math.max(0, C2(u)), 0, 0],
        'Foot.L': [-14 - 8 * p, 0, 0],
        'Thigh.R': [14 * p - 6, 0, -6], // stiff dragging right leg!
        'Shin.R': [10 + 14 * Math.max(0, -C2(u)), 0, 0],
        'Foot.R': [-6 + 10 * p, 0, 0],
        'UpperArm.L': [-44 + 14 * p, -6, 12],
        'Forearm.L': [-34 - 8 * p, 0, 0],
        'UpperArm.R': [-30 - 10 * p + off * 0.4, 8, -16],
        'Forearm.R': [-48 + 10 * p, 0, 0],
        ...fingerCurl(52, 44),
      },
    };
  }));

  clips.push(bakeClip('Chase', 0.720000, 30, skel, (u) => {
    // Frantic hunched lunge sprint — arms reaching forward!
    const p = S2(u);
    return {
      hips: [0.02 * p, -0.068 + 0.048 * Math.abs(S2(u)), 0.04],
      deltas: {
        Hips: [14, -12 * p, 5 * p],
        Spine: [20, 14 * p, -4 * p],
        Chest: [16, 8 * p, 0],
        Head: [-28, -6 * p, 6 * p],
        'Thigh.L': [-48 * p - 18, 0, 5],
        'Shin.L': [22 + 64 * Math.max(0, -C2(u) * 0.75 + 0.3), 0, 0],
        'Thigh.R': [48 * p - 18, 0, -5],
        'Shin.R': [22 + 64 * Math.max(0, C2(u) * 0.75 + 0.3), 0, 0],
        'UpperArm.L': [-74 + 26 * p, -10, 14],
        'Forearm.L': [-22 - 18 * Math.max(0, -p), 0, 0],
        'UpperArm.R': [-74 - 26 * p, 10, -14],
        'Forearm.R': [-22 - 18 * Math.max(0, p), 0, 0],
        ...fingerCurl(32, 32),
      },
    };
  }));

  clips.push(bakeClip('Attack', 0.850000, 30, skel, (u) => {
    // Windup overhead/wide -> vicious lunge swipe -> recovery
    const wind = u < 0.35 ? smoothstep(0, 0.35, u) : (1 - smoothstep(0.35, 0.56, u));
    const slash = u > 0.30 && u < 0.78 ? Math.sin(Math.min(1, (u - 0.30) / 0.42) * Math.PI) : 0;
    return {
      hips: [0, -0.05 - 0.04 * slash, 0.08 * slash - 0.05 * wind],
      deltas: {
        Spine: [-12 * wind + 28 * slash, 14 * wind - 18 * slash, 0],
        Chest: [-8 * wind + 22 * slash, 16 * wind - 22 * slash, 0],
        Head: [-10 + 18 * slash, -10 * wind, 0],
        'Thigh.L': [-22 - 14 * slash, 0, 6],
        'Shin.L': [28 + 18 * slash, 0, 0],
        'Thigh.R': [10 - 8 * wind, 0, -6],
        'Shin.R': [18, 0, 0],
        'UpperArm.L': [-52 - 58 * wind + 14 * slash, -24 * wind + 22 * slash, 28 * wind],
        'Forearm.L': [-54 + 34 * slash, 0, 0],
        'UpperArm.R': [-58 - 64 * wind + 22 * slash, 28 * wind - 24 * slash, -32 * wind],
        'Forearm.R': [-50 + 38 * slash, 0, 0],
        ...fingerCurl(18, 18), // open clawing hands!
      },
    };
  }));

  clips.push(bakeClip('Stagger', 0.550000, 30, skel, (u) => {
    // Hard recoil backward from weapon hit
    const hit = Math.sin(Math.pow(u, 0.55) * Math.PI);
    return {
      hips: [0.02 * hit, -0.03 * hit, -0.14 * hit],
      deltas: {
        Hips: [-12 * hit, 10 * hit, 6 * hit],
        Spine: [-22 * hit, 14 * hit, -8 * hit],
        Chest: [-16 * hit, 8 * hit, 0],
        Head: [-24 * hit, -18 * hit, 12 * hit],
        'UpperArm.L': [-14 - 46 * hit, 0, 38 * hit],
        'Forearm.L': [-34 - 22 * hit, 0, 0],
        'UpperArm.R': [-14 - 38 * hit, 0, -44 * hit],
        'Forearm.R': [-30 - 18 * hit, 0, 0],
        'Thigh.L': [-22 * hit, 0, 6],
        'Shin.L': [28 * hit, 0, 0],
        'Thigh.R': [14 * hit, 0, -6],
        'Shin.R': [16 * hit, 0, 0],
        ...fingerCurl(14, 14),
      },
    };
  }));

  clips.push(bakeClip('Down', 0.700000, 30, skel, (u) => {
    // Collapse face-down flat onto floor near Y=0 (skips transform.Rotate hack!)
    const f = smoothstep(0.0, 0.90, u);
    const hipDrop = -(skel.spec.hipY - 0.13) * f;
    return {
      hips: [0, hipDrop, 0.10 * f],
      deltas: {
        Hips: [88 * f, 0, 8 * f],
        Spine: [4 * f, 0, -6 * f],
        Chest: [0, 0, 4 * f],
        Head: [-16 * f, 32 * f, 0], // turned cheek resting on ground
        'Thigh.L': [4 * f, 0, 14 * f],
        'Shin.L': [18 * f, 0, 0],
        'Thigh.R': [-6 * f, 0, -16 * f],
        'Shin.R': [24 * f, 0, 0],
        'UpperArm.L': [-74 * f, 0, 42 * f],
        'Forearm.L': [-26 * f, 0, 0],
        'UpperArm.R': [-52 * f, 0, -48 * f],
        'Forearm.R': [-38 * f, 0, 0],
        ...fingerCurl(25, 25),
      },
    };
  }));

  return clips;
}

// Ba Sau clips: EXACT names Idle (3.0s) & Knock (1.4s)
function makeBaSauClips(skel) {
  const clips = [];
  clips.push(bakeClip('Idle', 3.000000, 30, skel, (u) => {
    const br = S2(u);
    const tremble = S2(u * 5) * 0.8;
    const rub = S2(u * 2);
    return {
      hips: [0, -0.015 + 0.004 * br, 0],
      deltas: {
        Spine: [6 + 1.5 * br, 0, 0],
        Chest: [8 + 2.0 * br, 0, 0],
        Neck: [4, 2 * br, 0],
        Head: [-10 + 1.5 * tremble, 6 * S2(u), 2 * tremble],
        // Nervous clasping/rubbing hands close to chest
        'UpperArm.L': [-28 + 2 * br, -18, 12],
        'Forearm.L': [-66 + 4 * rub, -16, 0],
        'Hand.L': [-10, 0, -10],
        'UpperArm.R': [-30 + 2 * br, 18, -12],
        'Forearm.R': [-68 - 4 * rub, 16, 0],
        'Hand.R': [-10, 0, 10],
        ...fingerCurl(36, 36),
      },
    };
  }));

  clips.push(bakeClip('Knock', 1.400000, 30, skel, (u) => {
    // Three gentle anxious right-hand door knocks (peaks at u=0.22, 0.50, 0.78)
    const k1 = Math.exp(-(((u - 0.22) / 0.065) ** 2));
    const k2 = Math.exp(-(((u - 0.50) / 0.065) ** 2));
    const k3 = Math.exp(-(((u - 0.78) / 0.065) ** 2));
    const knock = k1 + k2 + k3;
    const raise = smoothstep(0.0, 0.14, u) * (1 - smoothstep(0.88, 1.0, u));
    return {
      hips: [0, -0.018, 0.02 * raise],
      deltas: {
        Spine: [6 + 4 * raise, 0, 0],
        Chest: [8 + 5 * raise, 6 * raise, 0],
        Head: [-10 + 4 * knock, 4 * raise, 0],
        'UpperArm.L': [-26, -14, 12],
        'Forearm.L': [-60, -12, 0],
        'UpperArm.R': [-26 - 46 * raise + 10 * knock, 10, -8],
        'Forearm.R': [-64 - 24 * raise + 28 * knock, 8, 0],
        'Hand.R': [-10 + 18 * knock, 0, 0],
        ...fingerCurl(34, 82), // curled right knocking knuckle!
      },
    };
  }));

  return clips;
}

// ============================================================================
// 7. Binary GLB 2.0 Skinned + Animated Exporter (Zero External URIs!)
// ============================================================================
class CharacterGLB {
  constructor(rigName, texDir) {
    this.rigName = rigName;
    this.texDir = texDir;
    this.chunks = [];
    this.byteLen = 0;
    this.bufferViews = [];
    this.accessors = [];
    this.images = [];
    this.textures = [];
    this.samplers = [{ magFilter: 9729, minFilter: 9987, wrapS: 10497, wrapT: 10497 }];
    this.materials = [];
    this.matMap = new Map();
    this.imgMap = new Map();
    this.texMap = new Map();
  }

  _pad4() {
    const rem = this.byteLen & 3;
    if (rem) {
      this.chunks.push(Buffer.alloc(4 - rem));
      this.byteLen += 4 - rem;
    }
  }

  _view(buf, target) {
    this._pad4();
    const v = { buffer: 0, byteOffset: this.byteLen, byteLength: buf.length };
    if (target) v.target = target;
    this.bufferViews.push(v);
    this.chunks.push(buf);
    this.byteLen += buf.length;
    return this.bufferViews.length - 1;
  }

  _acc(arr, componentType, type, target, computeMinMax = false) {
    const buf = Buffer.from(arr.buffer, arr.byteOffset, arr.byteLength);
    const bv = this._view(buf, target);
    const ncomp = { SCALAR: 1, VEC2: 2, VEC3: 3, VEC4: 4, MAT4: 16 }[type];
    const count = arr.length / ncomp;
    const acc = { bufferView: bv, componentType, count, type };
    if (computeMinMax && count > 0) {
      const mn = new Array(ncomp).fill(Infinity);
      const mx = new Array(ncomp).fill(-Infinity);
      for (let i = 0; i < count; i++) {
        for (let k = 0; k < ncomp; k++) {
          const val = arr[i * ncomp + k];
          if (val < mn[k]) mn[k] = val;
          if (val > mx[k]) mx[k] = val;
        }
      }
      acc.min = mn;
      acc.max = mx;
    }
    this.accessors.push(acc);
    return this.accessors.length - 1;
  }

  _pngTex(fileName, clamp = false) {
    const key = fileName + (clamp ? '|C' : '|R');
    if (this.texMap.has(key)) return this.texMap.get(key);
    let imgIdx = this.imgMap.get(fileName);
    if (imgIdx === undefined) {
      const fullPath = path.join(this.texDir, fileName);
      const buf = fs.readFileSync(fullPath);
      const bv = this._view(buf);
      imgIdx = this.images.length;
      this.images.push({ bufferView: bv, mimeType: 'image/png', name: path.basename(fileName, '.png') });
      this.imgMap.set(fileName, imgIdx);
    }
    let samplerIdx = 0;
    if (clamp) {
      if (this.samplers.length < 2) {
        this.samplers.push({ magFilter: 9729, minFilter: 9987, wrapS: 33071, wrapT: 33071 });
      }
      samplerIdx = 1;
    }
    const ti = this.textures.length;
    this.textures.push({ source: imgIdx, sampler: samplerIdx });
    this.texMap.set(key, ti);
    return ti;
  }

  mat(name, cfg) {
    if (this.matMap.has(name)) return this.matMap.get(name);
    const pbr = {
      baseColorFactor: cfg.color ?? [1, 1, 1, 1],
      metallicFactor: cfg.metal ?? 0.0,
      roughnessFactor: cfg.rough ?? 0.84,
    };
    if (cfg.baseMap) pbr.baseColorTexture = { index: this._pngTex(cfg.baseMap, !!cfg.clamp) };
    if (cfg.mrMap) {
      pbr.metallicRoughnessTexture = { index: this._pngTex(cfg.mrMap, !!cfg.clamp) };
      pbr.metallicFactor = cfg.metal ?? 1.0;
      pbr.roughnessFactor = cfg.rough ?? 1.0;
    }
    const m = { name, pbrMetallicRoughness: pbr };
    if (cfg.doubleSided !== false) m.doubleSided = true;
    const idx = this.materials.length;
    this.materials.push(m);
    this.matMap.set(name, idx);
    return idx;
  }

  export(skel, parts, clips, outPath) {
    // 1. Build 40 joint nodes (index 0..39)
    const nodes = new Array(40);
    const childLists = Array.from({ length: 40 }, () => []);
    for (let i = 0; i < 40; i++) {
      const p = JOINT_PARENT[i];
      if (p >= 0) childLists[p].push(i);
    }
    for (let i = 0; i < 40; i++) {
      const node = {
        name: JOINT_NAMES[i],
        translation: [skel.localT[i].x, skel.localT[i].y, skel.localT[i].z],
        rotation: [skel.localR[i].x, skel.localR[i].y, skel.localR[i].z, skel.localR[i].w],
      };
      if (childLists[i].length > 0) node.children = childLists[i];
      nodes[i] = node;
    }

    // 2. InverseBindMatrices (40 MAT4 column-major)
    const ibmData = new Float32Array(40 * 16);
    for (let i = 0; i < 40; i++) {
      ibmData.set(skel.ibm[i].elements, i * 16);
    }
    const ibmAcc = this._acc(ibmData, 5126, 'MAT4', undefined, false);
    const skins = [{ inverseBindMatrices: ibmAcc, joints: Array.from({ length: 40 }, (_, i) => i) }];

    // 3. Meshes + skinned mesh nodes directly under Rig (so shin.GetChild(0) === Foot.L/R!)
    const meshes = [];
    const rigChildren = [0]; // Root joint is child of Rig
    let totalTris = 0;
    let minY = Infinity, maxY = -Infinity, minX = Infinity, maxX = -Infinity, minZ = Infinity, maxZ = -Infinity;

    for (const part of parts) {
      if (part.indices.length === 0) continue;
      const posArr = new Float32Array(part.pos);
      const nrmArr = new Float32Array(part.nrm);
      const uvArr = new Float32Array(part.uv);
      const jntArr = new Uint8Array(part.joints);
      const wgtArr = new Float32Array(part.weights);
      const idxArr = new Uint16Array(part.indices);
      if (posArr.length / 3 > 65535) throw new Error(`Mesh ${part.name} exceeds Uint16 index limit`);

      for (let i = 0; i < posArr.length; i += 3) {
        const x = posArr[i], y = posArr[i + 1], z = posArr[i + 2];
        if (x < minX) minX = x; if (x > maxX) maxX = x;
        if (y < minY) minY = y; if (y > maxY) maxY = y;
        if (z < minZ) minZ = z; if (z > maxZ) maxZ = z;
      }
      totalTris += idxArr.length / 3;

      const meshIdx = meshes.length;
      meshes.push({
        name: part.name,
        primitives: [{
          attributes: {
            POSITION: this._acc(posArr, 5126, 'VEC3', 34962, true),
            NORMAL: this._acc(nrmArr, 5126, 'VEC3', 34962, false),
            TEXCOORD_0: this._acc(uvArr, 5126, 'VEC2', 34962, false),
            JOINTS_0: this._acc(jntArr, 5121, 'VEC4', 34962, false),
            WEIGHTS_0: this._acc(wgtArr, 5126, 'VEC4', 34962, false),
          },
          indices: this._acc(idxArr, 5123, 'SCALAR', 34963, false),
          material: this.matMap.get(part.matName),
        }],
      });

      const nodeIdx = nodes.length;
      nodes.push({ name: part.name, mesh: meshIdx, skin: 0 });
      rigChildren.push(nodeIdx);
    }

    const rigNodeIdx = nodes.length;
    nodes.push({ name: this.rigName, children: rigChildren });

    // 4. Animations (120 channels per clip or compact T/R/S with STEP constants)
    const animations = [];
    for (const clip of clips) {
      const tAcc = this._acc(clip.times, 5126, 'SCALAR', undefined, true);
      const tStep = this._acc(new Float32Array([clip.times[0], clip.times[clip.times.length - 1]]), 5126, 'SCALAR', undefined, true);
      const samplers = [];
      const channels = [];
      const oneScale = this._acc(new Float32Array([1, 1, 1, 1, 1, 1]), 5126, 'VEC3', undefined, false);

      for (let i = 0; i < 40; i++) {
        // Rotation (LINEAR for motion)
        const rArr = clip.rotTracks[i];
        let variesR = false;
        for (let k = 4; k < rArr.length; k += 4) {
          if (Math.abs(rArr[k] - rArr[0]) > 1e-5 || Math.abs(rArr[k + 1] - rArr[1]) > 1e-5 ||
              Math.abs(rArr[k + 2] - rArr[2]) > 1e-5 || Math.abs(rArr[k + 3] - rArr[3]) > 1e-5) {
            variesR = true; break;
          }
        }
        const sR = samplers.length;
        if (variesR) {
          samplers.push({ input: tAcc, interpolation: 'LINEAR', output: this._acc(rArr, 5126, 'VEC4', undefined, false) });
        } else {
          const two = new Float32Array(8);
          two.set(rArr.subarray(0, 4), 0);
          two.set(rArr.subarray(0, 4), 4);
          samplers.push({ input: tStep, interpolation: 'STEP', output: this._acc(two, 5126, 'VEC4', undefined, false) });
        }
        channels.push({ sampler: sR, target: { node: i, path: 'rotation' } });

        // Translation (only Hips varies; rest constant STEP 2k)
        const pArr = clip.posTracks[i];
        let variesP = false;
        for (let k = 3; k < pArr.length; k += 3) {
          if (Math.abs(pArr[k] - pArr[0]) > 1e-5 || Math.abs(pArr[k + 1] - pArr[1]) > 1e-5 || Math.abs(pArr[k + 2] - pArr[2]) > 1e-5) {
            variesP = true; break;
          }
        }
        const sP = samplers.length;
        if (variesP) {
          samplers.push({ input: tAcc, interpolation: 'LINEAR', output: this._acc(pArr, 5126, 'VEC3', undefined, false) });
        } else {
          const two = new Float32Array(6);
          two.set(pArr.subarray(0, 3), 0);
          two.set(pArr.subarray(0, 3), 3);
          samplers.push({ input: tStep, interpolation: 'STEP', output: this._acc(two, 5126, 'VEC3', undefined, false) });
        }
        channels.push({ sampler: sP, target: { node: i, path: 'translation' } });

        // Scale (constant 1,1,1)
        const sS = samplers.length;
        samplers.push({ input: tStep, interpolation: 'STEP', output: oneScale });
        channels.push({ sampler: sS, target: { node: i, path: 'scale' } });
      }
      animations.push({ name: clip.name, samplers, channels });
    }

    this._pad4();
    const binBuf = Buffer.concat(this.chunks);
    const gltf = {
      asset: { version: '2.0', generator: 'VCL-CharacterGenerator/1.0' },
      scene: 0,
      scenes: [{ name: 'Scene', nodes: [rigNodeIdx] }],
      nodes,
      skins,
      meshes,
      materials: this.materials,
      textures: this.textures,
      images: this.images,
      samplers: this.samplers,
      accessors: this.accessors,
      bufferViews: this.bufferViews,
      buffers: [{ byteLength: binBuf.length }],
      animations,
    };

    let jsonBuf = Buffer.from(JSON.stringify(gltf), 'utf8');
    const jPad = (4 - (jsonBuf.length & 3)) & 3;
    if (jPad) jsonBuf = Buffer.concat([jsonBuf, Buffer.alloc(jPad, 0x20)]);

    const totalLen = 12 + 8 + jsonBuf.length + 8 + binBuf.length;
    const header = Buffer.alloc(20);
    header.writeUInt32LE(0x46546C67, 0); // glTF
    header.writeUInt32LE(2, 4);
    header.writeUInt32LE(totalLen, 8);
    header.writeUInt32LE(jsonBuf.length, 12);
    header.writeUInt32LE(0x4E4F534A, 16); // JSON

    const binHdr = Buffer.alloc(8);
    binHdr.writeUInt32LE(binBuf.length, 0);
    binHdr.writeUInt32LE(0x004E4942, 4); // BIN

    const glb = Buffer.concat([header, jsonBuf, binHdr, binBuf]);
    fs.writeFileSync(outPath, glb);

    return {
      bytes: glb.length,
      tris: totalTris,
      bounds: { min: [minX, minY, minZ], max: [maxX, maxY, maxZ] },
      height: maxY - minY,
      clips: clips.map((c) => `${c.name}(${c.duration.toFixed(2)}s)`),
    };
  }
}

// ============================================================================
// 8. Unity .meta GUID Management (Zero Collisions Across Assets/)
// ============================================================================
function collectExistingGuids(dir, outSet = new Set(), skipPaths = new Set()) {
  if (!fs.existsSync(dir)) return outSet;
  for (const ent of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, ent.name);
    if (ent.isDirectory()) collectExistingGuids(full, outSet, skipPaths);
    else if (ent.name.endsWith('.meta') && !skipPaths.has(full)) {
      const txt = fs.readFileSync(full, 'utf8');
      const m = txt.match(/guid:\s*([0-9a-f]{32})/);
      if (m) outSet.add(m[1]);
    }
  }
  return outSet;
}

function getOrAllocGuid(metaPath, usedGuids) {
  if (fs.existsSync(metaPath)) {
    const m = fs.readFileSync(metaPath, 'utf8').match(/guid:\s*([0-9a-f]{32})/);
    if (m && !usedGuids.has(m[1])) {
      usedGuids.add(m[1]);
      return m[1];
    }
  }
  let g;
  do { g = crypto.randomBytes(16).toString('hex'); } while (usedGuids.has(g));
  usedGuids.add(g);
  return g;
}

function writeFolderMeta(metaPath, guid) {
  const txt = `fileFormatVersion: 2
guid: ${guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
`;
  fs.writeFileSync(metaPath, txt, 'utf8');
}

function writeGlbMeta(metaPath, guid) {
  const txt = `fileFormatVersion: 2
guid: ${guid}
ScriptedImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 2
  userData: 
  assetBundleName: 
  assetBundleVariant: 
  script: {fileID: 11500000, guid: ${GLTFAST_IMPORTER_GUID}, type: 3}
  editorImportSettings:
    generateSecondaryUVSet: 0
  importSettings:
    nodeNameMethod: 1
    animationMethod: 1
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
  fs.writeFileSync(metaPath, txt, 'utf8');
}

// ============================================================================
// 9. Character Archetype Definitions & Build Pipeline
// ============================================================================
function buildAll() {
  fs.mkdirSync(OUT_DIR, { recursive: true });
  const tmpTex = fs.mkdtempSync(path.join(os.tmpdir(), 'vcl-char-tex-'));
  try {
    console.log('Generating procedural PBR textures in temp dir...');
    execFileSync('python3', ['-c', PYTHON_TEX_SCRIPT, tmpTex], { stdio: 'inherit' });

    const targetMetaFiles = new Set([
      OUT_DIR_META,
      path.join(OUT_DIR, 'My-v1-SoftMotion.glb.meta'),
      path.join(OUT_DIR, 'My-FPS-Arms.glb.meta'),
      path.join(OUT_DIR, 'Zombie-Office.glb.meta'),
      path.join(OUT_DIR, 'Zombie-Worker.glb.meta'),
      path.join(OUT_DIR, 'Zombie-Resident.glb.meta'),
      path.join(OUT_DIR, 'BaSau-Silhouette.glb.meta'),
    ]);
    const usedGuids = collectExistingGuids(path.join(ROOT, 'Assets'), new Set(), targetMetaFiles);
    writeFolderMeta(OUT_DIR_META, getOrAllocGuid(OUT_DIR_META, usedGuids));

    const results = [];

    // ------------------------------------------------------------------------
    // 1. My-v1-SoftMotion.glb (1.53 m native Vietnamese woman, distinct vs Thien!)
    // ------------------------------------------------------------------------
    {
      const skel = buildSkeleton({
        height: 1.53,
        hipY: 0.796,
        spineLen: 0.106,
        chestLen: 0.156,
        chestToNeck: 0.214,
        neckLen: 0.056,
        hipW: 0.078,
        shoulderW: 0.124,
        clavY: 0.184,
        upperArmLen: 0.216,
        forearmLen: 0.198,
        handLen: 0.072,
        thighLen: 0.355,
        shinLen: 0.369,
        ankleY: 0.072,
        kneeOut: 0.014,
        ankleOut: 0.016,
        footFwd: 0.146,
        stoop: 0.0,
      });
      const glb = new CharacterGLB('My v1 • Rig', tmpTex);
      glb.mat('face', { baseMap: 'face_my.png', mrMap: 'face_my_mr.png', clamp: true, metal: 0.0, rough: 1.0 });
      glb.mat('skin', { baseMap: 'skin_my.png', mrMap: 'skin_my_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('top', { baseMap: 'cloth_my_tee.png', mrMap: 'cloth_my_tee_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('collar', { color: [0.64, 0.25, 0.20, 1], metal: 0.0, rough: 0.85 });
      glb.mat('pants', { baseMap: 'cloth_my_pants.png', mrMap: 'cloth_my_pants_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('hair', { color: [0.028, 0.020, 0.022, 1], metal: 0.05, rough: 0.62 });
      glb.mat('hair2', { color: [0.044, 0.032, 0.032, 1], metal: 0.05, rough: 0.58 });
      glb.mat('scrunchie', { color: [0.58, 0.24, 0.22, 1], metal: 0.0, rough: 0.84 });
      glb.mat('shoe', { color: [0.78, 0.74, 0.68, 1], metal: 0.0, rough: 0.78 });
      glb.mat('sole', { color: [0.22, 0.19, 0.18, 1], metal: 0.0, rough: 0.88 });
      glb.mat('strap', { color: [0.16, 0.13, 0.12, 1], metal: 0.0, rough: 0.70 });
      glb.mat('metal', { color: [0.78, 0.79, 0.81, 1], metal: 0.90, rough: 0.28 });

      const parts = [];
      buildSculptedHead(parts, skel, {
        faceMat: 'face', skinMat: 'skin', hairMat: 'hair', hairMat2: 'hair2', scrunchieMat: 'scrunchie',
        hairStyle: 'my_ponytail', headW: 0.068, headD: 0.082, headH: 0.204, neckR: 0.040, softJaw: true,
      });
      buildTorsoAndOutfit(parts, skel, {
        outfit: 'my', topMat: 'top', collarMat: 'collar', strapMat: 'strap',
        torsoW: 0.134, waistW: 0.106, pelvisW: 0.132, torsoD: 0.092, bust: 0.022, neckR: 0.040,
      });
      buildLegsAndShoes(parts, skel, {
        pantsMat: 'pants', skinMat: 'skin', shoeMat: 'shoe', soleMat: 'sole',
        pelvisW: 0.132, torsoD: 0.092, thighR: 0.068, kneeR: 0.050, calfR: 0.052, ankleHemR: 0.036, bareAnkleR: 0.031,
        soleH: 0.020, shoeW: 0.039, cuffAboveAnkle: 0.034,
      });
      buildArmsAndHands(parts, skel, {
        topMat: 'top', skinMat: 'skin', metalMat: 'metal', hasWatch: true,
        bicepR: 0.039, elbowR: 0.032, wristR: 0.024, handLen: 0.072,
      });
      const clips = makePlayerClips(skel);
      const outPath = path.join(OUT_DIR, 'My-v1-SoftMotion.glb');
      const info = glb.export(skel, parts, clips, outPath);
      writeGlbMeta(outPath + '.meta', getOrAllocGuid(outPath + '.meta', usedGuids));
      results.push({ file: 'My-v1-SoftMotion.glb', ...info });
    }

    // ------------------------------------------------------------------------
    // 2. My-FPS-Arms.glb (eye origin, Root.T=(0,-1.420,-0.040), Hand.R matches Thien!)
    // ------------------------------------------------------------------------
    {
      const skel = buildSkeleton({
        height: 1.53,
        hipY: 0.796,
        spineLen: 0.106,
        chestLen: 0.156,
        chestToNeck: 0.214,
        neckLen: 0.056,
        hipW: 0.078,
        shoulderW: 0.124,
        clavY: 0.184,
        upperArmLen: 0.216,
        forearmLen: 0.198,
        handLen: 0.072,
        thighLen: 0.355,
        shinLen: 0.369,
        ankleY: 0.072,
        kneeOut: 0.014,
        ankleOut: 0.016,
        footFwd: 0.146,
        stoop: 0.0,
        rootOffset: [0, -1.420, -0.040],
      });
      const glb = new CharacterGLB('My v1 • Rig', tmpTex);
      glb.mat('skin', { baseMap: 'skin_my.png', mrMap: 'skin_my_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('top', { baseMap: 'cloth_my_tee.png', mrMap: 'cloth_my_tee_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('metal', { color: [0.80, 0.82, 0.84, 1], metal: 0.90, rough: 0.26 });

      const parts = [];
      buildArmsAndHands(parts, skel, {
        topMat: 'top', skinMat: 'skin', metalMat: 'metal', hasWatch: true,
        bicepR: 0.039, elbowR: 0.032, wristR: 0.024, handLen: 0.072,
      }, true);
      const clips = makeFpsArmClips(skel);

      // Print FP_Hold Hand.R orientation proof!
      const holdPose = evalPose(skel, {
        'UpperArm.R': [-36, 16, -2],
        'Forearm.R': [-56, 8, -4],
        'Hand.R': [0, 18, 0],
      });
      const hrP = holdPose.worldP[J['Hand.R']];
      const hrQ = holdPose.worldR[J['Hand.R']];
      const axX = v3(1, 0, 0).applyQuaternion(hrQ);
      const axY = v3(0, 1, 0).applyQuaternion(hrQ);
      const axZ = v3(0, 0, 1).applyQuaternion(hrQ);
      console.log(`My-FPS-Arms FP_Hold Hand.R: UnityPos=(${(-hrP.x).toFixed(3)}, ${hrP.y.toFixed(3)}, ${hrP.z.toFixed(3)})`);
      console.log(`  glTF +X=(${axX.x.toFixed(2)},${axX.y.toFixed(2)},${axX.z.toFixed(2)})  +Y=(${axY.x.toFixed(2)},${axY.y.toFixed(2)},${axY.z.toFixed(2)})  -Z(UP)=(${(-axZ.x).toFixed(2)},${(-axZ.y).toFixed(2)},${(-axZ.z).toFixed(2)})`);

      const outPath = path.join(OUT_DIR, 'My-FPS-Arms.glb');
      const info = glb.export(skel, parts, clips, outPath);
      writeGlbMeta(outPath + '.meta', getOrAllocGuid(outPath + '.meta', usedGuids));
      results.push({ file: 'My-FPS-Arms.glb', ...info });
    }

    // ------------------------------------------------------------------------
    // 3. Zombie-Office.glb (1.75 m, Day 1-2 VN office worker, blood smears)
    // ------------------------------------------------------------------------
    {
      const skel = buildSkeleton({
        height: 1.75,
        hipY: 0.916,
        spineLen: 0.129,
        chestLen: 0.184,
        chestToNeck: 0.246,
        neckLen: 0.064,
        hipW: 0.082,
        shoulderW: 0.146,
        clavY: 0.212,
        upperArmLen: 0.252,
        forearmLen: 0.232,
        handLen: 0.080,
        thighLen: 0.412,
        shinLen: 0.428,
        ankleY: 0.076,
        footFwd: 0.172,
        stoop: 0.11,
        asym: -0.012,
      });
      const glb = new CharacterGLB('Zombie Office • Rig', tmpTex);
      glb.mat('face', { baseMap: 'face_z_office.png', mrMap: 'face_z_office_mr.png', clamp: true, metal: 0.0, rough: 1.0 });
      glb.mat('skin', { baseMap: 'skin_z_office.png', mrMap: 'skin_z_office_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('top', { baseMap: 'cloth_z_office_shirt.png', mrMap: 'cloth_z_office_shirt_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('collar', { color: [0.58, 0.65, 0.72, 1], metal: 0.0, rough: 0.82 });
      glb.mat('pants', { baseMap: 'cloth_z_office_pants.png', mrMap: 'cloth_z_office_pants_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('hair', { color: [0.025, 0.022, 0.022, 1], metal: 0.04, rough: 0.56 });
      glb.mat('shoe', { color: [0.06, 0.055, 0.055, 1], metal: 0.10, rough: 0.44 });
      glb.mat('sole', { color: [0.03, 0.028, 0.028, 1], metal: 0.0, rough: 0.80 });
      glb.mat('strap', { color: [0.08, 0.12, 0.24, 1], metal: 0.0, rough: 0.72 });
      glb.mat('badge', { color: [0.82, 0.82, 0.78, 1], metal: 0.0, rough: 0.42 });
      glb.mat('belt', { color: [0.07, 0.05, 0.04, 1], metal: 0.05, rough: 0.52 });
      glb.mat('metal', { color: [0.58, 0.58, 0.56, 1], metal: 0.88, rough: 0.34 });

      const parts = [];
      buildSculptedHead(parts, skel, {
        faceMat: 'face', skinMat: 'skin', hairMat: 'hair',
        hairStyle: 'messy_office', headW: 0.071, headD: 0.088, headH: 0.214, neckR: 0.046, gaunt: true, browHeavy: true,
      });
      buildTorsoAndOutfit(parts, skel, {
        outfit: 'z_office', torsoMeshName: 'SM_Shirt • torso', topMat: 'top', collarMat: 'collar',
        strapMat: 'strap', badgeMat: 'badge', beltMat: 'belt', metalMat: 'metal', openCollar: true,
        torsoW: 0.158, waistW: 0.132, pelvisW: 0.142, torsoD: 0.104, neckR: 0.046, tunicHem: 0.055,
      });
      buildLegsAndShoes(parts, skel, {
        pantsMat: 'pants', skinMat: 'skin', shoeMat: 'shoe', soleMat: 'sole',
        pelvisW: 0.142, torsoD: 0.104, thighR: 0.074, kneeR: 0.056, calfR: 0.056, ankleHemR: 0.044, bareAnkleR: 0.036,
        soleH: 0.020, shoeW: 0.043, cuffAboveAnkle: 0.018,
      });
      buildArmsAndHands(parts, skel, {
        topMat: 'top', skinMat: 'skin', longSleeve: true,
        bicepR: 0.045, elbowR: 0.038, wristR: 0.029, handLen: 0.080,
      });
      const clips = makeZombieClips(skel, 0);
      const outPath = path.join(OUT_DIR, 'Zombie-Office.glb');
      const info = glb.export(skel, parts, clips, outPath);
      writeGlbMeta(outPath + '.meta', getOrAllocGuid(outPath + '.meta', usedGuids));
      results.push({ file: 'Zombie-Office.glb', ...info });
    }

    // ------------------------------------------------------------------------
    // 4. Zombie-Worker.glb (1.78 m broader build, security/maintenance + oil & blood)
    // ------------------------------------------------------------------------
    {
      const skel = buildSkeleton({
        height: 1.78,
        hipY: 0.934,
        spineLen: 0.138,
        chestLen: 0.192,
        chestToNeck: 0.258,
        neckLen: 0.066,
        hipW: 0.088,
        shoulderW: 0.168,
        clavY: 0.224,
        upperArmLen: 0.256,
        forearmLen: 0.236,
        handLen: 0.084,
        thighLen: 0.420,
        shinLen: 0.434,
        ankleY: 0.080,
        kneeOut: 0.020,
        footFwd: 0.178,
        stoop: 0.12,
        asym: 0.010,
      });
      const glb = new CharacterGLB('Zombie Worker • Rig', tmpTex);
      glb.mat('face', { baseMap: 'face_z_worker.png', mrMap: 'face_z_worker_mr.png', clamp: true, metal: 0.0, rough: 1.0 });
      glb.mat('skin', { baseMap: 'skin_z_worker.png', mrMap: 'skin_z_worker_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('top', { baseMap: 'cloth_z_worker_shirt.png', mrMap: 'cloth_z_worker_shirt_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('collar', { color: [0.09, 0.20, 0.26, 1], metal: 0.0, rough: 0.85 });
      glb.mat('pants', { baseMap: 'cloth_z_worker_pants.png', mrMap: 'cloth_z_worker_pants_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('hair', { color: [0.032, 0.026, 0.024, 1], metal: 0.02, rough: 0.72 });
      glb.mat('shoe', { color: [0.07, 0.06, 0.055, 1], metal: 0.05, rough: 0.56 });
      glb.mat('sole', { color: [0.028, 0.026, 0.026, 1], metal: 0.0, rough: 0.90 });
      glb.mat('belt', { color: [0.05, 0.05, 0.052, 1], metal: 0.05, rough: 0.65 });
      glb.mat('metal', { color: [0.50, 0.52, 0.52, 1], metal: 0.85, rough: 0.36 });

      const parts = [];
      buildSculptedHead(parts, skel, {
        faceMat: 'face', skinMat: 'skin', hairMat: 'hair',
        hairStyle: 'crew_worker', headW: 0.074, headD: 0.090, headH: 0.218, neckR: 0.052, gaunt: false, browHeavy: true,
      });
      buildTorsoAndOutfit(parts, skel, {
        outfit: 'z_worker', torsoMeshName: 'SM_WorkShirt • torso', topMat: 'top', collarMat: 'collar',
        beltMat: 'belt', metalMat: 'metal', openCollar: true,
        torsoW: 0.184, waistW: 0.156, pelvisW: 0.158, torsoD: 0.120, neckR: 0.052, tunicHem: 0.048,
      });
      buildLegsAndShoes(parts, skel, {
        pantsMat: 'pants', skinMat: 'skin', shoeMat: 'shoe', soleMat: 'sole', cargoPockets: true, boot: true,
        pelvisW: 0.158, torsoD: 0.120, thighR: 0.084, kneeR: 0.064, calfR: 0.064, ankleHemR: 0.052, bareAnkleR: 0.040,
        soleH: 0.028, shoeW: 0.048, cuffAboveAnkle: 0.044,
      });
      buildArmsAndHands(parts, skel, {
        topMat: 'top', skinMat: 'skin',
        bicepR: 0.054, elbowR: 0.044, wristR: 0.032, handLen: 0.084,
      });
      const clips = makeZombieClips(skel, 1);
      const outPath = path.join(OUT_DIR, 'Zombie-Worker.glb');
      const info = glb.export(skel, parts, clips, outPath);
      writeGlbMeta(outPath + '.meta', getOrAllocGuid(outPath + '.meta', usedGuids));
      results.push({ file: 'Zombie-Worker.glb', ...info });
    }

    // ------------------------------------------------------------------------
    // 5. Zombie-Resident.glb (1.58 m female resident, sage floral do bo + blood)
    // ------------------------------------------------------------------------
    {
      const skel = buildSkeleton({
        height: 1.58,
        hipY: 0.830,
        spineLen: 0.118,
        chestLen: 0.166,
        chestToNeck: 0.224,
        neckLen: 0.058,
        hipW: 0.080,
        shoulderW: 0.128,
        clavY: 0.194,
        upperArmLen: 0.226,
        forearmLen: 0.210,
        handLen: 0.074,
        thighLen: 0.372,
        shinLen: 0.388,
        ankleY: 0.070,
        kneeOut: 0.014,
        ankleOut: 0.016,
        footFwd: 0.150,
        stoop: 0.13,
        asym: -0.008,
      });
      const glb = new CharacterGLB('Zombie Resident • Rig', tmpTex);
      glb.mat('face', { baseMap: 'face_z_res.png', mrMap: 'face_z_res_mr.png', clamp: true, metal: 0.0, rough: 1.0 });
      glb.mat('skin', { baseMap: 'skin_z_res.png', mrMap: 'skin_z_res_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('top', { baseMap: 'cloth_z_res_shirt.png', mrMap: 'cloth_z_res_shirt_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('collar', { color: [0.34, 0.42, 0.33, 1], metal: 0.0, rough: 0.88 });
      glb.mat('pants', { baseMap: 'cloth_z_res_pants.png', mrMap: 'cloth_z_res_pants_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('hair', { color: [0.022, 0.018, 0.018, 1], metal: 0.04, rough: 0.54 });
      glb.mat('shoe', { color: [0.32, 0.28, 0.28, 1], metal: 0.0, rough: 0.82 });
      glb.mat('sole', { color: [0.16, 0.14, 0.14, 1], metal: 0.0, rough: 0.90 });

      const parts = [];
      buildSculptedHead(parts, skel, {
        faceMat: 'face', skinMat: 'skin', hairMat: 'hair',
        hairStyle: 'res_shaggy', headW: 0.068, headD: 0.083, headH: 0.204, neckR: 0.040, gaunt: true, softJaw: true,
      });
      buildTorsoAndOutfit(parts, skel, {
        outfit: 'z_res', torsoMeshName: 'SM_DoBo • top', topMat: 'top', collarMat: 'collar',
        torsoW: 0.138, waistW: 0.118, pelvisW: 0.140, torsoD: 0.098, bust: 0.020, neckR: 0.040, tunicHem: 0.085, hemFlare: 1.08,
      });
      buildLegsAndShoes(parts, skel, {
        pantsMat: 'pants', skinMat: 'skin', shoeMat: 'shoe', soleMat: 'sole', sandal: true,
        pelvisW: 0.140, torsoD: 0.098, thighR: 0.072, kneeR: 0.056, calfR: 0.056, ankleHemR: 0.048, bareAnkleR: 0.032,
        soleH: 0.016, shoeW: 0.038, cuffAboveAnkle: 0.042,
      });
      buildArmsAndHands(parts, skel, {
        topMat: 'top', skinMat: 'skin',
        bicepR: 0.040, elbowR: 0.033, wristR: 0.025, handLen: 0.074,
      });
      const clips = makeZombieClips(skel, 2);
      const outPath = path.join(OUT_DIR, 'Zombie-Resident.glb');
      const info = glb.export(skel, parts, clips, outPath);
      writeGlbMeta(outPath + '.meta', getOrAllocGuid(outPath + '.meta', usedGuids));
      results.push({ file: 'Zombie-Resident.glb', ...info });
    }

    // ------------------------------------------------------------------------
    // 6. BaSau-Silhouette.glb (1.50 m elderly VN woman, silver bun, NO glasses, ao ba ba)
    // ------------------------------------------------------------------------
    {
      const skel = buildSkeleton({
        height: 1.50,
        hipY: 0.788,
        spineLen: 0.108,
        chestLen: 0.156,
        chestToNeck: 0.212,
        neckLen: 0.055,
        hipW: 0.078,
        shoulderW: 0.120,
        clavY: 0.180,
        upperArmLen: 0.212,
        forearmLen: 0.198,
        handLen: 0.070,
        thighLen: 0.352,
        shinLen: 0.368,
        ankleY: 0.068,
        kneeOut: 0.014,
        ankleOut: 0.015,
        footFwd: 0.142,
        stoop: 0.15, // gentle elderly stoop!
      });
      const glb = new CharacterGLB('BaSau • Rig', tmpTex);
      glb.mat('face', { baseMap: 'face_basau.png', mrMap: 'face_basau_mr.png', clamp: true, metal: 0.0, rough: 1.0 });
      glb.mat('skin', { baseMap: 'skin_basau.png', mrMap: 'skin_basau_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('top', { baseMap: 'cloth_basau_top.png', mrMap: 'cloth_basau_top_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('collar', { color: [0.32, 0.20, 0.28, 1], metal: 0.0, rough: 0.88 });
      glb.mat('pants', { baseMap: 'cloth_basau_pants.png', mrMap: 'cloth_basau_pants_mr.png', metal: 0.0, rough: 1.0 });
      glb.mat('hair', { color: [0.56, 0.56, 0.58, 1], metal: 0.04, rough: 0.72 });
      glb.mat('hair2', { color: [0.42, 0.42, 0.45, 1], metal: 0.04, rough: 0.76 });
      glb.mat('pin', { color: [0.30, 0.18, 0.12, 1], metal: 0.15, rough: 0.48 });
      glb.mat('shoe', { color: [0.24, 0.18, 0.20, 1], metal: 0.0, rough: 0.82 });
      glb.mat('sole', { color: [0.12, 0.10, 0.10, 1], metal: 0.0, rough: 0.90 });

      const parts = [];
      buildSculptedHead(parts, skel, {
        faceMat: 'face', skinMat: 'skin', hairMat: 'hair', hairMat2: 'hair2', pinMat: 'pin',
        hairStyle: 'bun_elder', headW: 0.068, headD: 0.082, headH: 0.202, neckR: 0.040, softJaw: true,
      });
      buildTorsoAndOutfit(parts, skel, {
        outfit: 'basau', torsoMeshName: 'SM_AoBaBa • tunic', topMat: 'top', collarMat: 'collar',
        torsoW: 0.138, waistW: 0.126, pelvisW: 0.146, torsoD: 0.104, bust: 0.016, neckR: 0.040, tunicHem: 0.115, hemFlare: 1.12,
      });
      buildLegsAndShoes(parts, skel, {
        pantsMat: 'pants', skinMat: 'skin', shoeMat: 'shoe', soleMat: 'sole', sandal: true,
        pelvisW: 0.146, torsoD: 0.104, thighR: 0.076, kneeR: 0.062, calfR: 0.062, ankleHemR: 0.058, bareAnkleR: 0.032,
        soleH: 0.015, shoeW: 0.037, cuffAboveAnkle: 0.036,
      });
      buildArmsAndHands(parts, skel, {
        topMat: 'top', skinMat: 'skin', threeQuarterSleeve: true,
        bicepR: 0.039, elbowR: 0.033, wristR: 0.025, handLen: 0.070,
      });
      const clips = makeBaSauClips(skel);
      const outPath = path.join(OUT_DIR, 'BaSau-Silhouette.glb');
      const info = glb.export(skel, parts, clips, outPath);
      writeGlbMeta(outPath + '.meta', getOrAllocGuid(outPath + '.meta', usedGuids));
      results.push({ file: 'BaSau-Silhouette.glb', ...info });
    }

    console.log('\n=== Generated Character GLBs Summary ===');
    for (const r of results) {
      console.log(
        `${r.file.padEnd(22)} ${(r.bytes / 1024).toFixed(1).padStart(7)} KB  ${String(r.tris).padStart(5)} tris  H=${r.height.toFixed(3)}m  y=[${r.bounds.min[1].toFixed(3)}, ${r.bounds.max[1].toFixed(3)}]  clips=[${r.clips.join(', ')}]`,
      );
    }
  } finally {
    fs.rmSync(tmpTex, { recursive: true, force: true });
    console.log('Cleaned up temp texture dir:', tmpTex);
  }
}

buildAll();
