"""Domain 4 — Pure-Python Binary GLB v2 Parsing & Unity-Space Spatial Geometry Checks."""

from __future__ import annotations

import json
import math
import re
import struct
from pathlib import Path
from typing import Dict, List, Optional, Sequence, Tuple

from common import ResultCollector, read_text_utf8, rel_posix, strip_comments, summarize_list

DOMAIN = "D4_GLBSpatial"

GLTF_MAGIC = 0x46546C67
CHUNK_JSON = 0x4E4F534A
CHUNK_BIN = 0x004E4942

COMP_MAP = {
    5120: ("b", 1),
    5121: ("B", 1),
    5122: ("h", 2),
    5123: ("H", 2),
    5125: ("I", 4),
    5126: ("f", 4),
}

TYPE_COUNT = {
    "SCALAR": 1,
    "VEC2": 2,
    "VEC3": 3,
    "VEC4": 4,
    "MAT2": 4,
    "MAT3": 9,
    "MAT4": 16,
}

Vec3 = Tuple[float, float, float]
AABB = Tuple[Vec3, Vec3]  # (min, max)


def _mat4_identity() -> List[float]:
    return [
        1.0, 0.0, 0.0, 0.0,
        0.0, 1.0, 0.0, 0.0,
        0.0, 0.0, 1.0, 0.0,
        0.0, 0.0, 0.0, 1.0,
    ]


def _mat4_mul(a: Sequence[float], b: Sequence[float]) -> List[float]:
    """Column-major 4x4 matrix multiply (a * b)."""
    c = [0.0] * 16
    for col in range(4):
        bc0 = b[col * 4]
        bc1 = b[col * 4 + 1]
        bc2 = b[col * 4 + 2]
        bc3 = b[col * 4 + 3]
        for row in range(4):
            c[col * 4 + row] = (
                a[row] * bc0
                + a[4 + row] * bc1
                + a[8 + row] * bc2
                + a[12 + row] * bc3
            )
    return c


def _node_local_matrix(node: dict) -> List[float]:
    if "matrix" in node:
        return [float(x) for x in node["matrix"]]
    tx, ty, tz = node.get("translation", [0.0, 0.0, 0.0])
    qx, qy, qz, qw = node.get("rotation", [0.0, 0.0, 0.0, 1.0])
    sx, sy, sz = node.get("scale", [1.0, 1.0, 1.0])

    xx, yy, zz = qx * qx, qy * qy, qz * qz
    xy, xz, yz = qx * qy, qx * qz, qy * qz
    wx, wy, wz = qw * qx, qw * qy, qw * qz

    return [
        (1.0 - 2.0 * (yy + zz)) * sx, (2.0 * (xy + wz)) * sx,       (2.0 * (xz - wy)) * sx,       0.0,
        (2.0 * (xy - wz)) * sy,       (1.0 - 2.0 * (xx + zz)) * sy, (2.0 * (yz + wx)) * sy,       0.0,
        (2.0 * (xz + wy)) * sz,       (2.0 * (yz - wx)) * sz,       (1.0 - 2.0 * (xx + yy)) * sz, 0.0,
        float(tx),                    float(ty),                    float(tz),                    1.0,
    ]


def _mat4_point_to_unity(m: Sequence[float], p: Vec3) -> Vec3:
    x, y, z = p
    gx = m[0] * x + m[4] * y + m[8] * z + m[12]
    gy = m[1] * x + m[5] * y + m[9] * z + m[13]
    gz = m[2] * x + m[6] * y + m[10] * z + m[14]
    return (-gx, gy, gz)


def _aabb_union(a: Optional[AABB], b: Optional[AABB]) -> Optional[AABB]:
    if a is None:
        return b
    if b is None:
        return a
    return (
        (min(a[0][0], b[0][0]), min(a[0][1], b[0][1]), min(a[0][2], b[0][2])),
        (max(a[1][0], b[1][0]), max(a[1][1], b[1][1]), max(a[1][2], b[1][2])),
    )


def _aabb_overlap(a: AABB, b: AABB) -> Tuple[float, float, float]:
    return (
        max(0.0, min(a[1][0], b[1][0]) - max(a[0][0], b[0][0])),
        max(0.0, min(a[1][1], b[1][1]) - max(a[0][1], b[0][1])),
        max(0.0, min(a[1][2], b[1][2]) - max(a[0][2], b[0][2])),
    )


def _dist_pt_to_aabb(pt: Vec3, box: AABB) -> float:
    dx = max(box[0][0] - pt[0], 0.0, pt[0] - box[1][0])
    dy = max(box[0][1] - pt[1], 0.0, pt[1] - box[1][1])
    dz = max(box[0][2] - pt[2], 0.0, pt[2] - box[1][2])
    return math.sqrt(dx * dx + dy * dy + dz * dz)


def _aabb_gap(a: AABB, b: AABB) -> Tuple[float, float, float]:
    dx = max(a[0][0] - b[1][0], b[0][0] - a[1][0], 0.0)
    dy = max(a[0][1] - b[1][1], b[0][1] - a[1][1], 0.0)
    dz = max(a[0][2] - b[1][2], b[0][2] - a[1][2], 0.0)
    return (dx, dy, dz)


