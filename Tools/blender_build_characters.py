#!/usr/bin/env python3
"""Build brand-new anatomical character & FPS-arm models from scratch in Blender 4.0.2.

Replaces the retired SourceArt/IT-Survivor-Locomotion.blend and primitive Three.js characters
with cohesive, sculpted, textured, rigged glTF 2.0 assets matching approved concepts:
  - SourceArt/Thien-New.blend          -> Assets/VungCachLy/Art/Thien-v3-SoftMotion.glb (1.77 m)
  - SourceArt/Thien-FPS-Arms-New.blend -> Assets/VungCachLy/Art/Thien-FPS-Arms.glb
  - SourceArt/My-New.blend             -> Assets/VungCachLy/Art/Characters/My-v1-SoftMotion.glb (1.53 m)
  - SourceArt/My-FPS-Arms-New.blend    -> Assets/VungCachLy/Art/Characters/My-FPS-Arms.glb
  - SourceArt/BaSau-New.blend          -> Assets/VungCachLy/Art/Characters/BaSau-Silhouette.glb (1.54 m)
  - SourceArt/Zombie-Office-New.blend  -> Assets/VungCachLy/Art/Characters/Zombie-Office.glb (1.74 m)
  - SourceArt/Zombie-Resident-New.blend-> Assets/VungCachLy/Art/Characters/Zombie-Resident.glb (1.68 m)
  - SourceArt/Zombie-Worker-New.blend  -> Assets/VungCachLy/Art/Characters/Zombie-Worker.glb (1.80 m)

Run headless:
  blender --background --python Tools/blender_build_characters.py -- <tex_dir> <repo_root> [only_name]
"""
from __future__ import annotations

import math
import os
import sys
from pathlib import Path
from typing import Dict, List, Optional, Sequence, Tuple

import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

# Parse args after '--'
argv = sys.argv
if "--" in argv:
    args = argv[argv.index("--") + 1 :]
else:
    args = []

TEX_DIR = Path(args[0]) if len(args) >= 1 else Path("/tmp/vcl_pbr_tex")
REPO_ROOT = Path(args[1]) if len(args) >= 2 else Path.cwd()
ONLY_NAME = args[2].lower() if len(args) >= 3 else ""

SOURCE_ART = REPO_ROOT / "SourceArt"
ART_DIR = REPO_ROOT / "Assets" / "VungCachLy" / "Art"
CHAR_DIR = ART_DIR / "Characters"
SOURCE_ART.mkdir(parents=True, exist_ok=True)
ART_DIR.mkdir(parents=True, exist_ok=True)
CHAR_DIR.mkdir(parents=True, exist_ok=True)


def clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def create_pbr_material(name: str, tex_prefix: Optional[str] = None, fallback_rgba: Tuple[float, float, float, float] = (0.5, 0.5, 0.5, 1.0), metallic: float = 0.0, roughness: float = 0.65, uv_scale: float = 1.0, sheen: float = 0.0, coat: float = 0.0, emission_rgba: Optional[Tuple[float, float, float, float]] = None, emission_strength: float = 0.0, alpha: float = 1.0) -> bpy.types.Material:
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (500, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (180, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    bsdf.inputs["Base Color"].default_value = fallback_rgba
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Alpha"].default_value = alpha
    if sheen > 0.0 and "Sheen Weight" in bsdf.inputs:
        bsdf.inputs["Sheen Weight"].default_value = sheen
    if coat > 0.0 and "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat
    if emission_rgba is not None and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = emission_rgba
        bsdf.inputs["Emission Strength"].default_value = emission_strength

    if alpha < 0.99:
        mat.blend_method = "BLEND"

    if tex_prefix:
        alb_p = TEX_DIR / f"{tex_prefix}_albedo.png"
        nrm_p = TEX_DIR / f"{tex_prefix}_normal.png"
        orm_p = TEX_DIR / f"{tex_prefix}_orm.png"

        mapping = None
        if abs(uv_scale - 1.0) > 1e-4:
            tc = nt.nodes.new("ShaderNodeTexCoord")
            tc.location = (-780, 0)
            mapping = nt.nodes.new("ShaderNodeMapping")
            mapping.location = (-580, 0)
            mapping.inputs["Scale"].default_value = (uv_scale, uv_scale, uv_scale)
            nt.links.new(tc.outputs["UV"], mapping.inputs["Vector"])

        if alb_p.is_file():
            img = bpy.data.images.load(str(alb_p), check_existing=True)
            img.colorspace_settings.name = "sRGB"
            img.pack()
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = img
            tex.location = (-320, 260)
            if mapping:
                nt.links.new(mapping.outputs["Vector"], tex.inputs["Vector"])
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])

        if orm_p.is_file():
            img = bpy.data.images.load(str(orm_p), check_existing=True)
            img.colorspace_settings.name = "Non-Color"
            img.pack()
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = img
            tex.location = (-320, -20)
            if mapping:
                nt.links.new(mapping.outputs["Vector"], tex.inputs["Vector"])
            sep = nt.nodes.new("ShaderNodeSeparateColor")
            sep.location = (-60, -20)
            nt.links.new(tex.outputs["Color"], sep.inputs["Color"])
            nt.links.new(sep.outputs["Green"], bsdf.inputs["Roughness"])
            nt.links.new(sep.outputs["Blue"], bsdf.inputs["Metallic"])

        if nrm_p.is_file():
            img = bpy.data.images.load(str(nrm_p), check_existing=True)
            img.colorspace_settings.name = "Non-Color"
            img.pack()
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = img
            tex.location = (-320, -320)
            if mapping:
                nt.links.new(mapping.outputs["Vector"], tex.inputs["Vector"])
            nmap = nt.nodes.new("ShaderNodeNormalMap")
            nmap.location = (-40, -320)
            nmap.inputs["Strength"].default_value = 0.72
            nt.links.new(tex.outputs["Color"], nmap.inputs["Color"])
            nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    return mat


def _finish_mesh(name: str, bm: bmesh.types.BMesh, mat: bpy.types.Material, smooth: bool = True, coll: Optional[bpy.types.Collection] = None) -> bpy.types.Object:
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    if smooth:
        for p in mesh.polygons:
            p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    obj.data.materials.append(mat)
    if coll is None:
        bpy.context.scene.collection.objects.link(obj)
    else:
        coll.objects.link(obj)
    return obj


def build_lofted_tube(name: str, rings: Sequence[Sequence[Tuple[float, float, float]]], mat: bpy.types.Material, cap_start: bool = True, cap_end: bool = True, closed_u: bool = True, v_scale: float = 1.0, u_scale: float = 1.0, smooth: bool = True) -> bpy.types.Object:
    """Create clean manifold quad mesh from rings of 3D points with smooth UV coordinates."""
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    n_rings = len(rings)
    n_seg = len(rings[0])
    ring_verts: List[List[bmesh.types.BMVert]] = []
    for r in rings:
        ring_verts.append([bm.verts.new(pt) for pt in r])

    v_coords = [0.0]
    for i in range(1, n_rings):
        c0 = Vector(rings[i - 1][0])
        c1 = Vector(rings[i][0])
        v_coords.append(v_coords[-1] + (c1 - c0).length)
    v_total = max(v_coords[-1], 1e-4)

    for i in range(n_rings - 1):
        v0 = (v_coords[i] / v_total) * v_scale
        v1 = (v_coords[i + 1] / v_total) * v_scale
        max_j = n_seg if closed_u else (n_seg - 1)
        for j in range(max_j):
            jn = (j + 1) % n_seg
            f = bm.faces.new((ring_verts[i][j], ring_verts[i][jn], ring_verts[i + 1][jn], ring_verts[i + 1][j]))
            u0 = (j / n_seg) * u_scale
            u1 = ((j + 1) / n_seg) * u_scale
            f.loops[0][uv_layer].uv = (u0, v0)
            f.loops[1][uv_layer].uv = (u1, v0)
            f.loops[2][uv_layer].uv = (u1, v1)
            f.loops[3][uv_layer].uv = (u0, v1)

    if closed_u and cap_start and n_seg >= 3:
        center = sum((Vector(p) for p in rings[0]), Vector()) / n_seg
        vc = bm.verts.new(center)
        for j in range(n_seg):
            jn = (j + 1) % n_seg
            f = bm.faces.new((vc, ring_verts[0][jn], ring_verts[0][j]))
            for lp in f.loops:
                lp[uv_layer].uv = (0.5, 0.02)

    if closed_u and cap_end and n_seg >= 3:
        center = sum((Vector(p) for p in rings[-1]), Vector()) / n_seg
        vc = bm.verts.new(center)
        for j in range(n_seg):
            jn = (j + 1) % n_seg
            f = bm.faces.new((vc, ring_verts[-1][j], ring_verts[-1][jn]))
            for lp in f.loops:
                lp[uv_layer].uv = (0.5, 0.98)

    return _finish_mesh(name, bm, mat, smooth=smooth)


def apply_subsurf(obj: bpy.types.Object, levels: int = 1) -> None:
    """Apply Catmull-Clark subdivision before skinning so close-up silhouettes stay organic and smooth."""
    mod = obj.modifiers.new(name="Subsurf", type="SUBSURF")
    mod.levels = levels
    mod.render_levels = levels
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)


def build_swept_limb(name: str, pts: Sequence[Tuple[float, float, float]], r_lats: Sequence[float], r_fronts: Sequence[float], mat: bpy.types.Material, segs: int = 20, cap_start: bool = True, cap_end: bool = True, v_scale: float = 1.6, u_scale: float = 1.6, subsurf: bool = False) -> bpy.types.Object:
    """Sweep elliptical cross-sections perpendicular to the limb tangent for seamless organic shoulders and forearms."""
    rings: List[List[Tuple[float, float, float]]] = []
    n = len(pts)
    prev_up: Optional[Vector] = None
    for i, p in enumerate(pts):
        pos = Vector(p)
        if i == 0:
            tangent = (Vector(pts[1]) - pos).normalized()
        elif i == n - 1:
            tangent = (pos - Vector(pts[-2])).normalized()
        else:
            tangent = (Vector(pts[i + 1]) - Vector(pts[i - 1])).normalized()
        # Use stable world -Y (front) reference so cross-sections never twist along vertical/diagonal limbs
        front_ref = Vector((0.0, -1.0, 0.0)) if prev_up is None else prev_up
        if abs(tangent.dot(front_ref)) > 0.90:
            front_ref = Vector((0.0, 0.0, 1.0))
        lat = front_ref.cross(tangent).normalized()
        front = tangent.cross(lat).normalized()
        prev_up = front
        rl = r_lats[i]
        rf = r_fronts[i]
        ring: List[Tuple[float, float, float]] = []
        for j in range(segs):
            a = (j / segs) * 2.0 * math.pi
            v = pos + lat * (math.cos(a) * rl) + front * (math.sin(a) * rf)
            ring.append((v.x, v.y, v.z))
        rings.append(ring)
    obj = build_lofted_tube(name, rings, mat, cap_start=cap_start, cap_end=cap_end, v_scale=v_scale, u_scale=u_scale)
    if subsurf:
        apply_subsurf(obj, 1)
    return obj


def ring_ellipse(cx: float, cy: float, cz: float, rx: float, ry: float, segs: int = 16, tilt_x: float = 0.0, tilt_y: float = 0.0, warp_fn=None) -> List[Tuple[float, float, float]]:
    pts = []
    rot = Euler((tilt_x, tilt_y, 0.0), "XYZ").to_matrix()
    for j in range(segs):
        ang = (j / segs) * 2.0 * math.pi
        lx = math.cos(ang) * rx
        ly = math.sin(ang) * ry
        lz = 0.0
        if warp_fn is not None:
            lx, ly, lz = warp_fn(ang, lx, ly, lz)
        v = rot @ Vector((lx, ly, lz)) + Vector((cx, cy, cz))
        pts.append((v.x, v.y, v.z))
    return pts


def build_box_beveled(name: str, center: Tuple[float, float, float], size: Tuple[float, float, float], mat: bpy.types.Material, bevel: float = 0.008, rot_deg: Tuple[float, float, float] = (0.0, 0.0, 0.0), segments: int = 2, smooth: bool = True) -> bpy.types.Object:
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel > 0.0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=segments, affect="EDGES", clamp_overlap=True)
    uv_layer = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for lp in f.loops:
            co = lp.vert.co
            if az >= ax and az >= ay:
                lp[uv_layer].uv = (co.x * 2.0 + 0.5, co.y * 2.0 + 0.5)
            elif ax >= ay:
                lp[uv_layer].uv = (co.y * 2.0 + 0.5, co.z * 2.0 + 0.5)
            else:
                lp[uv_layer].uv = (co.x * 2.0 + 0.5, co.z * 2.0 + 0.5)
    rot_m = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(center) @ rot_m, verts=bm.verts)
    return _finish_mesh(name, bm, mat, smooth=smooth)


def build_uv_sphere(name: str, center: Tuple[float, float, float], radii: Tuple[float, float, float], mat: bpy.types.Material, segs: int = 16, rings: int = 12) -> bpy.types.Object:
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    uv_layer = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for lp in f.loops:
            co = lp.vert.co
            u = 0.5 + math.atan2(co.y, co.x) / (2.0 * math.pi)
            v = 0.5 + math.asin(max(-1.0, min(1.0, co.z))) / math.pi
            lp[uv_layer].uv = (u, v)
    bmesh.ops.scale(bm, vec=radii, verts=bm.verts)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(center), verts=bm.verts)
    return _finish_mesh(name, bm, mat, smooth=True)


