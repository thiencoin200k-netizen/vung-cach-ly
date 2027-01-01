"""Domain 5 — URP 17 Shaders, Planar Reflection, PC_Renderer, SampleSceneProfile & PC_RPAsset."""

from __future__ import annotations

import re
from pathlib import Path
from typing import List, Optional, Tuple

from common import (
    ResultCollector,
    extract_brace_block,
    find_shader_guids,
    line_of,
    parse_meta_guid,
    parse_unity_yaml_docs,
    read_text_utf8,
    strip_comments,
    summarize_list,
)

DOMAIN = "D5_ShadersPostFX"

EXPECTED_SHADERS = [
    "VCLOvercastSky",
    "VCLPlanarFloorOverlay",
    "VCLWetWindowGlass",
    "VCLVolumetricBeam",
    "VCLVolumetricFog",
]


def _extract_properties_scalars(shader_code: str) -> List[str]:
    """Return non-texture property names declared inside Shader Properties { ... }."""
    m = re.search(r"\bProperties\s*\{", shader_code)
    if not m:
        return []
    blk = extract_brace_block(shader_code, m.end() - 1)
    if not blk:
        return []
    scalars: List[str] = []
    # Match: _PropName ("Label", Type) = default
    prop_re = re.compile(r"^\s*(_\w+)\s*\([^)]*,\s*([A-Za-z0-9]+)(?:\([^)]*\))?\s*\)", flags=re.MULTILINE)
    for pm in prop_re.finditer(blk):
        name, ptype = pm.group(1), pm.group(2).lower()
        if ptype in ("2d", "3d", "cube", "2darray", "cubearray"):
            continue
        scalars.append(name)
    return scalars


def _extract_pow_first_args(code: str) -> List[Tuple[int, str]]:
    """Extract (line_number, first_arg) for every pow(...) call using balanced parens."""
    results: List[Tuple[int, str]] = []
    for m in re.finditer(r"\bpow\s*\(", code):
        start = m.end()
        depth = 1
        i = start
        comma_idx = -1
        while i < len(code) and depth > 0:
            c = code[i]
            if c == "(":
                depth += 1
            elif c == ")":
                depth -= 1
            elif c == "," and depth == 1 and comma_idx == -1:
                comma_idx = i
            i += 1
        if comma_idx != -1:
            results.append((line_of(code, m.start()), code[start:comma_idx].strip()))
    return results


def _has_positive_max_guard(arg: str) -> bool:
    for m in re.finditer(r"\bmax\s*\(", arg):
        # Parse top-level args inside max(...)
        start = m.end()
        depth = 1
        parts: List[str] = []
        buf_start = start
        i = start
        while i < len(arg) and depth > 0:
            c = arg[i]
            if c == "(":
                depth += 1
            elif c == ")":
                depth -= 1
                if depth == 0:
                    parts.append(arg[buf_start:i].strip())
            elif c == "," and depth == 1:
                parts.append(arg[buf_start:i].strip())
                buf_start = i + 1
            i += 1
        for p in parts:
            # Check positive numeric literal like 1e-4, 0.0001, 1e-5f, 0.001h
            cleaned = p.rstrip("fFhH")
            try:
                if float(cleaned) > 0.0:
                    return True
            except ValueError:
                pass
    return False