def _tri_aabb_intersect(v0: Vec3, v1: Vec3, v2: Vec3, box_min: Vec3, box_max: Vec3) -> bool:
    """Exact triangle-AABB intersection using Separating Axis Theorem (Akenine-Moller)."""
    # Quick AABB reject
    if (
        max(v0[0], v1[0], v2[0]) < box_min[0] or min(v0[0], v1[0], v2[0]) > box_max[0]
        or max(v0[1], v1[1], v2[1]) < box_min[1] or min(v0[1], v1[1], v2[1]) > box_max[1]
        or max(v0[2], v1[2], v2[2]) < box_min[2] or min(v0[2], v1[2], v2[2]) > box_max[2]
    ):
        return False

    cx = 0.5 * (box_min[0] + box_max[0])
    cy = 0.5 * (box_min[1] + box_max[1])
    cz = 0.5 * (box_min[2] + box_max[2])
    hx = 0.5 * (box_max[0] - box_min[0])
    hy = 0.5 * (box_max[1] - box_min[1])
    hz = 0.5 * (box_max[2] - box_min[2])

    p0 = (v0[0] - cx, v0[1] - cy, v0[2] - cz)
    p1 = (v1[0] - cx, v1[1] - cy, v1[2] - cz)
    p2 = (v2[0] - cx, v2[1] - cy, v2[2] - cz)

    f0 = (p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2])
    f1 = (p2[0] - p1[0], p2[1] - p1[1], p2[2] - p1[2])
    f2 = (p0[0] - p2[0], p0[1] - p2[1], p0[2] - p2[2])

    def sep_axis(ax: float, ay: float, az: float) -> bool:
        d0 = p0[0] * ax + p0[1] * ay + p0[2] * az
        d1 = p1[0] * ax + p1[1] * ay + p1[2] * az
        d2 = p2[0] * ax + p2[1] * ay + p2[2] * az
        r = hx * abs(ax) + hy * abs(ay) + hz * abs(az)
        return max(-max(d0, d1, d2), min(d0, d1, d2)) > r

    # 9 edge cross-products with box basis vectors
    for f in (f0, f1, f2):
        fx, fy, fz = f
        if sep_axis(0.0, -fz, fy):
            return False
        if sep_axis(fz, 0.0, -fx):
            return False
        if sep_axis(-fy, fx, 0.0):
            return False

    # Triangle plane normal
    nx = f0[1] * f1[2] - f0[2] * f1[1]
    ny = f0[2] * f1[0] - f0[0] * f1[2]
    nz = f0[0] * f1[1] - f0[1] * f1[0]
    if sep_axis(nx, ny, nz):
        return False

    return True


