"""Domain 8 — Static Bug Regressions (comment-stripped, method-scoped, zero false positives)."""

from __future__ import annotations

import re
from pathlib import Path
from typing import List, Optional, Tuple

from common import (
    ResultCollector,
    extract_method_body,
    read_text_utf8,
    strip_comments,
    strip_comments_and_strings,
)

DOMAIN = "D8_StaticRegressions"


def _load(root: Path, rel: str) -> Optional[Tuple[str, str]]:
    p = root / rel
    if not p.is_file():
        return None
    raw = read_text_utf8(p)
    return strip_comments(raw), strip_comments_and_strings(raw)


def _rect_intersect(a: Tuple[float, float, float, float], b: Tuple[float, float, float, float]) -> Optional[Tuple[float, float, float, float]]:
    ax0, ay0, aw, ah = a
    bx0, by0, bw, bh = b
    x0 = max(ax0, bx0)
    y0 = max(ay0, by0)
    x1 = min(ax0 + aw, bx0 + bw)
    y1 = min(ay0 + ah, by0 + bh)
    if x1 > x0 and y1 > y0:
        return (x0, y0, x1, y1)
    return None


def _find_rect_near(body: str, anchor_pattern: str, back: int = 320, fwd: int = 120, prefer_box: bool = False) -> Optional[Tuple[float, float, float, float]]:
    m = re.search(anchor_pattern, body)
    if not m:
        return None
    start = max(0, m.start() - back)
    window = body[start : min(len(body), m.end() + fwd)]
    if prefer_box:
        box_rects = list(re.finditer(r"GUI\.Box\s*\(\s*new\s+Rect\s*\(\s*([\d.]+)f?\s*,\s*([\d.]+)f?\s*,\s*([\d.]+)f?\s*,\s*([\d.]+)f?\s*\)", window))
        if box_rects:
            anchor_in_win = m.start() - start
            before = [r for r in box_rects if r.start() <= anchor_in_win]
            chosen = before[-1] if before else box_rects[0]
            return tuple(float(chosen.group(i)) for i in range(1, 5))
    rects = list(re.finditer(r"new\s+Rect\s*\(\s*([\d.]+)f?\s*,\s*([\d.]+)f?\s*,\s*([\d.]+)f?\s*,\s*([\d.]+)f?\s*\)", window))
    if not rects:
        return None
    anchor_in_win = m.start() - start
    before = [r for r in rects if r.start() <= anchor_in_win]
    chosen = before[-1] if before else rects[0]
    return tuple(float(chosen.group(i)) for i in range(1, 5))


def _check_vcl_motion(root: Path, res: ResultCollector) -> None:
    loaded = _load(root, "Assets/VungCachLy/Runtime/VCLMotion.cs")
    if not loaded:
        res.failed(DOMAIN, "reg.motion_arms", "Missing VCLMotion.cs")
        return
    code, _ = loaded
    draw = extract_method_body(code, r"\bvoid\s+Draw\s*\(")
    if not draw:
        res.failed(DOMAIN, "reg.motion_arms", "Could not locate VCLArms.Draw() method")
        return
    issues = []
    # Bug 1: FP_Idle overwrite after blend (after FP_Push sample)
    push_idx = draw.find('Sample("FP_Push"')
    if push_idx != -1:
        tail = draw[push_idx:]
        if re.search(r'Sample\s*\(\s*"FP_Idle"\s*,\s*1(?:\.0*)?f?\s*,', tail):
            issues.append("FP_Idle overwrite destroys blended arm poses after FP_Push")
    # Bug 2: strength hardcoded to 0
    if re.search(r"\bfloat\s+strength\s*=\s*0(?:\.0*)?f?\s*;", draw):
        issues.append("float strength = 0 zeroes out procedural sway/bob/impact (should honor reduce)")
    elif not re.search(r"\bstrength\b[\s\S]{0,80}\breduce\b|\breduce\b[\s\S]{0,80}\bstrength\b", draw):
        issues.append("procedural strength does not reference 'reduce' parameter")

    if issues:
        res.failed(DOMAIN, "reg.motion_arms", "VCLMotion.cs arm-blend/sway defect(s)", "; ".join(issues))
    else:
        res.passed(DOMAIN, "reg.motion_arms", "VCLMotion.cs preserves blended arm poses and wires reduce-aware sway/bob")


