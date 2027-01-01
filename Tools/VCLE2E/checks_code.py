"""Domain 2 (Compile, C# 9, Legacy APIs, Typo, --verify-* guards) & Domain 3 (Sacred Verification Invariants)."""

from __future__ import annotations

import os
import re
import subprocess
import tempfile
from pathlib import Path
from typing import Dict, List, Set

from common import (
    ResultCollector,
    decode_unity_yaml_escapes,
    line_of,
    read_text_utf8,
    rel_posix,
    scan_raw_string_literals,
    strip_comments,
    strip_comments_and_strings,
    summarize_list,
)

DOMAIN_CODE = "D2_CodeCompile"
DOMAIN_VERIFY = "D3_SacredVerify"

# Construct typo needle via Unicode escape so this file never self-matches.
TYPO_NEEDLE = "HI\u1ec2N NAM"

VERIFY_SYSTEMS = [
    "VCLVerticalSliceBootstrap",
    "VCLChapter1VerticalSlice",
    "VCLCompanionAI",
    "VCLStoryDirector",
    "VCLAtmosphereController",
    "VCLPlanarReflection",
    "VCLRainSystem",
    "VCLPostFXDirector",
    "VCLParticles",
    "VCLAudioManager",
    "VCLUIManager",
]

EXPECTED_DOORS = {
    "ApartmentDoor",
    "BathroomDoor",
    "StairDoor01",
    "StairDoor02",
    "StairDoor03",
    "StairDoor04",
    "StairDoor05",
    "StairDoor07",
    "StairDoor08",
    "StairDoor09",
    "StairDoor10",
}

BINARY_EXTS = {
    ".png", ".jpg", ".jpeg", ".tga", ".bmp", ".psd", ".gif", ".ico",
    ".glb", ".gltf", ".fbx", ".blend", ".blend1", ".obj",
    ".wav", ".mp3", ".ogg", ".flac",
    ".ttf", ".otf", ".woff", ".woff2",
    ".dll", ".so", ".dylib", ".exe", ".pdb", ".zip", ".gz", ".pdf",
    ".pyc", ".pyo",
}


def _iter_cs_files(base: Path) -> List[Path]:
    if not base.is_dir():
        return []
    out: List[Path] = []
    for dirpath, dirnames, filenames in os.walk(base):
        dirnames[:] = sorted(d for d in dirnames if d not in ("bin", "obj", ".git"))
        for fn in sorted(filenames):
            if fn.endswith(".cs"):
                out.append(Path(dirpath) / fn)
    return out


def _check_compile_harness(root: Path, default_root: Path, res: ResultCollector) -> None:
    csproj = root / "Tools" / "VCLCompileCheck" / "VCLCompileCheck.csproj"
    if not csproj.is_file():
        # Check for any csproj under Tools/VCLCompileCheck
        cc_dir = root / "Tools" / "VCLCompileCheck"
        candidates = list(cc_dir.glob("*.csproj")) if cc_dir.is_dir() else []
        if not candidates:
            res.failed(DOMAIN_CODE, "compile.harness", "Missing Tools/VCLCompileCheck/*.csproj (planned M1)")
            return
        csproj = candidates[0]

    use_temp_out = root.resolve() != default_root.resolve()
    try:
        if use_temp_out:
            with tempfile.TemporaryDirectory(prefix="vcl_cc_") as tmp:
                tmp_path = Path(tmp)
                cmd = [
                    "dotnet", "run",
                    "--project", str(csproj),
                    "--nologo",
                    f"-p:BaseIntermediateOutputPath={tmp_path / 'obj'}{os.sep}",
                    f"-p:BaseOutputPath={tmp_path / 'bin'}{os.sep}",
                ]
                proc = subprocess.run(cmd, cwd=str(root), capture_output=True, text=True, timeout=180)
        else:
            cmd = ["dotnet", "run", "--project", str(csproj), "--nologo"]
            proc = subprocess.run(cmd, cwd=str(root), capture_output=True, text=True, timeout=180)
    except FileNotFoundError:
        res.failed(DOMAIN_CODE, "compile.harness", "dotnet SDK not found in PATH")
        return
    except subprocess.TimeoutExpired:
        res.failed(DOMAIN_CODE, "compile.harness", "Tools/VCLCompileCheck timed out after 180s")
        return

    combined = (proc.stdout + "\n" + proc.stderr).strip()
    if proc.returncode == 0:
        last_line = combined.splitlines()[-1] if combined else "exit 0"
        res.passed(DOMAIN_CODE, "compile.harness", "Tools/VCLCompileCheck exited 0", last_line[:220])
    else:
        err_lines = [ln for ln in combined.splitlines() if "error " in ln.lower() or "fail" in ln.lower()]
        excerpt = " | ".join(err_lines[:6]) if err_lines else " | ".join(combined.splitlines()[-6:])
        res.failed(DOMAIN_CODE, "compile.harness", f"Tools/VCLCompileCheck failed (exit {proc.returncode})", excerpt[:320])