class GlbModel:
    def __init__(self, path: Path) -> None:
        self.path = path
        self.data = path.read_bytes()
        if len(self.data) < 20:
            raise ValueError("GLB file shorter than 20 bytes")
        magic, version, length = struct.unpack_from("<III", self.data, 0)
        if magic != GLTF_MAGIC:
            raise ValueError(f"Bad GLB magic: 0x{magic:08x}")
        if version != 2:
            raise ValueError(f"Unsupported GLB version: {version}")
        if length > len(self.data):
            raise ValueError(f"Declared GLB length {length} exceeds file size {len(self.data)}")

        pos = 12
        self.gltf: Optional[dict] = None
        self.bin_chunk = b""
        while pos + 8 <= length:
            clen, ctype = struct.unpack_from("<II", self.data, pos)
            pos += 8
            if pos + clen > len(self.data):
                raise ValueError("GLB chunk extends past EOF")
            payload = self.data[pos : pos + clen]
            pos += clen
            if ctype == CHUNK_JSON:
                self.gltf = json.loads(payload.decode("utf-8"))
            elif ctype == CHUNK_BIN:
                self.bin_chunk = payload

        if self.gltf is None:
            raise ValueError("GLB missing JSON chunk")

    def read_accessor(self, acc_idx: int) -> List[Tuple]:
        acc = self.gltf["accessors"][acc_idx]
        bv_idx = acc.get("bufferView")
        count = int(acc["count"])
        ctype = int(acc["componentType"])
        atype = acc["type"]
        if ctype not in COMP_MAP or atype not in TYPE_COUNT:
            raise ValueError(f"Unsupported accessor {ctype}/{atype}")
        fmt_ch, elem_size = COMP_MAP[ctype]
        ncomp = TYPE_COUNT[atype]
        if bv_idx is None:
            return [tuple(0 for _ in range(ncomp)) for _ in range(count)]
        bv = self.gltf["bufferViews"][bv_idx]
        base_off = int(bv.get("byteOffset", 0)) + int(acc.get("byteOffset", 0))
        stride = int(bv.get("byteStride", elem_size * ncomp))
        if stride <= 0:
            stride = elem_size * ncomp
        pack_fmt = "<" + (fmt_ch * ncomp)
        unpack = struct.Struct(pack_fmt).unpack_from
        out: List[Tuple] = []
        buf = self.bin_chunk
        for i in range(count):
            off = base_off + i * stride
            out.append(unpack(buf, off))
        return out

    def world_nodes(self) -> List[Tuple[int, str, List[float], dict]]:
        """Traverse scene hierarchy with full column-major 4x4 TRS/matrix recursion."""
        nodes = self.gltf.get("nodes", [])
        scenes = self.gltf.get("scenes", [])
        if scenes:
            si = int(self.gltf.get("scene", 0))
            roots = scenes[si].get("nodes", [])
        else:
            referenced = set()
            for nd in nodes:
                for ch in nd.get("children", []):
                    referenced.add(ch)
            roots = [i for i in range(len(nodes)) if i not in referenced]

        visited: List[Tuple[int, str, List[float], dict]] = []

        def dfs(idx: int, parent_m: List[float], depth: int) -> None:
            if depth > 64 or idx < 0 or idx >= len(nodes):
                return
            nd = nodes[idx]
            world_m = _mat4_mul(parent_m, _node_local_matrix(nd))
            visited.append((idx, str(nd.get("name", f"node_{idx}")), world_m, nd))
            for ch in nd.get("children", []):
                dfs(int(ch), world_m, depth + 1)

        ident = _mat4_identity()
        for r in roots:
            dfs(int(r), ident, 0)
        return visited

    def node_aabb_unity(self, node_idx: int, world_m: List[float], node: dict) -> Optional[AABB]:
        if "mesh" not in node:
            return None
        mesh = self.gltf["meshes"][node["mesh"]]
        minx = miny = minz = float("inf")
        maxx = maxy = maxz = float("-inf")
        found = False
        for prim in mesh.get("primitives", []):
            pos_acc = prim.get("attributes", {}).get("POSITION")
            if pos_acc is None:
                continue
            for v in self.read_accessor(pos_acc):
                ux, uy, uz = _mat4_point_to_unity(world_m, (float(v[0]), float(v[1]), float(v[2])))
                if ux < minx:
                    minx = ux
                if uy < miny:
                    miny = uy
                if uz < minz:
                    minz = uz
                if ux > maxx:
                    maxx = ux
                if uy > maxy:
                    maxy = uy
                if uz > maxz:
                    maxz = uz
                found = True
        return ((minx, miny, minz), (maxx, maxy, maxz)) if found else None

    def model_aabb_unity(self) -> Optional[AABB]:
        box: Optional[AABB] = None
        for idx, _name, wm, nd in self.world_nodes():
            box = _aabb_union(box, self.node_aabb_unity(idx, wm, nd))
        return box

    def node_triangles_unity(self, world_m: List[float], node: dict) -> List[Tuple[Vec3, Vec3, Vec3]]:
        if "mesh" not in node:
            return []
        mesh = self.gltf["meshes"][node["mesh"]]
        tris: List[Tuple[Vec3, Vec3, Vec3]] = []
        for prim in mesh.get("primitives", []):
            mode = int(prim.get("mode", 4))
            if mode != 4:  # TRIANGLES only
                continue
            pos_acc = prim.get("attributes", {}).get("POSITION")
            if pos_acc is None:
                continue
            raw_verts = self.read_accessor(pos_acc)
            verts = [_mat4_point_to_unity(world_m, (float(v[0]), float(v[1]), float(v[2]))) for v in raw_verts]
            idx_acc = prim.get("indices")
            if idx_acc is not None:
                indices = [int(t[0]) for t in self.read_accessor(idx_acc)]
            else:
                indices = list(range(len(verts)))
            for i in range(0, len(indices) - 2, 3):
                a, b, c = indices[i], indices[i + 1], indices[i + 2]
                if a < len(verts) and b < len(verts) and c < len(verts):
                    tris.append((verts[a], verts[b], verts[c]))
        return tris


def _material_has_texture(mat: dict) -> bool:
    pbr = mat.get("pbrMetallicRoughness", {})
    if pbr.get("baseColorTexture") or pbr.get("metallicRoughnessTexture"):
        return True
    if mat.get("normalTexture") or mat.get("occlusionTexture") or mat.get("emissiveTexture"):
        return True
    return False


