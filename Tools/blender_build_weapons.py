#!/usr/bin/env python3
"""Build Adobe-PBR-calibrated, beveled, weighted-normal weapons & survival props in Blender 4.0.2.

Rebuilds all 13 required weapons/pickups + 2 new crafting items into Assets/VungCachLy/Art/Weapons/:
  DaoBep, ChaoGang, CayLauNha, XaBeng, BinhPCCC, LonBia, NuocUong, DenPin,
  HopSoCuu, CanXang, OngHutXang, ChiaKhoa, BanDo, BangGac, ChaiThuyTinh

Run headless:
  blender --background --python Tools/blender_build_weapons.py -- <tex_dir> <repo_root>
"""
from __future__ import annotations

import math
import sys
from pathlib import Path
from typing import List, Optional, Tuple

import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

argv = sys.argv
args = argv[argv.index("--") + 1 :] if "--" in argv else []
TEX_DIR = Path(args[0]) if len(args) >= 1 else Path("/tmp/vcl_pbr_tex")
REPO_ROOT = Path(args[1]) if len(args) >= 2 else Path.cwd()
OUT_DIR = REPO_ROOT / "Assets" / "VungCachLy" / "Art" / "Weapons"
OUT_DIR.mkdir(parents=True, exist_ok=True)


def clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name: str, tex_prefix: Optional[str] = None, rgba=(0.5, 0.5, 0.5, 1.0), metallic=0.0, roughness=0.5, uv_scale=1.0, coat=0.0, alpha=1.0, emission=None, emission_str=0.0) -> bpy.types.Material:
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    bsdf.inputs["Base Color"].default_value = rgba
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Alpha"].default_value = alpha
    if coat > 0.0 and "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat
    if emission is not None and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = emission
        bsdf.inputs["Emission Strength"].default_value = emission_str
    if alpha < 0.99:
        mat.blend_method = "BLEND"

    if tex_prefix:
        mapping = None
        if abs(uv_scale - 1.0) > 1e-4:
            tc = nt.nodes.new("ShaderNodeTexCoord")
            mapping = nt.nodes.new("ShaderNodeMapping")
            mapping.inputs["Scale"].default_value = (uv_scale, uv_scale, uv_scale)
            nt.links.new(tc.outputs["UV"], mapping.inputs["Vector"])
        alb_p = TEX_DIR / f"{tex_prefix}_albedo.png"
        orm_p = TEX_DIR / f"{tex_prefix}_orm.png"
        nrm_p = TEX_DIR / f"{tex_prefix}_normal.png"
        if alb_p.is_file():
            img = bpy.data.images.load(str(alb_p), check_existing=True)
            img.colorspace_settings.name = "sRGB"
            img.pack()
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = img
            if mapping:
                nt.links.new(mapping.outputs["Vector"], tex.inputs["Vector"])
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        if orm_p.is_file():
            img = bpy.data.images.load(str(orm_p), check_existing=True)
            img.colorspace_settings.name = "Non-Color"
            img.pack()
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = img
            if mapping:
                nt.links.new(mapping.outputs["Vector"], tex.inputs["Vector"])
            sep = nt.nodes.new("ShaderNodeSeparateColor")
            nt.links.new(tex.outputs["Color"], sep.inputs["Color"])
            nt.links.new(sep.outputs["Green"], bsdf.inputs["Roughness"])
            nt.links.new(sep.outputs["Blue"], bsdf.inputs["Metallic"])
        if nrm_p.is_file():
            img = bpy.data.images.load(str(nrm_p), check_existing=True)
            img.colorspace_settings.name = "Non-Color"
            img.pack()
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = img
            if mapping:
                nt.links.new(mapping.outputs["Vector"], tex.inputs["Vector"])
            nmap = nt.nodes.new("ShaderNodeNormalMap")
            nmap.inputs["Strength"].default_value = 0.78
            nt.links.new(tex.outputs["Color"], nmap.inputs["Color"])
            nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def auto_box_uv(bm: bmesh.types.BMesh, scale: float = 2.5) -> None:
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for lp in f.loops:
            co = lp.vert.co
            if az >= ax and az >= ay:
                lp[uv_layer].uv = (co.x * scale + 0.5, co.y * scale + 0.5)
            elif ax >= ay:
                lp[uv_layer].uv = (co.y * scale + 0.5, co.z * scale + 0.5)
            else:
                lp[uv_layer].uv = (co.x * scale + 0.5, co.z * scale + 0.5)