def build_curved_hair_lock(name: str, pts: Sequence[Tuple[float, float, float]], widths: Sequence[float], thicks: Sequence[float], mat: bpy.types.Material, side_tilt: float = 0.0) -> bpy.types.Object:
    rings = []
    segs = 8
    n = len(pts)
    for i, p in enumerate(pts):
        pos = Vector(p)
        if i == 0:
            tangent = (Vector(pts[1]) - pos).normalized()
        elif i == n - 1:
            tangent = (pos - Vector(pts[-2])).normalized()
        else:
            tangent = (Vector(pts[i + 1]) - Vector(pts[i - 1])).normalized()
        up_ref = Vector((math.sin(side_tilt), 0.0, math.cos(side_tilt)))
        if abs(tangent.dot(up_ref)) > 0.92:
            up_ref = Vector((1.0, 0.0, 0.0))
        right = tangent.cross(up_ref).normalized()
        normal = right.cross(tangent).normalized()
        w = widths[i]
        th = thicks[i]
        ring = []
        for j in range(segs):
            a = (j / segs) * 2.0 * math.pi
            # Slightly flattened diamond-lens strand profile so hair catches anisotropic streaks
            offset = right * (math.cos(a) * w) + normal * (math.sin(a) * th * (1.0 - 0.18 * abs(math.cos(a))))
            v = pos + offset
            ring.append((v.x, v.y, v.z))
        rings.append(ring)
    return build_lofted_tube(name, rings, mat, cap_start=True, cap_end=True, v_scale=1.6, u_scale=1.0)


def build_sculpted_head(name: str, head_center_z: float, scale_h: float, width_mul: float, mat_skin: bpy.types.Material, mat_eye_white: bpy.types.Material, mat_iris: bpy.types.Material, mat_brow: bpy.types.Material, mat_lip: bpy.types.Material, feminine: bool = False, aged: bool = False, infected: bool = False, prefix: str = "") -> List[bpy.types.Object]:
    """Anatomically proportioned Vietnamese head facing Blender -Y (Unity +Z) with proud, crisp features."""
    objs: List[bpy.types.Object] = []
    segs = 32
    # Realistic human oval (~0.17m wide x 0.21m deep x 0.22m tall) — NO skinny stretched egg!
    profile = [
        (-0.106, 0.028, 0.024, -0.044),  # chin tip
        (-0.094, 0.052, 0.050, -0.036),  # under chin / jaw bottom
        (-0.076, 0.068, 0.066, -0.024),  # lower jaw / mouth line
        (-0.052, 0.078, 0.076, -0.016),  # mid cheek / upper jaw
        (-0.026, 0.084, 0.084, -0.010),  # cheekbones
        (0.000,  0.086, 0.088, -0.006),  # eye line (front surface at y ≈ -0.094)
        (0.026,  0.085, 0.090, -0.004),  # brow ridge
        (0.054,  0.082, 0.089, 0.000),   # forehead
        (0.079,  0.072, 0.080, 0.005),   # upper cranium
        (0.098,  0.050, 0.058, 0.010),   # crown
        (0.109,  0.018, 0.022, 0.012),   # apex
    ]
    if feminine:
        width_mul *= 0.96

    def face_warp(z_norm: float, ang: float, lx: float, ly: float, lz: float):
        front = max(0.0, -math.sin(ang))
        ax_center = abs(math.cos(ang))
        # Natural sculpted jawline: masculine defined for Thiên, delicate V-line for Mỹ, gaunt for infected
        if z_norm < -0.026:
            if feminine:
                jaw_taper = 1.0 - 0.16 * front * (1.0 - ax_center)
            elif infected:
                jaw_taper = 1.0 - 0.10 * front * (1.0 - ax_center)
            else:
                jaw_taper = 1.0 - 0.04 * front * (1.0 - ax_center)
            lx *= jaw_taper
            if not feminine and -0.088 < z_norm < -0.056 and 0.45 < ax_center < 0.90:
                lx *= 1.06
            if -0.102 < z_norm < -0.070 and front > 0.72:
                ly -= (0.006 if feminine else 0.009) * scale_h * (front ** 2)
        # Cheekbone volume (or gaunt sunken cheeks for infected)
        if -0.046 < z_norm < -0.008 and 0.25 < ax_center < 0.78 and front > 0.3:
            if infected and z_norm < -0.026:
                ly += 0.007 * scale_h * front * (1.0 - abs(ax_center - 0.52) / 0.32)
                lx *= 0.96
            else:
                ly -= 0.006 * scale_h * front * (1.0 - abs(ax_center - 0.52) / 0.32)
                lx *= 1.02
        # Gentle recessed eye sockets (NOT swallowing eyeballs!)
        if -0.014 < z_norm < 0.014 and front > 0.58:
            eye_l = math.exp(-((math.cos(ang) - 0.38) ** 2) / 0.026)
            eye_r = math.exp(-((math.cos(ang) + 0.38) ** 2) / 0.026)
            socket_depth = (eye_l + eye_r) * math.exp(-((z_norm - 0.0) ** 2) / 0.00018)
            ly += (0.007 if not infected else 0.013) * scale_h * socket_depth
        # Subtle sculpted brow ridge
        if 0.012 < z_norm < 0.032 and front > 0.55:
            brow = math.exp(-((z_norm - 0.022) ** 2) / 0.00010) * (1.0 - 0.22 * (math.cos(ang) ** 2))
            ly -= (0.006 if not feminine else 0.0035) * scale_h * brow
        # Back cranium fullness
        if math.sin(ang) > 0.0 and z_norm > -0.04:
            occ = math.sin(ang) * math.sin(max(0.0, min(1.0, (z_norm + 0.04) / 0.14)) * math.pi)
            ly += 0.012 * scale_h * occ
        return lx, ly, lz

    rings = []
    for z_off, rx, ry, cy in profile:
        r = ring_ellipse(
            0.0, cy * scale_h, head_center_z + z_off * scale_h,
            rx * width_mul * scale_h, ry * scale_h,
            segs=segs,
            warp_fn=lambda a, lx, ly, lz, zn=z_off: face_warp(zn, a, lx, ly, lz),
        )
        rings.append(r)
    head = build_lofted_tube(name, rings, mat_skin, cap_start=True, cap_end=True, v_scale=1.0, u_scale=1.0)
    apply_subsurf(head, 1)
    objs.append(head)

    # Front face reference surface at eye height is around y = -0.091 * s (with slight socket dip -> -0.087 * s)
    surf_y = -0.092 * scale_h

    # Prominent sculpted nose bridge + tip + alae wings (proud of face surface!)
    nose_pts = [
        (0.0, surf_y - 0.001 * scale_h, head_center_z + 0.014 * scale_h),
        (0.0, surf_y - 0.012 * scale_h, head_center_z - 0.008 * scale_h),
        (0.0, surf_y - 0.019 * scale_h, head_center_z - 0.028 * scale_h),
    ]
    objs.append(build_curved_hair_lock(f"{prefix}NoseBridge", nose_pts, [0.007 * scale_h, 0.009 * scale_h, 0.012 * scale_h], [0.008 * scale_h, 0.010 * scale_h, 0.011 * scale_h], mat_skin))
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        objs.append(build_uv_sphere(f"{prefix}NoseWing_{side}", (sgn * 0.012 * scale_h, surf_y - 0.009 * scale_h, head_center_z - 0.032 * scale_h), (0.008 * scale_h, 0.009 * scale_h, 0.007 * scale_h), mat_skin, segs=12, rings=8))

    # Sculpted outer ears clearly proud of sides
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        objs.append(build_uv_sphere(f"{prefix}Ear_{side}", (sgn * 0.084 * width_mul * scale_h, -0.004 * scale_h, head_center_z - 0.006 * scale_h), (0.014 * scale_h, 0.020 * scale_h, 0.030 * scale_h), mat_skin, segs=12, rings=10))

    # Eyes seated PROUD inside shallow socket so sclera, iris, eyelids & brows read clearly!
    eye_y = -0.084 * scale_h
    eye_z = head_center_z + 0.002 * scale_h
    eye_x = 0.031 * width_mul * scale_h
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        ex = sgn * eye_x
        objs.append(build_uv_sphere(f"{prefix}EyeSclera_{side}", (ex, eye_y, eye_z), (0.0135 * scale_h, 0.0125 * scale_h, 0.0105 * scale_h), mat_eye_white, segs=14, rings=10))
        objs.append(build_uv_sphere(f"{prefix}EyeIris_{side}", (ex, eye_y - 0.0108 * scale_h, eye_z), (0.0068 * scale_h, 0.0040 * scale_h, 0.0066 * scale_h), mat_iris, segs=12, rings=8))
        # Defined upper eyelid crease / lashline
        lid_pts = [
            (ex - 0.015 * scale_h, eye_y - 0.004 * scale_h, eye_z + 0.002 * scale_h),
            (ex, eye_y - 0.0128 * scale_h, eye_z + 0.008 * scale_h),
            (ex + 0.015 * scale_h, eye_y - 0.003 * scale_h, eye_z + 0.002 * scale_h),
        ]
        objs.append(build_curved_hair_lock(f"{prefix}EyelidUp_{side}", lid_pts, [0.0028 * scale_h, 0.0040 * scale_h, 0.0028 * scale_h], [0.0028 * scale_h, 0.0038 * scale_h, 0.0028 * scale_h], mat_brow if not infected else mat_skin))
        # Shaped eyebrow proud of brow ridge
        brow_pts = [
            (ex - sgn * 0.017 * scale_h, surf_y - 0.005 * scale_h, eye_z + 0.022 * scale_h),
            (ex, surf_y - 0.009 * scale_h, eye_z + (0.026 if feminine else 0.024) * scale_h),
            (ex + sgn * 0.019 * scale_h, surf_y - 0.001 * scale_h, eye_z + 0.020 * scale_h),
        ]
        objs.append(build_curved_hair_lock(f"{prefix}Eyebrow_{side}", brow_pts, [0.0048 * scale_h, 0.0052 * scale_h, 0.0030 * scale_h], [0.0032 * scale_h, 0.0036 * scale_h, 0.0024 * scale_h], mat_brow))

    # Distinct upper & lower lips proud of lower face surface (~y = -0.086)
    lip_y = -0.089 * scale_h
    lip_z = head_center_z - 0.056 * scale_h
    lip_w = 0.024 * scale_h if not feminine else 0.021 * scale_h
    up_lip = build_curved_hair_lock(
        f"{prefix}LipUpper",
        [(-lip_w, lip_y + 0.006 * scale_h, lip_z + 0.002 * scale_h), (0.0, lip_y - 0.006 * scale_h, lip_z + 0.005 * scale_h), (lip_w, lip_y + 0.006 * scale_h, lip_z + 0.002 * scale_h)],
        [0.0036 * scale_h, 0.0060 * scale_h, 0.0036 * scale_h],
        [0.0035 * scale_h, 0.0052 * scale_h, 0.0035 * scale_h],
        mat_lip,
    )
    lo_lip = build_curved_hair_lock(
        f"{prefix}LipLower",
        [(-lip_w * 0.9, lip_y + 0.006 * scale_h, lip_z - 0.006 * scale_h), (0.0, lip_y - 0.006 * scale_h, lip_z - 0.008 * scale_h), (lip_w * 0.9, lip_y + 0.006 * scale_h, lip_z - 0.006 * scale_h)],
        [0.0034 * scale_h, 0.0064 * scale_h, 0.0034 * scale_h],
        [0.0032 * scale_h, 0.0050 * scale_h, 0.0032 * scale_h],
        mat_lip,
    )
    objs.extend([up_lip, lo_lip])
    return objs


def build_glasses(head_center_z: float, scale_h: float, mat_frame: bpy.types.Material, mat_lens: bpy.types.Material) -> List[bpy.types.Object]:
    """Sleek modern open-frame dark glasses facing -Y (no milky white lens block!). Exact name 'Glasses • bridge'."""
    objs: List[bpy.types.Object] = []
    gy = -0.106 * scale_h
    gz = head_center_z + 0.002 * scale_h
    ex = 0.032 * scale_h
    objs.append(build_box_beveled("Glasses • bridge", (0.0, gy - 0.002 * scale_h, gz + 0.003 * scale_h), (0.020 * scale_h, 0.0035 * scale_h, 0.0032 * scale_h), mat_frame, bevel=0.0008, segments=1))
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        cx = sgn * ex
        rw, rh = 0.021 * scale_h, 0.014 * scale_h
        objs.append(build_box_beveled(f"Glasses_Top_{side}", (cx, gy, gz + rh), (rw * 2.0, 0.0038 * scale_h, 0.0034 * scale_h), mat_frame, bevel=0.0008, segments=1))
        objs.append(build_box_beveled(f"Glasses_Bot_{side}", (cx, gy, gz - rh * 0.92), (rw * 1.9, 0.0028 * scale_h, 0.0024 * scale_h), mat_frame, bevel=0.0006, segments=1))
        objs.append(build_box_beveled(f"Glasses_Out_{side}", (cx + sgn * rw, gy + 0.003 * scale_h, gz + 0.001 * scale_h), (0.0032 * scale_h, 0.0038 * scale_h, rh * 1.9), mat_frame, bevel=0.0008, segments=1))
        objs.append(build_box_beveled(f"Glasses_In_{side}", (cx - sgn * rw * 0.94, gy, gz + 0.001 * scale_h), (0.0030 * scale_h, 0.0038 * scale_h, rh * 1.85), mat_frame, bevel=0.0008, segments=1))
        arm_pts = [
            (cx + sgn * rw, gy + 0.004 * scale_h, gz + 0.008 * scale_h),
            (sgn * 0.086 * scale_h, -0.042 * scale_h, gz + 0.010 * scale_h),
            (sgn * 0.086 * scale_h, 0.014 * scale_h, gz + 0.002 * scale_h),
        ]
        objs.append(build_curved_hair_lock(f"Glasses_Temple_{side}", arm_pts, [0.0022 * scale_h] * 3, [0.0030 * scale_h] * 3, mat_frame))
    return objs