def _audit_all_glbs(root: Path, res: ResultCollector) -> Dict[str, GlbModel]:
    art = root / "Assets" / "VungCachLy" / "Art"
    loaded: Dict[str, GlbModel] = {}
    if not art.is_dir():
        res.failed(DOMAIN, "glb.integrity", "Missing Assets/VungCachLy/Art/ directory")
        return loaded

    glbs = sorted(art.rglob("*.glb"))
    if not glbs:
        res.failed(DOMAIN, "glb.integrity", "No .glb files found under Assets/VungCachLy/Art/")
        return loaded

    corrupt: List[str] = []
    ext_uris: List[str] = []
    missing_norm: List[str] = []
    missing_uv_tex: List[str] = []

    for p in glbs:
        rel = rel_posix(p, root)
        try:
            m = GlbModel(p)
        except Exception as exc:
            corrupt.append(f"{rel}: {exc}")
            continue
        loaded[rel] = m
        gltf = m.gltf
        for img in gltf.get("images", []):
            uri = img.get("uri")
            if uri and not str(uri).startswith("data:"):
                ext_uris.append(f"{rel}: {uri}")
        for buf in gltf.get("buffers", []):
            uri = buf.get("uri")
            if uri and not str(uri).startswith("data:"):
                ext_uris.append(f"{rel}: buffer {uri}")

        mats = gltf.get("materials", [])
        for mi, mesh in enumerate(gltf.get("meshes", [])):
            for pi, prim in enumerate(mesh.get("primitives", [])):
                attrs = prim.get("attributes", {})
                if "NORMAL" not in attrs:
                    missing_norm.append(f"{rel} m{mi}p{pi}")
                mat_idx = prim.get("material")
                if mat_idx is not None and 0 <= mat_idx < len(mats):
                    if _material_has_texture(mats[mat_idx]) and "TEXCOORD_0" not in attrs:
                        missing_uv_tex.append(f"{rel} m{mi}p{pi}")

    issues = []
    if corrupt:
        issues.append(f"corrupt={corrupt}")
    if ext_uris:
        issues.append(f"external_URIs={summarize_list(ext_uris, 6)}")
    if missing_norm:
        issues.append(f"missing_NORMAL={len(missing_norm)} ({summarize_list(missing_norm, 6)})")
    if missing_uv_tex:
        issues.append(f"textured_missing_TEXCOORD_0={len(missing_uv_tex)} ({summarize_list(missing_uv_tex, 6)})")

    if issues:
        res.failed(DOMAIN, "glb.integrity", f"GLB integrity defects across {len(glbs)} file(s)", "; ".join(issues))
    else:
        res.passed(DOMAIN, "glb.integrity", f"All {len(loaded)} GLB v2 files valid (0 external URIs, 0 missing NORMAL, 0 textured missing TEXCOORD_0)")

    # Emissive strength advisory check on active GLBs
    active_names = {"Home0603-VisualUpgrade.glb", "Chapter1-BasementB1.glb", "Hien-Nam-Optimized.glb"}
    emissive_notes = []
    for rel, m in loaded.items():
        if Path(rel).name not in active_names:
            continue
        exts = m.gltf.get("extensionsUsed", [])
        if "KHR_materials_emissive_strength" in exts:
            max_str = 0.0
            cnt = 0
            for mat in m.gltf.get("materials", []):
                val = mat.get("extensions", {}).get("KHR_materials_emissive_strength", {}).get("emissiveStrength")
                if val is not None:
                    cnt += 1
                    max_str = max(max_str, float(val))
            if cnt > 0:
                emissive_notes.append(f"{Path(rel).name}: {cnt} mats (max {max_str:.2f})")
    if emissive_notes:
        res.warned(DOMAIN, "glb.emissive_strength", "Active GLBs use KHR_materials_emissive_strength (verify glTFast/ACES bloom balance)", "; ".join(emissive_notes))
    else:
        res.passed(DOMAIN, "glb.emissive_strength", "Active GLBs contain no KHR_materials_emissive_strength overrides")

    return loaded