def _check_csharp9_syntax(root: Path, res: ResultCollector) -> None:
    files = _iter_cs_files(root / "Assets" / "VungCachLy") + _iter_cs_files(root / "Tools" / "VCLE2E")
    if not files:
        res.failed(DOMAIN_CODE, "syntax.csharp9", "No .cs files found to scan")
        return

    file_scoped_ns_re = re.compile(r"^\s*namespace\s+[A-Za-z_][\w.]*\s*;", flags=re.MULTILINE)
    global_using_re = re.compile(r"^\s*global\s+using\s+", flags=re.MULTILINE)
    # Match C# 11 'required' member modifier (after access/static/virtual/override/new/start of statement)
    required_re = re.compile(r"(?:^|[;{}]\s*|(?:public|protected|private|internal|new|override|virtual)\s+)required\s+[A-Za-z_][\w.<>,\[\]\s?]+\s+[A-Za-z_]\w*\s*[{=;]", flags=re.MULTILINE)
    # Match C# 12 collection expression: '=' not preceded by =!<> and not '=>', followed by '['
    collection_expr_re = re.compile(r"(?<![=!<>])=\s*(?!>)\[")
    # Also catch 'return [];' or 'return [1, 2];'
    return_col_expr_re = re.compile(r"\breturn\s*\[")

    hits: List[str] = []
    for f in files:
        src = read_text_utf8(f)
        stripped = strip_comments_and_strings(src)
        rel = rel_posix(f, root)
        for m in file_scoped_ns_re.finditer(stripped):
            hits.append(f"{rel}:{line_of(stripped, m.start())} file-scoped namespace")
        for m in global_using_re.finditer(stripped):
            hits.append(f"{rel}:{line_of(stripped, m.start())} global using")
        for m in required_re.finditer(stripped):
            hits.append(f"{rel}:{line_of(stripped, m.start())} required modifier")
        for ln in scan_raw_string_literals(src):
            hits.append(f"{rel}:{ln} raw string literal")
        for m in collection_expr_re.finditer(stripped):
            # Ignore C# preprocessor or attribute syntax edge cases (attributes don't follow '=')
            # Ignore comments already stripped; ignore '=='/'!='/'<='/'>='/'=>' already excluded by regex
            hits.append(f"{rel}:{line_of(stripped, m.start())} collection expression '= ['")
        for m in return_col_expr_re.finditer(stripped):
            hits.append(f"{rel}:{line_of(stripped, m.start())} collection expression 'return ['")

    if hits:
        res.failed(DOMAIN_CODE, "syntax.csharp9", f"Found {len(hits)} C# 10+ syntax hit(s) in {len(files)} files", summarize_list(hits, 10))
    else:
        res.passed(DOMAIN_CODE, "syntax.csharp9", f"All {len(files)} .cs files are clean of scanned C# 10+ syntax")


def _check_legacy_apis(root: Path, res: ResultCollector) -> None:
    files = _iter_cs_files(root / "Assets" / "VungCachLy")
    legacy_input_re = re.compile(r"\b(?:UnityEngine\.)?Input\s*\.\s*(?:GetKey|GetKeyDown|GetKeyUp|GetButton|GetButtonDown|GetButtonUp|GetAxis|GetAxisRaw|GetMouseButton|GetMouseButtonDown|GetMouseButtonUp|mousePosition|anyKey|touchCount|GetTouch)\b")
    unity_input_prefix_re = re.compile(r"\bUnityEngine\.Input\s*\.")
    find_old_re = re.compile(r"\bFindObjects?OfType\s*(?:<|\()")

    hits: List[str] = []
    for f in files:
        src = strip_comments_and_strings(read_text_utf8(f))
        rel = rel_posix(f, root)
        for m in unity_input_prefix_re.finditer(src):
            hits.append(f"{rel}:{line_of(src, m.start())} legacy UnityEngine.Input.")
        for m in legacy_input_re.finditer(src):
            # Exclude InputSystem namespace references if someone writes InputSystem.Input...
            ctx = src[max(0, m.start() - 16) : m.start()]
            if "InputSystem." in ctx:
                continue
            hits.append(f"{rel}:{line_of(src, m.start())} legacy Input API ({m.group(0).strip()})")
        for m in find_old_re.finditer(src):
            hits.append(f"{rel}:{line_of(src, m.start())} deprecated {m.group(0).rstrip('<(')}")

    if hits:
        res.failed(DOMAIN_CODE, "api.no_legacy", f"Found {len(hits)} prohibited legacy Unity API usage(s)", summarize_list(hits, 10))
    else:
        res.passed(DOMAIN_CODE, "api.no_legacy", f"Zero legacy Input/FindObject(s)OfType usages across {len(files)} .cs files")