def build_thien_hair(head_center_z: float, scale_h: float, mat_hair: bpy.types.Material) -> List[bpy.types.Object]:
    """Layered messy dark mid-length hair covering scalp cleanly with zero skin poke-through."""
    objs: List[bpy.types.Object] = []
    objs.append(build_uv_sphere("Thien_HairCap", (0.0, 0.012 * scale_h, head_center_z + 0.042 * scale_h), (0.098 * scale_h, 0.106 * scale_h, 0.090 * scale_h), mat_hair, segs=24, rings=14))
    objs.append(build_uv_sphere("Thien_HairNape", (0.0, 0.058 * scale_h, head_center_z - 0.020 * scale_h), (0.082 * scale_h, 0.058 * scale_h, 0.072 * scale_h), mat_hair, segs=16, rings=12))
    bangs = [
        [(-0.052, -0.048, 0.086), (-0.074, -0.086, 0.052), (-0.068, -0.096, 0.022)],
        [(-0.026, -0.054, 0.096), (-0.036, -0.092, 0.058), (-0.024, -0.104, 0.028)],
        [(0.004, -0.056, 0.098), (-0.002, -0.096, 0.060), (0.012, -0.104, 0.030)],
        [(0.030, -0.052, 0.094), (0.044, -0.090, 0.056), (0.042, -0.100, 0.026)],
        [(0.054, -0.046, 0.084), (0.076, -0.082, 0.048), (0.070, -0.092, 0.020)],
        [(-0.078, -0.016, 0.066), (-0.096, -0.036, 0.018), (-0.092, -0.030, -0.042)],
        [(0.078, -0.016, 0.066), (0.096, -0.036, 0.018), (0.092, -0.030, -0.042)],
        [(-0.050, 0.058, 0.042), (-0.064, 0.092, -0.016), (-0.056, 0.086, -0.076)],
        [(-0.018, 0.070, 0.050), (-0.024, 0.100, -0.010), (-0.018, 0.094, -0.082)],
        [(0.018, 0.070, 0.050), (0.024, 0.100, -0.012), (0.018, 0.092, -0.080)],
        [(0.050, 0.058, 0.042), (0.064, 0.090, -0.016), (0.056, 0.084, -0.074)],
    ]
    for i, pts in enumerate(bangs):
        scaled = [(p[0] * scale_h, p[1] * scale_h, head_center_z + p[2] * scale_h) for p in pts]
        objs.append(build_curved_hair_lock(f"Thien_HairLock_{i}", scaled, [0.026 * scale_h, 0.024 * scale_h, 0.010 * scale_h], [0.014 * scale_h, 0.012 * scale_h, 0.006 * scale_h], mat_hair, side_tilt=0.14 * math.sin(i)))
    return objs


def build_my_hair(head_center_z: float, scale_h: float, mat_hair: bpy.types.Material, mat_tie: bpy.types.Material) -> List[bpy.types.Object]:
    """Full dark hair scalp + messy low ponytail + framing bangs (zero forehead poke-through!)."""
    objs: List[bpy.types.Object] = []
    objs.append(build_uv_sphere("My_HairCap", (0.0, 0.014 * scale_h, head_center_z + 0.042 * scale_h), (0.096 * scale_h, 0.104 * scale_h, 0.088 * scale_h), mat_hair, segs=24, rings=14))
    objs.append(build_uv_sphere("My_HairBack", (0.0, 0.058 * scale_h, head_center_z + 0.006 * scale_h), (0.086 * scale_h, 0.058 * scale_h, 0.068 * scale_h), mat_hair, segs=18, rings=12))
    tie_ring = [ring_ellipse(0.0, 0.100 * scale_h, head_center_z - 0.032 * scale_h, 0.026 * scale_h, 0.026 * scale_h, segs=12, tilt_x=math.radians(65)),
                ring_ellipse(0.0, 0.114 * scale_h, head_center_z - 0.038 * scale_h, 0.024 * scale_h, 0.024 * scale_h, segs=12, tilt_x=math.radians(65))]
    objs.append(build_lofted_tube("My_HairTie", tie_ring, mat_tie, cap_start=True, cap_end=True))
    ponytail = [
        [(0.0, 0.104, -0.036), (0.0, 0.144, -0.088), (-0.008, 0.152, -0.168), (-0.014, 0.142, -0.228)],
        [(-0.018, 0.102, -0.038), (-0.030, 0.136, -0.090), (-0.038, 0.140, -0.160)],
        [(0.018, 0.102, -0.038), (0.032, 0.136, -0.092), (0.040, 0.138, -0.164)],
        [(0.004, 0.106, -0.028), (0.012, 0.154, -0.074), (0.020, 0.162, -0.142)],
    ]
    for i, pts in enumerate(ponytail):
        scaled = [(p[0] * scale_h, p[1] * scale_h, head_center_z + p[2] * scale_h) for p in pts]
        ws = [0.026 * scale_h] + [0.028 * scale_h] * (len(pts) - 2) + [0.010 * scale_h]
        ts = [0.018 * scale_h] + [0.016 * scale_h] * (len(pts) - 2) + [0.008 * scale_h]
        objs.append(build_curved_hair_lock(f"My_Ponytail_{i}", scaled, ws, ts, mat_hair))
    strands = [
        [(-0.014, -0.052, 0.094), (-0.048, -0.086, 0.052), (-0.076, -0.074, -0.002), (-0.076, -0.056, -0.064)],
        [(0.014, -0.052, 0.094), (0.050, -0.086, 0.052), (0.078, -0.074, -0.002), (0.078, -0.056, -0.060)],
        [(-0.032, -0.048, 0.088), (-0.066, -0.078, 0.042), (-0.086, -0.052, -0.028)],
        [(0.032, -0.048, 0.088), (0.066, -0.078, 0.042), (0.086, -0.052, -0.028)],
        [(0.002, -0.058, 0.096), (-0.018, -0.092, 0.058), (-0.030, -0.096, 0.034)],
    ]
    for i, pts in enumerate(strands):
        scaled = [(p[0] * scale_h, p[1] * scale_h, head_center_z + p[2] * scale_h) for p in pts]
        ws = [0.018 * scale_h] * (len(pts) - 1) + [0.007 * scale_h]
        ts = [0.010 * scale_h] * (len(pts) - 1) + [0.005 * scale_h]
        objs.append(build_curved_hair_lock(f"My_Bang_{i}", scaled, ws, ts, mat_hair))
    return objs


def build_hand_with_fingers(prefix: str, wrist_pos: Vector, fwd_dir: Vector, side_sign: float, scale: float, mat_skin: bpy.types.Material, relaxed_curl: float = 0.25) -> List[bpy.types.Object]:
    """Build articulated palm + 4 fingers + opposable thumb aligned along fwd_dir."""
    objs: List[bpy.types.Object] = []
    f = fwd_dir.normalized()
    up_ref = Vector((0.0, 0.0, 1.0)) if abs(f.z) < 0.85 else Vector((0.0, -1.0, 0.0))
    lat = f.cross(up_ref).normalized()
    up = lat.cross(f).normalized()
    if side_sign < 0:
        lat = -lat

    def to_world(lx: float, ly: float, lz: float) -> Tuple[float, float, float]:
        p = wrist_pos + lat * (lx * scale) + f * (ly * scale) + up * (lz * scale)
        return (p.x, p.y, p.z)

    palm_rings = [
        [to_world(math.cos(a) * 0.026, 0.0, math.sin(a) * 0.015) for a in [k * 2 * math.pi / 10 for k in range(10)]],
        [to_world(math.cos(a) * 0.036, 0.045, math.sin(a) * 0.016) for a in [k * 2 * math.pi / 10 for k in range(10)]],
        [to_world(math.cos(a) * 0.039, 0.088, math.sin(a) * 0.013) for a in [k * 2 * math.pi / 10 for k in range(10)]],
    ]
    objs.append(build_lofted_tube(f"{prefix}_Palm", palm_rings, mat_skin, cap_start=True, cap_end=True))

    finger_specs = [
        (-0.027, 0.088, 0.072, 0.0086, "Index"),
        (-0.009, 0.091, 0.079, 0.0088, "Middle"),
        (0.010,  0.088, 0.073, 0.0082, "Ring"),
        (0.027,  0.083, 0.058, 0.0072, "Pinky"),
    ]
    for fx, start_y, flen, rad, fname in finger_specs:
        pts = [
            to_world(fx, start_y, 0.0),
            to_world(fx, start_y + flen * 0.45, -flen * 0.14 * relaxed_curl),
            to_world(fx, start_y + flen * 0.80, -flen * 0.44 * relaxed_curl),
            to_world(fx, start_y + flen * 0.96, -flen * 0.72 * relaxed_curl),
        ]
        objs.append(build_curved_hair_lock(f"{prefix}_{fname}", pts, [rad * scale, rad * 0.94 * scale, rad * 0.84 * scale, rad * 0.65 * scale], [rad * scale, rad * 0.94 * scale, rad * 0.84 * scale, rad * 0.65 * scale], mat_skin))

    thumb_pts = [
        to_world(-0.032, 0.032, -0.006),
        to_world(-0.048, 0.058, -0.012),
        to_world(-0.054, 0.084, -0.018),
    ]
    objs.append(build_curved_hair_lock(f"{prefix}_Thumb", thumb_pts, [0.0115 * scale, 0.010 * scale, 0.008 * scale], [0.0105 * scale, 0.009 * scale, 0.007 * scale], mat_skin))
    return objs


def build_digital_watch(prefix: str, wrist_pos: Vector, scale: float, mat_band: bpy.types.Material, mat_face: bpy.types.Material) -> List[bpy.types.Object]:
    objs: List[bpy.types.Object] = []
    band_r = [
        ring_ellipse(wrist_pos.x, wrist_pos.y, wrist_pos.z + 0.010 * scale, 0.031 * scale, 0.028 * scale, segs=16),
        ring_ellipse(wrist_pos.x, wrist_pos.y, wrist_pos.z - 0.010 * scale, 0.031 * scale, 0.028 * scale, segs=16),
    ]
    objs.append(build_lofted_tube(f"{prefix}_WatchBand", band_r, mat_band, cap_start=True, cap_end=True))
    objs.append(build_box_beveled(f"{prefix}_WatchCase", (wrist_pos.x + 0.026 * scale, wrist_pos.y - 0.010 * scale, wrist_pos.z), (0.016 * scale, 0.036 * scale, 0.034 * scale), mat_band, bevel=0.004 * scale, segments=2))
    objs.append(build_box_beveled(f"{prefix}_WatchDial", (wrist_pos.x + 0.033 * scale, wrist_pos.y - 0.010 * scale, wrist_pos.z), (0.004 * scale, 0.024 * scale, 0.020 * scale), mat_face, bevel=0.001 * scale, segments=1))
    return objs


def build_boot_or_sneaker(name_upper: str, name_sole: str, ankle_x: float, foot_y_heel: float, foot_y_toe: float, scale: float, mat_upper: bpy.types.Material, mat_sole: bpy.types.Material, tall_boot: bool = True) -> List[bpy.types.Object]:
    """Treaded rubber sole + sculpted boot/sneaker upper facing -Y."""
    objs: List[bpy.types.Object] = []
    sole_h = 0.032 * scale
    foot_len = abs(foot_y_toe - foot_y_heel)
    mid_y = (foot_y_heel + foot_y_toe) * 0.5
    s_rings = [
        ring_ellipse(ankle_x, mid_y, 0.0, 0.052 * scale, foot_len * 0.51, segs=18, warp_fn=lambda a, lx, ly, lz: (lx * (0.85 if math.sin(a) > 0 else 1.05), ly, lz)),
        ring_ellipse(ankle_x, mid_y, sole_h, 0.054 * scale, foot_len * 0.52, segs=18, warp_fn=lambda a, lx, ly, lz: (lx * (0.86 if math.sin(a) > 0 else 1.06), ly, lz)),
    ]
    objs.append(build_lofted_tube(name_sole, s_rings, mat_sole, cap_start=True, cap_end=True, v_scale=1.0, u_scale=2.0))
    top_z = (0.145 if tall_boot else 0.098) * scale
    u_rings = [
        ring_ellipse(ankle_x, mid_y, sole_h - 0.004 * scale, 0.052 * scale, foot_len * 0.50, segs=18, warp_fn=lambda a, lx, ly, lz: (lx * (0.86 if math.sin(a) > 0 else 1.02), ly, lz)),
        ring_ellipse(ankle_x, mid_y + 0.015 * scale, sole_h + 0.038 * scale, 0.049 * scale, foot_len * 0.43, segs=18, warp_fn=lambda a, lx, ly, lz: (lx, ly * (1.0 if math.sin(a) > 0 else 0.92), lz)),
        ring_ellipse(ankle_x, foot_y_heel * 0.65, sole_h + 0.068 * scale, 0.046 * scale, 0.066 * scale, segs=18),
        ring_ellipse(ankle_x, foot_y_heel * 0.45, top_z, 0.050 * scale, 0.056 * scale, segs=18),
    ]
    objs.append(build_lofted_tube(name_upper, u_rings, mat_upper, cap_start=True, cap_end=True))
    return objs


def build_strap_ribbon(name: str, pts: Sequence[Tuple[float, float, float]], width: float, thick: float, mat: bpy.types.Material, hug_torso: bool = False) -> bpy.types.Object:
    """Build flat broad strap lying tangent against torso front, shoulders, and outer ribs (zero floating!)."""
    rings = []
    segs = 8
    n = len(pts)
    for i, p in enumerate(pts):
        pos = Vector(p)
        t = (Vector(pts[min(n - 1, i + 1)]) - Vector(pts[max(0, i - 1)])).normalized()
        if hug_torso and abs(t.z) > 0.35 and (pos.x * pos.x + pos.y * pos.y) > 1e-4:
            # Radial outward normal in XY keeps strap flat against chest AND wrapped smoothly around outer ribs
            normal = Vector((pos.x, pos.y, 0.0)).normalized()
            right = t.cross(normal).normalized()
        else:
            right = Vector((1.0, 0.0, 0.0))
            normal = t.cross(right).normalized()
            if normal.length < 1e-4:
                normal = Vector((0.0, -1.0, 0.0))
        ring = []
        for j in range(segs):
            a = (j / segs) * 2.0 * math.pi
            v = pos + right * (math.cos(a) * width) + normal * (math.sin(a) * thick)
            ring.append((v.x, v.y, v.z))
        rings.append(ring)
    return build_lofted_tube(name, rings, mat, cap_start=True, cap_end=True, v_scale=2.0, u_scale=1.0)