def _check_character_and_weapon_glbs(root: Path, loaded: Dict[str, GlbModel], res: ResultCollector) -> None:
    by_name = {Path(rel).name.lower(): m for rel, m in loaded.items()}

    def check_rigged(check_id: str, filename: str, min_skins: int, min_clips: int, height_range: Optional[Tuple[float, float]] = None) -> None:
        m = by_name.get(filename.lower())
        if not m:
            res.failed(DOMAIN, check_id, f"Missing required GLB: {filename}")
            return
        skins = len(m.gltf.get("skins", []))
        clips = len(m.gltf.get("animations", []))
        issues = []
        if skins < min_skins:
            issues.append(f"skins={skins}<{min_skins}")
        if clips < min_clips:
            issues.append(f"clips={clips}<{min_clips}")
        height_txt = ""
        if height_range is not None:
            box = m.model_aabb_unity()
            if box:
                h = box[1][1] - box[0][1]
                height_txt = f", height={h:.2f}m"
                if not (height_range[0] <= h <= height_range[1]):
                    issues.append(f"height={h:.2f}m outside [{height_range[0]:.2f},{height_range[1]:.2f}]")
        if issues:
            res.failed(DOMAIN, check_id, f"{filename} failed rig/clip check", "; ".join(issues))
        else:
            res.passed(DOMAIN, check_id, f"{filename}: {skins} skin(s), {clips} animation clip(s){height_txt}")

    check_rigged("char.thien_body", "Thien-v3-SoftMotion.glb", 1, 6, (1.60, 1.95))
    check_rigged("char.thien_arms", "Thien-FPS-Arms.glb", 1, 5)
    check_rigged("char.my_body", "My-v1-SoftMotion.glb", 1, 6, (1.38, 1.68))
    check_rigged("char.my_arms", "My-FPS-Arms.glb", 1, 5)

    basau = by_name.get("basau-silhouette.glb")
    if not basau:
        res.failed(DOMAIN, "char.basau", "Missing required GLB: BaSau-Silhouette.glb")
    elif len(basau.gltf.get("meshes", [])) < 1:
        res.failed(DOMAIN, "char.basau", "BaSau-Silhouette.glb has 0 meshes")
    else:
        res.passed(DOMAIN, "char.basau", f"BaSau-Silhouette.glb present ({len(basau.gltf.get('meshes', []))} meshes)")

    # 3 civilian zombie archetypes
    zombies = [
        (Path(rel).name, m)
        for rel, m in loaded.items()
        if "zombie" in Path(rel).name.lower() or "/zombies/" in rel.lower()
    ]
    if len(zombies) < 3:
        res.failed(DOMAIN, "char.zombies", f"Expected >=3 civilian zombie archetype GLBs, found {len(zombies)}", summarize_list(n for n, _ in zombies))
    else:
        bad_z = []
        for zn, zm in zombies:
            if len(zm.gltf.get("skins", [])) < 1 or len(zm.gltf.get("animations", [])) < 4:
                bad_z.append(f"{zn} (skins={len(zm.gltf.get('skins', []))}, clips={len(zm.gltf.get('animations', []))})")
        if bad_z:
            res.failed(DOMAIN, "char.zombies", f"Zombie GLB(s) missing skin or clips (<4)", "; ".join(bad_z))
        else:
            res.passed(DOMAIN, "char.zombies", f"Found {len(zombies)} rigged zombie archetype GLBs", summarize_list(n for n, _ in zombies))

    # 13 weapon & pickup GLBs
    required_items = [
        "DaoBep", "ChaoGang", "CayLauNha", "XaBeng", "BinhPCCC",
        "LonBia", "NuocUong", "DenPin", "HopSoCuu", "CanXang",
        "OngHutXang", "ChiaKhoa", "BanDo",
    ]
    all_names = [(Path(rel).stem.lower(), Path(rel).name) for rel in loaded]
    missing_items = []
    found_items = []
    for item in required_items:
        key = item.lower()
        match = next((orig for stem, orig in all_names if key in stem), None)
        if match:
            found_items.append(f"{item}->{match}")
        else:
            missing_items.append(item)
    if missing_items:
        res.failed(DOMAIN, "weapons.glbs", f"Missing {len(missing_items)}/13 weapon/pickup GLBs", ", ".join(missing_items))
    else:
        res.passed(DOMAIN, "weapons.glbs", f"All 13 weapon/pickup GLBs present", summarize_list(found_items, 13))


def _find_model(loaded: Dict[str, GlbModel], filename: str) -> Optional[GlbModel]:
    target = filename.lower()
    for rel, m in loaded.items():
        if Path(rel).name.lower() == target:
            return m
    return None


def _check_room0405_spatial(loaded: Dict[str, GlbModel], res: ResultCollector) -> None:
    b1 = _find_model(loaded, "Chapter1-BasementB1.glb")
    hn = _find_model(loaded, "Hien-Nam-Optimized.glb")
    if not b1 or not hn:
        res.failed(DOMAIN, "spatial.room0405_clearance", "Cannot check Room0405: missing Chapter1-BasementB1.glb or Hien-Nam-Optimized.glb")
        return

    room_slab: Optional[AABB] = None
    room_vol: Optional[AABB] = None
    for idx, name, wm, nd in b1.world_nodes():
        if not name.startswith("Room0405"):
            continue
        box = b1.node_aabb_unity(idx, wm, nd)
        if not box:
            continue
        if box[1][1] <= 10.35:
            room_slab = _aabb_union(room_slab, box)
        else:
            room_vol = _aabb_union(room_vol, box)

    if not room_slab or not room_vol:
        res.failed(DOMAIN, "spatial.room0405_clearance", "Could not locate Room0405 slab/interior nodes in Chapter1-BasementB1.glb")
        return

    slab_hits = []
    glass_hits = []
    louver_hits = []

    for idx, name, wm, nd in hn.world_nodes():
        nl = name.lower()
        is_floor4 = ("sàn" in nl) and ("10." in name or "giếng thang.008" in nl)
        is_glass = "kính mặt tiền" in nl
        is_louver = name.startswith("Lam") or name.startswith("Lưỡi lam")
        if not (is_floor4 or is_glass or is_louver):
            continue
        box = hn.node_aabb_unity(idx, wm, nd)
        if not box:
            continue
        if is_floor4:
            ox, oy, oz = _aabb_overlap(room_slab, box)
            coplanar = abs(room_slab[1][1] - box[1][1]) < 0.02
            if ox > 0.05 and oz > 0.05 and (oy > 0.01 or coplanar):
                slab_hits.append(f"{name} overlap=({ox:.2f},{oy:.2f},{oz:.2f}) topY={box[1][1]:.3f}")
        if is_glass:
            ox, oy, oz = _aabb_overlap(room_vol, box)
            if ox > 0.005 and oy > 0.05 and oz > 0.005:
                glass_hits.append(f"{name} overlap=({ox:.3f},{oy:.2f},{oz:.3f})")
        if is_louver:
            ox, oy, oz = _aabb_overlap(room_vol, box)
            if ox > 0.02 and oy > 0.05 and oz > 0.02:
                louver_hits.append(f"{name} overlap=({ox:.2f},{oy:.2f},{oz:.2f})")

    if slab_hits or glass_hits or louver_hits:
        parts = []
        if slab_hits:
            parts.append(f"coplanar F4 slabs={len(slab_hits)} [{summarize_list(slab_hits, 4)}]")
        if glass_hits:
            parts.append(f"facade glass={len(glass_hits)} [{summarize_list(glass_hits, 4)}]")
        if louver_hits:
            parts.append(f"louvers={len(louver_hits)} [{summarize_list(louver_hits, 4)}]")
        res.failed(DOMAIN, "spatial.room0405_clearance", "Room0405 collides/z-fights with Hien-Nam-Optimized.glb", "; ".join(parts))
    else:
        res.passed(DOMAIN, "spatial.room0405_clearance", "Room0405 has zero coplanar F4 slab, facade glass, or louver collisions")