def _check_story_director(root: Path, res: ResultCollector) -> None:
    loaded = _load(root, "Assets/VungCachLy/Runtime/Story/VCLStoryDirector.cs")
    if not loaded:
        res.failed(DOMAIN, "reg.story_director", "Missing VCLStoryDirector.cs")
        return
    code, _ = loaded
    issues = []

    # 1. Fridge one-shot loot guard
    on_int = extract_method_body(code, r"\bvoid\s+OnInteraction\s*\(") or ""
    fridge_m = re.search(r'targetId\s*==\s*"Fridge"[\s\S]{0,260}?AddItem\s*\(\s*VCLItemId\.LonBia', on_int)
    if fridge_m:
        guard_window = on_int[max(0, fridge_m.start() - 260) : fridge_m.end()]
        if not re.search(r"fridgeLooted|wasChecked|wasFridge|CheckedFridge\s*\)|!\s*\w*[Ff]ridge\w*", guard_window) and not re.search(r"bool\s+\w+\s*=\s*Story\.CheckedFridge", on_int):
            issues.append("Fridge loot lacks one-shot guard (infinite LonBia/NuocUong)")

    # 2. ExternalUIActive property
    has_ext_ui = re.search(r"\bbool\s+ExternalUIActive\b", code) is not None
    if not has_ext_ui:
        issues.append("missing ExternalUIActive property")

    # 3. Vietnamese font loading in OnGUI/Awake/Start
    if not re.search(r"Resources\.Load<Font>|VCLMenuFont|BeVietnamPro|BarlowCondensed", code):
        issues.append("does not load Vietnamese font (Resources.Load<Font>)")

    # 4. Per-frame FindAnyObjectByType in Update()
    upd = extract_method_body(code, r"\bvoid\s+Update\s*\(") or ""
    if re.search(r"\bFindAnyObjectByType\s*<", upd):
        issues.append("per-frame FindAnyObjectByType inside Update()")

    if issues:
        res.failed(DOMAIN, "reg.story_director", f"VCLStoryDirector.cs defect(s) ({len(issues)})", "; ".join(issues))
    else:
        res.passed(DOMAIN, "reg.story_director", "VCLStoryDirector.cs clean (one-shot Fridge, ExternalUIActive, VN font, cached refs)")

    # 5. Actual 2D rectangle overlap computation between StoryDirector OnGUI and VCLSession OnGUI
    sess_loaded = _load(root, "Assets/VungCachLy/Runtime/VCLSession.cs")
    sd_ongui = extract_method_body(code, r"\bvoid\s+OnGUI\s*\(") or ""
    ss_ongui = extract_method_body(sess_loaded[0], r"\bvoid\s+OnGUI\s*\(") if sess_loaded else ""
    ss_ongui = ss_ongui or ""

    stats_rect = _find_rect_near(sd_ongui, r"CharacterSpec\.DisplayName|Vũ khí:", back=360, fwd=80, prefer_box=True)
    sub_rect = _find_rect_near(sd_ongui, r"currentLine\.Speaker|currentLine\.Text", back=260, fwd=80, prefer_box=True)
    toast_rect = _find_rect_near(ss_ongui, r",\s*message\s*,", back=120, fwd=40, prefer_box=False) or _find_rect_near(ss_ongui, r"message\b", back=120, fwd=40, prefer_box=False)

    overlaps = []
    if stats_rect and sub_rect:
        ix = _rect_intersect(stats_rect, sub_rect)
        if ix:
            overlaps.append(f"stats{stats_rect}∩subtitle{sub_rect}=[{ix[0]:.0f}..{ix[2]:.0f}]x[{ix[1]:.0f}..{ix[3]:.0f}]")
    if stats_rect and toast_rect:
        ix = _rect_intersect(stats_rect, toast_rect)
        if ix:
            overlaps.append(f"stats{stats_rect}∩toast{toast_rect}=[{ix[0]:.0f}..{ix[2]:.0f}]x[{ix[1]:.0f}..{ix[3]:.0f}]")
    if sub_rect and toast_rect:
        ix = _rect_intersect(sub_rect, toast_rect)
        if ix:
            overlaps.append(f"subtitle{sub_rect}∩toast{toast_rect}=[{ix[0]:.0f}..{ix[2]:.0f}]x[{ix[1]:.0f}..{ix[3]:.0f}]")

    if overlaps and not has_ext_ui:
        res.failed(DOMAIN, "reg.ongui_overlap", "Active legacy OnGUI rectangles overlap (1080x720)", "; ".join(overlaps))
    elif overlaps and has_ext_ui:
        res.warned(DOMAIN, "reg.ongui_overlap", "Legacy OnGUI fallback rects still overlap (yielded when ExternalUIActive=true)", "; ".join(overlaps))
    else:
        res.passed(DOMAIN, "reg.ongui_overlap", "Zero overlapping rects between StoryDirector stats/subtitles and Session toast")


