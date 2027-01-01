#!/usr/bin/env python3
"""
Convert Unity 6 project assets (Hien-Nam-Optimized.glb, Home0603*.glb, Textures/PBR/*.png,
SourceArt/*.json) into a compact web preview asset bundle (keeping 100% real Unity geometry
and textures, using WebP encoding for tileable PBR maps so the single HTML stays fast on mobile).
"""
import io
import json
import struct
import zlib
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "Assets/VungCachLy/Art"
TEX = ROOT / "Assets/VungCachLy/Textures/PBR"
OUT = Path("/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/a193a90d-e9c8-4f2d-8930-9c2d9f5f9ca6/scratch/vcl3d/assets_pack")
OUT.mkdir(parents=True, exist_ok=True)


def read_glb(path):
    d = path.read_bytes()
    magic, ver, ln = struct.unpack("<III", d[:12])
    assert magic == 0x46546C67 and ver == 2
    jlen, jtype = struct.unpack("<II", d[12:20])
    assert jtype == 0x4E4F534A
    gltf = json.loads(d[20 : 20 + jlen].decode("utf-8"))
    bstart = 20 + jlen
    blen, btype = struct.unpack("<II", d[bstart : bstart + 8])
    assert btype == 0x004E4942
    bin_data = d[bstart + 8 : bstart + 8 + blen]
    return gltf, bin_data


def write_glb(gltf, bin_bytes, out_path):
    pad_b = (4 - (len(bin_bytes) & 3)) & 3
    if pad_b:
        bin_bytes += b"\x00" * pad_b
    gltf["buffers"] = [{"byteLength": len(bin_bytes)}]
    jbytes = json.dumps(gltf, separators=(",", ":")).encode("utf-8")
    pad_j = (4 - (len(jbytes) & 3)) & 3
    if pad_j:
        jbytes += b" " * pad_j
    total = 12 + 8 + len(jbytes) + 8 + len(bin_bytes)
    header = struct.pack("<III", 0x46546C67, 2, total)
    jh = struct.pack("<II", len(jbytes), 0x4E4F534A)
    bh = struct.pack("<II", len(bin_bytes), 0x004E4942)
    out_path.write_bytes(header + jh + jbytes + bh + bin_bytes)