def _check_b1_stair_connectivity(root: Path, loaded: Dict[str, GlbModel], res: ResultCollector) -> None:
    b1 = _find_model(loaded, "Chapter1-BasementB1.glb")
    hn = _find_model(loaded, "Hien-Nam-Optimized.glb")
    if not b1 or not hn:
        res.failed(DOMAIN, "spatial.b1_stair_connect", "Missing Chapter1-BasementB1.glb or Hien-Nam-Optimized.glb")
        return

    b1_stair: Optional[AABB] = None
    for idx, name, wm, nd in b1.world_nodes():
        if name.startswith("B1_StairEntry"):
            b1_stair = _aabb_union(b1_stair, b1.node_aabb_unity(idx, wm, nd))

    t01_box: Optional[AABB] = None
    for idx, name, wm, nd in hn.world_nodes():
        if "Bậc thang" in name and "T01" in name:
            t01_box = _aabb_union(t01_box, hn.node_aabb_unity(idx, wm, nd))

    if not b1_stair or not t01_box:
        res.failed(DOMAIN, "spatial.b1_stair_connect", "Could not locate B1_StairEntry or 'Bậc thang • cụm T01'")
        return

    dx, dy, dz = _aabb_gap(b1_stair, t01_box)
    gap = math.sqrt(dx * dx + dy * dy + dz * dz)

    # Check if there is an explicit stair transition link in code
    slice_path = root / "Assets" / "VungCachLy" / "Runtime" / "Gameplay" / "VCLChapter1VerticalSlice.cs"
    has_transition_link = False
    if slice_path.is_file():
        sc = strip_comments(read_text_utf8(slice_path))
        has_transition_link = bool(re.search(r"Teleport\s*\([^)]*-3\.\d+|B1_StairEntry", sc))

    if gap <= 0.25 or has_transition_link:
        ev = f"gap={gap:.3f}m (dX={dx:.2f}, dY={dy:.2f}, dZ={dz:.2f})"
        if has_transition_link and gap > 0.25:
            ev += " + explicit code transition link"
        res.passed(DOMAIN, "spatial.b1_stair_connect", "B1_StairEntry connected to Stair A F1", ev)
    else:
        res.failed(
            DOMAIN,
            "spatial.b1_stair_connect",
            f"B1_StairEntry disconnected from 'Bậc thang • cụm T01' (gap={gap:.3f}m > 0.25m, no transition link)",
            f"dX={dx:.3f}m, dY={dy:.3f}m, dZ={dz:.3f}m",
        )


def _check_b1_exit_ramp(loaded: Dict[str, GlbModel], res: ResultCollector) -> None:
    b1 = _find_model(loaded, "Chapter1-BasementB1.glb")
    hn = _find_model(loaded, "Hien-Nam-Optimized.glb")
    if not b1 or not hn:
        res.failed(DOMAIN, "spatial.b1_exit_ramp", "Missing Chapter1-BasementB1.glb or Hien-Nam-Optimized.glb")
        return

    ramp: Optional[AABB] = None
    for idx, name, wm, nd in b1.world_nodes():
        if name.startswith("B1_ExitRamp"):
            ramp = _aabb_union(ramp, b1.node_aabb_unity(idx, wm, nd))

    if not ramp:
        res.failed(DOMAIN, "spatial.b1_exit_ramp", "Could not locate B1_ExitRamp nodes")
        return

    hits = []
    for idx, name, wm, nd in hn.world_nodes():
        if name not in ("Nền cánh nhà", "Sân lát"):
            continue
        box = hn.node_aabb_unity(idx, wm, nd)
        if not box:
            continue
        ox, oy, oz = _aabb_overlap(ramp, box)
        if ox > 0.05 and oy > 0.02 and oz > 0.05:
            hits.append(f"{name} overlap=({ox:.2f},{oy:.2f},{oz:.2f})m")

    if hits:
        res.failed(DOMAIN, "spatial.b1_exit_ramp", "Ground slab(s) cap/intersect B1_ExitRamp", "; ".join(hits))
    else:
        res.passed(DOMAIN, "spatial.b1_exit_ramp", "B1_ExitRamp clear of 'Nền cánh nhà' and 'Sân lát'")


