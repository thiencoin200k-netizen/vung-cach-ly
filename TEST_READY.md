# TEST_READY — Vùng Cách Ly E2E Baseline Snapshot

**Command:** `python3 Tools/VCLE2E/run_e2e.py`  
**Optional JSON:** `python3 Tools/VCLE2E/run_e2e.py --json /tmp/vcl_e2e_snapshot.json`  
**Root:** `/home/antigravity/thiencoin200k-netizen/vung-cach-ly`  
**Timestamp (UTC):** `2027-01-01T05:44:55Z`  
**Elapsed:** `12.85s`  
**Exit Code:** `1` (expected — fails honestly on remaining in-progress/planned M1–M6 gaps & defects)  
**Totals:** **`47 PASSED, 37 FAILED, 2 WARNED`**

> This suite is fully operational, crash-free (zero Python tracebacks, zero unhandled exceptions), and calibrated against real artifacts with zero false positives. Every `FAIL` below represents a genuine current gap or defect pending M1 finalization / M2–M6 delivery. **Phase 1 Final Milestone (`PROJECT.md` #28) drives `python3 Tools/VCLE2E/run_e2e.py` to exit `0` (`0 FAILED`).**

## Domain-by-Domain Baseline Summary

| Domain | PASS | FAIL | WARN | Key Findings |
|---|---:|---:|---:|---|
| `D1_AssetsMeta` | 6 | 3 | 0 | 499 unique GUIDs, 0 orphans, Layer 8/9/10 & `EditorBuildSettings` OK, 0 `node_modules`. FAIL: 28 missing `.meta` (new M3/M4 files awaiting final sync), `Particles/Unlit` absent from `GraphicsSettings.m_AlwaysIncludedShaders`, `node_modules/` missing from `.gitignore`. |
| `D2_CodeCompile` | 2 | 3 | 0 | All 38 `.cs` files C# 9 clean, 0 legacy `Input`/`FindObject(s)OfType` usages. FAIL: `Tools/VCLCompileCheck` exit 1 (`VCLAtmosphereController.cs(68,51): CS1503`), building-name typo in 2 files (`VCLSession.cs:368`, `VCLSettingsMenu.cs:84`), 5 missing + 3 unguarded `--verify-*` systems (`3/11` OK). |
| `D3_SacredVerify` | 6 | 0 | 0 | `VCLVerification*.cs` unmodified vs git HEAD; `VCLSettings`, `VCLSession`, `VCLNetwork` (`28760`), `ChapterOne.unity` (exact `11` doors + `Bản tin Cần Thơ`), and stairwell/UseAt literals all intact. |
| `D4_GLBSpatial` | 7 | 7 | 2 | All 27 GLB v2 files valid, `Thien-*` rigged, all 13 weapon/pickup GLBs present, `Home0603-VisualUpgrade.glb` & `Chapter1-BasementB1.glb` clear of stairwell route (per-triangle SAT, interpolated Y), 6 B1 `SliceInteractable`s within `dist_pt_to_aabb`. FAIL: missing `My-v1-SoftMotion.glb`, `My-FPS-Arms.glb`, `BaSau-Silhouette.glb`, 3 zombie archetypes; `Room0405` coplanar/glass/louver overlaps; `B1_StairEntry` `1.958m` gap; `B1_ExitRamp` capped by ground slabs. WARN: `KHR_materials_emissive_strength`, unlinked `B1_Jerrycan`/`B1_SiphonHose`. |
| `D5_ShadersPostFX` | 2 | 10 | 0 | All 5 HLSL shaders present, `PC_RPAsset.asset` DepthTexture+SRPBatcher OK. FAIL: `VCLPlanarFloorOverlay` missing `UNITY_UV_STARTS_AT_TOP`, multi-floor Y, and `UnityPerMaterial` CBUFFER; `VCLWetWindowGlass` ±X axis; `VCLVolumetricBeam` `Cull Off`/no depth fade; `VCLVolumetricFog` blocky noise & `_BaseHeight=16.435`; 6 NaN-risk `pow()` calls; `VCLPlanarReflection.cs` missing 4 guards; `PC_Renderer.asset` missing `FullScreenPassRendererFeature`; `SampleSceneProfile.asset` Tonemapping/Bloom off target. |
| `D6_AudioUIFonts` | 6 | 1 | 0 | All 73 WAVs valid (9 preserved `Audio/Home/*.wav` + all 17 M4 SFX categories at 44.1/48 kHz), 16 UI PNGs valid, `VCLMenuFont.ttf` + 8 OFL VN fonts (`Be Vietnam Pro` + `Barlow Condensed`) cover 134/134 VN & 95/95 ASCII. FAIL: missing vignette/peephole & Thiên/Mỹ portraits under `Textures/UI/`. |
| `D7_E2ESim` | 18 | 0 | 0 | **100% green** (live M1 Core landed during test authoring!): Bà Sáu Accept & Refuse full playthroughs, B1 anti-soft-lock, explicit `SiphonKit` step, 6-beat checkpoint roundtrip, 6 weapons durability exhaustion, consumables cap/healing/water BVA, noise/vision/distraction priority BVA, `Alert` reachability, `Chase`/`Attack` `Tick(dt)` decay, `VCLCharacterSpec`, `UseBattery`, `VCLFirearmSpec` (2 firearms gated OFF in Ch. 1), `VCLSaveState` (19 top / 74 deep members), `VCLAudioCatalog` (5 buses, 45 events), `VCLKeybinds`, `VCLNetworkProtocol`, `VCLHudViewModel` (12 screens, `1920×1080`/`1366×768`/`1024×768`). |
| `D8_StaticRegressions` | 0 | 13 | 0 | Honestly catches all pre-M2/M5/M6 defects: `VCLMotion` (`FP_Idle`/`strength=0`), `VCLStoryDirector` (infinite Fridge, `ExternalUIActive`, VN font, `FindAnyObjectByType`), active `OnGUI` rect overlaps (`stats∩subtitle=[185..377]×[626..660]`, `stats∩toast`, `subtitle∩toast`), `VCLChapter1VerticalSlice` (7), `VCLPlayer` (6), `VCLZombieController` (3), `VCLCompanionAI` (3 incl. disconnect recovery), `VCLSettingsMenu` (4), missing `VCLUIManager`/`VCLSession.ExternalUIActive`/`VCLAudioManager`/`VCLSaveManager`, `VCLAtmosphereController` (3), `VCLRainSystem` cutoff, `VCLControllerChecks` `1.61f`, `VCLHomeVisualUpgrade` (10). |

## Exact Snapshot Output (Verbatim)

```text
[D1_AssetsMeta] PASS=6 FAIL=3 WARN=0
  FAIL meta.missing: 28 asset/folder entries missing .meta files
  PASS meta.orphans: No orphan .meta files under Assets/
  PASS meta.duplicate_guids: All 499 GUIDs are unique
  PASS meta.format: All .meta files have fileFormatVersion: 2 and valid lowercase 32-hex GUIDs
  PASS project.tagmanager_layers: TagManager layers 8=Player, 9=Zombie, 10=Interactable configured
  FAIL project.always_included_shaders: Missing 1 shader(s) from GraphicsSettings.m_AlwaysIncludedShaders
       -> Universal Render Pipeline/Particles/Unlit (guid 0406db5a14f94604a8c57ccfbc9f3b46 or package shader ref absent)
  PASS project.build_settings: ChapterOne.unity is present and enabled in EditorBuildSettings.asset
  PASS repo.no_node_modules: Zero node_modules directories inside repo
  FAIL repo.gitignore: .gitignore missing 1 required ignore pattern(s)
       -> node_modules/

[D2_CodeCompile] PASS=2 FAIL=3 WARN=0
  FAIL compile.harness: Tools/VCLCompileCheck failed (exit 1)
       -> Assets/VungCachLy/Runtime/VCLAtmosphereController.cs(68,51): error CS1503: Argument 1: cannot convert from 'int' to 'string'
  PASS syntax.csharp9: All 38 .cs files are clean of scanned C# 10+ syntax
  PASS api.no_legacy: Zero legacy Input/FindObject(s)OfType usages across 35 .cs files
  FAIL typo.hien_nam: Found 2 file(s) with misspelled building name
       -> Assets/VungCachLy/Runtime/VCLSession.cs:368, Assets/VungCachLy/Runtime/VCLSettingsMenu.cs:84
  FAIL verify.auto_disable_guards: 5 missing system(s), 3 unguarded system(s) (3/11 OK)

[D3_SacredVerify] PASS=6 FAIL=0 WARN=0
  PASS verify.files_unmodified: VCLVerification.cs and VCLVerification.Home.cs are unmodified vs git HEAD
  PASS verify.settings_defaults: VCLSettings defaults intact (fov=78, sens=0.14, vol=0.8, PrefKey=VCL.Settings.v1)
  PASS verify.session_invariants: VCLSession spawn/yaw/layer/reach/timeScale invariants intact
  PASS verify.network_port: VCLNetwork TCP Port = 28760 intact
  PASS verify.scene_doors_props: ChapterOne.unity has exact 11 doors (excl. StairDoor06), 4 required props, Computer='Bản tin Cần Thơ' (69 total interactables)
  PASS verify.route_literals: VCLVerification.cs stairwell route & UseAt coordinates intact

[D4_GLBSpatial] PASS=7 FAIL=7 WARN=2
  PASS glb.integrity: All 27 GLB v2 files valid (0 external URIs, 0 missing NORMAL, 0 textured missing TEXCOORD_0)
  WARN glb.emissive_strength: Active GLBs use KHR_materials_emissive_strength (verify glTFast/ACES bloom balance)
  PASS char.thien_body: Thien-v3-SoftMotion.glb: 1 skin(s), 6 animation clip(s), height=1.76m
  PASS char.thien_arms: Thien-FPS-Arms.glb: 1 skin(s), 5 animation clip(s)
  FAIL char.my_body / char.my_arms / char.basau / char.zombies
  PASS weapons.glbs: All 13 weapon/pickup GLBs present
  FAIL spatial.room0405_clearance / spatial.b1_stair_connect / spatial.b1_exit_ramp
  PASS spatial.stairwell_b1 / spatial.stairwell_vu / spatial.slice_coords
  WARN spatial.siphon_props_linked

[D5_ShadersPostFX] PASS=2 FAIL=10 WARN=0
  PASS shaders.presence / urp.pc_rpasset
  FAIL shader.planar_uv_flip / shader.planar_multifloor / shader.wet_glass_axis / shader.volumetric_beam / shader.volumetric_fog / shaders.srp_batcher_cbuffer / shaders.pow_nan_safety / planar.script / urp.pc_renderer_fog / postfx.sample_profile

[D6_AudioUIFonts] PASS=6 FAIL=1 WARN=0
  PASS audio.wav_integrity (73 WAVs) / audio.home_preserved (9) / audio.m4_categories (17) / ui.png_quality (16 PNGs) / fonts.legacy_fallback / fonts.ofl_vn (8 font files)
  FAIL ui.required_assets: Missing vignette/peephole, portraits(thien/my)

[D7_E2ESim] PASS=18 FAIL=0 WARN=0
  PASS sim.story_playthrough_accept / sim.story_playthrough_refuse / sim.b1_anti_softlock / sim.siphonkit_explicit / sim.checkpoint_roundtrip / sim.weapons_durability / sim.consumables_bva / sim.stealth_vision_distraction / sim.zombie_alert_reachable / sim.zombie_tick_decay / sim.character_specs
  PASS contract.use_battery / contract.firearm_spec / contract.save_state / contract.audio_catalog / contract.keybinds / contract.network_protocol / contract.hud_viewmodel

[D8_StaticRegressions] PASS=0 FAIL=13 WARN=0
  FAIL reg.motion_arms / reg.story_director / reg.ongui_overlap / reg.vertical_slice / reg.player / reg.zombie_controller / reg.companion_ai / reg.settings_menu / reg.runtime_managers / reg.atmosphere / reg.rain / reg.controller_checks_eye / reg.home_visual_upgrade

TOTAL: 47 PASSED, 37 FAILED, 2 WARNED (12.85s)
```

## Isolation Verification (`--root`)
Verified `python3 Tools/VCLE2E/run_e2e.py --root <empty_tmpdir> --json <tmp>/out.json`:
- `ISO_EXIT=1`, `HAS_TRACEBACK=False`, `TOTAL: 3 PASSED, 49 FAILED, 1 WARNED (3.78s)`.
- Real repo files and `E2ESim/{bin,obj}` are left untouched via temp MSBuild `BaseIntermediateOutputPath` / `BaseOutputPath` redirection.