def pack_hien6():
    gltf, bin_data = read_glb(ART / "Hien-Nam-Optimized.glb")
    nodes = gltf["nodes"]
    meshes = gltf["meshes"]
    accs = gltf["accessors"]
    bvs = gltf["bufferViews"]

    # Keep nodes overlapping Floor 6 (Y in [15.5, 19.6]) and exterior ground/street below
    # Skip giant 306m glitch node or far-away lower interior floors
    keep_node_idxs = []
    scene_roots = gltf["scenes"][gltf.get("scene", 0)]["nodes"]

    def keep_check(ni):
        n = nodes[ni]
        name = n.get("name", "")
        if "Bản mã khuôn cửa" in name:
            return False
        if "mesh" not in n:
            return True
        m = meshes[n["mesh"]]
        mn = [1e9] * 3
        mx = [-1e9] * 3
        for p in m["primitives"]:
            pa = accs[p["attributes"]["POSITION"]]
            if "min" in pa and "max" in pa:
                for k in range(3):
                    mn[k] = min(mn[k], pa["min"][k])
                    mx[k] = max(mx[k], pa["max"][k])
            else:
                return True
        t = n.get("translation", [0, 0, 0])
        s = n.get("scale", [1, 1, 1])
        y0 = t[1] + mn[1] * s[1]
        y1 = t[1] + mx[1] * s[1]
        # Floor 6 slice (with small margin for ceiling/stair)
        if y1 >= 15.6 and y0 <= 19.7:
            return True
        # Exterior street/courtyard context below
        if y1 < 12.0 and any(k in name for k in ("Đường", "Vỉa", "Sân", "Cỏ", "Mặt đất", "Bồn cây", "Hàng rào", "Tán cây", "Thân cây")):
            return True
        return False

    # Collect kept roots & recursively kept nodes
    new_idx_map = {}
    used_meshes = set()
    used_mats = set()

    def collect(ni):
        if ni in new_idx_map:
            return new_idx_map[ni]
        n = nodes[ni]
        has_mesh = "mesh" in n
        children = [collect(c) for c in n.get("children", [])]
        children = [c for c in children if c is not None]
        if (has_mesh and keep_check(ni)) or (not has_mesh and children):
            new_n = dict(n)
            if children:
                new_n["children"] = children
            else:
                new_n.pop("children", None)
            if has_mesh:
                used_meshes.add(n["mesh"])
            idx = len(keep_node_idxs)
            keep_node_idxs.append(new_n)
            new_idx_map[ni] = idx
            return idx
        new_idx_map[ni] = None
        return None

    new_roots = [c for c in (collect(r) for r in scene_roots) if c is not None]

    # Collect used materials/accessors/bufferViews (strip old embedded textures!)
    used_accs = set()
    mesh_remap = {}
    new_meshes = []
    for mi in sorted(used_meshes):
        m = meshes[mi]
        new_prims = []
        for p in m["primitives"]:
            np = {"attributes": {}}
            for k, ai in p["attributes"].items():
                np["attributes"][k] = ai
                used_accs.add(ai)
            if "indices" in p:
                np["indices"] = p["indices"]
                used_accs.add(p["indices"])
            if "material" in p:
                np["material"] = p["material"]
                used_mats.add(p["material"])
            if "mode" in p:
                np["mode"] = p["mode"]
            new_prims.append(np)
        mesh_remap[mi] = len(new_meshes)
        new_meshes.append({"name": m.get("name", ""), "primitives": new_prims})

    for n in keep_node_idxs:
        if "mesh" in n:
            n["mesh"] = mesh_remap[n["mesh"]]

    # Strip texture refs from materials while preserving base colors, metallic, roughness, alpha, names
    mat_remap = {}
    new_mats = []
    for mati in sorted(used_mats):
        om = gltf["materials"][mati]
        pbr = om.get("pbrMetallicRoughness", {})
        nm = {
            "name": om.get("name", f"mat_{mati}"),
            "pbrMetallicRoughness": {
                "baseColorFactor": pbr.get("baseColorFactor", [1, 1, 1, 1]),
                "metallicFactor": pbr.get("metallicFactor", 0.0),
                "roughnessFactor": pbr.get("roughnessFactor", 0.7),
            },
        }
        if "alphaMode" in om:
            nm["alphaMode"] = om["alphaMode"]
        if "doubleSided" in om:
            nm["doubleSided"] = om["doubleSided"]
        if "emissiveFactor" in om:
            nm["emissiveFactor"] = om["emissiveFactor"]
        mat_remap[mati] = len(new_mats)
        new_mats.append(nm)

    for m in new_meshes:
        for p in m["primitives"]:
            if "material" in p:
                p["material"] = mat_remap[p["material"]]

    used_bvs = set()
    acc_remap = {}
    new_accs = []
    for ai in sorted(used_accs):
        oa = dict(accs[ai])
        if "bufferView" in oa:
            used_bvs.add(oa["bufferView"])
        acc_remap[ai] = len(new_accs)
        new_accs.append(oa)

    for m in new_meshes:
        for p in m["primitives"]:
            p["attributes"] = {k: acc_remap[v] for k, v in p["attributes"].items()}
            if "indices" in p:
                p["indices"] = acc_remap[p["indices"]]

    bv_remap = {}
    new_bvs = []
    chunks = []
    off = 0
    for bvi in sorted(used_bvs):
        obv = bvs[bvi]
        start = obv.get("byteOffset", 0)
        ln = obv["byteLength"]
        raw = bin_data[start : start + ln]
        pad = (4 - (off & 3)) & 3
        if pad:
            chunks.append(b"\x00" * pad)
            off += pad
        nbv = {"buffer": 0, "byteOffset": off, "byteLength": ln}
        if "byteStride" in obv:
            nbv["byteStride"] = obv["byteStride"]
        if "target" in obv:
            nbv["target"] = obv["target"]
        bv_remap[bvi] = len(new_bvs)
        new_bvs.append(nbv)
        chunks.append(raw)
        off += ln

    for a in new_accs:
        if "bufferView" in a:
            a["bufferView"] = bv_remap[a["bufferView"]]

    out_gltf = {
        "asset": {"version": "2.0", "generator": "VCL Unity->Web Floor 6 Slice"},
        "scene": 0,
        "scenes": [{"nodes": new_roots}],
        "nodes": keep_node_idxs,
        "meshes": new_meshes,
        "materials": new_mats,
        "accessors": new_accs,
        "bufferViews": new_bvs,
    }
    out_path = OUT / "hien6.glb"
    write_glb(out_gltf, b"".join(chunks), out_path)
    print(f"hien6.glb: {len(keep_node_idxs)} nodes, {len(new_meshes)} meshes, {out_path.stat().st_size/1024:.1f} KB")


def compress_img_bytes(raw_bytes, name):
    """Convert embedded PNGs to compact WebP (lossy q80 for PBR, high quality q92 for crisp text/signs)."""
    im = Image.open(io.BytesIO(raw_bytes))
    is_text = any(name.startswith(p) for p in ("Screen_", "Sign_", "Art_", "Photo_", "Pillar_"))
    buf = io.BytesIO()
    if is_text:
        im.save(buf, format="WEBP", quality=92, method=4)
        return buf.getvalue(), "image/webp"
    if "Normal" in name:
        if im.width > 256:
            im = im.resize((256, 256), Image.Resampling.BILINEAR)
        im.save(buf, format="WEBP", quality=82, method=4)
        return buf.getvalue(), "image/webp"
    if "MR" in name or "Mask" in name:
        if im.width > 256:
            im = im.resize((256, 256), Image.Resampling.BILINEAR)
        im.save(buf, format="WEBP", quality=78, method=4)
        return buf.getvalue(), "image/webp"
    im.save(buf, format="WEBP", quality=80, method=4)
    return buf.getvalue(), "image/webp"