def build_backpack(prefix: str, back_y: float, top_z: float, bot_z: float, width: float, depth: float, shoulder_x: float, shoulder_z: float, chest_y: float, torso_w: float, chest_d: float, s: float, mat_pack: bpy.types.Material, mat_metal: bpy.types.Material, mat_flash: Optional[bpy.types.Material] = None, crossbody: bool = False) -> List[bpy.types.Object]:
    objs: List[bpy.types.Object] = []
    h = top_z - bot_z
    rings = [
        ring_ellipse(0.0, back_y + depth * 0.48, bot_z, width * 0.48, depth * 0.48, segs=16, warp_fn=lambda a, lx, ly, lz: (lx, ly * (0.45 if math.sin(a) < 0 else 1.05), lz)),
        ring_ellipse(0.0, back_y + depth * 0.52, bot_z + h * 0.25, width * 0.52, depth * 0.54, segs=16, warp_fn=lambda a, lx, ly, lz: (lx, ly * (0.45 if math.sin(a) < 0 else 1.06), lz)),
        ring_ellipse(0.0, back_y + depth * 0.52, bot_z + h * 0.72, width * 0.50, depth * 0.52, segs=16, warp_fn=lambda a, lx, ly, lz: (lx, ly * (0.45 if math.sin(a) < 0 else 1.05), lz)),
        ring_ellipse(0.0, back_y + depth * 0.42, top_z, width * 0.40, depth * 0.40, segs=16, warp_fn=lambda a, lx, ly, lz: (lx, ly * (0.45 if math.sin(a) < 0 else 1.0), lz)),
    ]
    objs.append(build_lofted_tube(f"{prefix}_PackBody", rings, mat_pack, cap_start=True, cap_end=True, v_scale=1.5))
    objs.append(build_box_beveled(f"{prefix}_PackPouch", (0.0, back_y + depth * 0.96, bot_z + h * 0.32), (width * 0.68, depth * 0.34, h * 0.44), mat_pack, bevel=0.018, segments=2))
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        objs.append(build_box_beveled(f"{prefix}_SidePouch_{side}", (sgn * width * 0.50, back_y + depth * 0.55, bot_z + h * 0.26), (0.042, depth * 0.56, h * 0.36), mat_pack, bevel=0.012, segments=2))
        sx = sgn * shoulder_x * 0.56
        # Route continuously: upper pack -> clavicle (1.47s) -> chest hug (-1.16*chest_d) -> outer ribs (1.13*torso_w, 1.00s) -> lower pack side
        strap_pts = [
            (sgn * width * 0.36, back_y + 0.025, top_z - 0.02),
            (sx, back_y * 0.62, 1.445 * s),
            (sx, -0.005 * s, 1.472 * s),
            (sx, -chest_d * 0.92, 1.385 * s),
            (sx * 1.02, -chest_d * 1.15, 1.24 * s),
            (sgn * torso_w * 0.78, -chest_d * 0.92, 1.10 * s),
            (sgn * torso_w * 1.13, -0.01 * s, 1.00 * s),
            (sgn * width * 0.46, back_y + 0.02, bot_z + 0.045),
        ]
        objs.append(build_strap_ribbon(f"{prefix}_Strap_{side}", strap_pts, width=0.018 * s, thick=0.005 * s, mat=mat_pack, hug_torso=True))
        objs.append(build_box_beveled(f"{prefix}_DRing_{side}", (sx * 1.02, -chest_d * 1.19, 1.28 * s), (0.026 * s, 0.006 * s, 0.016 * s), mat_metal, bevel=0.002 * s, segments=1))
        objs.append(build_box_beveled(f"{prefix}_Buckle_{side}", (sgn * torso_w * 0.94, -chest_d * 0.66, 1.06 * s), (0.024 * s, 0.008 * s, 0.018 * s), mat_metal, bevel=0.002 * s, rot_deg=(0, 0, sgn * -35), segments=1))

    if mat_flash is not None:
        fx, fy, fz = -shoulder_x * 0.56, -chest_d * 1.20, 1.21 * s
        objs.append(build_box_beveled(f"{prefix}_Carabiner", (fx, fy + 0.004 * s, fz + 0.044 * s), (0.015 * s, 0.006 * s, 0.028 * s), mat_metal, bevel=0.002 * s, segments=1))
        f_rings = [
            ring_ellipse(fx, fy, fz - 0.030 * s, 0.009 * s, 0.009 * s, segs=12),
            ring_ellipse(fx, fy, fz + 0.016 * s, 0.009 * s, 0.009 * s, segs=12),
            ring_ellipse(fx, fy, fz + 0.028 * s, 0.013 * s, 0.013 * s, segs=12),
        ]
        objs.append(build_lofted_tube(f"{prefix}_MiniFlashlight", f_rings, mat_flash, cap_start=True, cap_end=True))

    if crossbody:
        cb_pts = [
            (shoulder_x * 0.54, 0.01 * s, 1.46 * s),
            (0.03 * s, -chest_d * 1.13, 1.24 * s),
            (-torso_w * 0.64, -chest_d * 0.98, 1.02 * s),
            (-torso_w * 1.12, 0.0, 0.96 * s),
            (-width * 0.46, back_y + 0.03, bot_z + 0.01),
        ]
        objs.append(build_strap_ribbon(f"{prefix}_Crossbody", cb_pts, width=0.014 * s, thick=0.004 * s, mat=mat_pack, hug_torso=True))
    return objs


def create_humanoid_armature(name: str, height: float, shoulder_w: float, hip_w: float) -> Tuple[bpy.types.Object, Dict[str, Tuple[Vector, Vector]]]:
    """Fresh humanoid armature matching exact Unity VCLPlayer / VCLMotion bone contract."""
    arm_data = bpy.data.armatures.new(name)
    arm_obj = bpy.data.objects.new(name, arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    s = height / 1.77
    hips_z = 0.94 * s
    spine_z = 1.09 * s
    chest_z = 1.30 * s
    neck_z = 1.47 * s
    head_z = 1.56 * s
    head_top_z = height
    knee_z = 0.50 * s
    ankle_z = 0.09 * s
    sh_z = 1.42 * s
    elb_x = shoulder_w + 0.14 * s
    elb_z = 1.18 * s
    wrist_x = shoulder_w + 0.22 * s
    wrist_z = 0.95 * s

    specs = {
        "Hips": (Vector((0, 0, hips_z)), Vector((0, 0, spine_z)), None),
        "Spine": (Vector((0, 0, spine_z)), Vector((0, 0, chest_z)), "Hips"),
        "Chest": (Vector((0, 0, chest_z)), Vector((0, 0, neck_z)), "Spine"),
        "Neck": (Vector((0, 0, neck_z)), Vector((0, 0, head_z)), "Chest"),
        "Head": (Vector((0, 0, head_z)), Vector((0, 0, head_top_z)), "Neck"),
        "Thigh.L": (Vector((hip_w, 0, hips_z - 0.02 * s)), Vector((hip_w * 0.98, -0.01 * s, knee_z)), "Hips"),
        "Shin.L": (Vector((hip_w * 0.98, -0.01 * s, knee_z)), Vector((hip_w * 0.98, 0.01 * s, ankle_z)), "Thigh.L"),
        "Foot.L": (Vector((hip_w * 0.98, 0.01 * s, ankle_z)), Vector((hip_w * 0.98, -0.15 * s, 0.02 * s)), "Shin.L"),
        "Thigh.R": (Vector((-hip_w, 0, hips_z - 0.02 * s)), Vector((-hip_w * 0.98, -0.01 * s, knee_z)), "Hips"),
        "Shin.R": (Vector((-hip_w * 0.98, -0.01 * s, knee_z)), Vector((-hip_w * 0.98, 0.01 * s, ankle_z)), "Thigh.R"),
        "Foot.R": (Vector((-hip_w * 0.98, 0.01 * s, ankle_z)), Vector((-hip_w * 0.98, -0.15 * s, 0.02 * s)), "Shin.R"),
        "UpperArm.L": (Vector((shoulder_w, 0, sh_z)), Vector((elb_x, 0.02 * s, elb_z)), "Chest"),
        "Forearm.L": (Vector((elb_x, 0.02 * s, elb_z)), Vector((wrist_x, -0.04 * s, wrist_z)), "UpperArm.L"),
        "Hand.L": (Vector((wrist_x, -0.04 * s, wrist_z)), Vector((wrist_x + 0.02 * s, -0.07 * s, wrist_z - 0.11 * s)), "Forearm.L"),
        "UpperArm.R": (Vector((-shoulder_w, 0, sh_z)), Vector((-elb_x, 0.02 * s, elb_z)), "Chest"),
        "Forearm.R": (Vector((-elb_x, 0.02 * s, elb_z)), Vector((-wrist_x, -0.04 * s, wrist_z)), "UpperArm.R"),
        "Hand.R": (Vector((-wrist_x, -0.04 * s, wrist_z)), Vector((-wrist_x - 0.02 * s, -0.07 * s, wrist_z - 0.11 * s)), "Forearm.R"),
    }

    created = {}
    bone_segs: Dict[str, Tuple[Vector, Vector]] = {}
    for bname, (head, tail, parent) in specs.items():
        eb = arm_data.edit_bones.new(bname)
        eb.head = head
        eb.tail = tail
        if parent is not None:
            eb.parent = created[parent]
        created[bname] = eb
        bone_segs[bname] = (head.copy(), tail.copy())

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj, bone_segs


def _dist_to_segment(p: Vector, a: Vector, b: Vector) -> float:
    ab = b - a
    denom = ab.length_squared
    if denom < 1e-8:
        return (p - a).length
    t = max(0.0, min(1.0, (p - a).dot(ab) / denom))
    proj = a + ab * t
    return (p - proj).length


def bind_analytical_weights(arm_obj: bpy.types.Object, mesh_objs: Sequence[bpy.types.Object], bone_segs: Dict[str, Tuple[Vector, Vector]], rigid_map: Optional[Dict[str, str]] = None) -> None:
    """Fast, deterministic smooth skinning with max 4 normalized influences per vertex."""
    rigid_map = rigid_map or {}
    bnames = list(bone_segs.keys())
    for obj in mesh_objs:
        obj.parent = arm_obj
        mod = obj.modifiers.new(name="Armature", type="ARMATURE")
        mod.object = arm_obj
        for bname in bnames:
            obj.vertex_groups.new(name=bname)

        forced = None
        for key, btarget in rigid_map.items():
            if key in obj.name:
                forced = btarget
                break

        if forced is not None:
            vg = obj.vertex_groups[forced]
            indices = [v.index for v in obj.data.vertices]
            if indices:
                vg.add(indices, 1.0, "REPLACE")
            continue

        # Smooth segment distance weights (sigma tuned for crisp joint bending)
        for v in obj.data.vertices:
            co = obj.matrix_world @ v.co
            # Restrict arm/leg cross-bleeding by X sign where appropriate
            scores: List[Tuple[float, str]] = []
            for bname, (a, b) in bone_segs.items():
                d = _dist_to_segment(co, a, b)
                if bname.endswith(".L") and co.x < -0.04:
                    d += 0.35
                elif bname.endswith(".R") and co.x > 0.04:
                    d += 0.35
                # Keep leg bones off torso/arms above hips
                if bname.startswith("Thigh") and co.z > (a.z + 0.14):
                    d += 0.35
                if (bname.startswith("UpperArm") or bname.startswith("Forearm") or bname.startswith("Hand")) and abs(co.x) < 0.08:
                    d += 0.35
                if bname == "Head" and co.z < (a.z - 0.06):
                    d += 0.40
                scores.append((d, bname))
            scores.sort(key=lambda t: t[0])
            top = scores[:3]
            weights = [1.0 / ((d + 0.038) ** 3.2) for d, _ in top]
            total = sum(weights)
            for (d, bname), w in zip(top, weights):
                nw = w / total
                if nw > 0.01:
                    obj.vertex_groups[bname].add([v.index], nw, "REPLACE")


def add_keyed_action(arm_obj: bpy.types.Object, action_name: str, frames_poses: List[Tuple[int, Dict[str, Tuple[float, float, float]], Tuple[float, float, float]]]) -> None:
    """Create a smooth cyclic or pose action keyed cleanly for glTF 2.0 export."""
    act = bpy.data.actions.new(name=action_name)
    act.use_fake_user = True
    arm_obj.animation_data_create()
    arm_obj.animation_data.action = act

    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)

    for frame, rots_deg, hips_loc in frames_poses:
        for bname, pb in arm_obj.pose.bones.items():
            r = rots_deg.get(bname, (0.0, 0.0, 0.0))
            pb.rotation_euler = tuple(math.radians(a) for a in r)
            pb.keyframe_insert(data_path="rotation_euler", frame=frame)
            if bname == "Hips":
                pb.location = hips_loc
                pb.keyframe_insert(data_path="location", frame=frame)

    for fc in act.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = "BEZIER"

    # Push to NLA track so glTF exporter reliably embeds ALL clips
    track = arm_obj.animation_data.nla_tracks.new()
    track.name = action_name
    strip = track.strips.new(action_name, frames_poses[0][0], act)
    strip.name = action_name
    arm_obj.animation_data.action = None