def finalize(name: str, bm: bmesh.types.BMesh, mat: bpy.types.Material, bevel: float = 0.0, segments: int = 2, weighted: bool = True, uv_scale: float = 2.5, planar_uv: bool = False) -> bpy.types.Object:
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel > 0.0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=segments, affect="EDGES", clamp_overlap=True)
    if not planar_uv:
        auto_box_uv(bm, scale=uv_scale)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    if weighted:
        mesh.use_auto_smooth = True
        mesh.auto_smooth_angle = math.radians(45.0)
    obj = bpy.data.objects.new(name, mesh)
    obj.data.materials.append(mat)
    bpy.context.scene.collection.objects.link(obj)
    if weighted:
        wn = obj.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
        wn.keep_sharp = True
    return obj


def add_box(name: str, center, size, mat, rot_deg=(0, 0, 0), bevel=0.004, segments=2, uv_scale=2.5, weighted=True):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    rot_m = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(center) @ rot_m, verts=bm.verts)
    return finalize(name, bm, mat, bevel=bevel, segments=segments, weighted=weighted, uv_scale=uv_scale)


def add_cyl(name: str, center, radius_bot, radius_top, depth, mat, segs=24, rot_deg=(0, 0, 0), bevel=0.002, uv_cyl=True):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=radius_bot, radius2=radius_top, depth=depth)
    if uv_cyl:
        uv_layer = bm.loops.layers.uv.verify()
        for f in bm.faces:
            is_cap = abs(f.normal.z) > 0.7
            for lp in f.loops:
                co = lp.vert.co
                if is_cap:
                    lp[uv_layer].uv = (co.x / max(radius_bot, radius_top, 0.01) * 0.4 + 0.5, co.y / max(radius_bot, radius_top, 0.01) * 0.4 + 0.5)
                else:
                    u = 0.5 + math.atan2(co.y, co.x) / (2.0 * math.pi)
                    v = (co.z / max(depth, 0.01)) + 0.5
                    lp[uv_layer].uv = (u, v)
    rot_m = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(center) @ rot_m, verts=bm.verts)
    return finalize(name, bm, mat, bevel=bevel, segments=1, weighted=True, planar_uv=uv_cyl)


def add_tube_path(name: str, pts, radii, mat, segs=14):
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.verify()
    rings = []
    for i, p in enumerate(pts):
        pos = Vector(p)
        t = (Vector(pts[min(len(pts)-1, i+1)]) - Vector(pts[max(0, i-1)])).normalized()
        ref = Vector((0, 1, 0)) if abs(t.y) < 0.85 else Vector((1, 0, 0))
        r = t.cross(ref).normalized()
        u = r.cross(t).normalized()
        rad = radii[i] if isinstance(radii, (list, tuple)) else radii
        ring = [bm.verts.new(pos + r * (math.cos(j * 2 * math.pi / segs) * rad) + u * (math.sin(j * 2 * math.pi / segs) * rad)) for j in range(segs)]
        rings.append(ring)
    for i in range(len(rings) - 1):
        v0, v1 = i / (len(rings) - 1), (i + 1) / (len(rings) - 1)
        for j in range(segs):
            jn = (j + 1) % segs
            f = bm.faces.new((rings[i][j], rings[i][jn], rings[i + 1][jn], rings[i + 1][j]))
            f.loops[0][uv_layer].uv = (j / segs, v0)
            f.loops[1][uv_layer].uv = ((j + 1) / segs, v0)
            f.loops[2][uv_layer].uv = ((j + 1) / segs, v1)
            f.loops[3][uv_layer].uv = (j / segs, v1)
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    return finalize(name, bm, mat, bevel=0.0, weighted=False, planar_uv=True)


def export_glb(filename: str) -> None:
    out_path = OUT_DIR / filename
    bpy.ops.export_scene.gltf(
        filepath=str(out_path),
        export_format="GLB",
        export_yup=True,
        export_apply=True,
        export_texcoords=True,
        export_normals=True,
        export_tangents=True,
        export_materials="EXPORT",
    )
    print(f"[WEAPON OK] {filename}")