def pack_glb_webp(src_name, dst_name):
    gltf, bin_data = read_glb(ART / src_name)
    bvs = gltf["bufferViews"]
    imgs = gltf.get("images", [])
    img_bvs = {im["bufferView"]: im.get("name", "") for im in imgs}

    new_bvs = []
    chunks = []
    off = 0
    for i, obv in enumerate(bvs):
        start = obv.get("byteOffset", 0)
        ln = obv["byteLength"]
        raw = bin_data[start : start + ln]
        if i in img_bvs:
            raw, mime = compress_img_bytes(raw, img_bvs[i])
            for im in imgs:
                if im["bufferView"] == i:
                    im["mimeType"] = mime
        pad = (4 - (off & 3)) & 3
        if pad:
            chunks.append(b"\x00" * pad)
            off += pad
        nbv = {"buffer": 0, "byteOffset": off, "byteLength": len(raw)}
        if "byteStride" in obv:
            nbv["byteStride"] = obv["byteStride"]
        if "target" in obv:
            nbv["target"] = obv["target"]
        new_bvs.append(nbv)
        chunks.append(raw)
        off += len(raw)

    gltf["bufferViews"] = new_bvs
    out_path = OUT / dst_name
    write_glb(gltf, b"".join(chunks), out_path)
    print(f"{dst_name}: {out_path.stat().st_size/1024:.1f} KB")


def pack_upgrade():
    pack_glb_webp("Home0603-VisualUpgrade.glb", "upgrade_web.glb")


def pack_pbr_bundle():
    """Encode the exact Unity PBR PNG textures used for upgrading base Hien-Nam/Home0603 meshes."""
    sets = ["WoodFloor", "PlasterWall", "PorcelainTile", "GachBong", "BalconyTerrazzo", "FabricSofa", "RugIndochine", "WalnutWood", "BrushedMetal", "QuartzCounter", "RainDropNormal"]
    out = {}
    for name in sets:
        for suf, max_sz, q in [("_Albedo", 512, 80), ("_Normal", 256, 82)]:
            p = TEX / f"{name}{suf}.png"
            if not p.exists():
                continue
            im = Image.open(p)
            if im.width > max_sz:
                im = im.resize((max_sz, max_sz), Image.Resampling.BILINEAR)
            buf = io.BytesIO()
            im.save(buf, format="WEBP", quality=q, method=4)
            out[f"{name}{suf}"] = buf.getvalue()
        mr = ROOT / f"Tools/.cache/{name}_MR.png"
        if mr.exists():
            im = Image.open(mr)
            if im.width > 256:
                im = im.resize((256, 256), Image.Resampling.BILINEAR)
            buf = io.BytesIO()
            im.save(buf, format="WEBP", quality=78, method=4)
            out[f"{name}_MR"] = buf.getvalue()
    # Serialize simple length-prefixed binary bundle for compact gzip!
    chunks = [struct.pack("<I", len(out))]
    for k, v in out.items():
        kb = k.encode("utf-8")
        chunks.append(struct.pack("<H", len(kb)) + kb + struct.pack("<I", len(v)) + v)
    blob = b"".join(chunks)
    (OUT / "pbr.bin").write_bytes(blob)
    print(f"pbr.bin: {len(out)} WebP textures, {len(blob)/1024:.1f} KB")


def main():
    pack_hien6()
    for fn in ("Home0603.glb", "Home0603-Furnishings.glb", "Home0603-Fixtures.glb"):
        (OUT / fn).write_bytes((ART / fn).read_bytes())
    pack_upgrade()
    if (ART / "Chapter1-BasementB1.glb").exists():
        pack_glb_webp("Chapter1-BasementB1.glb", "basement_web.glb")
    pack_pbr_bundle()
    # Copy Unity layout & furnishings manifests
    (OUT / "layout.json").write_bytes((ROOT / "SourceArt/Home0603-layout.json").read_bytes())
    (OUT / "furnishings.json").write_bytes((ROOT / "SourceArt/Home0603-furnishings.json").read_bytes())
    # Summary of gzip sizes
    tot = 0
    for p in sorted(OUT.iterdir()):
        gz = len(zlib.compress(p.read_bytes(), 6))
        tot += gz
        print(f"  {p.name:28s} raw={p.stat().st_size/1024:7.1f}KB  gz={gz/1024:7.1f}KB")
    print(f"TOTAL GZIPPED ASSET PAYLOAD: {tot/1024:.1f} KB")


if __name__ == "__main__":
    main()