def add_humanoid_clips(arm_obj: bpy.types.Object, infected: bool = False) -> None:
    if not infected:
        # Idle (60 frames subtle breathing)
        add_keyed_action(arm_obj, "Idle", [
            (0, {"Chest": (1.5, 0, 0), "UpperArm.L": (4, 0, 4), "UpperArm.R": (4, 0, -4), "Forearm.L": (-10, 0, 0), "Forearm.R": (-10, 0, 0)}, (0, 0, 0.0)),
            (30, {"Chest": (-1.0, 0, 0), "Head": (1.5, 2, 0), "UpperArm.L": (2, 0, 6), "UpperArm.R": (2, 0, -6), "Forearm.L": (-14, 0, 0), "Forearm.R": (-14, 0, 0)}, (0, 0, 0.012)),
            (60, {"Chest": (1.5, 0, 0), "UpperArm.L": (4, 0, 4), "UpperArm.R": (4, 0, -4), "Forearm.L": (-10, 0, 0), "Forearm.R": (-10, 0, 0)}, (0, 0, 0.0)),
        ])
        # Walk (32 frames)
        add_keyed_action(arm_obj, "Walk", [
            (0, {"Thigh.L": (24, 0, 0), "Shin.L": (-10, 0, 0), "Thigh.R": (-22, 0, 0), "Shin.R": (-20, 0, 0), "UpperArm.L": (-20, 0, 4), "UpperArm.R": (22, 0, -4), "Forearm.L": (-18, 0, 0), "Forearm.R": (-12, 0, 0), "Chest": (3, -4, 0)}, (0, 0, -0.02)),
            (8, {"Thigh.L": (4, 0, 0), "Shin.L": (-6, 0, 0), "Thigh.R": (8, 0, 0), "Shin.R": (-38, 0, 0), "UpperArm.L": (0, 0, 4), "UpperArm.R": (0, 0, -4), "Forearm.L": (-16, 0, 0), "Forearm.R": (-16, 0, 0), "Chest": (3, 0, 0)}, (0, 0, 0.025)),
            (16, {"Thigh.L": (-22, 0, 0), "Shin.L": (-20, 0, 0), "Thigh.R": (24, 0, 0), "Shin.R": (-10, 0, 0), "UpperArm.L": (22, 0, 4), "UpperArm.R": (-20, 0, -4), "Forearm.L": (-12, 0, 0), "Forearm.R": (-18, 0, 0), "Chest": (3, 4, 0)}, (0, 0, -0.02)),
            (24, {"Thigh.L": (8, 0, 0), "Shin.L": (-38, 0, 0), "Thigh.R": (4, 0, 0), "Shin.R": (-6, 0, 0), "UpperArm.L": (0, 0, 4), "UpperArm.R": (0, 0, -4), "Forearm.L": (-16, 0, 0), "Forearm.R": (-16, 0, 0), "Chest": (3, 0, 0)}, (0, 0, 0.025)),
            (32, {"Thigh.L": (24, 0, 0), "Shin.L": (-10, 0, 0), "Thigh.R": (-22, 0, 0), "Shin.R": (-20, 0, 0), "UpperArm.L": (-20, 0, 4), "UpperArm.R": (22, 0, -4), "Forearm.L": (-18, 0, 0), "Forearm.R": (-12, 0, 0), "Chest": (3, -4, 0)}, (0, 0, -0.02)),
        ])
        # Run (20 frames)
        add_keyed_action(arm_obj, "Run", [
            (0, {"Thigh.L": (42, 0, 0), "Shin.L": (-25, 0, 0), "Thigh.R": (-38, 0, 0), "Shin.R": (-42, 0, 0), "UpperArm.L": (-42, 0, 6), "UpperArm.R": (44, 0, -6), "Forearm.L": (-65, 0, 0), "Forearm.R": (-55, 0, 0), "Chest": (14, -7, 0)}, (0, 0, -0.04)),
            (5, {"Thigh.L": (10, 0, 0), "Shin.L": (-20, 0, 0), "Thigh.R": (16, 0, 0), "Shin.R": (-68, 0, 0), "UpperArm.L": (0, 0, 6), "UpperArm.R": (0, 0, -6), "Forearm.L": (-65, 0, 0), "Forearm.R": (-65, 0, 0), "Chest": (14, 0, 0)}, (0, 0, 0.055)),
            (10, {"Thigh.L": (-38, 0, 0), "Shin.L": (-42, 0, 0), "Thigh.R": (42, 0, 0), "Shin.R": (-25, 0, 0), "UpperArm.L": (44, 0, 6), "UpperArm.R": (-42, 0, -6), "Forearm.L": (-55, 0, 0), "Forearm.R": (-65, 0, 0), "Chest": (14, 7, 0)}, (0, 0, -0.04)),
            (15, {"Thigh.L": (16, 0, 0), "Shin.L": (-68, 0, 0), "Thigh.R": (10, 0, 0), "Shin.R": (-20, 0, 0), "UpperArm.L": (0, 0, 6), "UpperArm.R": (0, 0, -6), "Forearm.L": (-65, 0, 0), "Forearm.R": (-65, 0, 0), "Chest": (14, 0, 0)}, (0, 0, 0.055)),
            (20, {"Thigh.L": (42, 0, 0), "Shin.L": (-25, 0, 0), "Thigh.R": (-38, 0, 0), "Shin.R": (-42, 0, 0), "UpperArm.L": (-42, 0, 6), "UpperArm.R": (44, 0, -6), "Forearm.L": (-65, 0, 0), "Forearm.R": (-55, 0, 0), "Chest": (14, -7, 0)}, (0, 0, -0.04)),
        ])
        # Jump (24 frames)
        add_keyed_action(arm_obj, "Jump", [
            (0, {"Thigh.L": (26, 0, 0), "Shin.L": (-38, 0, 0), "Thigh.R": (26, 0, 0), "Shin.R": (-38, 0, 0), "Chest": (14, 0, 0), "UpperArm.L": (-24, 0, 8), "UpperArm.R": (-24, 0, -8)}, (0, 0, -0.10)),
            (10, {"Thigh.L": (22, 0, 0), "Shin.L": (-34, 0, 0), "Thigh.R": (-16, 0, 0), "Shin.R": (-46, 0, 0), "Chest": (-6, 0, 0), "UpperArm.L": (46, 0, 14), "UpperArm.R": (46, 0, -14)}, (0, 0, 0.16)),
            (24, {"Thigh.L": (10, 0, 0), "Shin.L": (-14, 0, 0), "Thigh.R": (10, 0, 0), "Shin.R": (-14, 0, 0), "Chest": (6, 0, 0), "UpperArm.L": (8, 0, 6), "UpperArm.R": (8, 0, -6)}, (0, 0, 0.0)),
        ])
        # Crouch (40 frames)
        add_keyed_action(arm_obj, "Crouch", [
            (0, {"Spine": (18, 0, 0), "Chest": (12, 0, 0), "Head": (-20, 0, 0), "Thigh.L": (46, 0, 6), "Shin.L": (-64, 0, 0), "Thigh.R": (44, 0, -6), "Shin.R": (-60, 0, 0), "UpperArm.L": (22, 0, 8), "UpperArm.R": (22, 0, -8), "Forearm.L": (-32, 0, 0), "Forearm.R": (-32, 0, 0)}, (0, 0, -0.26)),
            (20, {"Spine": (20, 0, 0), "Chest": (10, 0, 0), "Head": (-22, 0, 0), "Thigh.L": (48, 0, 6), "Shin.L": (-66, 0, 0), "Thigh.R": (46, 0, -6), "Shin.R": (-62, 0, 0), "UpperArm.L": (24, 0, 8), "UpperArm.R": (24, 0, -8), "Forearm.L": (-35, 0, 0), "Forearm.R": (-35, 0, 0)}, (0, 0, -0.27)),
            (40, {"Spine": (18, 0, 0), "Chest": (12, 0, 0), "Head": (-20, 0, 0), "Thigh.L": (46, 0, 6), "Shin.L": (-64, 0, 0), "Thigh.R": (44, 0, -6), "Shin.R": (-60, 0, 0), "UpperArm.L": (22, 0, 8), "UpperArm.R": (22, 0, -8), "Forearm.L": (-32, 0, 0), "Forearm.R": (-32, 0, 0)}, (0, 0, -0.26)),
        ])
        # Melee (18 frames)
        add_keyed_action(arm_obj, "Melee", [
            (0, {"Chest": (0, -18, 0), "UpperArm.R": (54, -22, -26), "Forearm.R": (-42, 0, 0)}, (0, 0, 0.0)),
            (6, {"Chest": (8, 28, 0), "UpperArm.R": (72, 26, 20), "Forearm.R": (-16, 0, 0), "UpperArm.L": (-24, 0, 14)}, (0, 0, -0.02)),
            (18, {"Chest": (0, 0, 0), "UpperArm.R": (4, 0, -4), "Forearm.R": (-10, 0, 0)}, (0, 0, 0.0)),
        ])
    else:
        # Infected 6 clips: Idle, Shamble, Chase, Attack, Stagger, Down
        add_keyed_action(arm_obj, "Idle", [
            (0, {"Spine": (12, 0, 4), "Chest": (10, -4, 3), "Head": (-8, 12, -10), "UpperArm.L": (18, 0, 10), "UpperArm.R": (26, 0, -12), "Forearm.L": (-28, 0, 0), "Forearm.R": (-36, 0, 0)}, (0, 0, -0.04)),
            (28, {"Spine": (14, 2, -4), "Chest": (12, 6, -3), "Head": (-6, -10, 8), "UpperArm.L": (24, 0, 12), "UpperArm.R": (16, 0, -10), "Forearm.L": (-34, 0, 0), "Forearm.R": (-24, 0, 0)}, (0, 0, -0.05)),
            (56, {"Spine": (12, 0, 4), "Chest": (10, -4, 3), "Head": (-8, 12, -10), "UpperArm.L": (18, 0, 10), "UpperArm.R": (26, 0, -12), "Forearm.L": (-28, 0, 0), "Forearm.R": (-36, 0, 0)}, (0, 0, -0.04)),
        ])
        add_keyed_action(arm_obj, "Shamble", [
            (0, {"Spine": (16, -6, 6), "Chest": (14, -4, 4), "Head": (-10, 8, -12), "Thigh.L": (22, 0, 0), "Shin.L": (-16, 0, 0), "Thigh.R": (-18, 0, 0), "Shin.R": (-28, 0, 0), "UpperArm.L": (42, 0, 10), "UpperArm.R": (28, 0, -14), "Forearm.L": (-32, 0, 0), "Forearm.R": (-22, 0, 0)}, (0, 0, -0.05)),
            (18, {"Spine": (18, 6, -6), "Chest": (12, 6, -4), "Head": (-8, -10, 10), "Thigh.L": (-18, 0, 0), "Shin.L": (-26, 0, 0), "Thigh.R": (24, 0, 0), "Shin.R": (-14, 0, 0), "UpperArm.L": (26, 0, 12), "UpperArm.R": (46, 0, -10), "Forearm.L": (-24, 0, 0), "Forearm.R": (-38, 0, 0)}, (0, 0, -0.03)),
            (36, {"Spine": (16, -6, 6), "Chest": (14, -4, 4), "Head": (-10, 8, -12), "Thigh.L": (22, 0, 0), "Shin.L": (-16, 0, 0), "Thigh.R": (-18, 0, 0), "Shin.R": (-28, 0, 0), "UpperArm.L": (42, 0, 10), "UpperArm.R": (28, 0, -14), "Forearm.L": (-32, 0, 0), "Forearm.R": (-22, 0, 0)}, (0, 0, -0.05)),
        ])
        add_keyed_action(arm_obj, "Chase", [
            (0, {"Spine": (24, -8, 0), "Chest": (18, -8, 0), "Head": (-22, 0, 6), "Thigh.L": (40, 0, 0), "Shin.L": (-22, 0, 0), "Thigh.R": (-34, 0, 0), "Shin.R": (-36, 0, 0), "UpperArm.L": (68, 0, 12), "UpperArm.R": (58, 0, -12), "Forearm.L": (-28, 0, 0), "Forearm.R": (-22, 0, 0)}, (0, 0, -0.06)),
            (9, {"Spine": (24, 8, 0), "Chest": (18, 8, 0), "Head": (-22, 0, -6), "Thigh.L": (-34, 0, 0), "Shin.L": (-36, 0, 0), "Thigh.R": (40, 0, 0), "Shin.R": (-22, 0, 0), "UpperArm.L": (56, 0, 12), "UpperArm.R": (72, 0, -12), "Forearm.L": (-20, 0, 0), "Forearm.R": (-32, 0, 0)}, (0, 0, 0.02)),
            (18, {"Spine": (24, -8, 0), "Chest": (18, -8, 0), "Head": (-22, 0, 6), "Thigh.L": (40, 0, 0), "Shin.L": (-22, 0, 0), "Thigh.R": (-34, 0, 0), "Shin.R": (-36, 0, 0), "UpperArm.L": (68, 0, 12), "UpperArm.R": (58, 0, -12), "Forearm.L": (-28, 0, 0), "Forearm.R": (-22, 0, 0)}, (0, 0, -0.06)),
        ])
        add_keyed_action(arm_obj, "Attack", [
            (0, {"Chest": (-12, -22, 0), "UpperArm.R": (108, -16, -24), "UpperArm.L": (92, 16, 22)}, (0, 0, -0.02)),
            (8, {"Chest": (28, 22, 0), "UpperArm.R": (56, 12, 18), "UpperArm.L": (52, -12, -18), "Forearm.R": (-24, 0, 0)}, (0, 0, -0.08)),
            (20, {"Chest": (10, 0, 0), "UpperArm.R": (26, 0, -10), "UpperArm.L": (26, 0, 10)}, (0, 0, -0.04)),
        ])
        add_keyed_action(arm_obj, "Stagger", [
            (0, {"Spine": (-18, -12, 8), "Chest": (-16, -12, 6), "Head": (-20, 16, 10), "UpperArm.L": (24, 0, 36), "UpperArm.R": (18, 0, -40)}, (0, 0.08, -0.06)),
            (18, {"Spine": (10, 0, 0), "Chest": (8, 0, 0), "Head": (-4, 0, 0), "UpperArm.L": (18, 0, 10), "UpperArm.R": (18, 0, -10)}, (0, 0, -0.04)),
        ])
        add_keyed_action(arm_obj, "Down", [
            (0, {"Hips": (-42, 0, 0), "Chest": (10, 0, 0)}, (0, 0.12, -0.34)),
            (14, {"Hips": (-86, 0, 0), "Thigh.L": (16, 0, 8), "Thigh.R": (8, 0, -10), "UpperArm.L": (12, 0, 48), "UpperArm.R": (18, 0, -42)}, (0, 0.25, -0.82)),
            (30, {"Hips": (-86, 0, 0), "Thigh.L": (16, 0, 8), "Thigh.R": (8, 0, -10), "UpperArm.L": (12, 0, 48), "UpperArm.R": (18, 0, -42)}, (0, 0.25, -0.82)),
        ])