def _check_vertical_slice(root: Path, res: ResultCollector) -> None:
    loaded = _load(root, "Assets/VungCachLy/Runtime/Gameplay/VCLChapter1VerticalSlice.cs")
    if not loaded:
        res.failed(DOMAIN, "reg.vertical_slice", "Missing VCLChapter1VerticalSlice.cs")
        return
    code, _ = loaded
    issues = []

    # 1. GeneratorDoorB1 item grant gated on OpenedGeneratorRoom
    trig = extract_method_body(code, r"\bvoid\s+TriggerSliceInteraction\s*\(") or ""
    gen_m = re.search(r'case\s+"GeneratorDoorB1"\s*:([\s\S]*?)break\s*;', trig)
    if gen_m:
        gblk = gen_m.group(1)
        if "OngHutXang" in gblk and "OpenedGeneratorRoom" not in gblk:
            issues.append("GeneratorDoorB1 grants OngHutXang/CanXangRong without checking OpenedGeneratorRoom")
    else:
        issues.append("GeneratorDoorB1 handler missing")

    # 2. ActivePrompt (VCLPromptState) exposed for all 10 interactables
    if not re.search(r"\bVCLPromptState\s+ActivePrompt\b", code):
        issues.append("missing public VCLPromptState ActivePrompt (10 SliceInteractables invisible to UI)")

    # 3. Peephole0603 XZ horizontal distance + vertical tolerance (not 3D sphere from elevated y=17.95)
    upd = extract_method_body(code, r"\bvoid\s+Update\s*\(") or ""
    if re.search(r"Vector3\.Distance\s*\(\s*pos\s*,\s*it\.position\s*\)", upd):
        issues.append("uses 3D Vector3.Distance(pos, it.position) (Peephole0603 Y=17.95 shrinks horizontal radius to 0.676m)")

    # 4. SiphonBike1/2 partial/blocked feedback & noise cooldown
    siph_m = re.search(r'case\s+"SiphonBike1"\s*:[\s\S]*?case\s+"SiphonBike2"\s*:([\s\S]*?)break\s*;', trig)
    if siph_m:
        sblk = siph_m.group(1)
        if "SiphonedCount == 1" not in sblk and "HasSiphonKit" not in sblk and "else" not in sblk:
            issues.append("SiphonBike1/2 lacks blocked/partial (1/2) player feedback")
    if re.search(r"EmitNoise\s*\(\s*item\.position\s*,\s*VCLStealthRules\.SiphonNoise", upd):
        snoise_m = re.search(r"if\s*\([^{]*SiphonBike1[^{]*\)\s*\{([^}]*)\}", upd)
        if snoise_m and not re.search(r"Cooldown|Timer|Interval|nextSiphon", snoise_m.group(1), flags=re.IGNORECASE):
            issues.append("SiphonBike EmitNoise fires every frame without cooldown")

    # 5. Per-frame FindAnyObjectByType in Update
    if re.search(r"\bFindAnyObjectByType\s*<", upd):
        issues.append("per-frame FindAnyObjectByType inside Update()")

    # 6. Ending stats hook
    if "GetEndingStats" not in code or "OnVerticalSliceCompleted" not in code:
        issues.append("missing GetEndingStats() / OnVerticalSliceCompleted")

    if issues:
        res.failed(DOMAIN, "reg.vertical_slice", f"VCLChapter1VerticalSlice.cs defect(s) ({len(issues)})", "; ".join(issues))
    else:
        res.passed(DOMAIN, "reg.vertical_slice", "VCLChapter1VerticalSlice.cs clean (Generator gate, ActivePrompt, XZ dist, feedback, cooldown, ending hook)")