def _audit_shaders(root: Path, res: ResultCollector) -> None:
    shader_dir = root / "Assets" / "VungCachLy" / "Shaders"
    if not shader_dir.is_dir():
        res.failed(DOMAIN, "shaders.presence", "Missing Assets/VungCachLy/Shaders/ directory")
        return

    missing = [f"{s}.shader" for s in EXPECTED_SHADERS if not (shader_dir / f"{s}.shader").is_file()]
    if missing:
        res.failed(DOMAIN, "shaders.presence", f"Missing shader file(s): {', '.join(missing)}")
    else:
        res.passed(DOMAIN, "shaders.presence", "All 5 custom HLSL shaders present")

    cbuffer_issues: List[str] = []
    pow_issues: List[str] = []

    for sh_name in EXPECTED_SHADERS:
        p = shader_dir / f"{sh_name}.shader"
        if not p.is_file():
            continue
        code = strip_comments(read_text_utf8(p))

        # 1. SRP Batcher CBUFFER_START(UnityPerMaterial)
        scalars = _extract_properties_scalars(code)
        cb_m = re.search(r"CBUFFER_START\s*\(\s*UnityPerMaterial\s*\)([\s\S]*?)CBUFFER_END", code)
        if not cb_m:
            cbuffer_issues.append(f"{sh_name}: missing CBUFFER_START(UnityPerMaterial) (props: {scalars})")
        else:
            cb_body = cb_m.group(1)
            uncovered = [s for s in scalars if not re.search(rf"\b{re.escape(s)}\b", cb_body)]
            if uncovered:
                cbuffer_issues.append(f"{sh_name}: props outside UnityPerMaterial CBUFFER: {uncovered}")

        # 2. pow(base, exp) NaN safety
        for ln, arg in _extract_pow_first_args(code):
            if _has_positive_max_guard(arg):
                continue
            if "saturate(" in arg or "clamp(" in arg:
                pow_issues.append(f"{sh_name}:{ln} pow({arg}, ...) can reach 0.0 without max(..., eps>0)")
            else:
                pow_issues.append(f"{sh_name}:{ln} pow({arg}, ...) unguarded base (negative/zero NaN risk)")

        # 3. Shader-specific checks
        if sh_name == "VCLPlanarFloorOverlay":
            uv_flip_ok = "UNITY_UV_STARTS_AT_TOP" in code or "_ProjectionParams.x" in code
            if uv_flip_ok:
                res.passed(DOMAIN, "shader.planar_uv_flip", "VCLPlanarFloorOverlay handles UV Y-flip (UNITY_UV_STARTS_AT_TOP / _ProjectionParams)")
            else:
                res.failed(DOMAIN, "shader.planar_uv_flip", "VCLPlanarFloorOverlay missing UNITY_UV_STARTS_AT_TOP / _ProjectionParams Y-flip handling")

            multi_floor_ok = bool(re.search(r"_FloorY|worldPos\.y|\.wp\.y|i\.wp\.y|-3\.", code)) and (
                "b1" in code.lower() or "puddle" in code.lower() or "_PlaneY" in code or "_FloorY" in code
            )
            if multi_floor_ok:
                res.passed(DOMAIN, "shader.planar_multifloor", "VCLPlanarFloorOverlay supports multi-floor (F6 + B1) Y handling")
            else:
                res.failed(DOMAIN, "shader.planar_multifloor", "VCLPlanarFloorOverlay hardcoded to Floor 6 XZ mask only (no B1/multi-floor Y support)")

        elif sh_name == "VCLWetWindowGlass":
            axis_hardcoded = bool(re.search(r"float2\s*\(\s*[\w.]*wp\.z\s*,\s*[\w.]*wp\.y\s*\)", code)) or bool(
                re.search(r"float3\s*\(\s*0(?:\.0)?\s*,\s*n1\.y\s*\+\s*n2\.y\s*,\s*n1\.x\s*\+\s*n2\.x\s*\)", code)
            )
            if axis_hardcoded:
                res.failed(DOMAIN, "shader.wet_glass_axis", "VCLWetWindowGlass hardcodes ±X normal axis (wp.z, wp.y / float3(0,...))")
            else:
                res.passed(DOMAIN, "shader.wet_glass_axis", "VCLWetWindowGlass uses general-axis projection/normal mapping")

        elif sh_name == "VCLVolumetricBeam":
            cull_back = re.search(r"\bCull\s+Back\b", code) is not None
            cull_off = re.search(r"\bCull\s+Off\b", code) is not None
            depth_fade = "SampleSceneDepth" in code
            issues = []
            if not cull_back or cull_off:
                issues.append("expected 'Cull Back' (found Cull Off)" if cull_off else "missing explicit 'Cull Back'")
            if not depth_fade:
                issues.append("missing SampleSceneDepth soft depth fade")
            if issues:
                res.failed(DOMAIN, "shader.volumetric_beam", "VCLVolumetricBeam missing culling/depth-fade upgrade", "; ".join(issues))
            else:
                res.passed(DOMAIN, "shader.volumetric_beam", "VCLVolumetricBeam uses Cull Back + SampleSceneDepth soft depth fade")

        elif sh_name == "VCLVolumetricFog":
            blocky_noise = re.search(r"floor\s*\(\s*p\s*\*\s*0?\.5\b", code) is not None
            issues = []
            if blocky_noise:
                issues.append("blocky floor(p * 0.5...) voxel noise still present")
            if re.search(r'_BaseHeight\s*\([^)]*\)\s*=\s*16\.435\b', code) and not re.search(r"_VCLFogBaseHeight|_WorldSpaceCameraPos\.y|ro\.y\s*[-+]", code):
                # Also allow if runtime controller sets _BaseHeight dynamically
                atmo_cs = root / "Assets" / "VungCachLy" / "Runtime" / "VCLAtmosphereController.cs"
                postfx_cs = root / "Assets" / "VungCachLy" / "Runtime" / "VCLPostFXDirector.cs"
                dyn_set = any(
                    f.is_file() and "_BaseHeight" in strip_comments(read_text_utf8(f))
                    for f in (atmo_cs, postfx_cs)
                )
                if not dyn_set:
                    issues.append("hardcoded _BaseHeight = 16.435 (no dynamic multi-floor fog height)")
            if issues:
                res.failed(DOMAIN, "shader.volumetric_fog", "VCLVolumetricFog visual/height defect(s)", "; ".join(issues))
            else:
                res.passed(DOMAIN, "shader.volumetric_fog", "VCLVolumetricFog uses smooth noise and dynamic floor height")

    if cbuffer_issues:
        res.failed(DOMAIN, "shaders.srp_batcher_cbuffer", f"SRP Batcher CBUFFER issues in {len(cbuffer_issues)} shader(s)", "; ".join(cbuffer_issues))
    else:
        res.passed(DOMAIN, "shaders.srp_batcher_cbuffer", "All 5 shaders wrap non-texture properties in CBUFFER_START(UnityPerMaterial)")

    if pow_issues:
        res.failed(DOMAIN, "shaders.pow_nan_safety", f"Found {len(pow_issues)} NaN-risk pow() call(s)", summarize_list(pow_issues, 8))
    else:
        res.passed(DOMAIN, "shaders.pow_nan_safety", "All pow() calls use positive max(..., eps) base guards")