def build_full_character(config: dict) -> None:
    """Build one complete sculpted character from scratch, save .blend, export .glb."""
    clear_scene()
    key = config["key"]
    H = config["height"]
    s = H / 1.77
    fem = config.get("feminine", False)
    aged = config.get("aged", False)
    infected = config.get("infected", False)
    is_thien = key == "thien"
    is_my = key == "my"
    is_basau = key == "basau"

    # Materials
    mat_skin = create_pbr_material(f"{key}_Skin", config["skin_tex"], uv_scale=1.5, sheen=0.05)
    mat_eye_white = create_pbr_material(f"{key}_EyeWhite", fallback_rgba=(0.86, 0.84, 0.80, 1.0) if not infected else (0.76, 0.72, 0.62, 1.0), roughness=0.14, coat=0.6)
    mat_iris = create_pbr_material(f"{key}_Iris", fallback_rgba=(0.14, 0.10, 0.08, 1.0) if not infected else (0.58, 0.56, 0.44, 1.0), roughness=0.10, coat=0.8)
    mat_brow = create_pbr_material(f"{key}_Brow", fallback_rgba=(0.10, 0.09, 0.08, 1.0) if not aged else (0.45, 0.44, 0.42, 1.0), roughness=0.68)
    mat_lip = create_pbr_material(f"{key}_Lip", fallback_rgba=(0.56, 0.34, 0.30, 1.0) if not infected else (0.34, 0.28, 0.28, 1.0), roughness=0.45)
    mat_hair = create_pbr_material(f"{key}_Hair", config["hair_tex"], uv_scale=1.4)
    mat_inner = create_pbr_material(f"{key}_Tee", config["tee_tex"], uv_scale=2.0, sheen=0.18)
    mat_outer = create_pbr_material(f"{key}_Outer", config["outer_tex"], uv_scale=1.8, sheen=0.14) if config.get("outer_tex") else mat_inner
    mat_pants = create_pbr_material(f"{key}_Pants", config["pants_tex"], uv_scale=2.0, sheen=0.10)
    mat_boot = create_pbr_material(f"{key}_Boot", config["boot_tex"], uv_scale=1.6)
    mat_sole = create_pbr_material(f"{key}_Sole", "rubber_sole", uv_scale=2.0)
    mat_pack = create_pbr_material(f"{key}_Pack", config["pack_tex"], uv_scale=1.6, sheen=0.10) if config.get("pack_tex") else None
    mat_metal = create_pbr_material(f"{key}_Metal", "metal_steel_brushed", uv_scale=1.5)
    mat_dark_metal = create_pbr_material(f"{key}_DarkMetal", "metal_dark_gunmetal", uv_scale=1.5)

    # Body proportion scalars
    shoulder_w = (0.175 if fem else (0.208 if config.get("broad") else 0.192)) * s
    hip_w = (0.100 if fem else 0.094) * s
    torso_w = (0.156 if fem else (0.196 if config.get("broad") else 0.178)) * s
    chest_d = (0.114 if fem else (0.128 if config.get("broad") else 0.116)) * s
    waist_w = (0.118 if fem else (0.162 if config.get("broad") else 0.144)) * s
    head_cz = H - 0.122 * s
    prefix = f"{key.capitalize()}_"

    meshes: List[bpy.types.Object] = []
    rigid_map: Dict[str, str] = {}

    # 1. Head & Face (Thiên MUST use exact SM_Face + Glasses • bridge!)
    face_name = "SM_Face" if is_thien else f"{prefix}Face"
    head_objs = build_sculpted_head(face_name, head_cz, s * (1.03 if fem else 1.0), 1.05 if config.get("broad") else 1.0, mat_skin, mat_eye_white, mat_iris, mat_brow, mat_lip, feminine=fem, aged=aged, infected=infected, prefix=prefix)
    meshes.extend(head_objs)
    for o in head_objs:
        rigid_map[o.name] = "Head"

    # Hair
    if is_thien:
        h_objs = build_thien_hair(head_cz, s, mat_hair)
    elif is_my:
        mat_tie = create_pbr_material("My_HairTieMat", fallback_rgba=(0.14, 0.14, 0.15, 1.0), roughness=0.80)
        h_objs = build_my_hair(head_cz, s, mat_hair, mat_tie)
    elif is_basau:
        h_objs = [
            build_uv_sphere("BaSau_HairCap", (0.0, 0.014 * s, head_cz + 0.038 * s), (0.095 * s, 0.104 * s, 0.086 * s), mat_hair, segs=22, rings=14),
            build_uv_sphere("BaSau_HairBun", (0.0, 0.108 * s, head_cz + 0.008 * s), (0.052 * s, 0.042 * s, 0.050 * s), mat_hair, segs=16, rings=12),
            build_curved_hair_lock("BaSau_SideL", [(0.048 * s, -0.046 * s, head_cz + 0.082 * s), (0.082 * s, -0.036 * s, head_cz + 0.026 * s), (0.072 * s, 0.028 * s, head_cz - 0.010 * s)], [0.026 * s, 0.024 * s, 0.016 * s], [0.014 * s, 0.012 * s, 0.008 * s], mat_hair),
            build_curved_hair_lock("BaSau_SideR", [(-0.048 * s, -0.046 * s, head_cz + 0.082 * s), (-0.082 * s, -0.036 * s, head_cz + 0.026 * s), (-0.072 * s, 0.028 * s, head_cz - 0.010 * s)], [0.026 * s, 0.024 * s, 0.016 * s], [0.014 * s, 0.012 * s, 0.008 * s], mat_hair),
        ]
    else:
        h_objs = [build_uv_sphere(f"{prefix}HairCap", (0.0, 0.012 * s, head_cz + 0.040 * s), (0.094 * s, 0.104 * s, 0.086 * s), mat_hair, segs=20, rings=12)]
        for i in range(5):
            sx = (-0.048 + i * 0.024) * s
            pts = [(sx, -0.048 * s, head_cz + 0.088 * s), (sx * 1.15, -0.086 * s, head_cz + 0.046 * s), (sx * 1.05, -0.094 * s, head_cz + 0.018 * s)]
            h_objs.append(build_curved_hair_lock(f"{prefix}HairStrand_{i}", pts, [0.020 * s, 0.015 * s, 0.008 * s], [0.010 * s, 0.007 * s, 0.004 * s], mat_hair))
    meshes.extend(h_objs)
    for o in h_objs:
        rigid_map[o.name] = "Head"

    # Thiên sleek glasses (required by VCLControllerChecks.cs!)
    if is_thien:
        mat_frame = create_pbr_material("Thien_GlassesFrame", fallback_rgba=(0.12, 0.12, 0.13, 1.0), metallic=0.85, roughness=0.30)
        mat_lens = create_pbr_material("Thien_GlassesLens", fallback_rgba=(0.76, 0.84, 0.88, 1.0), roughness=0.05, coat=1.0, alpha=0.14)
        g_objs = build_glasses(head_cz, s, mat_frame, mat_lens)
        meshes.extend(g_objs)
        for o in g_objs:
            rigid_map[o.name] = "Head"

    # 2. Short natural neck & 9-ring sculpted Torso with sloped trapezius base
    neck_rings = [
        ring_ellipse(0.0, 0.002 * s, 1.43 * s, 0.064 * s, 0.062 * s, segs=20),
        ring_ellipse(0.0, -0.002 * s, 1.49 * s, 0.055 * s, 0.056 * s, segs=20),
        ring_ellipse(0.0, -0.006 * s, head_cz - 0.068 * s, 0.052 * s, 0.054 * s, segs=20),
    ]
    neck_obj = build_lofted_tube(f"{prefix}Neck", neck_rings, mat_skin, cap_start=True, cap_end=True)
    apply_subsurf(neck_obj, 1)
    meshes.append(neck_obj)

    def chest_warp(z_t: float, ang: float, lx: float, ly: float, lz: float):
        if math.sin(ang) > 0.0:
            ly *= 0.84
        elif fem and 0.45 < z_t < 0.78:
            ly *= 1.12
        fold = 0.0025 * s * math.sin(ang * 5.0 + z_t * 14.0)
        return lx * (1.0 + fold / max(abs(lx), 0.08)), ly + fold * 0.4, lz

    torso_rings = [
        ring_ellipse(0.0, 0.0, 0.89 * s, waist_w * 1.03, chest_d * 0.90, segs=24, warp_fn=lambda a, x, y, z: chest_warp(0.0, a, x, y, z)),
        ring_ellipse(0.0, 0.0, 0.97 * s, waist_w * 0.99, chest_d * 0.87, segs=24, warp_fn=lambda a, x, y, z: chest_warp(0.14, a, x, y, z)),
        ring_ellipse(0.0, 0.0, 1.06 * s, waist_w * 1.03, chest_d * 0.90, segs=24, warp_fn=lambda a, x, y, z: chest_warp(0.30, a, x, y, z)),
        ring_ellipse(0.0, 0.0, 1.16 * s, torso_w * 0.94, chest_d * 0.98, segs=24, warp_fn=lambda a, x, y, z: chest_warp(0.48, a, x, y, z)),
        ring_ellipse(0.0, 0.0, 1.26 * s, torso_w * 1.00, chest_d * 1.04, segs=24, warp_fn=lambda a, x, y, z: chest_warp(0.65, a, x, y, z)),
        ring_ellipse(0.0, 0.0, 1.35 * s, shoulder_w * 1.01, chest_d * 0.99, segs=24, warp_fn=lambda a, x, y, z: chest_warp(0.80, a, x, y, z)),
        ring_ellipse(0.0, 0.0, 1.41 * s, shoulder_w * 0.94, chest_d * 0.86, segs=24, warp_fn=lambda a, x, y, z: chest_warp(0.90, a, x, y, z)),
        ring_ellipse(0.0, 0.0, 1.45 * s, 0.118 * s, 0.088 * s, segs=24),
        ring_ellipse(0.0, 0.0, 1.475 * s, 0.072 * s, 0.068 * s, segs=24),
    ]
    shirt_obj = build_lofted_tube(f"{prefix}ShirtInner", torso_rings, mat_inner, cap_start=True, cap_end=True, v_scale=2.0, u_scale=2.0)
    apply_subsurf(shirt_obj, 1)
    meshes.append(shirt_obj)

    # 3. Layered Open Overshirt / Utility Jacket / Worker Vest (TRUE front gap at -90 deg showing inner tee!)
    if config.get("has_jacket"):
        for side, sgn in (("L", 1.0), ("R", -1.0)):
            j_rings = []
            for z_t, z_val, rx, ry in [
                (0.0, 0.875 * s, waist_w * 1.12, chest_d * 1.01),
                (0.28, 1.04 * s, waist_w * 1.10, chest_d * 1.00),
                (0.56, 1.24 * s, torso_w * 1.07, chest_d * 1.12),
                (0.80, 1.37 * s, shoulder_w * 1.05, chest_d * 1.05),
                (0.96, 1.435 * s, shoulder_w * 0.92, chest_d * 0.88),
            ]:
                if sgn > 0:
                    ang_start, ang_end = math.radians(-58.0), math.radians(90.0)
                else:
                    ang_start, ang_end = math.radians(90.0), math.radians(238.0)
                pts = []
                n_s = 16
                for k in range(n_s):
                    t = k / (n_s - 1)
                    a = ang_start + (ang_end - ang_start) * t
                    fold = 0.003 * s * math.sin(t * 9.0 + z_t * 10.0)
                    px = math.cos(a) * (rx + fold)
                    py = math.sin(a) * (ry * (0.86 if math.sin(a) > 0 else 1.05) + fold)
                    pts.append((px, py, z_val))
                j_rings.append(pts)
            panel = build_lofted_tube(f"{prefix}JacketPanel_{side}", j_rings, mat_outer, cap_start=False, cap_end=False, closed_u=False, v_scale=2.0, u_scale=1.5)
            sol = panel.modifiers.new(name="Solidify", type="SOLIDIFY")
            sol.thickness = 0.009 * s
            sol.offset = 1.0
            bpy.context.view_layer.objects.active = panel
            bpy.ops.object.modifier_apply(modifier=sol.name)
            apply_subsurf(panel, 1)
            meshes.append(panel)

            # Flattened chest pocket aligned flush on outer jacket front (clear of backpack strap!)
            px = sgn * (torso_w * 0.80)
            py = -chest_d * 0.93
            meshes.append(build_box_beveled(f"{prefix}Pocket_{side}", (px, py, 1.21 * s), (0.058 * s, 0.008 * s, 0.068 * s), mat_outer, bevel=0.003 * s, rot_deg=(0, 0, sgn * -34), segments=1))
            meshes.append(build_box_beveled(f"{prefix}PocketFlap_{side}", (px, py - 0.003 * s, 1.242 * s), (0.060 * s, 0.009 * s, 0.017 * s), mat_outer, bevel=0.002 * s, rot_deg=(0, 0, sgn * -34), segments=1))
            meshes.append(build_uv_sphere(f"{prefix}Button_{side}", (px, py - 0.006 * s, 1.236 * s), (0.004 * s, 0.003 * s, 0.004 * s), mat_dark_metal, segs=8, rings=6))

        col_pts_r = []
        for z_off, rad_m in [(1.438 * s, 1.02), (1.488 * s, 1.12)]:
            r = []
            for k in range(18):
                a = math.radians(-56.0 + (k / 17.0) * 292.0)
                r.append((math.cos(a) * 0.088 * s * rad_m, math.sin(a) * 0.084 * s * rad_m, z_off))
            col_pts_r.append(r)
        collar = build_lofted_tube(f"{prefix}Collar", col_pts_r, mat_outer, cap_start=False, cap_end=False, closed_u=False)
        sol = collar.modifiers.new(name="Solidify", type="SOLIDIFY")
        sol.thickness = 0.008 * s
        bpy.context.view_layer.objects.active = collar
        bpy.ops.object.modifier_apply(modifier=sol.name)
        apply_subsurf(collar, 1)
        meshes.append(collar)

    if config.get("worker_vest"):
        mat_refl = create_pbr_material("Worker_Reflective", fallback_rgba=(0.82, 0.84, 0.78, 1.0), metallic=0.65, roughness=0.22)
        for rz in (1.06 * s, 1.20 * s):
            sr = [ring_ellipse(0.0, 0.0, rz, torso_w * 1.12, chest_d * 1.15, segs=22),
                  ring_ellipse(0.0, 0.0, rz + 0.032 * s, torso_w * 1.12, chest_d * 1.15, segs=22)]
            meshes.append(build_lofted_tube(f"{prefix}ReflectStripe_{int(rz*100)}", sr, mat_refl, cap_start=True, cap_end=True))

    if config.get("office_tie"):
        mat_tie = create_pbr_material("Office_Tie", "fabric_tie_red", uv_scale=2.0)
        tie_pts = [(0.0, -0.082 * s, 1.43 * s), (0.012 * s, -chest_d * 1.09, 1.26 * s), (0.024 * s, -chest_d * 1.04, 1.06 * s)]
        meshes.append(build_strap_ribbon(f"{prefix}Tie", tie_pts, width=0.022 * s, thick=0.004 * s, mat=mat_tie))

    # 4. Belt + Waist Hardware
    mat_belt = create_pbr_material(f"{key}_Belt", "leather_boot_dark", uv_scale=2.0)
    b_rings = [
        ring_ellipse(0.0, 0.0, 0.900 * s, waist_w * 1.07, chest_d * 0.92, segs=24),
        ring_ellipse(0.0, 0.0, 0.935 * s, waist_w * 1.07, chest_d * 0.92, segs=24),
    ]
    meshes.append(build_lofted_tube(f"{prefix}Belt", b_rings, mat_belt, cap_start=True, cap_end=True))
    meshes.append(build_box_beveled(f"{prefix}BeltBuckle", (0.0, -chest_d * 0.94, 0.917 * s), (0.042 * s, 0.010 * s, 0.036 * s), mat_metal, bevel=0.003 * s, segments=1))

    # 5. Trousers / Legs (smooth tapered rounded pelvis — ZERO flat hip shelf!)
    leg_meshes: List[bpy.types.Object] = []
    pelvis_rings = [
        ring_ellipse(0.0, 0.005 * s, 0.74 * s, hip_w * 1.22, 0.098 * s, segs=24),
        ring_ellipse(0.0, 0.008 * s, 0.80 * s, hip_w * 1.48, 0.112 * s, segs=24),
        ring_ellipse(0.0, 0.004 * s, 0.86 * s, hip_w * 1.46, 0.110 * s, segs=24),
        ring_ellipse(0.0, 0.0, 0.91 * s, waist_w * 1.04, chest_d * 0.90, segs=24),
    ]
    pelvis_obj = build_lofted_tube(f"{prefix}Trousers_Pelvis", pelvis_rings, mat_pants, cap_start=True, cap_end=True, v_scale=1.5, u_scale=2.0)
    apply_subsurf(pelvis_obj, 1)
    leg_meshes.append(pelvis_obj)
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        lx = sgn * hip_w * 0.88
        l_rings = [
            ring_ellipse(lx * 0.96, 0.004 * s, 0.86 * s, 0.088 * s, 0.096 * s, segs=18),
            ring_ellipse(lx, -0.005 * s, 0.68 * s, 0.082 * s, 0.088 * s, segs=18),
            ring_ellipse(lx * 0.98, -0.008 * s, 0.50 * s, 0.068 * s, 0.072 * s, segs=18),
            ring_ellipse(lx * 0.98, 0.004 * s, 0.34 * s, 0.071 * s, 0.075 * s, segs=18),
            ring_ellipse(lx * 0.98, 0.010 * s, 0.13 * s, 0.058 * s, 0.062 * s, segs=18),
        ]
        leg_obj = build_lofted_tube(f"{prefix}Trousers_{side}", l_rings, mat_pants, cap_start=True, cap_end=True, v_scale=2.2, u_scale=1.8)
        apply_subsurf(leg_obj, 1)
        leg_meshes.append(leg_obj)
        if is_thien or config.get("worker_vest"):
            leg_meshes.append(build_box_beveled(f"{prefix}Trousers_CargoPocket_{side}", (lx + sgn * 0.078 * s, 0.0, 0.64 * s), (0.014 * s, 0.096 * s, 0.118 * s), mat_pants, bevel=0.005 * s, segments=1))
        b_objs = build_boot_or_sneaker(f"{prefix}Boot_{side}", f"{prefix}Sole_{side}", lx * 0.98, 0.068 * s, -0.185 * s, s, mat_boot, mat_sole, tall_boot=(not fem and not is_basau))
        leg_meshes.extend(b_objs)
    meshes.extend(leg_meshes)

    # 6. Continuous Swept Arms (NO floating shoulder spheres, smooth deltoid-to-wrist anatomy!)
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        in_p = Vector((sgn * (shoulder_w * 0.68), 0.0, 1.385 * s))
        delt_p = Vector((sgn * (shoulder_w * 1.00), 0.004 * s, 1.365 * s))
        bi_p = Vector((sgn * (shoulder_w + 0.072 * s), 0.012 * s, 1.265 * s))
        el_p = Vector((sgn * (shoulder_w + 0.125 * s), 0.020 * s, 1.180 * s))
        wr_p = Vector((sgn * (shoulder_w + 0.205 * s), -0.040 * s, 0.950 * s))
        cuff_p = el_p.lerp(wr_p, 0.34 if (is_thien or is_my) else 0.96)
        sl_mat = mat_outer if config.get("has_jacket") else mat_inner

        sl_pts = [tuple(in_p), tuple(delt_p), tuple(bi_p), tuple(el_p)]
        sl_rl = [0.080 * s, 0.075 * s, 0.066 * s, 0.060 * s]
        sl_rf = [0.078 * s, 0.072 * s, 0.064 * s, 0.058 * s]
        if is_thien or is_my:
            sl_pts.append(tuple(cuff_p))
            sl_rl.append(0.056 * s)
            sl_rf.append(0.054 * s)
        else:
            sl_pts.append(tuple(el_p.lerp(wr_p, 0.50)))
            sl_rl.append(0.052 * s)
            sl_rf.append(0.050 * s)
            sl_pts.append(tuple(cuff_p))
            sl_rl.append(0.042 * s)
            sl_rf.append(0.039 * s)
        meshes.append(build_swept_limb(f"{prefix}Sleeve_{side}", sl_pts, sl_rl, sl_rf, sl_mat, segs=20, v_scale=1.6, u_scale=1.6, subsurf=True))

        c_dir = (wr_p - el_p).normalized()
        if is_thien or is_my:
            cuff_pts = [tuple(cuff_p - c_dir * 0.014 * s), tuple(cuff_p + c_dir * 0.016 * s)]
            meshes.append(build_swept_limb(f"{prefix}SleeveCuff_{side}", cuff_pts, [0.063 * s, 0.061 * s], [0.061 * s, 0.059 * s], mat_outer, segs=20, subsurf=False))

        fa_start = cuff_p - c_dir * 0.045 * s
        fa_mid = fa_start.lerp(wr_p, 0.45)
        fa_end = wr_p + c_dir * 0.012 * s
        meshes.append(build_swept_limb(
            f"{prefix}Forearm_{side}",
            [tuple(fa_start), tuple(fa_mid), tuple(fa_end)],
            [0.048 * s, 0.043 * s, 0.032 * s],
            [0.046 * s, 0.041 * s, 0.028 * s],
            mat_skin, segs=18, v_scale=1.2, u_scale=1.2, subsurf=True,
        ))

        if is_thien and side == "L":
            mat_watch = create_pbr_material("Thien_WatchBody", fallback_rgba=(0.14, 0.14, 0.15, 1.0), roughness=0.45)
            mat_dial = create_pbr_material("Thien_WatchDial", fallback_rgba=(0.24, 0.30, 0.28, 1.0), roughness=0.18, emission_rgba=(0.28, 0.44, 0.38, 1.0), emission_strength=0.4)
            meshes.extend(build_digital_watch(prefix, wr_p + Vector((0, 0, 0.022 * s)), s, mat_watch, mat_dial))

        meshes.extend(build_hand_with_fingers(f"{prefix}Hand_{side}", wr_p, (wr_p - el_p).normalized() + Vector((0, -0.25, -0.65)), sgn, s, mat_skin, relaxed_curl=0.28 if not infected else 0.55))

    # 7. Backpack & props (Thiên & Mỹ)
    if mat_pack is not None:
        mat_flash = create_pbr_material("My_MiniFlash", "prop_flashlight_body", uv_scale=1.5) if is_my else None
        bp = build_backpack(
            prefix, back_y=chest_d * 0.80, top_z=1.41 * s, bot_z=0.96 * s,
            width=0.30 * s, depth=0.14 * s, shoulder_x=shoulder_w, shoulder_z=1.43 * s, chest_y=-chest_d,
            torso_w=torso_w, chest_d=chest_d, s=s,
            mat_pack=mat_pack, mat_metal=mat_metal, mat_flash=mat_flash, crossbody=is_my,
        )
        meshes.extend(bp)
        for o in bp:
            rigid_map[o.name] = "Chest"

    if is_basau:
        # Realistic handheld metal flashlight cylinder + warm recessed lens (replaces glowing egg!)
        mat_fl_body = create_pbr_material("BaSau_FlashBody", "prop_flashlight_body", uv_scale=1.5)
        mat_fl_lens = create_pbr_material("BaSau_FlashLens", fallback_rgba=(0.98, 0.84, 0.56, 1.0), roughness=0.12, emission_rgba=(1.0, 0.82, 0.46, 1.0), emission_strength=1.8)
        fx, fy, fz = -(shoulder_w + 0.215 * s), -0.095 * s, 0.875 * s
        fl_pts = [(fx, fy + 0.08 * s, fz + 0.02 * s), (fx, fy - 0.06 * s, fz - 0.02 * s), (fx, fy - 0.09 * s, fz - 0.03 * s)]
        fl_body = build_swept_limb("BaSau_FlashBody", fl_pts, [0.017 * s, 0.017 * s, 0.024 * s], [0.017 * s, 0.017 * s, 0.024 * s], mat_fl_body, segs=16)
        fl_lens = build_uv_sphere("BaSau_FlashLens", (fx, fy - 0.090 * s, fz - 0.030 * s), (0.019 * s, 0.006 * s, 0.019 * s), mat_fl_lens, segs=14, rings=8)
        meshes.extend([fl_body, fl_lens])
        rigid_map[fl_body.name] = "Hand.R"
        rigid_map[fl_lens.name] = "Hand.R"

    # Ground meshes to exact z=0.0 BEFORE binding armature & NLA tracks so armature stays at origin (0,0,0)
    bpy.context.view_layer.update()
    min_z = min((o.matrix_world @ Vector(corner)).z for o in meshes for corner in o.bound_box)
    for o in meshes:
        o.location.z -= min_z
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
    for o in meshes:
        o.select_set(False)

    arm_obj, bone_segs = create_humanoid_armature(f"{key.capitalize()}_Armature", H, shoulder_w, hip_w)
    bind_analytical_weights(arm_obj, meshes, bone_segs, rigid_map)

    if not is_basau:
        add_humanoid_clips(arm_obj, infected=infected)
    else:
        add_keyed_action(arm_obj, "Idle", [
            (0, {"Spine": (10, 0, 0), "Head": (-6, 0, 0), "UpperArm.R": (22, 0, -10), "Forearm.R": (-52, 0, 0)}, (0, 0, -0.02)),
            (40, {"Spine": (12, 0, 0), "Head": (-8, 6, 0), "UpperArm.R": (20, 0, -10), "Forearm.R": (-50, 0, 0)}, (0, 0, -0.028)),
            (80, {"Spine": (10, 0, 0), "Head": (-6, 0, 0), "UpperArm.R": (22, 0, -10), "Forearm.R": (-52, 0, 0)}, (0, 0, -0.02)),
        ])

    # Disable NLA while confirming neutral rest pose; re-enable right before glTF export so all clips export cleanly!
    if arm_obj.animation_data:
        arm_obj.animation_data.use_nla = False
    for pb in arm_obj.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_euler = (0, 0, 0)
    arm_obj.location = (0, 0, 0)
    bpy.context.view_layer.update()

    if arm_obj.animation_data:
        arm_obj.animation_data.use_nla = True

    blend_out = SOURCE_ART / config["blend_name"]
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_out))

    glb_out = config["glb_out"]
    bpy.ops.export_scene.gltf(
        filepath=str(glb_out),
        export_format="GLB",
        export_yup=True,
        export_apply=True,
        export_texcoords=True,
        export_normals=True,
        export_tangents=True,
        export_materials="EXPORT",
        export_skins=True,
        export_all_influences=False,
        export_animations=True,
        export_nla_strips=True,
        export_animation_mode="NLA_TRACKS",
        export_optimize_animation_size=False,
        export_current_frame=False,
        export_reset_pose_bones=True,
    )
    print(f"[CHARACTER OK] {key}: saved {blend_out.name} & exported {glb_out.name}")