def _check_vcl_player(root: Path, res: ResultCollector) -> None:
    loaded = _load(root, "Assets/VungCachLy/Runtime/VCLPlayer.cs")
    if not loaded:
        res.failed(DOMAIN, "reg.player", "Missing VCLPlayer.cs")
        return
    code, _ = loaded
    issues = []

    # 1. TPS melee allowed (no && !thirdPerson gating TryMeleeAttack)
    if re.search(r"&&\s*!thirdPerson\s*\)\s*\{?\s*(?:arms\.TryPush\(\);\s*)?TryMeleeAttack\s*\(", code):
        issues.append("TryMeleeAttack blocked in TPS (&& !thirdPerson)")

    # 2. CharacterSpec speeds & HearingBonus wired
    if "CharacterSpec.WalkSpeed" not in code or "CharacterSpec.RunSpeed" not in code:
        issues.append("CharacterSpec.WalkSpeed/RunSpeed not wired")
    if "HearingBonus" not in code:
        issues.append("CharacterSpec.HearingBonus not referenced")

    # 3. Melee SphereCast not mask ~0
    melee = extract_method_body(code, r"\b(?:bool|void)\s+TryMeleeAttack\s*\(") or ""
    if re.search(r"Physics\.SphereCast\s*\([^;]*,\s*~0\s*,", melee):
        issues.append("melee SphereCast uses ~0 mask (hits Layer 8 Player/self)")

    # 4. UseWater / drink hotkey wired
    if "UseWater" not in code and "TryDrinkWater" not in code:
        issues.append("no UseWater / drink hotkey wired")

    # 5. Downed / bleedout / revive state
    missing_down = [sym for sym in ("IsDowned", "BleedoutRemaining", "ReviveProgress") if sym not in code]
    if missing_down:
        issues.append(f"missing downed/revive state: {', '.join(missing_down)}")

    if issues:
        res.failed(DOMAIN, "reg.player", f"VCLPlayer.cs defect(s) ({len(issues)})", "; ".join(issues))
    else:
        res.passed(DOMAIN, "reg.player", "VCLPlayer.cs clean (TPS melee, CharacterSpec, filtered hit mask, UseWater, downed/revive)")


def _check_zombie_controller(root: Path, res: ResultCollector) -> None:
    loaded = _load(root, "Assets/VungCachLy/Runtime/Gameplay/VCLZombieController.cs")
    if not loaded:
        res.failed(DOMAIN, "reg.zombie_controller", "Missing VCLZombieController.cs")
        return
    code, _ = loaded
    issues = []

    if re.search(r"transform\.position\s*\+=", code) and "CharacterController" not in code:
        issues.append("uses raw transform.position += wall-ghosting without CharacterController")

    emit = extract_method_body(code, r"\bvoid\s+EmitNoise\s*\(") or ""
    if emit and not re.search(r"Abs\s*\([^)]*\.y\s*-\s*[^)]*\.y\s*\)", emit):
        issues.append("EmitNoise lacks floor-height |dy| filter (leaks noise across F6/F4/B1)")

    upd = extract_method_body(code, r"\bvoid\s+Update\s*\(") or ""
    if re.search(r"FindAnyObjectByType\s*<\s*VCLAtmosphereController\s*>", upd):
        issues.append("per-frame FindAnyObjectByType<VCLAtmosphereController> inside Update()")

    if issues:
        res.failed(DOMAIN, "reg.zombie_controller", f"VCLZombieController.cs defect(s) ({len(issues)})", "; ".join(issues))
    else:
        res.passed(DOMAIN, "reg.zombie_controller", "VCLZombieController.cs clean (CharacterController, floor-aware noise, cached atmo)")