def _check_stairwell_route(root: Path, loaded: Dict[str, GlbModel], res: ResultCollector) -> None:
    # Exact VCLVerification.cs route with interpolated stair-flight Y (feet -> head)
    # Seg0: apt->hallway, Seg1..3: hallway/landing F6, Seg4: flight F6->mid 17.925, Seg5: mid landing, Seg6: flight mid->F7 19.45
    segments = [
        ((-5.90, 16.43, 21.25), (-7.65, 16.40, 21.25), "Seg0"),
        ((-7.65, 16.40, 21.25), (-7.65, 16.40, 2.30),  "Seg1"),
        ((-7.65, 16.40, 2.30),  (-7.75, 16.40, -0.85), "Seg2"),
        ((-7.75, 16.40, -0.85), (-5.45, 16.40, -0.85), "Seg3"),
        ((-5.45, 16.40, -0.85), (-5.45, 17.925, -6.05),"Seg4"),
        ((-5.45, 17.925, -6.05),(-7.35, 17.925, -6.05),"Seg5"),
        ((-7.35, 17.925, -6.05),(-7.35, 19.45, -1.10), "Seg6"),
    ]
    radius = 0.28
    foot_pad = 0.05
    head_h = 1.72

    # Build swept sample AABBs per segment (step 0.15m)
    samples: List[Tuple[str, AABB]] = []
    for p0, p1, label in segments:
        dist = math.sqrt((p1[0] - p0[0]) ** 2 + (p1[2] - p0[2]) ** 2)
        steps = max(1, int(math.ceil(dist / 0.15)))
        for s in range(steps + 1):
            t = s / steps
            x = p0[0] + (p1[0] - p0[0]) * t
            y = p0[1] + (p1[1] - p0[1]) * t
            z = p0[2] + (p1[2] - p0[2]) * t
            samples.append((label, ((x - radius, y + foot_pad, z - radius), (x + radius, y + head_h, z + radius))))

    def check_model_tris(model: GlbModel) -> Dict[str, Tuple[int, set]]:
        hits: Dict[str, Tuple[int, set]] = {}
        for idx, name, wm, nd in model.world_nodes():
            if "mesh" not in nd:
                continue
            # Coarse skip against full route bounds
            nbox = model.node_aabb_unity(idx, wm, nd)
            if not nbox:
                continue
            tris = None
            tri_count = 0
            segs_hit = set()
            for label, sbox in samples:
                ox, oy, oz = _aabb_overlap(nbox, sbox)
                if ox <= 0.0 or oy <= 0.0 or oz <= 0.0:
                    continue
                if tris is None:
                    tris = model.node_triangles_unity(wm, nd)
                for v0, v1, v2 in tris:
                    if _tri_aabb_intersect(v0, v1, v2, sbox[0], sbox[1]):
                        tri_count += 1
                        segs_hit.add(label)
                        break  # count hit sample slice
            if tri_count > 0:
                hits[f"{idx}:{name}"] = (tri_count, segs_hit)
        return hits

    b1 = _find_model(loaded, "Chapter1-BasementB1.glb")
    if b1:
        b1_hits = check_model_tris(b1)
        if b1_hits:
            res.failed(DOMAIN, "spatial.stairwell_b1", "Chapter1-BasementB1.glb intersects stairwell verification route", str(b1_hits))
        else:
            res.passed(DOMAIN, "spatial.stairwell_b1", "Chapter1-BasementB1.glb clear of stairwell verification route (per-triangle)")
    else:
        res.failed(DOMAIN, "spatial.stairwell_b1", "Missing Chapter1-BasementB1.glb")

    vu = _find_model(loaded, "Home0603-VisualUpgrade.glb")
    if not vu:
        res.failed(DOMAIN, "spatial.stairwell_vu", "Missing Home0603-VisualUpgrade.glb")
        return

    vu_hits = check_model_tris(vu)
    # Check whether VCLHomeVisualUpgrade.cs attaches MeshCollider to Home0603-VisualUpgrade.glb
    upgrade_cs = root / "Assets" / "VungCachLy" / "Editor" / "VCLHomeVisualUpgrade.cs"
    vu_has_collider = False
    if upgrade_cs.is_file():
        uc = strip_comments(read_text_utf8(upgrade_cs))
        # Inspect lines between UpgradeGlb instantiate and next numbered step comment or next section
        m = re.search(r"VisualUpgrade[\s\S]{0,900}AddComponent<MeshCollider>", uc)
        if m:
            # Make sure it's not the Chapter1_BasementB1 block later in the file
            between = m.group(0)
            if "Chapter1_BasementB1" not in between and "sliceGlb" not in between:
                vu_has_collider = True

    if not vu_hits:
        res.passed(DOMAIN, "spatial.stairwell_vu", "Home0603-VisualUpgrade.glb completely clear of stairwell route (per-triangle, interpolated Y)")
    else:
        desc = ", ".join(f"{k}({v[0]} slices on {sorted(v[1])})" for k, v in vu_hits.items())
        if vu_has_collider:
            res.failed(DOMAIN, "spatial.stairwell_vu", "Home0603-VisualUpgrade.glb intersects stairwell route AND has MeshCollider", desc)
        else:
            res.warned(DOMAIN, "spatial.stairwell_vu", "Home0603-VisualUpgrade.glb has visual clutter intersecting route (no MeshCollider attached)", desc)