def _audit_planar_reflection_cs(root: Path, res: ResultCollector) -> None:
    p = root / "Assets" / "VungCachLy" / "Runtime" / "VCLPlanarReflection.cs"
    if not p.is_file():
        res.failed(DOMAIN, "planar.script", "Missing VCLPlanarReflection.cs")
        return
    code = strip_comments(read_text_utf8(p))
    checks = {
        "GL.invertCulling": "GL.invertCulling" in code,
        "GL.GetGPUProjectionMatrix": "GL.GetGPUProjectionMatrix" in code,
        "quality==0": re.search(r"quality\s*==\s*0", code) is not None,
        "GraphicsDeviceType.Null": "GraphicsDeviceType.Null" in code,
        "--verify-": "--verify-" in code,
        "multi_floor_switch": bool(re.search(r"-3\.\d+|b1FloorY|floorY\s*=\s*[^1]", code, flags=re.IGNORECASE)) or len(re.findall(r"\bfloorY\s*=", code)) >= 2,
    }
    missing = [k for k, ok in checks.items() if not ok]
    if missing:
        res.failed(DOMAIN, "planar.script", f"VCLPlanarReflection.cs missing {len(missing)} requirement(s)", ", ".join(missing))
    else:
        res.passed(DOMAIN, "planar.script", "VCLPlanarReflection.cs has invertCulling, GPU proj matrix, quality/Null/verify guards, and F6/B1 switching")


def _find_mat_shader_guid(root: Path, mat_guid: str) -> Optional[str]:
    mat_root = root / "Assets" / "VungCachLy"
    if not mat_root.is_dir():
        return None
    for meta in mat_root.rglob("*.mat.meta"):
        if parse_meta_guid(meta) == mat_guid:
            mat_path = meta.with_name(meta.name[:-5])
            if mat_path.is_file():
                mt = read_text_utf8(mat_path)
                sm = re.search(r"m_Shader:\s*\{[^}]*guid:\s*([0-9a-f]{32})", mt)
                return sm.group(1) if sm else None
    return None


def _audit_pc_renderer(root: Path, res: ResultCollector) -> None:
    p = root / "Assets" / "Settings" / "PC_Renderer.asset"
    if not p.is_file():
        res.failed(DOMAIN, "urp.pc_renderer_fog", "Missing Assets/Settings/PC_Renderer.asset")
        return
    txt = read_text_utf8(p)
    docs = {fid: body for _cid, fid, body in parse_unity_yaml_docs(txt)}

    # Collect referenced m_RendererFeatures fileIDs
    feat_ids = re.findall(r"m_RendererFeatures:([\s\S]*?)(?:\n\s*[a-zA-Z_]\w*:|\Z)", txt)
    ids: List[str] = []
    if feat_ids:
        ids = re.findall(r"fileID:\s*(-?\d+)", feat_ids[0])

    fog_guid = find_shader_guids(root).get("VCLVolumetricFog")
    found_feature = False
    issues: List[str] = []
    for fid in ids:
        body = docs.get(fid, "")
        if "FullScreenPassRendererFeature" in body or "passMaterial:" in body:
            found_feature = True
            active_m = re.search(r"^\s*m_Active:\s*(\d+)", body, flags=re.MULTILINE)
            if not active_m or active_m.group(1) != "1":
                issues.append(f"feature {fid} not active (m_Active != 1)")
            mat_m = re.search(r"passMaterial:\s*\{[^}]*guid:\s*([0-9a-f]{32})", body)
            if not mat_m:
                issues.append(f"feature {fid} passMaterial missing guid")
            else:
                sh_guid = _find_mat_shader_guid(root, mat_m.group(1))
                if not fog_guid:
                    issues.append("VCLVolumetricFog.shader.meta missing GUID")
                elif sh_guid != fog_guid:
                    issues.append(f"passMaterial shader guid {sh_guid} != VCLVolumetricFog guid {fog_guid}")

    if not found_feature:
        res.failed(DOMAIN, "urp.pc_renderer_fog", "PC_Renderer.asset missing FullScreenPassRendererFeature for VCLVolumetricFog")
    elif issues:
        res.failed(DOMAIN, "urp.pc_renderer_fog", "PC_Renderer.asset FullScreenPassRendererFeature misconfigured", "; ".join(issues))
    else:
        res.passed(DOMAIN, "urp.pc_renderer_fog", "PC_Renderer.asset wires active FullScreenPassRendererFeature to VCLVolumetricFog")