def _check_companion_ai(root: Path, res: ResultCollector) -> None:
    loaded = _load(root, "Assets/VungCachLy/Runtime/Gameplay/VCLCompanionAI.cs")
    if not loaded:
        res.failed(DOMAIN, "reg.companion_ai", "Missing VCLCompanionAI.cs")
        return
    code, _ = loaded
    sess_loaded = _load(root, "Assets/VungCachLy/Runtime/VCLSession.cs")
    sess_code = sess_loaded[0] if sess_loaded else ""
    issues = []

    # Disconnect recovery: check OnPlayerConnection uses session.Authoritative OR host clears Online = false on disconnect
    on_pc = extract_method_body(code, r"\bvoid\s+OnPlayerConnection\s*\(") or code
    uses_auth = "session.Authoritative" in on_pc
    disc_block_m = re.search(r'if\s*\(\s*network\.server\s*&&\s*text\s*==\s*"DISCONNECTED"\s*\)\s*\{([^}]*)\}', sess_code)
    host_clears_online = bool(disc_block_m and re.search(r"\bOnline\s*=\s*false", disc_block_m.group(1)))
    if re.search(r"!session\.Online\b", on_pc) and not uses_auth and not host_clears_online:
        issues.append("disconnect recovery blocked (OnPlayerConnection checks !session.Online while host never clears Online)")

    if not re.search(r"Raycast|SphereCast|obstacle|steer|whisker", code, flags=re.IGNORECASE):
        issues.append("missing obstacle/steering check")

    missing_coop = []
    if "crouching" not in code:
        missing_coop.append("crouch sync")
    if "flashlight" not in code.lower():
        missing_coop.append("flashlight sync")
    if "revive" not in code.lower() and "IsDowned" not in code:
        missing_coop.append("revive")
    if "warning" not in code.lower() and "zombie" not in code.lower():
        missing_coop.append("zombie warning")
    if missing_coop:
        issues.append("missing companion features: " + ", ".join(missing_coop))

    if issues:
        res.failed(DOMAIN, "reg.companion_ai", f"VCLCompanionAI.cs defect(s) ({len(issues)})", "; ".join(issues))
    else:
        res.passed(DOMAIN, "reg.companion_ai", "VCLCompanionAI.cs clean (disconnect recovery, steering, crouch/flashlight/revive/warning)")


def _check_settings_menu(root: Path, res: ResultCollector) -> None:
    loaded = _load(root, "Assets/VungCachLy/Runtime/VCLSettingsMenu.cs")
    if not loaded:
        res.failed(DOMAIN, "reg.settings_menu", "Missing VCLSettingsMenu.cs")
        return
    code, _ = loaded
    issues = []

    if re.search(r"settings\.SetSensitivity\s*\(", code):
        issues.append("calls settings.SetSensitivity(...) directly inside menu (bypasses Draft/Cancel/Apply)")
    if not re.search(r"\bbool\s+ExternalUIActive\b", code):
        issues.append("missing ExternalUIActive handoff property")
    # 5-bus audio controls
    bus_hits = sum(1 for b in ("SFX", "Music", "Ambience", "Voice") if b.lower() in code.lower())
    if bus_hits < 4:
        issues.append(f"missing 5-bus audio controls ({bus_hits}/4 extra buses referenced)")
    # Updated keybind help beyond basic 5 keys
    if not re.search(r"Tab|Inventory|Túi|Crouch|Khom|Hồi máu|Ném", code):
        issues.append("keybind help outdated (lists only basic WASD/Shift/E/V/Esc)")

    if issues:
        res.failed(DOMAIN, "reg.settings_menu", f"VCLSettingsMenu.cs defect(s) ({len(issues)})", "; ".join(issues))
    else:
        res.passed(DOMAIN, "reg.settings_menu", "VCLSettingsMenu.cs clean (Draft sensitivity, ExternalUIActive, 5-bus audio, updated keybinds)")


