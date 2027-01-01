#!/usr/bin/env python3
"""Deterministic, idempotent Unity 6 .meta generator and validator for Vùng Cách Ly.

Rules:
- Never overwrites existing .meta files or existing GUIDs.
- Scans ALL existing .meta files under Assets/ first to avoid GUID collisions.
- Supports --paths (repeatable or comma-separated), --dry-run, and --check.
- Automatically ensures parent directory .meta files exist up to Assets/ without
  scanning sibling directories.
"""

import argparse
import hashlib
import os
import re
import sys
from pathlib import Path
from typing import Dict, List, Set, Tuple

GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)
FMT_RE = re.compile(r"^fileFormatVersion:\s*2\s*$", re.MULTILINE)
HEX32_RE = re.compile(r"^[0-9a-f]{32}$")


def is_ignored_name(name: str) -> bool:
    return name.startswith(".") or name.endswith("~")


def to_rel_posix(path: Path, repo_root: Path) -> str:
    return path.resolve().relative_to(repo_root.resolve()).as_posix()


def parse_meta(meta_path: Path) -> Tuple[bool, str, str]:
    try:
        text = meta_path.read_text(encoding="utf-8", errors="strict")
    except Exception as exc:
        return False, "", f"unreadable: {exc}"
    if not FMT_RE.search(text):
        return False, "", "missing 'fileFormatVersion: 2'"
    match = GUID_RE.search(text)
    if not match:
        return False, "", "missing valid 32-char lowercase hex guid"
    return True, match.group(1), ""


def scan_all_metas(assets_root: Path, repo_root: Path) -> Tuple[Dict[str, List[str]], List[str], List[str]]:
    """Return (guid_to_paths, malformed_reports, orphan_reports) across all of Assets/."""
    guid_to_paths: Dict[str, List[str]] = {}
    malformed: List[str] = []
    orphans: List[str] = []

    if not assets_root.is_dir():
        return guid_to_paths, malformed, orphans

    for dirpath, dirnames, filenames in os.walk(assets_root):
        dirnames[:] = sorted(d for d in dirnames if not is_ignored_name(d))
        dp = Path(dirpath)
        for fname in sorted(filenames):
            if is_ignored_name(fname) or not fname.endswith(".meta"):
                continue
            meta_path = dp / fname
            rel_meta = to_rel_posix(meta_path, repo_root)
            target = dp / fname[:-5]
            if not target.exists():
                orphans.append(rel_meta)
            ok, guid, reason = parse_meta(meta_path)
            if not ok:
                malformed.append(f"{rel_meta}: {reason}")
                continue
            guid_to_paths.setdefault(guid, []).append(rel_meta)

    return guid_to_paths, malformed, orphans


def make_guid(rel_posix_path: str, used_guids: Set[str]) -> str:
    seed = f"VungCachLy:{rel_posix_path}"
    candidate = hashlib.sha256(seed.encode("utf-8")).hexdigest()[:32]
    idx = 1
    while candidate in used_guids:
        candidate = hashlib.sha256(f"{seed}:collision:{idx}".encode("utf-8")).hexdigest()[:32]
        idx += 1
    used_guids.add(candidate)
    return candidate