def _check_slice_interactables_vs_b1(root: Path, loaded: Dict[str, GlbModel], res: ResultCollector) -> None:
    b1 = _find_model(loaded, "Chapter1-BasementB1.glb")
    slice_cs = root / "Assets" / "VungCachLy" / "Runtime" / "Gameplay" / "VCLChapter1VerticalSlice.cs"
    if not b1 or not slice_cs.is_file():
        res.failed(DOMAIN, "spatial.slice_coords", "Missing Chapter1-BasementB1.glb or VCLChapter1VerticalSlice.cs")
        return

    code = strip_comments(read_text_utf8(slice_cs))
    entry_re = re.compile(
        r'id\s*=\s*"([^"]+)"[\s\S]{0,220}?position\s*=\s*new\s+Vector3\(\s*([-\d.]+)f?\s*,\s*([-\d.]+)f?\s*,\s*([-\d.]+)f?\s*\)\s*,\s*radius\s*=\s*([-\d.]+)f?'
    )
    entries = {}
    for m in entry_re.finditer(code):
        entries[m.group(1)] = ((float(m.group(2)), float(m.group(3)), float(m.group(4))), float(m.group(5)))

    group_map = {
        "HeroBikeH08": "B1_HeroBikeH08",
        "GeneratorDoorB1": "B1_GeneratorDoor",
        "SiphonBike1": "B1_SiphonBike1",
        "SiphonBike2": "B1_SiphonBike2",
        "MotorbikeAlarm": "B1_MotorbikeAlarm",
        "BasementExitRamp": "B1_ExitRamp",
    }

    node_boxes: Dict[str, AABB] = {}
    for idx, name, wm, nd in b1.world_nodes():
        box = b1.node_aabb_unity(idx, wm, nd)
        if not box:
            continue
        for prefix in list(group_map.values()) + ["B1_Jerrycan", "B1_SiphonHose", "Room0405_Victim"]:
            if name.startswith(prefix):
                node_boxes[prefix] = _aabb_union(node_boxes.get(prefix), box)

    bad = []
    details = []
    for sid, prefix in group_map.items():
        if sid not in entries:
            bad.append(f"{sid}: missing from PopulateDefaults")
            continue
        if prefix not in node_boxes:
            bad.append(f"{sid}: GLB node group {prefix} missing")
            continue
        pt, rad = entries[sid]
        d = _dist_pt_to_aabb(pt, node_boxes[prefix])
        details.append(f"{sid}={d:.3f}m(r={rad:.1f})")
        if d > rad:
            bad.append(f"{sid}: d_aabb={d:.3f}m > radius={rad:.1f}m")

    # Advisory: check B1_Jerrycan & B1_SiphonHose proximity to any interactable
    unlinked = []
    for prop in ("B1_Jerrycan", "B1_SiphonHose"):
        if prop in node_boxes:
            best_d = min((_dist_pt_to_aabb(pt, node_boxes[prop]) for pt, _ in entries.values()), default=99.0)
            if not any("SiphonKit" in sid or "Jerrycan" in sid for sid in entries):
                unlinked.append(f"{prop} (nearest interactable {best_d:.2f}m)")

    if bad:
        res.failed(DOMAIN, "spatial.slice_coords", "SliceInteractable coord(s) out of range of B1 GLB geometry", "; ".join(bad))
    else:
        res.passed(DOMAIN, "spatial.slice_coords", "All 6 B1 SliceInteractables within radius via dist_pt_to_aabb", ", ".join(details))

    if unlinked:
        res.warned(DOMAIN, "spatial.siphon_props_linked", "B1_Jerrycan/B1_SiphonHose exist in GLB without dedicated SliceInteractable IDs", "; ".join(unlinked))
    else:
        res.passed(DOMAIN, "spatial.siphon_props_linked", "B1 siphon kit props linked to interactable IDs")


def run(root: Path, res: ResultCollector) -> None:
    loaded = _audit_all_glbs(root, res)
    _check_character_and_weapon_glbs(root, loaded, res)
    _check_room0405_spatial(loaded, res)
    _check_b1_stair_connectivity(root, loaded, res)
    _check_b1_exit_ramp(loaded, res)
    _check_stairwell_route(root, loaded, res)
    _check_slice_interactables_vs_b1(root, loaded, res)