def _extract_param_value(body: str, param: str) -> Optional[float]:
    # Matches:
    #   mode:
    #     m_OverrideState: 1
    #     m_Value: 2
    m = re.search(rf"^\s*{re.escape(param)}:\s*\n(?:\s+m_OverrideState:\s*\d+\s*\n)?\s+m_Value:\s*(-?[\d.]+)", body, flags=re.MULTILINE)
    if m:
        return float(m.group(1))
    return None


def _audit_sample_scene_profile(root: Path, res: ResultCollector) -> None:
    p = root / "Assets" / "Settings" / "SampleSceneProfile.asset"
    if not p.is_file():
        res.failed(DOMAIN, "postfx.sample_profile", "Missing Assets/Settings/SampleSceneProfile.asset")
        return
    docs = parse_unity_yaml_docs(read_text_utf8(p))
    tm_body = ""
    bloom_body = ""
    for _cid, _fid, body in docs:
        if re.search(r"m_Name:\s*Tonemapping", body) or re.search(r"^\s*acesPreset:", body, flags=re.MULTILINE):
            tm_body = body
        if re.search(r"m_Name:\s*Bloom", body) or re.search(r"^\s*highQualityFiltering:", body, flags=re.MULTILINE):
            bloom_body = body

    issues: List[str] = []
    if not tm_body:
        issues.append("Tonemapping component not found")
    else:
        act = re.search(r"^\s*active:\s*(\d+)", tm_body, flags=re.MULTILINE)
        mode = _extract_param_value(tm_body, "mode")
        if not act or act.group(1) != "1":
            issues.append("Tonemapping not active")
        if mode is None or int(round(mode)) != 2:
            issues.append(f"Tonemapping mode={mode} (expected 2 = ACES)")

    if not bloom_body:
        issues.append("Bloom component not found")
    else:
        act = re.search(r"^\s*active:\s*(\d+)", bloom_body, flags=re.MULTILINE)
        thr = _extract_param_value(bloom_body, "threshold")
        inten = _extract_param_value(bloom_body, "intensity")
        if not act or act.group(1) != "1":
            issues.append("Bloom not active")
        if thr is None or abs(thr - 1.1) > 0.05:
            issues.append(f"Bloom threshold={thr} (expected 1.1 ± 0.05)")
        if inten is None or abs(inten - 0.10) > 0.03:
            issues.append(f"Bloom intensity={inten} (expected 0.10 ± 0.03)")

    if issues:
        res.failed(DOMAIN, "postfx.sample_profile", "SampleSceneProfile.asset post-FX settings off target", "; ".join(issues))
    else:
        res.passed(DOMAIN, "postfx.sample_profile", "SampleSceneProfile.asset matches ACES (mode=2), Bloom threshold≈1.1, intensity≈0.10")


def _audit_pc_rpasset(root: Path, res: ResultCollector) -> None:
    p = root / "Assets" / "Settings" / "PC_RPAsset.asset"
    if not p.is_file():
        res.failed(DOMAIN, "urp.pc_rpasset", "Missing Assets/Settings/PC_RPAsset.asset")
        return
    txt = read_text_utf8(p)
    depth_ok = re.search(r"^\s*m_RequireDepthTexture:\s*1\s*$", txt, flags=re.MULTILINE) is not None
    srp_ok = re.search(r"^\s*m_UseSRPBatcher:\s*1\s*$", txt, flags=re.MULTILINE) is not None
    bad = []
    if not depth_ok:
        bad.append("m_RequireDepthTexture != 1")
    if not srp_ok:
        bad.append("m_UseSRPBatcher != 1")
    if bad:
        res.failed(DOMAIN, "urp.pc_rpasset", "PC_RPAsset.asset misconfigured", ", ".join(bad))
    else:
        res.passed(DOMAIN, "urp.pc_rpasset", "PC_RPAsset.asset has m_RequireDepthTexture=1 and m_UseSRPBatcher=1")


def run(root: Path, res: ResultCollector) -> None:
    _audit_shaders(root, res)
    _audit_planar_reflection_cs(root, res)
    _audit_pc_renderer(root, res)
    _audit_sample_scene_profile(root, res)
    _audit_pc_rpasset(root, res)
