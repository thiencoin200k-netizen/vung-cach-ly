#!/usr/bin/env python3
"""Render studio Cycles/EEVEE multi-angle contact sheets from exported GLBs via Blender 4.0.2.

Usage:
  blender --background --python Tools/blender_render_qa.py -- characters <out_png> <repo_root>
  blender --background --python Tools/blender_render_qa.py -- weapons <out_png> <repo_root>
"""
from __future__ import annotations

import math
import sys
from pathlib import Path
from typing import List, Tuple

import bpy
from mathutils import Vector

argv = sys.argv
args = argv[argv.index("--") + 1 :] if "--" in argv else []
MODE = args[0] if len(args) >= 1 else "characters"
OUT_PNG = Path(args[1]) if len(args) >= 2 else Path("/tmp/qa_sheet.png")
REPO_ROOT = Path(args[2]) if len(args) >= 3 else Path.cwd()
ART_DIR = REPO_ROOT / "Assets" / "VungCachLy" / "Art"


def clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def setup_studio(res_x: int = 1600, res_y: int = 900, samples: int = 24) -> None:
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "AgX" if "AgX" in [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items] else "Filmic"

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.14, 0.16, 0.18, 1.0)
        bg.inputs["Strength"].default_value = 1.0

    # Key warm, cool fill, strong rim light
    def add_area(name: str, loc: Tuple[float, float, float], rot_deg: Tuple[float, float, float], energy: float, size: float, color: Tuple[float, float, float]):
        ld = bpy.data.lights.new(name=name, type="AREA")
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)

    add_area("Key", (3.5, -4.8, 3.8), (58, 0, 36), 420.0, 2.8, (1.0, 0.94, 0.86))
    add_area("Fill", (-4.2, -3.5, 2.2), (68, 0, -48), 160.0, 3.4, (0.76, 0.86, 1.0))
    add_area("Rim", (0.0, 4.5, 3.2), (-62, 0, 0), 280.0, 3.2, (0.86, 0.94, 1.0))

    # Matte studio ground plane
    bpy.ops.mesh.primitive_plane_add(size=40.0, location=(0, 0, -0.002))
    floor = bpy.context.active_object
    mat = bpy.data.materials.new("StudioFloor")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.16, 0.17, 0.18, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.78
    floor.data.materials.append(mat)


def aim_camera(loc: Tuple[float, float, float], target: Tuple[float, float, float], lens: float = 50.0) -> bpy.types.Object:
    cd = bpy.data.cameras.new("Cam")
    cd.lens = lens
    co = bpy.data.objects.new("Cam", cd)
    bpy.context.scene.collection.objects.link(co)
    co.location = loc
    direction = Vector(target) - Vector(loc)
    co.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = co
    return co


def import_glb_at(glb_path: Path, loc: Tuple[float, float, float], rot_z_deg: float = 0.0, scale: float = 1.0) -> List[bpy.types.Object]:
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(glb_path))
    after = [o for o in bpy.data.objects if o not in before]
    for o in after:
        if o.type == "ARMATURE" and o.animation_data:
            o.animation_data.action = None
            while len(o.animation_data.nla_tracks) > 0:
                o.animation_data.nla_tracks.remove(o.animation_data.nla_tracks[0])
            for pb in o.pose.bones:
                pb.rotation_mode = "XYZ"
                pb.location = (0, 0, 0)
                pb.rotation_euler = (0, 0, 0)
    roots = [o for o in after if o.parent is None]
    for r in roots:
        r.rotation_mode = "XYZ"
        r.location = (r.location.x + loc[0], r.location.y + loc[1], r.location.z + loc[2])
        r.rotation_euler.z += math.radians(rot_z_deg)
        r.scale = (r.scale.x * scale, r.scale.y * scale, r.scale.z * scale)
    bpy.context.view_layer.update()
    return after