def build_daobep():
    clear_scene()
    m_steel = make_mat("Knife_Steel", "metal_steel_brushed", uv_scale=2.0)
    m_wood = make_mat("Knife_Wood", "prop_wood_handle", uv_scale=2.0)
    m_rivet = make_mat("Knife_Brass", "metal_brass", uv_scale=2.0)
    # Tapered forged chef's blade
    bm = bmesh.new()
    prof = [
        (0.00, 0.00, 0.044), (0.08, -0.002, 0.042), (0.15, -0.006, 0.032),
        (0.20, -0.012, 0.016), (0.225, -0.016, 0.002),
    ]
    rings = []
    for y, z_spine, h in prof:
        th = 0.0032 * (1.0 - y / 0.28)
        rings.append([
            bm.verts.new((-th, y, z_spine + h * 0.5)),
            bm.verts.new((th, y, z_spine + h * 0.5)),
            bm.verts.new((0.0004, y, z_spine - h * 0.5)),
            bm.verts.new((-0.0004, y, z_spine - h * 0.5)),
        ])
    for i in range(len(rings) - 1):
        for j in range(4):
            jn = (j + 1) % 4
            bm.faces.new((rings[i][j], rings[i][jn], rings[i + 1][jn], rings[i + 1][j]))
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    finalize("DaoBep_Blade", bm, m_steel, bevel=0.0006, segments=1, uv_scale=4.0)
    add_box("DaoBep_Bolster", (0, -0.004, 0.002), (0.014, 0.014, 0.034), m_steel, bevel=0.002, segments=2)
    add_box("DaoBep_Handle", (0, -0.072, 0.006), (0.022, 0.128, 0.026), m_wood, rot_deg=(4, 0, 0), bevel=0.006, segments=2)
    for ry in (-0.032, -0.072, -0.112):
        add_cyl(f"DaoBep_Rivet_{int(-ry*1000)}", (0, ry, 0.006), 0.0032, 0.0032, 0.025, m_rivet, segs=12, rot_deg=(0, 90, 0), bevel=0.0)
    export_glb("DaoBep.glb")


def build_chaogang():
    clear_scene()
    m_iron = make_mat("CastIron", "prop_castiron", uv_scale=2.0, coat=0.18)
    m_steel = make_mat("Iron_Ring", "metal_dark_gunmetal", uv_scale=1.5)
    # Recessed cast iron skillet basin
    bm = bmesh.new()
    segs = 32
    prof = [(0.0, 0.0), (0.118, 0.0), (0.132, 0.012), (0.140, 0.052), (0.144, 0.055), (0.130, 0.052), (0.120, 0.014), (0.0, 0.012)]
    rings = []
    for r, z in prof:
        if r == 0.0:
            rings.append([bm.verts.new((0, 0, z))] * segs)
        else:
            rings.append([bm.verts.new((math.cos(j * 2 * math.pi / segs) * r, math.sin(j * 2 * math.pi / segs) * r, z)) for j in range(segs)])
    for i in range(len(rings) - 1):
        for j in range(segs):
            jn = (j + 1) % segs
            if rings[i][j] == rings[i][jn]:
                bm.faces.new((rings[i][j], rings[i + 1][jn], rings[i + 1][j]))
            elif rings[i + 1][j] == rings[i + 1][jn]:
                bm.faces.new((rings[i][j], rings[i][jn], rings[i + 1][j]))
            else:
                bm.faces.new((rings[i][j], rings[i][jn], rings[i + 1][jn], rings[i + 1][j]))
    finalize("ChaoGang_Pan", bm, m_iron, bevel=0.0, uv_scale=3.0)
    add_box("ChaoGang_Handle", (0, -0.228, 0.056), (0.032, 0.185, 0.013), m_iron, rot_deg=(8, 0, 0), bevel=0.004, segments=2)
    add_box("ChaoGang_AssistEar", (0, 0.156, 0.050), (0.068, 0.034, 0.012), m_iron, bevel=0.004, segments=2)
    add_cyl("ChaoGang_HoleRim", (0, -0.305, 0.066), 0.011, 0.011, 0.016, m_steel, segs=16, rot_deg=(8, 0, 0))
    export_glb("ChaoGang.glb")