def _check_typo_scan(root: Path, res: ResultCollector) -> None:
    needle_cf = TYPO_NEEDLE.casefold()
    hits: List[str] = []
    scan_roots = [root / "Assets", root / "Docs", root / "Tools"]
    excluded_rel_prefixes = ("Tools/VCLE2E/", ".agents/")
    excluded_names = {"TEST_INFRA.md", "TEST_READY.md"}
    scanned = 0

    for sr in scan_roots:
        if not sr.is_dir():
            continue
        for dirpath, dirnames, filenames in os.walk(sr):
            dp = Path(dirpath)
            dirnames[:] = sorted(d for d in dirnames if d not in ("bin", "obj", "__pycache__", ".cache", "node_modules", ".git"))
            for fn in sorted(filenames):
                if fn in excluded_names:
                    continue
                fp = dp / fn
                if fp.suffix.lower() in BINARY_EXTS or fp.suffix.lower() == ".meta":
                    continue
                rel = rel_posix(fp, root)
                if any(rel.startswith(pref) for pref in excluded_rel_prefixes):
                    continue
                try:
                    raw = fp.read_bytes()
                except OSError:
                    continue
                if b"\x00" in raw[:4096]:
                    continue
                txt = raw.decode("utf-8", errors="replace")
                if fp.suffix.lower() in (".unity", ".prefab", ".asset"):
                    txt = decode_unity_yaml_escapes(txt)
                scanned += 1
                if needle_cf in txt.casefold():
                    for idx, line in enumerate(txt.splitlines(), 1):
                        if needle_cf in line.casefold():
                            hits.append(f"{rel}:{idx}")
                            break

    if hits:
        res.failed(DOMAIN_CODE, "typo.hien_nam", f"Found {len(hits)} file(s) with misspelled building name", summarize_list(hits, 12))
    else:
        res.passed(DOMAIN_CODE, "typo.hien_nam", f"Zero misspelled building-name occurrences across {scanned} text files")


def _check_verify_guards(root: Path, res: ResultCollector) -> None:
    cs_files = _iter_cs_files(root / "Assets" / "VungCachLy" / "Runtime")
    by_stem: Dict[str, List[Path]] = {}
    for f in cs_files:
        by_stem.setdefault(f.stem, []).append(f)

    missing_files: List[str] = []
    missing_guards: List[str] = []
    ok_list: List[str] = []
    for sys_name in VERIFY_SYSTEMS:
        matches = by_stem.get(sys_name)
        if not matches:
            missing_files.append(f"{sys_name}.cs")
            continue
        code = strip_comments(read_text_utf8(matches[0]))
        if '"--verify-"' in code or "--verify-" in code:
            ok_list.append(sys_name)
        else:
            missing_guards.append(rel_posix(matches[0], root))

    if missing_files or missing_guards:
        parts = []
        if missing_files:
            parts.append("missing files: " + ", ".join(missing_files))
        if missing_guards:
            parts.append("missing '--verify-' guard: " + ", ".join(missing_guards))
        res.failed(
            DOMAIN_CODE,
            "verify.auto_disable_guards",
            f"{len(missing_files)} missing system(s), {len(missing_guards)} unguarded system(s) ({len(ok_list)}/{len(VERIFY_SYSTEMS)} OK)",
            "; ".join(parts),
        )
    else:
        res.passed(DOMAIN_CODE, "verify.auto_disable_guards", f"All {len(VERIFY_SYSTEMS)} runtime managers contain '--verify-' auto-disable guards")