def render_characters() -> None:
    tmp_dir = OUT_PNG.parent / "scratch" / "qa_tiles"
    tmp_dir.mkdir(parents=True, exist_ok=True)

    clear_scene()
    setup_studio(1600, 720, samples=20)
    lineup = [
        (ART_DIR / "Thien-v3-SoftMotion.glb", -2.50, 0.0),
        (ART_DIR / "Characters" / "My-v1-SoftMotion.glb", -1.50, 0.0),
        (ART_DIR / "Characters" / "BaSau-Silhouette.glb", -0.55, 0.0),
        (ART_DIR / "Characters" / "Zombie-Office.glb", 0.45, 0.0),
        (ART_DIR / "Characters" / "Zombie-Resident.glb", 1.45, 0.0),
        (ART_DIR / "Characters" / "Zombie-Worker.glb", 2.50, 0.0),
    ]
    for gp, x, rz in lineup:
        if gp.is_file():
            import_glb_at(gp, (x, 0.0, 0.0), rot_z_deg=rz)
    aim_camera((0.0, -7.2, 1.15), (0.0, 0.0, 0.90), lens=44.0)
    bpy.context.scene.render.filepath = str(tmp_dir / "char_lineup.png")
    bpy.ops.render.render(write_still=True)

    clear_scene()
    setup_studio(1200, 720, samples=28)
    import_glb_at(ART_DIR / "Thien-v3-SoftMotion.glb", (-0.44, 0.0, 0.0), rot_z_deg=22.0)
    import_glb_at(ART_DIR / "Characters" / "My-v1-SoftMotion.glb", (0.44, -0.04, 0.0), rot_z_deg=-22.0)
    aim_camera((0.0, -2.55, 1.50), (0.0, 0.0, 1.38), lens=60.0)
    bpy.context.scene.render.filepath = str(tmp_dir / "char_closeup.png")
    bpy.ops.render.render(write_still=True)

    clear_scene()
    setup_studio(1200, 720, samples=20)
    import_glb_at(ART_DIR / "Thien-v3-SoftMotion.glb", (-0.48, 0.0, 0.0), rot_z_deg=180.0)
    import_glb_at(ART_DIR / "Characters" / "My-v1-SoftMotion.glb", (0.48, 0.0, 0.0), rot_z_deg=180.0)
    # Character rotated 180 deg so backpack & ponytail face the studio key light at -Y!
    aim_camera((0.0, -2.75, 1.25), (0.0, 0.0, 1.05), lens=48.0)
    bpy.context.scene.render.filepath = str(tmp_dir / "char_back.png")
    bpy.ops.render.render(write_still=True)

    clear_scene()
    setup_studio(1200, 620, samples=24)
    import_glb_at(ART_DIR / "Thien-FPS-Arms.glb", (-0.46, 0.0, 1.15), rot_z_deg=0.0)
    import_glb_at(ART_DIR / "Characters" / "My-FPS-Arms.glb", (0.46, 0.0, 1.15), rot_z_deg=0.0)
    aim_camera((0.0, -1.35, 1.32), (0.0, 0.15, 0.96), lens=42.0)
    bpy.context.scene.render.filepath = str(tmp_dir / "char_fps.png")
    bpy.ops.render.render(write_still=True)

    print(f"TILES_DONE:{tmp_dir}")


def render_weapons() -> None:
    tmp_dir = OUT_PNG.parent / "scratch" / "qa_tiles"
    tmp_dir.mkdir(parents=True, exist_ok=True)
    wdir = ART_DIR / "Weapons"
    items = [
        ("DaoBep.glb", 25, 0, -25), ("ChaoGang.glb", 45, 0, 25), ("CayLauNha.glb", 0, 0, 25), ("XaBeng.glb", 0, 0, 25), ("BinhPCCC.glb", 0, 0, 25),
        ("CanXang.glb", 0, 0, 28), ("HopSoCuu.glb", 20, 0, 25), ("DenPin.glb", 15, 0, 58), ("LonBia.glb", 0, 0, 25), ("NuocUong.glb", 0, 0, 25),
        ("OngHutXang.glb", 35, 0, 20), ("ChiaKhoa.glb", 55, 0, 20), ("BanDo.glb", 55, 0, 12), ("BangGac.glb", 18, 0, 25), ("ChaiThuyTinh.glb", 0, 0, 25),
    ]
    clear_scene()
    setup_studio(1600, 960, samples=24)
    cols = 5
    for idx, (fn, rx, ry, rz) in enumerate(items):
        p = wdir / fn
        if not p.is_file():
            continue
        r = idx // cols
        c = idx % cols
        x = (c - 2.0) * 0.72
        z = (1.0 - r) * 0.62 + 0.72
        objs = import_glb_at(p, (0.0, 0.0, 0.0), rot_z_deg=rz)
        roots = [o for o in objs if o.parent is None]
        for rt in roots:
            rt.rotation_euler.x += math.radians(rx)
            rt.rotation_euler.y += math.radians(ry)
        meshes = [o for o in objs if o.type == "MESH"]
        if not meshes:
            continue
        bpy.context.view_layer.update()
        min_v = Vector((1e9, 1e9, 1e9))
        max_v = Vector((-1e9, -1e9, -1e9))
        for m in meshes:
            for corner in m.bound_box:
                wc = m.matrix_world @ Vector(corner)
                min_v.x, min_v.y, min_v.z = min(min_v.x, wc.x), min(min_v.y, wc.y), min(min_v.z, wc.z)
                max_v.x, max_v.y, max_v.z = max(max_v.x, wc.x), max(max_v.y, wc.y), max(max_v.z, wc.z)
        size = max_v - min_v
        max_dim = max(size.x, size.y, size.z, 0.05)
        fit_s = 0.44 / max_dim
        center = (min_v + max_v) * 0.5
        for rt in roots:
            rt.scale = (rt.scale.x * fit_s, rt.scale.y * fit_s, rt.scale.z * fit_s)
            rt.location = (x - center.x * fit_s, -center.y * fit_s, z - center.z * fit_s)
    aim_camera((0.0, -4.85, 0.96), (0.0, 0.0, 0.72), lens=44.0)
    bpy.context.scene.render.filepath = str(OUT_PNG)
    bpy.ops.render.render(write_still=True)
    print(f"WEAPONS_DONE:{OUT_PNG}")


if __name__ == "__main__":
    if MODE == "weapons":
        render_weapons()
    else:
        render_characters()