def build_caylaunha():
    clear_scene()
    m_steel = make_mat("Mop_Steel", "metal_steel_brushed", uv_scale=2.0)
    m_grip = make_mat("Mop_Grip", "rubber_hose", uv_scale=2.0)
    m_head = make_mat("Mop_Cloth", "prop_mop_head", uv_scale=2.0)
    m_cap = make_mat("Mop_Clamp", "prop_crowbar_blue", uv_scale=1.5)
    add_cyl("CayLauNha_Pole", (0, 0, 0.65), 0.013, 0.013, 1.30, m_steel, segs=18, bevel=0.001)
    add_cyl("CayLauNha_Grip", (0, 0, 1.24), 0.017, 0.017, 0.16, m_grip, segs=16, bevel=0.003)
    add_cyl("CayLauNha_Clamp", (0, 0, 0.08), 0.032, 0.024, 0.10, m_cap, segs=16, bevel=0.003)
    for k in range(14):
        ang = k * 2 * math.pi / 14
        pts = [(math.cos(ang) * 0.018, math.sin(ang) * 0.018, 0.06), (math.cos(ang) * 0.065, math.sin(ang) * 0.065, -0.02), (math.cos(ang) * 0.095, math.sin(ang) * 0.095, -0.11)]
        add_tube_path(f"CayLauNha_Strand_{k}", pts, [0.011, 0.012, 0.008], m_head, segs=8)
    export_glb("CayLauNha.glb")


def build_xabeng():
    clear_scene()
    m_bar = make_mat("Crowbar_Blue", "prop_crowbar_blue", uv_scale=1.8)
    m_tip = make_mat("Crowbar_Steel", "metal_steel_brushed", uv_scale=2.0)
    pts = [(0, 0, 0.0), (0, 0, 0.56), (0, -0.022, 0.64), (0, -0.072, 0.67), (0, -0.112, 0.635), (0, -0.125, 0.585)]
    add_tube_path("XaBeng_Shaft", pts, [0.013, 0.013, 0.013, 0.012, 0.010, 0.006], m_bar, segs=6)
    add_box("XaBeng_ChiselTip", (0, 0.004, -0.018), (0.028, 0.010, 0.065), m_tip, rot_deg=(12, 0, 0), bevel=0.002, segments=1)
    add_box("XaBeng_ClawTip", (0, -0.128, 0.578), (0.032, 0.010, 0.038), m_tip, rot_deg=(-38, 0, 0), bevel=0.002, segments=1)
    export_glb("XaBeng.glb")


def build_binhpccc():
    clear_scene()
    m_red = make_mat("PCCC_Body", "prop_pccc_red", uv_scale=1.0, coat=0.28)
    m_metal = make_mat("PCCC_Steel", "metal_steel_brushed", uv_scale=2.0)
    m_brass = make_mat("PCCC_Brass", "metal_brass", uv_scale=2.0)
    m_hose = make_mat("PCCC_Hose", "rubber_hose", uv_scale=2.0)
    m_gauge = make_mat("PCCC_Gauge", rgba=(0.86, 0.85, 0.78, 1.0), roughness=0.22)
    add_cyl("BinhPCCC_Tank", (0, 0, 0.21), 0.078, 0.078, 0.38, m_red, segs=28, bevel=0.006)
    add_cyl("BinhPCCC_Dome", (0, 0, 0.42), 0.077, 0.030, 0.065, m_red, segs=28, bevel=0.004)
    add_cyl("BinhPCCC_BaseRing", (0, 0, 0.018), 0.081, 0.081, 0.032, m_hose, segs=28, bevel=0.003)
    add_cyl("BinhPCCC_ValveNeck", (0, 0, 0.47), 0.020, 0.020, 0.055, m_brass, segs=18)
    add_box("BinhPCCC_HandleBot", (-0.042, 0, 0.485), (0.095, 0.022, 0.012), m_metal, rot_deg=(0, 8, 0), bevel=0.002)
    add_box("BinhPCCC_HandleTop", (-0.040, 0, 0.520), (0.105, 0.022, 0.010), m_metal, rot_deg=(0, -18, 0), bevel=0.002)
    add_cyl("BinhPCCC_Gauge", (0, -0.028, 0.480), 0.016, 0.016, 0.012, m_gauge, segs=16, rot_deg=(90, 0, 0))
    add_tube_path("BinhPCCC_Hose", [(0.022, 0, 0.47), (0.095, 0, 0.44), (0.105, 0, 0.28), (0.095, -0.02, 0.14)], 0.010, m_hose, segs=12)
    add_cyl("BinhPCCC_Nozzle", (0.095, -0.02, 0.11), 0.018, 0.011, 0.075, m_hose, segs=14)
    export_glb("BinhPCCC.glb")