def render_folder_meta(guid: str) -> str:
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "folderAsset: yes\n"
        "DefaultImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def render_default_meta(guid: str) -> str:
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "DefaultImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def render_cs_meta(guid: str) -> str:
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "MonoImporter:\n"
        "  externalObjects: {}\n"
        "  serializedVersion: 2\n"
        "  defaultReferences: []\n"
        "  executionOrder: 0\n"
        "  icon: {instanceID: 0}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def render_shader_meta(guid: str) -> str:
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "ShaderImporter:\n"
        "  externalObjects: {}\n"
        "  defaultTextures: []\n"
        "  nonModifiableTextures: []\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def render_png_meta(guid: str, rel_posix: str) -> str:
    lower = rel_posix.lower()
    if "/textures/ui/" in lower:
        texture_type = 8
        sprite_mode = 1
        srgb = 1
        linear = 0
        alpha_is_trans = 1
        enable_mipmap = 0
        filter_mode = 1
        aniso = 1
        wrap = 1
    elif lower.endswith("_normal.png"):
        texture_type = 1
        sprite_mode = 0
        srgb = 0
        linear = 1
        alpha_is_trans = 0
        enable_mipmap = 1
        filter_mode = 2
        aniso = 8
        wrap = 0
    elif lower.endswith("_mask.png"):
        texture_type = 0
        sprite_mode = 0
        srgb = 0
        linear = 1
        alpha_is_trans = 0
        enable_mipmap = 1
        filter_mode = 2
        aniso = 8
        wrap = 0
    else:
        texture_type = 0
        sprite_mode = 0
        srgb = 1
        linear = 0
        alpha_is_trans = 0
        enable_mipmap = 1
        filter_mode = 2
        aniso = 8
        wrap = 0

    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "TextureImporter:\n"
        "  internalIDToNameTable: []\n"
        "  externalObjects: {}\n"
        "  serializedVersion: 13\n"
        "  mipmaps:\n"
        "    mipMapMode: 0\n"
        f"    enableMipMap: {enable_mipmap}\n"
        f"    sRGBTexture: {srgb}\n"
        f"    linearTexture: {linear}\n"
        "    fadeOut: 0\n"
        "    borderMipMap: 0\n"
        "    mipMapsPreserveCoverage: 0\n"
        "    alphaTestReferenceValue: 0.5\n"
        "    mipMapFadeDistanceStart: 1\n"
        "    mipMapFadeDistanceEnd: 3\n"
        "  bumpmap:\n"
        "    convertToNormalMap: 0\n"
        "    externalNormalMap: 0\n"
        "    heightScale: 0.25\n"
        "    normalMapFilter: 0\n"
        "    flipGreenChannel: 0\n"
        "  isReadable: 0\n"
        "  streamingMipmaps: 0\n"
        "  streamingMipmapsPriority: 0\n"
        "  vTOnly: 0\n"
        "  ignoreMipmapLimit: 0\n"
        "  grayScaleToAlpha: 0\n"
        "  generateCubemap: 6\n"
        "  cubemapConvolution: 0\n"
        "  seamlessCubemap: 0\n"
        "  textureFormat: 1\n"
        "  maxTextureSize: 2048\n"
        "  textureSettings:\n"
        "    serializedVersion: 2\n"
        f"    filterMode: {filter_mode}\n"
        f"    aniso: {aniso}\n"
        "    mipBias: 0\n"
        f"    wrapU: {wrap}\n"
        f"    wrapV: {wrap}\n"
        f"    wrapW: {wrap}\n"
        "  nPOTScale: 0\n"
        "  lightmap: 0\n"
        "  compressionQuality: 50\n"
        f"  spriteMode: {sprite_mode}\n"
        "  spriteExtrude: 1\n"
        "  spriteMeshType: 1\n"
        "  alignment: 0\n"
        "  spritePivot: {x: 0.5, y: 0.5}\n"
        "  spritePixelsToUnits: 100\n"
        "  spriteBorder: {x: 0, y: 0, z: 0, w: 0}\n"
        "  spriteGenerateFallbackPhysicsShape: 1\n"
        "  alphaUsage: 1\n"
        f"  alphaIsTransparency: {alpha_is_trans}\n"
        "  spriteTessellationMethod: 0\n"
        "  spriteTessellationDetail: -1\n"
        "  spriteGeometrySubdivision: -1\n"
        f"  textureType: {texture_type}\n"
        "  textureShape: 1\n"
        "  singleChannelComponent: 0\n"
        "  flipbookRows: 1\n"
        "  flipbookColumns: 1\n"
        "  maxTextureSizeSet: 0\n"
        "  compressionQualitySet: 0\n"
        "  textureFormatSet: 0\n"
        "  ignorePngGamma: 0\n"
        "  applyGammaDecoding: 0\n"
        "  swizzle: 50462976\n"
        "  cookieLightType: 0\n"
        "  platformSettings:\n"
        "  - serializedVersion: 4\n"
        "    buildTarget: DefaultTexturePlatform\n"
        "    maxTextureSize: 2048\n"
        "    resizeAlgorithm: 0\n"
        "    textureFormat: -1\n"
        "    textureCompression: 1\n"
        "    compressionQuality: 50\n"
        "    crunchedCompression: 0\n"
        "    allowsAlphaSplitting: 0\n"
        "    overridden: 0\n"
        "    ignorePlatformSupport: 0\n"
        "    androidETC2FallbackOverride: 0\n"
        "    forceMaximumCompressionQuality_BC6H_BC7: 0\n"
        "  - serializedVersion: 4\n"
        "    buildTarget: Standalone\n"
        "    maxTextureSize: 2048\n"
        "    resizeAlgorithm: 0\n"
        "    textureFormat: -1\n"
        "    textureCompression: 1\n"
        "    compressionQuality: 50\n"
        "    crunchedCompression: 0\n"
        "    allowsAlphaSplitting: 0\n"
        "    overridden: 0\n"
        "    ignorePlatformSupport: 0\n"
        "    androidETC2FallbackOverride: 0\n"
        "    forceMaximumCompressionQuality_BC6H_BC7: 0\n"
        "  spriteSheet:\n"
        "    serializedVersion: 2\n"
        "    sprites: []\n"
        "    outline: []\n"
        "    customData: \n"
        "    physicsShape: []\n"
        "    bones: []\n"
        "    spriteID: \n"
        "    internalID: 0\n"
        "    vertices: []\n"
        "    indices: \n"
        "    edges: []\n"
        "    weights: []\n"
        "    secondaryTextures: []\n"
        "    spriteCustomMetadata:\n"
        "      entries: []\n"
        "    nameFileIdTable: {}\n"
        "  mipmapLimitGroupName: \n"
        "  pSDRemoveMatte: 0\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def render_wav_meta(guid: str) -> str:
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "AudioImporter:\n"
        "  externalObjects: {}\n"
        "  serializedVersion: 8\n"
        "  defaultSettings:\n"
        "    serializedVersion: 2\n"
        "    loadType: 0\n"
        "    sampleRateSetting: 0\n"
        "    sampleRateOverride: 44100\n"
        "    compressionFormat: 1\n"
        "    quality: 1\n"
        "    conversionMode: 0\n"
        "    preloadAudioData: 0\n"
        "  platformSettingOverrides: {}\n"
        "  forceToMono: 0\n"
        "  normalize: 1\n"
        "  loadInBackground: 0\n"
        "  ambisonic: 0\n"
        "  3D: 1\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def render_font_meta(guid: str, stem: str) -> str:
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "TrueTypeFontImporter:\n"
        "  externalObjects: {}\n"
        "  serializedVersion: 4\n"
        "  fontSize: 16\n"
        "  forceTextureCase: -2\n"
        "  characterSpacing: 0\n"
        "  characterPadding: 1\n"
        "  includeFontData: 1\n"
        "  fontNames:\n"
        f"  - {stem}\n"
        "  fallbackFontReferences: []\n"
        "  customCharacters: \n"
        "  fontRenderingMode: 0\n"
        "  ascentCalculationMode: 1\n"
        "  useLegacyBoundsCalculation: 0\n"
        "  shouldRoundAdvanceValue: 1\n"
        "  subsetRecipes: []\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def render_glb_meta(guid: str, rel_posix: str) -> str:
    animation_method = 1 if "/art/characters/" in rel_posix.lower() else 2
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "ScriptedImporter:\n"
        "  internalIDToNameTable: []\n"
        "  externalObjects: {}\n"
        "  serializedVersion: 2\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
        "  script: {fileID: 11500000, guid: 715df9372183c47e389bb6e19fbc3b52, type: 3}\n"
        "  editorImportSettings:\n"
        "    generateSecondaryUVSet: 0\n"
        "  importSettings:\n"
        "    nodeNameMethod: 1\n"
        f"    animationMethod: {animation_method}\n"
        "    generateMipMaps: 1\n"
        "    texturesReadable: 0\n"
        "    defaultMinFilterMode: 9729\n"
        "    defaultMagFilterMode: 9729\n"
        "    anisotropicFilterLevel: 8\n"
        "  instantiationSettings:\n"
        "    mask: -1\n"
        "    layer: 0\n"
        "    skinUpdateWhenOffscreen: 1\n"
        "    lightIntensityFactor: 1\n"
        "    sceneObjectCreation: 2\n"
        "  assetDependencies: []\n"
        "  reportItems: []\n"
    )