def _check_verification_git_clean(root: Path, res: ResultCollector) -> None:
    if not (root / ".git").exists():
        res.warned(DOMAIN_VERIFY, "verify.files_unmodified", "Non-git root; skipped git diff check on VCLVerification*.cs")
        return
    targets = [
        "Assets/VungCachLy/Runtime/VCLVerification.cs",
        "Assets/VungCachLy/Runtime/VCLVerification.Home.cs",
    ]
    for t in targets:
        if not (root / t).is_file():
            res.failed(DOMAIN_VERIFY, "verify.files_unmodified", f"Missing sacred file {t}")
            return
    try:
        proc = subprocess.run(
            ["git", "diff", "--exit-code", "--"] + targets,
            cwd=str(root),
            capture_output=True,
            text=True,
            timeout=30,
        )
    except (FileNotFoundError, subprocess.TimeoutExpired) as exc:
        res.warned(DOMAIN_VERIFY, "verify.files_unmodified", f"Unable to run git diff: {exc}")
        return
    if proc.returncode == 0:
        res.passed(DOMAIN_VERIFY, "verify.files_unmodified", "VCLVerification.cs and VCLVerification.Home.cs are unmodified vs git HEAD")
    else:
        res.failed(DOMAIN_VERIFY, "verify.files_unmodified", "Sacred VCLVerification*.cs file(s) modified!", proc.stdout[:300])


def _check_settings_invariants(root: Path, res: ResultCollector) -> None:
    p = root / "Assets" / "VungCachLy" / "Runtime" / "VCLSettings.cs"
    if not p.is_file():
        res.failed(DOMAIN_VERIFY, "verify.settings_defaults", "Missing VCLSettings.cs")
        return
    code = strip_comments(read_text_utf8(p))
    checks = {
        "fov=78": re.search(r"\bfov\s*=\s*78(?:\.0*)?f?\b", code) is not None,
        "sensitivity=0.14": re.search(r"\bsensitivity\s*=\s*0?\.14f?\b", code) is not None,
        "volume=0.8": re.search(r"\bvolume\s*=\s*0?\.8f?\b", code) is not None,
        'PrefKey="VCL.Settings.v1"': re.search(r'PrefKey\s*=\s*"VCL\.Settings\.v1"', code) is not None,
    }
    bad = [k for k, ok in checks.items() if not ok]
    if bad:
        res.failed(DOMAIN_VERIFY, "verify.settings_defaults", f"VCLSettings defaults mismatch: {', '.join(bad)}")
    else:
        res.passed(DOMAIN_VERIFY, "verify.settings_defaults", "VCLSettings defaults intact (fov=78, sens=0.14, vol=0.8, PrefKey=VCL.Settings.v1)")


def _check_session_invariants(root: Path, res: ResultCollector) -> None:
    p = root / "Assets" / "VungCachLy" / "Runtime" / "VCLSession.cs"
    if not p.is_file():
        res.failed(DOMAIN_VERIFY, "verify.session_invariants", "Missing VCLSession.cs")
        return
    code = strip_comments(read_text_utf8(p))
    checks = {
        "spawn_-4.95/-4.15": re.search(r"-4\.95f\s*:\s*-4\.15f\s*,\s*16\.5f\s*,\s*20\.52f", code) is not None,
        "yaw=50": re.search(r"\byaw\s*=\s*50(?:\.0*)?f?\b", code) is not None,
        "layer=8": re.search(r"\blayer\s*=\s*8\b", code) is not None,
        "interactionLayers=1": re.search(r"\binteractionLayers\s*=\s*1\b", code) is not None,
        "interactionReach=2.35": re.search(r"\binteractionReach\s*=\s*2\.35f?\b", code) is not None,
        "timeScale_rule": re.search(r"Time\.timeScale\s*=\s*Paused\s*&&\s*!Online\s*\?\s*0\s*:\s*1", code) is not None,
    }
    bad = [k for k, ok in checks.items() if not ok]
    if bad:
        res.failed(DOMAIN_VERIFY, "verify.session_invariants", f"VCLSession invariant(s) broken: {', '.join(bad)}")
    else:
        res.passed(DOMAIN_VERIFY, "verify.session_invariants", "VCLSession spawn/yaw/layer/reach/timeScale invariants intact")


def _check_network_invariants(root: Path, res: ResultCollector) -> None:
    p = root / "Assets" / "VungCachLy" / "Runtime" / "VCLNetwork.cs"
    if not p.is_file():
        res.failed(DOMAIN_VERIFY, "verify.network_port", "Missing VCLNetwork.cs")
        return
    code = strip_comments(read_text_utf8(p))
    if re.search(r"\bPort\s*=\s*28760\b", code):
        res.passed(DOMAIN_VERIFY, "verify.network_port", "VCLNetwork TCP Port = 28760 intact")
    else:
        res.failed(DOMAIN_VERIFY, "verify.network_port", "VCLNetwork Port = 28760 missing or changed")