def build_lonbia():
    clear_scene()
    m_can = make_mat("Beer_Label", "prop_beer_can", uv_scale=1.0, coat=0.22)
    m_alu = make_mat("Beer_Aluminum", "metal_steel_brushed", uv_scale=1.5)
    add_cyl("LonBia_Body", (0, 0, 0.062), 0.033, 0.033, 0.104, m_can, segs=24, bevel=0.002)
    add_cyl("LonBia_Shoulder", (0, 0, 0.118), 0.033, 0.027, 0.014, m_alu, segs=24, bevel=0.001)
    add_cyl("LonBia_RimTop", (0, 0, 0.126), 0.0275, 0.0275, 0.006, m_alu, segs=24, bevel=0.001)
    add_cyl("LonBia_Base", (0, 0, 0.006), 0.028, 0.033, 0.012, m_alu, segs=24, bevel=0.001)
    add_box("LonBia_Tab", (0, -0.006, 0.130), (0.012, 0.022, 0.003), m_alu, bevel=0.0005, segments=1)
    export_glb("LonBia.glb")


def build_nuocuong():
    clear_scene()
    m_pet = make_mat("Water_Bottle", rgba=(0.74, 0.86, 0.92, 1.0), roughness=0.10, coat=0.85, alpha=0.45)
    m_lbl = make_mat("Water_Label", "prop_water_label", uv_scale=1.0)
    m_cap = make_mat("Water_Cap", rgba=(0.14, 0.36, 0.62, 1.0), roughness=0.44)
    add_cyl("NuocUong_Body", (0, 0, 0.095), 0.033, 0.033, 0.150, m_pet, segs=24, bevel=0.004)
    add_cyl("NuocUong_Label", (0, 0, 0.092), 0.0342, 0.0342, 0.068, m_lbl, segs=24, bevel=0.0)
    add_cyl("NuocUong_Shoulder", (0, 0, 0.188), 0.033, 0.014, 0.042, m_pet, segs=24, bevel=0.002)
    add_cyl("NuocUong_Cap", (0, 0, 0.214), 0.0155, 0.0155, 0.018, m_cap, segs=18, bevel=0.002)
    export_glb("NuocUong.glb")


def build_denpin():
    clear_scene()
    m_body = make_mat("Flash_Body", "prop_flashlight_body", uv_scale=1.8)
    m_metal = make_mat("Flash_Bezel", "metal_dark_gunmetal", uv_scale=1.5)
    m_lens = make_mat("Flash_Lens", rgba=(0.95, 0.92, 0.78, 1.0), roughness=0.10, emission=(1.0, 0.92, 0.70, 1.0), emission_str=1.8)
    m_btn = make_mat("Flash_Btn", "prop_pccc_red", uv_scale=1.0)
    add_cyl("DenPin_Grip", (0, 0, 0.0), 0.017, 0.017, 0.155, m_body, segs=20, rot_deg=(90, 0, 0), bevel=0.002)
    add_cyl("DenPin_Neck", (0, -0.090, 0), 0.028, 0.018, 0.036, m_metal, segs=20, rot_deg=(90, 0, 0), bevel=0.002)
    add_cyl("DenPin_Head", (0, -0.120, 0), 0.030, 0.028, 0.034, m_body, segs=24, rot_deg=(90, 0, 0), bevel=0.003)
    add_cyl("DenPin_Lens", (0, -0.136, 0), 0.024, 0.024, 0.006, m_lens, segs=20, rot_deg=(90, 0, 0), bevel=0.0)
    add_box("DenPin_Button", (0, -0.045, 0.018), (0.014, 0.020, 0.008), m_btn, bevel=0.002, segments=1)
    export_glb("DenPin.glb")


def build_hopsocuu():
    clear_scene()
    m_case = make_mat("Medkit_Case", "prop_medkit_white", uv_scale=1.0, coat=0.18)
    m_red = make_mat("Medkit_Trim", "prop_pccc_red", uv_scale=1.0)
    m_metal = make_mat("Medkit_Latch", "metal_steel_brushed", uv_scale=1.5)
    add_box("HopSoCuu_Body", (0, 0, 0.045), (0.28, 0.21, 0.090), m_case, bevel=0.012, segments=2, uv_scale=3.2)
    # Recessed seam rim + red latches + carry handle
    add_box("HopSoCuu_Seam", (0, 0, 0.048), (0.286, 0.216, 0.010), m_red, bevel=0.002, segments=1)
    for sx in (-0.075, 0.075):
        add_box(f"HopSoCuu_Latch_{int(sx*100)}", (sx, -0.109, 0.052), (0.034, 0.014, 0.036), m_metal, bevel=0.002, segments=1)
    add_box("HopSoCuu_Handle", (0, -0.125, 0.046), (0.105, 0.018, 0.016), m_red, bevel=0.004, segments=2)
    export_glb("HopSoCuu.glb")


