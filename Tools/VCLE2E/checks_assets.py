"""Domain 1 — Assets, .meta Integrity, ProjectSettings, node_modules & .gitignore."""

from __future__ import annotations

import os
import re
from collections import defaultdict
from pathlib import Path
from typing import Dict, List

from common import (
    ResultCollector,
    find_shader_guids,
    parse_meta_guid,
    pruned_walk_find_dirs,
    read_text_utf8,
    rel_posix,
    summarize_list,
)

DOMAIN = "D1_AssetsMeta"
GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", flags=re.MULTILINE)
FMT_VER_RE = re.compile(r"^fileFormatVersion:\s*(\d+)\s*$", flags=re.MULTILINE)


def _check_metas(root: Path, res: ResultCollector) -> None:
    assets = root / "Assets"
    if not assets.is_dir():
        res.failed(DOMAIN, "meta.assets_dir", "Missing Assets/ directory", str(assets))
        return

    missing: List[str] = []
    orphans: List[str] = []
    malformed: List[str] = []
    guid_map: Dict[str, List[str]] = defaultdict(list)
    meta_count = 0

    for dirpath, dirnames, filenames in os.walk(assets):
        dp = Path(dirpath)
        dirnames.sort()
        filenames.sort()

        # Check subdirectories (ignore hidden VCS dirs if any)
        for d in list(dirnames):
            if d.startswith(".") or d.endswith("~"):
                dirnames.remove(d)
                continue
            target = dp / d
            meta = dp / f"{d}.meta"
            if not meta.is_file():
                missing.append(rel_posix(target, root) + "/")

        # Check files and .meta files
        for fn in filenames:
            if fn.startswith(".") or fn.endswith("~"):
                continue
            p = dp / fn
            if fn.endswith(".meta"):
                meta_count += 1
                target_path = dp / fn[:-5]
                if not target_path.exists():
                    orphans.append(rel_posix(p, root))
                txt = read_text_utf8(p)
                fm = FMT_VER_RE.search(txt)
                gm = GUID_RE.search(txt)
                if not fm or fm.group(1) != "2" or not gm:
                    reasons = []
                    if not fm or fm.group(1) != "2":
                        reasons.append("fileFormatVersion!=2")
                    if not gm:
                        reasons.append("missing/invalid lowercase 32-hex guid")
                    malformed.append(f"{rel_posix(p, root)} ({', '.join(reasons)})")
                else:
                    guid_map[gm.group(1)].append(rel_posix(p, root))
                    if target_path.is_dir() and "folderAsset: yes" not in txt:
                        malformed.append(f"{rel_posix(p, root)} (folder missing folderAsset: yes)")
            else:
                meta = dp / f"{fn}.meta"
                if not meta.is_file():
                    missing.append(rel_posix(p, root))

    dups = [f"{g}: {paths}" for g, paths in guid_map.items() if len(paths) > 1]

    if missing:
        res.failed(DOMAIN, "meta.missing", f"{len(missing)} asset/folder entries missing .meta files", summarize_list(missing, 12))
    else:
        res.passed(DOMAIN, "meta.missing", f"All files and folders under Assets/ have .meta files ({meta_count} metas scanned)")

    if orphans:
        res.failed(DOMAIN, "meta.orphans", f"{len(orphans)} orphan .meta file(s) found", summarize_list(orphans, 12))
    else:
        res.passed(DOMAIN, "meta.orphans", "No orphan .meta files under Assets/")

    if dups:
        res.failed(DOMAIN, "meta.duplicate_guids", f"{len(dups)} duplicate GUID(s) detected", summarize_list(dups, 8))
    else:
        res.passed(DOMAIN, "meta.duplicate_guids", f"All {len(guid_map)} GUIDs are unique")

    if malformed:
        res.failed(DOMAIN, "meta.format", f"{len(malformed)} malformed .meta file(s)", summarize_list(malformed, 10))
    else:
        res.passed(DOMAIN, "meta.format", "All .meta files have fileFormatVersion: 2 and valid lowercase 32-hex GUIDs")


def _parse_tagmanager_layers(text: str) -> List[str]:
    """Line-based parser preserving blank '- ' entries so indices stay exact."""
    layers: List[str] = []
    in_layers = False
    for raw in text.splitlines():
        if not in_layers:
            if raw.strip() == "layers:":
                in_layers = True
            continue
        if raw.startswith("  - ") or raw.startswith("- "):
            prefix = "  - " if raw.startswith("  - ") else "- "
            layers.append(raw[len(prefix):].strip())
        elif raw.strip() == "-":
            layers.append("")
        elif raw.strip() == "":
            continue
        else:
            break
    return layers