def build_fps_arms(key: str, sleeve_tex: str, skin_tex: str, blend_name: str, glb_out: Path, scale: float = 1.0, has_watch: bool = False) -> None:
    """Build detailed FPS arms with CLOSED solid rolled cuffs, forearm muscles, watch, and sculpted fingers."""
    clear_scene()
    mat_sleeve = create_pbr_material(f"{key}_FPS_Sleeve", sleeve_tex, uv_scale=2.0, sheen=0.14)
    mat_skin = create_pbr_material(f"{key}_FPS_Skin", skin_tex, uv_scale=1.6, sheen=0.05)

    # Armature facing -Y (glTF +Z = Unity +Z) with exact bone contract
    arm_data = bpy.data.armatures.new(f"{key}_FPS_Armature")
    arm_obj = bpy.data.objects.new(f"{key}_FPS_Armature", arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    bone_defs = {
        "UpperArm.L": (Vector((0.23 * scale, 0.14 * scale, -0.22 * scale)), Vector((0.21 * scale, -0.10 * scale, -0.21 * scale)), None),
        "Forearm.L": (Vector((0.21 * scale, -0.10 * scale, -0.21 * scale)), Vector((0.15 * scale, -0.39 * scale, -0.15 * scale)), "UpperArm.L"),
        "Hand.L": (Vector((0.15 * scale, -0.39 * scale, -0.15 * scale)), Vector((0.12 * scale, -0.51 * scale, -0.12 * scale)), "Forearm.L"),
        "UpperArm.R": (Vector((-0.23 * scale, 0.14 * scale, -0.22 * scale)), Vector((-0.21 * scale, -0.10 * scale, -0.21 * scale)), None),
        "Forearm.R": (Vector((-0.21 * scale, -0.10 * scale, -0.21 * scale)), Vector((-0.15 * scale, -0.39 * scale, -0.15 * scale)), "UpperArm.R"),
        "Hand.R": (Vector((-0.15 * scale, -0.39 * scale, -0.15 * scale)), Vector((-0.12 * scale, -0.51 * scale, -0.12 * scale)), "Forearm.R"),
    }
    eb_map = {}
    bone_segs = {}
    for bn, (h, t, par) in bone_defs.items():
        eb = arm_data.edit_bones.new(bn)
        eb.head = h
        eb.tail = t
        if par:
            eb.parent = eb_map[par]
        eb_map[bn] = eb
        bone_segs[bn] = (h.copy(), t.copy())
    bpy.ops.object.mode_set(mode="OBJECT")

    meshes: List[bpy.types.Object] = []
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        sh, el = bone_segs[f"UpperArm.{side}"]
        _, wr = bone_segs[f"Forearm.{side}"]
        fwd = (wr - el).normalized()
        cuff_p = el.lerp(wr, 0.22)

        def make_arm_ring(center: Vector, r_lat: float, r_up: float) -> List[Tuple[float, float, float]]:
            up_r = Vector((0, 0, 1))
            lat = fwd.cross(up_r).normalized()
            up = lat.cross(fwd).normalized()
            return [tuple(center + lat * (math.cos(a) * r_lat * scale) + up * (math.sin(a) * r_up * scale)) for a in [j * 2 * math.pi / 18 for j in range(18)]]

        # Closed sleeve + thick rolled cuff band (zero hollow open tube!)
        sl_rings = [make_arm_ring(sh, 0.068, 0.066), make_arm_ring(el, 0.062, 0.060), make_arm_ring(cuff_p, 0.056, 0.055)]
        meshes.append(build_lofted_tube(f"{key}_FPS_Sleeve_{side}", sl_rings, mat_sleeve, cap_start=True, cap_end=True, v_scale=1.6, u_scale=1.6))
        cuff_rings = [make_arm_ring(cuff_p - fwd * 0.018 * scale, 0.064, 0.062), make_arm_ring(cuff_p + fwd * 0.022 * scale, 0.062, 0.060)]
        meshes.append(build_lofted_tube(f"{key}_FPS_Cuff_{side}", cuff_rings, mat_sleeve, cap_start=True, cap_end=True))

        # Exposed forearm seated cleanly INSIDE closed cuff
        fa_rings = [make_arm_ring(cuff_p - fwd * 0.03 * scale, 0.045, 0.043), make_arm_ring(cuff_p.lerp(wr, 0.5), 0.040, 0.037), make_arm_ring(wr, 0.030, 0.024)]
        meshes.append(build_lofted_tube(f"{key}_FPS_Forearm_{side}", fa_rings, mat_skin, cap_start=True, cap_end=True))

        # Hand & fingers
        meshes.extend(build_hand_with_fingers(f"{key}_FPS_Hand_{side}", wr, fwd, sgn, scale, mat_skin, relaxed_curl=0.32))

        if has_watch and side == "L":
            mat_watch = create_pbr_material(f"{key}_FPS_Watch", fallback_rgba=(0.14, 0.14, 0.15, 1.0), roughness=0.45)
            mat_dial = create_pbr_material(f"{key}_FPS_WatchDial", fallback_rgba=(0.24, 0.30, 0.28, 1.0), roughness=0.16, emission_rgba=(0.26, 0.44, 0.38, 1.0), emission_strength=0.45)
            wp = wr - fwd * 0.035 * scale
            band_rings = [make_arm_ring(wp - fwd * 0.012 * scale, 0.034, 0.029), make_arm_ring(wp + fwd * 0.012 * scale, 0.034, 0.029)]
            meshes.append(build_lofted_tube(f"{key}_FPS_WatchBand", band_rings, mat_watch, cap_start=True, cap_end=True))
            meshes.append(build_box_beveled(f"{key}_FPS_WatchCase", (wp.x, wp.y, wp.z + 0.028 * scale), (0.034 * scale, 0.038 * scale, 0.012 * scale), mat_watch, bevel=0.003 * scale, segments=2))
            meshes.append(build_box_beveled(f"{key}_FPS_WatchDial", (wp.x, wp.y, wp.z + 0.034 * scale), (0.024 * scale, 0.026 * scale, 0.004 * scale), mat_dial, bevel=0.001 * scale, segments=1))

    bind_analytical_weights(arm_obj, meshes, bone_segs)

    # 5 required FPS clips: FP_Idle, FP_Walk, FP_Run, FP_Hold, FP_Push
    add_keyed_action(arm_obj, "FP_Idle", [
        (0, {"Forearm.L": (2, 0, 0), "Forearm.R": (2, 0, 0)}, (0, 0, 0)),
        (30, {"Forearm.L": (-1.5, 0, 0), "Forearm.R": (-1.5, 0, 0)}, (0, 0, 0)),
        (60, {"Forearm.L": (2, 0, 0), "Forearm.R": (2, 0, 0)}, (0, 0, 0)),
    ])
    add_keyed_action(arm_obj, "FP_Walk", [
        (0, {"Forearm.L": (5, 0, 1), "Forearm.R": (-4, 0, -1)}, (0, 0, 0)),
        (14, {"Forearm.L": (-4, 0, -1), "Forearm.R": (5, 0, 1)}, (0, 0, 0)),
        (28, {"Forearm.L": (5, 0, 1), "Forearm.R": (-4, 0, -1)}, (0, 0, 0)),
    ])
    add_keyed_action(arm_obj, "FP_Run", [
        (0, {"UpperArm.L": (8, 0, 2), "UpperArm.R": (-8, 0, -2), "Forearm.L": (14, 0, 0), "Forearm.R": (6, 0, 0)}, (0, 0, 0)),
        (10, {"UpperArm.L": (-8, 0, -2), "UpperArm.R": (8, 0, 2), "Forearm.L": (6, 0, 0), "Forearm.R": (14, 0, 0)}, (0, 0, 0)),
        (20, {"UpperArm.L": (8, 0, 2), "UpperArm.R": (-8, 0, -2), "Forearm.L": (14, 0, 0), "Forearm.R": (6, 0, 0)}, (0, 0, 0)),
    ])
    add_keyed_action(arm_obj, "FP_Hold", [
        (0, {"Forearm.R": (12, -8, 12), "Hand.R": (6, 0, 0)}, (0, 0, 0)),
        (30, {"Forearm.R": (11, -8, 12), "Hand.R": (5, 0, 0)}, (0, 0, 0)),
    ])
    add_keyed_action(arm_obj, "FP_Push", [
        (0, {"UpperArm.L": (0, 0, 0), "UpperArm.R": (0, 0, 0)}, (0, 0, 0)),
        (6, {"UpperArm.L": (24, 0, 8), "UpperArm.R": (24, 0, -8), "Forearm.L": (-14, 0, 0), "Forearm.R": (-14, 0, 0)}, (0, 0, 0)),
        (16, {"UpperArm.L": (0, 0, 0), "UpperArm.R": (0, 0, 0)}, (0, 0, 0)),
    ])

    blend_out = SOURCE_ART / blend_name
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_out))
    bpy.ops.export_scene.gltf(
        filepath=str(glb_out),
        export_format="GLB",
        export_yup=True,
        export_apply=True,
        export_texcoords=True,
        export_normals=True,
        export_tangents=True,
        export_materials="EXPORT",
        export_skins=True,
        export_animations=True,
        export_nla_strips=True,
        export_animation_mode="NLA_TRACKS",
        export_optimize_animation_size=False,
    )
    print(f"[FPS ARMS OK] {key}: saved {blend_out.name} & exported {glb_out.name}")