def build_canxang():
    clear_scene()
    m_red = make_mat("CanXang_MatteRed", "prop_canxang_red", uv_scale=1.3)
    m_dark = make_mat("CanXang_Cap", "rubber_hose", uv_scale=1.5)
    m_metal = make_mat("CanXang_Clip", "metal_dark_gunmetal", uv_scale=1.5)
    # Main molded 5L jerrycan body
    add_box("CanXang_Body", (0, 0, 0.165), (0.148, 0.242, 0.305), m_red, bevel=0.016, segments=2, uv_scale=2.6)
    # Structural X-stamped recessed ribs on sides
    for sx in (-0.075, 0.075):
        for ang in (36, -36):
            add_box(f"CanXang_Rib_{int(sx*100)}_{ang}", (sx, 0, 0.155), (0.008, 0.175, 0.022), m_red, rot_deg=(ang, 0, 0), bevel=0.002, segments=1)
    # Integrated molded top carry handle
    add_box("CanXang_HandleBar", (0, 0.018, 0.342), (0.048, 0.135, 0.026), m_red, bevel=0.006, segments=2)
    add_box("CanXang_HandlePostF", (0, -0.042, 0.320), (0.048, 0.026, 0.042), m_red, bevel=0.004, segments=1)
    add_box("CanXang_HandlePostB", (0, 0.078, 0.320), (0.048, 0.026, 0.042), m_red, bevel=0.004, segments=1)
    # Threaded spout + cap tether
    add_cyl("CanXang_Neck", (0, -0.088, 0.322), 0.022, 0.022, 0.040, m_red, segs=18, rot_deg=(24, 0, 0))
    add_cyl("CanXang_Cap", (0, -0.098, 0.344), 0.026, 0.025, 0.022, m_dark, segs=18, rot_deg=(24, 0, 0), bevel=0.003)
    add_box("CanXang_SafetyPin", (0, -0.072, 0.312), (0.032, 0.012, 0.010), m_metal, bevel=0.001, segments=1)
    export_glb("CanXang.glb")


def build_onghutxang():
    clear_scene()
    m_tube = make_mat("Siphon_Tube", rgba=(0.82, 0.78, 0.62, 1.0), roughness=0.22, coat=0.65, alpha=0.72)
    m_bulb = make_mat("Siphon_Bulb", "prop_pccc_red", uv_scale=1.0)
    m_brass = make_mat("Siphon_Clamp", "metal_brass", uv_scale=1.5)
    pts = []
    for i in range(28):
        t = i / 27.0
        ang = t * 2.8 * math.pi
        r = 0.095 - 0.018 * t
        pts.append((math.cos(ang) * r, math.sin(ang) * r, 0.02 + t * 0.06))
    add_tube_path("OngHutXang_Coil", pts, 0.009, m_tube, segs=12)
    add_cyl("OngHutXang_Bulb", (0.095, 0.0, 0.045), 0.024, 0.024, 0.085, m_bulb, segs=18, rot_deg=(90, 0, 0), bevel=0.006)
    add_cyl("OngHutXang_NozzleBrass", (0.095, -0.048, 0.045), 0.012, 0.010, 0.024, m_brass, segs=14, rot_deg=(90, 0, 0))
    export_glb("OngHutXang.glb")