def _check_tag_manager(root: Path, res: ResultCollector) -> None:
    p = root / "ProjectSettings" / "TagManager.asset"
    if not p.is_file():
        res.failed(DOMAIN, "project.tagmanager_layers", "Missing ProjectSettings/TagManager.asset")
        return
    layers = _parse_tagmanager_layers(read_text_utf8(p))
    expected = {8: "Player", 9: "Zombie", 10: "Interactable"}
    if len(layers) < 11:
        res.failed(DOMAIN, "project.tagmanager_layers", f"TagManager layers list too short ({len(layers)})", str(layers))
        return
    mismatches = []
    for idx, want in expected.items():
        got = layers[idx]
        if got != want:
            mismatches.append(f"Layer {idx}: expected '{want}', got '{got}'")
    if mismatches:
        res.failed(DOMAIN, "project.tagmanager_layers", "Required physics layers not configured in TagManager.asset", "; ".join(mismatches))
    else:
        res.passed(DOMAIN, "project.tagmanager_layers", "TagManager layers 8=Player, 9=Zombie, 10=Interactable configured")


def _extract_yaml_list_block(text: str, key: str) -> List[str]:
    lines = text.splitlines()
    block: List[str] = []
    in_block = False
    key_indent = 0
    for raw in lines:
        if not in_block:
            stripped = raw.lstrip()
            if stripped == f"{key}:" or stripped.startswith(f"{key}:"):
                in_block = True
                key_indent = len(raw) - len(stripped)
                rest = stripped[len(key) + 1:].strip()
                if rest == "[]":
                    return []
            continue
        if raw.strip() == "":
            continue
        indent = len(raw) - len(raw.lstrip())
        if raw.lstrip().startswith("- "):
            block.append(raw.lstrip()[2:].strip())
        elif indent > key_indent:
            block.append(raw.strip())
        else:
            break
    return block


def _check_graphics_settings(root: Path, res: ResultCollector) -> None:
    p = root / "ProjectSettings" / "GraphicsSettings.asset"
    if not p.is_file():
        res.failed(DOMAIN, "project.always_included_shaders", "Missing ProjectSettings/GraphicsSettings.asset")
        return
    txt = read_text_utf8(p)
    entries = _extract_yaml_list_block(txt, "m_AlwaysIncludedShaders")
    joined = "\n".join(entries)

    shader_dir = root / "Assets" / "VungCachLy" / "Shaders"
    expected_shaders = [
        "VCLOvercastSky",
        "VCLPlanarFloorOverlay",
        "VCLWetWindowGlass",
        "VCLVolumetricBeam",
        "VCLVolumetricFog",
    ]
    guids = find_shader_guids(root)
    missing: List[str] = []
    for sh in expected_shaders:
        sh_path = shader_dir / f"{sh}.shader"
        if not sh_path.is_file():
            missing.append(f"{sh}.shader (file missing)")
            continue
        g = guids.get(sh)
        if not g:
            missing.append(f"{sh}.shader (missing .meta GUID)")
            continue
        if g not in joined:
            missing.append(f"{sh} (guid {g} not in m_AlwaysIncludedShaders)")

    # Check Particles/Unlit reference (via URP package shader GUID in Library/Packages or known meta/reference, or builtin ref)
    particles_ok = False
    particles_evidence = ""
    # URP Particles/Unlit canonical shader GUID in Unity URP package is 7f5b4a... or check PackageCache/meta if present
    urp_particles_guids = set()
    # Search for Particles/Unlit in GraphicsSettings comments, PackageCache, or Assets
    for pkg_root in (root / "Library" / "PackageCache", root / "Packages"):
        if pkg_root.is_dir():
            for sh_meta in pkg_root.rglob("ParticlesUnlit.shader.meta"):
                g = parse_meta_guid(sh_meta)
                if g:
                    urp_particles_guids.add(g)
    # Also accept any known Particles/Unlit URP GUID (0406db5a14f94604a8c57ccfbc9f3b46) or name mention
    known_urp_particles = {"0406db5a14f94604a8c57ccfbc9f3b46"} | urp_particles_guids
    for g in known_urp_particles:
        if g in joined:
            particles_ok = True
            particles_evidence = f"guid {g}"
            break
    if not particles_ok and "Particles/Unlit" in txt:
        particles_ok = True
        particles_evidence = "shader name reference"
    # Fallback: check if any non-VCL custom shader GUID appears beyond the 7 built-in entries (strictly avoid blind pass!)
    if not particles_ok:
        # Check built-in Particles/Unlit fileID 200 or 203? No — report specifically what's missing.
        missing.append("Universal Render Pipeline/Particles/Unlit (guid 0406db5a14f94604a8c57ccfbc9f3b46 or package shader ref absent)")

    if missing:
        res.failed(
            DOMAIN,
            "project.always_included_shaders",
            f"Missing {len(missing)} shader(s) from GraphicsSettings.m_AlwaysIncludedShaders",
            "; ".join(missing),
        )
    else:
        res.passed(
            DOMAIN,
            "project.always_included_shaders",
            f"All 5 custom shaders + Particles/Unlit ({particles_evidence}) listed in m_AlwaysIncludedShaders",
        )