def render_meta_for(entry: Path, rel_posix: str, guid: str) -> str:
    if entry.is_dir():
        return render_folder_meta(guid)
    ext = entry.suffix.lower()
    if ext == ".cs":
        return render_cs_meta(guid)
    if ext == ".shader":
        return render_shader_meta(guid)
    if ext == ".png":
        return render_png_meta(guid, rel_posix)
    if ext == ".wav":
        return render_wav_meta(guid)
    if ext in (".ttf", ".otf"):
        return render_font_meta(guid, entry.stem)
    if ext == ".glb":
        return render_glb_meta(guid, rel_posix)
    return render_default_meta(guid)


def collect_target_entries(repo_root: Path, assets_root: Path, raw_paths: List[str]) -> List[Path]:
    seen: Set[Path] = set()
    entries: List[Path] = []

    def add_entry(p: Path) -> None:
        rp = p.resolve()
        if rp == assets_root.resolve() or rp in seen:
            return
        if not str(rp).startswith(str(assets_root.resolve()) + os.sep):
            return
        if is_ignored_name(rp.name):
            return
        seen.add(rp)
        entries.append(rp)

    def add_ancestors(p: Path) -> None:
        cur = p.resolve().parent
        assets_res = assets_root.resolve()
        while str(cur).startswith(str(assets_res) + os.sep):
            add_entry(cur)
            cur = cur.parent

    if not raw_paths:
        raw_paths = ["Assets"]

    for item in raw_paths:
        for part in item.split(","):
            token = part.strip()
            if not token:
                continue
            target = (repo_root / token).resolve()
            if not target.exists():
                raise FileNotFoundError(f"Target path does not exist: {token}")
            add_ancestors(target)
            if target.is_file():
                if not target.name.endswith(".meta"):
                    add_entry(target)
                continue
            if target != assets_root.resolve():
                add_entry(target)
            for dirpath, dirnames, filenames in os.walk(target):
                dirnames[:] = sorted(d for d in dirnames if not is_ignored_name(d))
                dp = Path(dirpath)
                for dname in dirnames:
                    add_entry(dp / dname)
                for fname in sorted(filenames):
                    if is_ignored_name(fname) or fname.endswith(".meta"):
                        continue
                    add_entry(dp / fname)

    entries.sort(key=lambda p: to_rel_posix(p, repo_root))
    return entries