def _check_manager_modules(root: Path, res: ResultCollector) -> None:
    missing = []
    if not (root / "Assets" / "VungCachLy" / "Runtime" / "UI").is_dir() or not list((root / "Assets" / "VungCachLy" / "Runtime" / "UI").glob("*VCLUIManager*.cs")):
        missing.append("VCLUIManager (Runtime/UI/)")
    sess = _load(root, "Assets/VungCachLy/Runtime/VCLSession.cs")
    if not sess or not re.search(r"\bbool\s+ExternalUIActive\b", sess[0]):
        missing.append("VCLSession.ExternalUIActive")
    if not (root / "Assets" / "VungCachLy" / "Runtime" / "Audio").is_dir() or not list((root / "Assets" / "VungCachLy" / "Runtime" / "Audio").glob("*VCLAudioManager*.cs")):
        missing.append("VCLAudioManager (Runtime/Audio/)")
    if not (root / "Assets" / "VungCachLy" / "Runtime" / "Save").is_dir() or not list((root / "Assets" / "VungCachLy" / "Runtime" / "Save").glob("*VCLSaveManager*.cs")):
        missing.append("VCLSaveManager (Runtime/Save/)")

    if missing:
        res.failed(DOMAIN, "reg.runtime_managers", f"Missing {len(missing)} planned manager/hook deliverable(s)", ", ".join(missing))
    else:
        res.passed(DOMAIN, "reg.runtime_managers", "VCLUIManager, VCLSession.ExternalUIActive, VCLAudioManager, and VCLSaveManager all present")


def _check_atmo_rain_controller(root: Path, res: ResultCollector) -> None:
    atmo = _load(root, "Assets/VungCachLy/Runtime/VCLAtmosphereController.cs")
    if not atmo:
        res.failed(DOMAIN, "reg.atmosphere", "Missing VCLAtmosphereController.cs")
    else:
        code, _ = atmo
        upd = extract_method_body(code, r"\bvoid\s+Update\s*\(") or ""
        set_fl = extract_method_body(code, r"\bvoid\s+SetFlashlight\s*\(") or ""
        issues = []
        if "Playing" not in upd or "Paused" not in upd:
            issues.append("Update() missing session.Playing/Paused guards")
        if "battery" not in set_fl.lower() and "flashlightBattery" not in code:
            issues.append("flashlight enable lacks battery == 0 guard")
        if "PrimitiveType.Cylinder" in code:
            issues.append("flashlight beam still uses untapered PrimitiveType.Cylinder")
        if issues:
            res.failed(DOMAIN, "reg.atmosphere", f"VCLAtmosphereController.cs defect(s) ({len(issues)})", "; ".join(issues))
        else:
            res.passed(DOMAIN, "reg.atmosphere", "VCLAtmosphereController.cs clean (Playing/Paused, battery guard, tapered cone)")

    rain = _load(root, "Assets/VungCachLy/Runtime/VCLRainSystem.cs")
    if not rain:
        res.failed(DOMAIN, "reg.rain", "Missing VCLRainSystem.cs")
    else:
        code, _ = rain
        has_cutoff = bool(re.search(r"pos\.y\s*[<>]|position\.y\s*[<>]|basement|interior|underRoof|floorCutoff", code, flags=re.IGNORECASE))
        if not has_cutoff:
            res.failed(DOMAIN, "reg.rain", "VCLRainSystem.cs lacks floor-height/interior cutoff (would rain in Basement B1)")
        else:
            res.passed(DOMAIN, "reg.rain", "VCLRainSystem.cs includes floor-height/interior cutoff")

    cc = _load(root, "Assets/VungCachLy/Editor/VCLControllerChecks.cs")
    if not cc:
        res.failed(DOMAIN, "reg.controller_checks_eye", "Missing VCLControllerChecks.cs")
    else:
        code, _ = cc
        if re.search(r"Vector3\.up\s*\*\s*1\.61f", code):
            res.failed(DOMAIN, "reg.controller_checks_eye", "VCLControllerChecks.cs still hardcodes 1.61f (mismatches Thien.StandEyeOffset=1.65f by 4cm > 3cm tol)")
        else:
            res.passed(DOMAIN, "reg.controller_checks_eye", "VCLControllerChecks.cs aligned with StandEyeOffset (no 1.61f mismatch)")