CHARACTERS = [
    {
        "key": "thien",
        "height": 1.77,
        "feminine": False,
        "has_jacket": True,
        "skin_tex": "skin_thien",
        "hair_tex": "hair_dark",
        "tee_tex": "fabric_charcoal_tee",
        "outer_tex": "fabric_olive_shirt",
        "pants_tex": "fabric_cargo_pants",
        "boot_tex": "leather_boot_dark",
        "pack_tex": "fabric_canvas_dark",
        "blend_name": "Thien-New.blend",
        "glb_out": ART_DIR / "Thien-v3-SoftMotion.glb",
    },
    {
        "key": "my",
        "height": 1.53,
        "feminine": True,
        "has_jacket": True,
        "skin_tex": "skin_my",
        "hair_tex": "hair_dark",
        "tee_tex": "fabric_olive_tee",
        "outer_tex": "fabric_terracotta",
        "pants_tex": "fabric_slim_pants",
        "boot_tex": "leather_boot_dark",
        "pack_tex": "fabric_canvas_olive",
        "blend_name": "My-New.blend",
        "glb_out": CHAR_DIR / "My-v1-SoftMotion.glb",
    },
    {
        "key": "basau",
        "height": 1.54,
        "feminine": True,
        "aged": True,
        "has_jacket": False,
        "skin_tex": "skin_basau",
        "hair_tex": "hair_silver",
        "tee_tex": "fabric_basau_dobo",
        "pants_tex": "fabric_silk_black",
        "boot_tex": "leather_boot_dark",
        "blend_name": "BaSau-New.blend",
        "glb_out": CHAR_DIR / "BaSau-Silhouette.glb",
    },
    {
        "key": "zombie_office",
        "height": 1.74,
        "infected": True,
        "office_tie": True,
        "has_jacket": False,
        "skin_tex": "skin_infected",
        "hair_tex": "hair_infected",
        "tee_tex": "fabric_office_shirt",
        "pants_tex": "fabric_slim_pants",
        "boot_tex": "leather_boot_dark",
        "blend_name": "Zombie-Office-New.blend",
        "glb_out": CHAR_DIR / "Zombie-Office.glb",
    },
    {
        "key": "zombie_resident",
        "height": 1.68,
        "infected": True,
        "has_jacket": False,
        "skin_tex": "skin_infected_dark",
        "hair_tex": "hair_infected",
        "tee_tex": "fabric_resident_tee",
        "pants_tex": "fabric_cargo_pants",
        "boot_tex": "leather_boot_dark",
        "blend_name": "Zombie-Resident-New.blend",
        "glb_out": CHAR_DIR / "Zombie-Resident.glb",
    },
    {
        "key": "zombie_worker",
        "height": 1.80,
        "infected": True,
        "broad": True,
        "worker_vest": True,
        "has_jacket": True,
        "skin_tex": "skin_infected",
        "hair_tex": "hair_infected",
        "tee_tex": "fabric_worker_navy",
        "outer_tex": "fabric_worker_vest",
        "pants_tex": "fabric_worker_navy",
        "boot_tex": "leather_boot_dark",
        "blend_name": "Zombie-Worker-New.blend",
        "glb_out": CHAR_DIR / "Zombie-Worker.glb",
    },
]


def main() -> None:
    print(f"Building characters in Blender {bpy.app.version_string} (TEX_DIR={TEX_DIR})")
    for cfg in CHARACTERS:
        if ONLY_NAME and ONLY_NAME != cfg["key"]:
            continue
        build_full_character(cfg)

    if not ONLY_NAME or ONLY_NAME == "thien_arms":
        build_fps_arms("Thien", "fabric_olive_shirt", "skin_thien", "Thien-FPS-Arms-New.blend", ART_DIR / "Thien-FPS-Arms.glb", scale=1.0, has_watch=True)
    if not ONLY_NAME or ONLY_NAME == "my_arms":
        build_fps_arms("My", "fabric_terracotta", "skin_my", "My-FPS-Arms-New.blend", CHAR_DIR / "My-FPS-Arms.glb", scale=0.88, has_watch=False)
    print("ALL CHARACTER EXPORTS COMPLETE")


if __name__ == "__main__":
    main()