def build_chiakhoa():
    clear_scene()
    m_brass = make_mat("Key_Brass", "metal_brass", uv_scale=1.5)
    m_ring = make_mat("Key_Steel", "metal_steel_brushed", uv_scale=1.5)
    m_fob = make_mat("Key_Fob", "rubber_hose", uv_scale=1.5)
    # Key ring + fob + 2 cut keys
    ring_pts = [(math.cos(j * 2 * math.pi / 20) * 0.018, math.sin(j * 2 * math.pi / 20) * 0.018, 0.004) for j in range(21)]
    add_tube_path("ChiaKhoa_Ring", ring_pts, 0.0025, m_ring, segs=8)
    add_box("ChiaKhoa_Fob", (0, 0.046, 0.006), (0.032, 0.052, 0.012), m_fob, bevel=0.003, segments=2)
    add_box("ChiaKhoa_Shaft1", (0.008, -0.042, 0.004), (0.008, 0.068, 0.003), m_brass, rot_deg=(0, 0, 14), bevel=0.0005, segments=1)
    add_box("ChiaKhoa_Bow1", (0.016, -0.012, 0.004), (0.022, 0.022, 0.004), m_brass, bevel=0.002, segments=1)
    add_box("ChiaKhoa_Shaft2", (-0.010, -0.036, 0.004), (0.008, 0.056, 0.003), m_ring, rot_deg=(0, 0, -18), bevel=0.0005, segments=1)
    export_glb("ChiaKhoa.glb")


def build_bando():
    clear_scene()
    m_map = make_mat("Map_Paper", "prop_map_paper", uv_scale=1.0)
    # Tri-folded Vietnamese Cần Thơ map sheet
    add_box("BanDo_Left", (-0.072, 0, 0.004), (0.076, 0.165, 0.004), m_map, rot_deg=(0, -6, 0), bevel=0.001, segments=1, uv_scale=1.0)
    add_box("BanDo_Mid", (0.0, 0, 0.006), (0.076, 0.165, 0.004), m_map, rot_deg=(0, 4, 0), bevel=0.001, segments=1, uv_scale=1.0)
    add_box("BanDo_Right", (0.072, 0, 0.004), (0.076, 0.165, 0.004), m_map, rot_deg=(0, -6, 0), bevel=0.001, segments=1, uv_scale=1.0)
    export_glb("BanDo.glb")


def build_banggac():
    clear_scene()
    m_gauze = make_mat("Bandage_Gauze", "prop_bandage_gauze", uv_scale=1.8)
    m_tape = make_mat("Bandage_Clip", "prop_water_label", uv_scale=1.0)
    add_cyl("BangGac_Roll", (0, 0, 0.038), 0.036, 0.036, 0.068, m_gauze, segs=24, rot_deg=(0, 90, 0), bevel=0.004)
    add_box("BangGac_Strip", (0, -0.044, 0.012), (0.066, 0.068, 0.004), m_gauze, rot_deg=(-18, 0, 0), bevel=0.001, segments=1)
    add_box("BangGac_Band", (0, 0.0, 0.038), (0.022, 0.075, 0.075), m_tape, bevel=0.002, segments=1)
    export_glb("BangGac.glb")


def build_chaithuytinh():
    clear_scene()
    m_glass = make_mat("Bottle_Amber", rgba=(0.56, 0.30, 0.12, 1.0), roughness=0.09, coat=0.95, alpha=0.68)
    m_cap = make_mat("Bottle_Cap", "metal_brass", uv_scale=1.5)
    m_lbl = make_mat("Bottle_Label", "prop_map_paper", uv_scale=1.0)
    add_cyl("ChaiThuyTinh_Body", (0, 0, 0.072), 0.032, 0.032, 0.136, m_glass, segs=24, bevel=0.004)
    add_cyl("ChaiThuyTinh_Shoulder", (0, 0, 0.160), 0.032, 0.013, 0.044, m_glass, segs=24, bevel=0.002)
    add_cyl("ChaiThuyTinh_Neck", (0, 0, 0.200), 0.013, 0.012, 0.046, m_glass, segs=18, bevel=0.002)
    add_cyl("ChaiThuyTinh_Cap", (0, 0, 0.226), 0.014, 0.014, 0.010, m_cap, segs=18)
    add_cyl("ChaiThuyTinh_Label", (0, 0, 0.074), 0.033, 0.033, 0.058, m_lbl, segs=24, bevel=0.0)
    export_glb("ChaiThuyTinh.glb")


def main() -> None:
    print(f"Building 15 PBR weapons/props in Blender {bpy.app.version_string}")
    for fn in [
        build_daobep, build_chaogang, build_caylaunha, build_xabeng, build_binhpccc,
        build_lonbia, build_nuocuong, build_denpin, build_hopsocuu, build_canxang,
        build_onghutxang, build_chiakhoa, build_bando, build_banggac, build_chaithuytinh,
    ]:
        fn()
    print("ALL 15 WEAPON/PROP GLBS COMPLETE")


if __name__ == "__main__":
    main()