def _check_scene_invariants(root: Path, res: ResultCollector) -> None:
    scene = root / "Assets" / "VungCachLy" / "Scenes" / "ChapterOne.unity"
    if not scene.is_file():
        res.failed(DOMAIN_VERIFY, "verify.scene_doors_props", "Missing ChapterOne.unity")
        return
    raw = read_text_utf8(scene)
    # Scan MonoBehaviour blocks that have interactionId:
    door_ids: Set[str] = set()
    all_ids: Set[str] = set()
    computer_inspection = ""
    door_count = 0

    for m in re.finditer(r"^\s*interactionId:\s*(.+?)\s*$", raw, flags=re.MULTILINE):
        raw_id = m.group(1).strip().strip('"').strip("'")
        iid = decode_unity_yaml_escapes(raw_id)
        all_ids.add(iid)
        # Inspect following ~25 lines of the same MonoBehaviour block
        end_idx = raw.find("--- !u!", m.end())
        if end_idx == -1:
            end_idx = len(raw)
        snippet = raw[m.start() : min(end_idx, m.start() + 1800)]
        is_door_m = re.search(r"^\s*isDoor:\s*(\d+)\s*$", snippet, flags=re.MULTILINE)
        if is_door_m and is_door_m.group(1) == "1":
            door_count += 1
            door_ids.add(iid)
        if iid == "Computer":
            insp_m = re.search(r"^\s*inspection:\s*(.+?)(?=\n\s*[a-zA-Z_]\w*:|\Z)", snippet, flags=re.MULTILINE | re.DOTALL)
            if insp_m:
                computer_inspection = decode_unity_yaml_escapes(insp_m.group(1))

    required_props = {"LightSwitch", "Tap", "Computer", "Parcels"}
    missing_props = sorted(required_props - all_ids)
    issues = []
    if door_count != 11 or door_ids != EXPECTED_DOORS:
        issues.append(f"isDoor:1 count={door_count} ids={sorted(door_ids)} (expected 11 exact excluding StairDoor06)")
    if "StairDoor06" in door_ids:
        issues.append("StairDoor06 must NOT have isDoor:1")
    if missing_props:
        issues.append(f"missing props: {missing_props}")
    if "Bản tin Cần Thơ" not in computer_inspection:
        issues.append(f"Computer inspection missing 'Bản tin Cần Thơ' (got {computer_inspection[:60]!r})")

    if issues:
        res.failed(DOMAIN_VERIFY, "verify.scene_doors_props", "ChapterOne.unity sacred door/prop invariant broken", "; ".join(issues))
    else:
        res.passed(
            DOMAIN_VERIFY,
            "verify.scene_doors_props",
            f"ChapterOne.unity has exact 11 doors (excl. StairDoor06), 4 required props, Computer='Bản tin Cần Thơ' ({len(all_ids)} total interactables)",
        )


def _check_verification_route_literals(root: Path, res: ResultCollector) -> None:
    p = root / "Assets" / "VungCachLy" / "Runtime" / "VCLVerification.cs"
    if not p.is_file():
        res.failed(DOMAIN_VERIFY, "verify.route_literals", "Missing VCLVerification.cs")
        return
    code = strip_comments(read_text_utf8(p))
    compact = re.sub(r"\s+", "", code)
    coord_needles = [
        "(-5.9f,16.5f,21.25f)",
        "(-7.35f,-1.1f)",
        "19.45f",
        "(-5.4f,16.5f,21.5f)",
        "(-1.58f,16.5f,22.65f)",
        "(-5.18f,16.5f,19.85f)",
        "(-5.27f,16.5f,21.3f)",
    ]
    missing = [n for n in coord_needles if n not in compact]
    if "Bản tin Cần Thơ" not in code:
        missing.append("Bản tin Cần Thơ")
    if missing:
        res.failed(DOMAIN_VERIFY, "verify.route_literals", f"VCLVerification.cs missing expected literal(s): {missing}")
    else:
        res.passed(DOMAIN_VERIFY, "verify.route_literals", "VCLVerification.cs stairwell route & UseAt coordinates intact")


def run(root: Path, default_root: Path, res: ResultCollector) -> None:
    _check_compile_harness(root, default_root, res)
    _check_csharp9_syntax(root, res)
    _check_legacy_apis(root, res)
    _check_typo_scan(root, res)
    _check_verify_guards(root, res)

    _check_verification_git_clean(root, res)
    _check_settings_invariants(root, res)
    _check_session_invariants(root, res)
    _check_network_invariants(root, res)
    _check_scene_invariants(root, res)
    _check_verification_route_literals(root, res)