def main() -> int:
    parser = argparse.ArgumentParser(description="Generate or validate Unity 6 .meta files.")
    parser.add_argument(
        "--paths",
        nargs="+",
        action="append",
        default=[],
        help="Relative paths under Assets/ (repeatable or comma-separated).",
    )
    parser.add_argument("--dry-run", action="store_true", help="Print planned .meta files without writing.")
    parser.add_argument("--check", action="store_true", help="Validate without writing; exit non-zero on issues.")
    args = parser.parse_args()

    repo_root = Path(__file__).resolve().parent.parent
    assets_root = repo_root / "Assets"
    flat_paths = [p for group in args.paths for p in group]

    guid_to_paths, repo_malformed, repo_orphans = scan_all_metas(assets_root, repo_root)
    used_guids: Set[str] = set(guid_to_paths.keys())
    repo_dups = {g: ps for g, ps in guid_to_paths.items() if len(ps) > 1}

    entries = collect_target_entries(repo_root, assets_root, flat_paths)
    missing_entries: List[Path] = []
    target_prefixes: List[str] = []
    if flat_paths:
        for group in args.paths:
            for item in group:
                for part in item.split(","):
                    tok = part.strip().replace("\\", "/").rstrip("/")
                    if tok:
                        target_prefixes.append(tok)

    def in_scope(rel_meta: str) -> bool:
        if not target_prefixes:
            return True
        rel_asset = rel_meta[:-5] if rel_meta.endswith(".meta") else rel_meta
        for pref in target_prefixes:
            if rel_asset == pref or rel_asset.startswith(pref + "/"):
                return True
        return False

    for entry in entries:
        meta_path = Path(str(entry) + ".meta")
        if not meta_path.exists():
            missing_entries.append(entry)

    scoped_malformed = [m for m in repo_malformed if in_scope(m.split(":", 1)[0])]
    scoped_orphans = [o for o in repo_orphans if in_scope(o)]

    if args.check:
        print(f"CHECK entries_in_scope={len(entries)} missing={len(missing_entries)} "
              f"scoped_orphans={len(scoped_orphans)} scoped_malformed={len(scoped_malformed)} "
              f"repo_duplicate_guids={len(repo_dups)} repo_orphans={len(repo_orphans)} repo_malformed={len(repo_malformed)}")
        for e in missing_entries:
            print(f"MISSING  {to_rel_posix(e, repo_root)}")
        for o in scoped_orphans:
            print(f"ORPHAN   {o}")
        for m in scoped_malformed:
            print(f"MALFORM  {m}")
        for g, ps in sorted(repo_dups.items()):
            print(f"DUPGUID  {g}: {', '.join(ps)}")
        if missing_entries or scoped_orphans or scoped_malformed or repo_dups:
            return 1
        return 0

    created = 0
    for entry in missing_entries:
        rel_posix = to_rel_posix(entry, repo_root)
        guid = make_guid(rel_posix, used_guids)
        meta_path = Path(str(entry) + ".meta")
        content = render_meta_for(entry, rel_posix, guid)
        if args.dry_run:
            print(f"WOULD CREATE  {rel_posix}.meta  guid={guid}")
        else:
            meta_path.write_text(content, encoding="utf-8", newline="\n")
            print(f"CREATED  {rel_posix}.meta  guid={guid}")
        created += 1

    print(f"SUMMARY entries_in_scope={len(entries)} created={created} "
          f"repo_duplicate_guids={len(repo_dups)} repo_orphans={len(repo_orphans)} repo_malformed={len(repo_malformed)}")
    if repo_dups:
        for g, ps in sorted(repo_dups.items()):
            print(f"DUPGUID  {g}: {', '.join(ps)}")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