def _check_editor_build_settings(root: Path, res: ResultCollector) -> None:
    p = root / "ProjectSettings" / "EditorBuildSettings.asset"
    if not p.is_file():
        res.failed(DOMAIN, "project.build_settings", "Missing ProjectSettings/EditorBuildSettings.asset")
        return
    txt = read_text_utf8(p)
    entries = _extract_yaml_list_block(txt, "m_Scenes")
    scene_blob = "\n".join(entries)
    m = re.search(
        r"enabled:\s*(\d+)[\s\S]{0,160}?path:\s*Assets/VungCachLy/Scenes/ChapterOne\.unity",
        scene_blob,
    )
    if m and m.group(1) == "1":
        res.passed(DOMAIN, "project.build_settings", "ChapterOne.unity is present and enabled in EditorBuildSettings.asset")
    elif m:
        res.failed(DOMAIN, "project.build_settings", "ChapterOne.unity is in EditorBuildSettings.asset but disabled", f"enabled: {m.group(1)}")
    else:
        res.failed(DOMAIN, "project.build_settings", "ChapterOne.unity missing from EditorBuildSettings.asset")


def _check_node_modules(root: Path, res: ResultCollector) -> None:
    hits = pruned_walk_find_dirs(root, "node_modules")
    if hits:
        res.failed(DOMAIN, "repo.no_node_modules", f"Found {len(hits)} node_modules dir(s) inside repo", summarize_list(rel_posix(h, root) for h in hits))
    else:
        res.passed(DOMAIN, "repo.no_node_modules", "Zero node_modules directories inside repo")


def _check_gitignore(root: Path, res: ResultCollector) -> None:
    p = root / ".gitignore"
    if not p.is_file():
        res.failed(DOMAIN, "repo.gitignore", "Missing .gitignore")
        return
    lines = [ln.strip() for ln in read_text_utf8(p).splitlines() if ln.strip() and not ln.strip().startswith("#")]
    joined = "\n".join(lines)
    required = {
        "Tools/.cache/": lambda: any(x in ("Tools/.cache/", "Tools/.cache", "/Tools/.cache/", "/Tools/.cache", ".cache/") for x in lines),
        "Tools/VCLTests/bin/": lambda: any(x in ("Tools/VCLTests/bin/", "Tools/VCLTests/bin", "bin/", "**/bin/", "Tools/**/bin/", "Tools/VCLTests/[Bb]in/") for x in lines) or ("bin/" in joined),
        "Tools/VCLTests/obj/": lambda: any(x in ("Tools/VCLTests/obj/", "Tools/VCLTests/obj", "obj/", "**/obj/", "Tools/**/obj/", "Tools/VCLTests/[Oo]bj/") for x in lines) or ("obj/" in joined),
        "__pycache__/": lambda: any(x in ("__pycache__/", "__pycache__", "**/__pycache__/") for x in lines),
        "node_modules/": lambda: any(x in ("node_modules/", "node_modules", "**/node_modules/") for x in lines),
    }
    # Use slightly stricter check for bin/ and obj/ so comments or partial substrings don't fool it
    missing = []
    for label, fn in required.items():
        if label in ("Tools/VCLTests/bin/", "Tools/VCLTests/obj/"):
            leaf = "bin" if "bin" in label else "obj"
            ok = any(
                re.fullmatch(rf"(/?Tools/(VCLTests|\*\*)/)?(\[{leaf[0].upper()}{leaf[0]}\]{leaf[1:]}|{leaf})/?", x)
                or x == f"**/{leaf}/"
                for x in lines
            )
            if not ok:
                missing.append(label)
        elif not fn():
            missing.append(label)
    if missing:
        res.failed(DOMAIN, "repo.gitignore", f".gitignore missing {len(missing)} required ignore pattern(s)", ", ".join(missing))
    else:
        res.passed(DOMAIN, "repo.gitignore", ".gitignore covers Tools/.cache/, bin/, obj/, __pycache__/, node_modules/")


def run(root: Path, res: ResultCollector) -> None:
    _check_metas(root, res)
    _check_tag_manager(root, res)
    _check_graphics_settings(root, res)
    _check_editor_build_settings(root, res)
    _check_node_modules(root, res)
    _check_gitignore(root, res)