def _check_home_visual_upgrade(root: Path, res: ResultCollector) -> None:
    loaded = _load(root, "Assets/VungCachLy/Editor/VCLHomeVisualUpgrade.cs")
    if not loaded:
        res.failed(DOMAIN, "reg.home_visual_upgrade", "Missing VCLHomeVisualUpgrade.cs")
        return
    code, _ = loaded
    issues = []

    if '"Vữa"' not in code:
        issues.append('missing "Vữa" plaster selector (misses Hien-Nam-Optimized.glb plaster)')
    if re.search(r'Contains\("Sảnh"\)\s*&&\s*[\w.]*Contains\("sàn"\)', code):
        issues.append('broken 0-hit hallway selector Contains("Sảnh") && Contains("sàn")')
    elif not re.search(r"Sàn • 16|Sàn quanh giếng thang|Gạch hành lang|SM_HN_Hall", code):
        issues.append("hallway tile selector does not match actual Hien-Nam-Optimized.glb floor names")

    # Blackout light completeness
    if re.search(r'StartsWith\("HallLight_6"\)', code):
        issues.append('hallLights only matches HallLight_6 (misses HallLight_1..5/7..10)')
    if "Balcony wall light" not in code:
        issues.append('interiorLights misses "Balcony wall light"')
    desk_idx = code.find('"IT_DeskWarmFill"')
    balc_idx = code.find('"BalconyCoolBounce"')
    assign_idx = code.find("atmo.interiorLights =")
    if assign_idx != -1 and (desk_idx > assign_idx or balc_idx > assign_idx):
        # Check if later appended/reassigned after creation
        after_tail = code[max(desk_idx, balc_idx) :]
        if "interiorLights" not in after_tail:
            issues.append("IT_DeskWarmFill / BalconyCoolBounce created AFTER atmo.interiorLights assignment")

    if '"_OcclusionMap"' not in code:
        issues.append("MakePbrMat does not bind _OcclusionMap")

    # Selective MeshCollider on BasementB1
    mc_m = re.search(r"foreach\s*\(\s*var\s+\w+\s+in\s+inst\.GetComponentsInChildren<MeshFilter>[\s\S]{0,360}?AddComponent<MeshCollider>", code)
    if mc_m and not re.search(r"Puddle|Marking|Decal|Blinker|MEP|Sign", mc_m.group(0), flags=re.IGNORECASE):
        issues.append("indiscriminate MeshCollider added to all B1 meshes (includes puddles/markings/signs)")

    # Planar overlay Y check (must not float +39mm above hallway Y=16.400)
    fy_m = re.search(r"const\s+float\s+FloorY\s*=\s*([\d.]+)f?\s*;", code)
    if fy_m and float(fy_m.group(1)) >= 16.430 and "16.404" not in code and "16.400" not in code:
        issues.append(f"planar FloorY={fy_m.group(1)} (+0.004 overlay floats ~39mm above hallway slab Y=16.400)")

    # Non-capsule zombies (match method declaration, not call site!)
    sz = extract_method_body(code, r"\bstatic\s+\w+\s+SpawnZombie\s*\(") or extract_method_body(code, r"\bVCLZombieController\s+SpawnZombie\s*\(") or ""
    if "PrimitiveType.Capsule" in sz:
        issues.append("SpawnZombie still uses PrimitiveType.Capsule placeholders")

    # Single idempotent InstallAll()
    if not re.search(r"\bpublic\s+static\s+void\s+InstallAll\s*\(", code):
        issues.append("missing single idempotent InstallAll() method")

    if issues:
        res.failed(DOMAIN, "reg.home_visual_upgrade", f"VCLHomeVisualUpgrade.cs defect(s) ({len(issues)})", "; ".join(issues))
    else:
        res.passed(DOMAIN, "reg.home_visual_upgrade", "VCLHomeVisualUpgrade.cs clean (selectors, blackout lights, _OcclusionMap, selective collider, planar Y, zombie GLBs, InstallAll)")


def run(root: Path, res: ResultCollector) -> None:
    _check_vcl_motion(root, res)
    _check_story_director(root, res)
    _check_vertical_slice(root, res)
    _check_vcl_player(root, res)
    _check_zombie_controller(root, res)
    _check_companion_ai(root, res)
    _check_settings_menu(root, res)
    _check_manager_modules(root, res)
    _check_atmo_rain_controller(root, res)
    _check_home_visual_upgrade(root, res)
