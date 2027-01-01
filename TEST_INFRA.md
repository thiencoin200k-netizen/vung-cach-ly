# TEST_INFRA — Vùng Cách Ly Unity 6 E2E Test Infrastructure

## 1. Purpose & Design Philosophy
`Tools/VCLE2E/` provides a deterministic, opaque-box, zero-Unity-Editor End-to-End (E2E) verification suite for **Vùng Cách Ly** (Unity 6 `6000.6.11f1`, URP `17.6.0`, Input System `1.20.1`, glTFast `6.21.0`). Every check evaluates live repository artifacts, binary formats, HLSL/C# source semantics, Unity YAML assets, or a compiled C# 9 simulation against `Assets/VungCachLy/Runtime/Core/*.cs`.

- **No Unity Editor / Blender / `node_modules` dependency:** Pure Python 3.12 stdlib + `PIL` (`Pillow`), plus `.NET` (`net8.0`, `LangVersion=9.0`).
- **Zero false positives by construction:** Comment-stripped / string-stripped lexers for C# and HLSL, negative YAML anchor support, Unity `\uXXXX`/`\xXX` escape decoding, full column-major 4×4 TRS/matrix GLB recursion, per-triangle SAT intersection with interpolated stair-flight Y, `dist_pt_to_aabb`, and exact SFNT `cmap` Format 4 + Format 12 parsing.
- **Honest status semantics:**
  - `PASS`: Artifact/code/simulation genuinely meets the Phase 1 contract.
  - `FAIL`: Real defect or missing required Phase 1 deliverable (forces exit code `1`).
  - `WARN`: Strictly non-blocking advisory note (e.g., `KHR_materials_emissive_strength` balance note, visual clutter with no attached collider, non-git `--root`, or legacy `OnGUI` fallback overlap gated behind `ExternalUIActive`).

## 2. Execution Commands

| Use Case | Command |
|---|---|
| Full suite (Domains 1–8) | `python3 Tools/VCLE2E/run_e2e.py` |
| Full suite with JSON report | `python3 Tools/VCLE2E/run_e2e.py --json path/to/report.json` |
| Isolated test against another repo/temp copy | `python3 Tools/VCLE2E/run_e2e.py --root /path/to/repo_copy` |
| Standalone C# 9 simulation harness | `dotnet run --project Tools/VCLE2E/E2ESim --nologo` |
| Standalone simulation with JSON | `dotnet run --project Tools/VCLE2E/E2ESim --nologo -- --json /tmp/sim.json` |

- Exit code is `0` when `FAILED == 0`, and `1` whenever `FAILED > 0` (no silent failures).
- When `--root <path>` differs from the real repo root, both `E2ESim` and `Tools/VCLCompileCheck` redirect `BaseIntermediateOutputPath` and `BaseOutputPath` into a temporary directory and pass `-p:RepoRoot=<path>` to `E2ESim.csproj`, so the real repo is never mutated.

## 3. Suite Architecture (`Tools/VCLE2E/`)

```text
Tools/VCLE2E/
├── run_e2e.py                 # CLI runner (--root, --json), Domains 1–8 orchestration & report formatter
├── common.py                  # ResultCollector, C#/HLSL comment+string lexer, brace extractor, YAML & escape helpers
├── checks_assets.py           # Domain 1: Assets/.meta, TagManager, GraphicsSettings, EditorBuildSettings, node_modules, .gitignore
├── checks_code.py             # Domain 2: VCLCompileCheck, C# 9 syntax, legacy APIs, building-name typo, --verify-* guards
│                              # Domain 3: Sacred VCLVerification* invariants, VCLSettings/VCLSession/VCLNetwork/ChapterOne.unity YAML
├── checks_glb.py              # Domain 4: Pure-Python GLB v2 parser, 4×4 TRS recursion, Room0405/B1 spatial proofs,
│                              #           per-triangle stairwell SAT, SliceInteractable dist_pt_to_aabb, char/weapon GLBs
├── checks_shaders.py          # Domain 5: 5 URP HLSL shaders, VCLPlanarReflection, PC_Renderer, SampleSceneProfile, PC_RPAsset
├── checks_media.py            # Domain 6: WAV RIFF/PCM/RMS/clipping/Hz, UI PNG alpha/dims/variance, SFNT 134/134 VN fonts
├── checks_regressions.py      # Domain 8: Method-scoped static regressions & actual 2D OnGUI rectangle intersection math
└── E2ESim/
    ├── E2ESim.csproj          # net8.0, LangVersion=9.0, Nullable=disable, ImplicitUsings=disable, -p:RepoRoot=...
    ├── Program.cs             # SimCollector & JSON/text output runner
    ├── ScenariosCore.cs       # Direct typed opaque-box simulations of VCLCharacterSpecs/WeaponCatalog/CombatLogic/StoryChapterOne
    └── ScenariosContracts.cs  # Reflection-based behavioral tests for M1 Core contracts (compiles before & after M1)
```

## 4. Known Baseline vs. Phase 1 Target

- **Baseline (pre-M1–M6):** Missing deliverables (e.g. `Tools/VCLCompileCheck`, Layer 8–10 names, `m_AlwaysIncludedShaders`, `My-*`/`BaSau`/zombie/weapon GLBs, M4 44.1 kHz WAVs/UI PNGs/OFL fonts, M1 Core contracts, M2 shader/URP upgrades, M5/M6 runtime managers & UI) and known bugs (B1 soft-lock, unreachable `SiphonKit`, `VCLZombieBrain.Alert`/decay, `VCLMotion` `FP_Idle`/`strength=0`, overlapping `OnGUI` rects, `HIỂN NAM` typo, `1.61f` mismatch, `VCLHomeVisualUpgrade` selector/blackout/collider/planar-Y bugs, `Room0405` & `B1_ExitRamp` spatial overlaps) honestly report `FAIL`.
- **Phase 1 Final Target:** `python3 Tools/VCLE2E/run_e2e.py` exits `0` with `0 FAILED` across all 8 domains.

## 5. Sacred Verification Invariants Protected (Domain 3)
1. `VCLVerification.cs` and `VCLVerification.Home.cs` are strictly unmodified (`git diff --exit-code`), preserving stairwell route literals and `UseAt` coordinates.
2. CLI `--verify-solo`, `--verify-host`, `--verify-client`, `--verify-settings`, `--verify-home` auto-disable all 11 runtime systems (`VCLVerticalSliceBootstrap`, `VCLChapter1VerticalSlice`, `VCLCompanionAI`, `VCLStoryDirector`, `VCLAtmosphereController`, `VCLPlanarReflection`, `VCLRainSystem`, `VCLPostFXDirector`, `VCLParticles`, `VCLAudioManager`, `VCLUIManager`).
3. `VCLSettings.cs`: `fov = 78`, `sensitivity = .14f`, `volume = .8f`, `PrefKey = "VCL.Settings.v1"`.
4. `VCLSession.cs`: spawns P1 `-4.95f` / P2 `-4.15f`, `16.5f`, `20.52f`, `yaw = 50`, `layer = 8`, `interactionLayers = 1`, `interactionReach = 2.35f`, `Time.timeScale = Paused && !Online ? 0 : 1`.
5. `VCLNetwork.cs`: TCP `Port = 28760`.
6. `ChapterOne.unity`: exact `11` `isDoor: 1` doors (excluding `StairDoor06`), keys `LightSwitch`, `Tap`, `Computer` (`"Bản tin Cần Thơ"` decoded from Unity `\uXXXX`/`\xXX` escapes), `Parcels`.
7. Zero misspelled building-name occurrences (`HIỂN NAM` → always `HIÊN NAM`) across `Assets/`, `Docs/`, and `Tools/`.

## 6. Feature #1–#28 → Tier 1–4 Coverage Matrix

- **Tier 1 (Category-Partition):** Equivalence classes of valid/invalid inputs, asset types, modes, and contracts.
- **Tier 2 (Boundary Value Analysis — BVA):** Thresholds, caps, tolerances, null/empty/full/max boundaries.
- **Tier 3 (Pairwise Combinations):** Cross-product interactions (state × environment, branch × checkpoint, weapon × zombie).
- **Tier 4 (Real-World End-to-End Scenarios):** Multi-step user journeys, spatial geometry pipelines, and cross-file contracts.

| # | Feature (`PROJECT.md`) | Tier 1 — Category-Partition | Tier 2 — BVA Edges | Tier 3 — Pairwise Combinations | Tier 4 — Real-World E2E Scenarios | Automated Checks (`Domain:id`) |
|---|---|---|---|---|---|---|
| 1 | C# 9 Stub Compile-Check Harness | Valid C# 9 vs C# 10+ syntax (`namespace;`, `global using`, `required`, `"""`, `= [`), legacy APIs | Empty string/comment-only triggers ignored; `InputSystem` vs `UnityEngine.Input.` | Runtime + Editor + E2ESim `.cs` × `net8.0`/`LangVersion=9.0` | Full `dotnet run --project Tools/VCLCompileCheck` compile pass | `D2_CodeCompile:compile.harness`, `syntax.csharp9`, `api.no_legacy` |
| 2 | `.meta` Determinism & Orphan Cleanup | Files, folders (`folderAsset: yes`), valid/malformed `.meta`, orphan `.meta` | `fileFormatVersion: 2`, exact 32-hex lowercase GUID, 0 duplicates, 0 orphans | `.gitignore` × build outputs (`Tools/.cache/`, `bin/`, `obj/`, `__pycache__/`, `node_modules/`) | Repo-wide `.meta` integrity audit + pruned `node_modules` walk | `D1_AssetsMeta:meta.*`, `repo.no_node_modules`, `repo.gitignore` |
| 3 | Layer Tags & Always-Included Shaders | Built-in vs user layers; built-in vs custom shader GUIDs | Exact indices 8=`Player`, 9=`Zombie`, 10=`Interactable` (blank `- ` preserved) | 5 custom `.shader.meta` GUIDs + `Particles/Unlit` × `m_AlwaysIncludedShaders` | Unity player shader stripping & physics layer resolution check | `D1_AssetsMeta:project.tagmanager_layers`, `project.always_included_shaders`, `project.build_settings` |
| 4 | Story B1 Soft-Lock & SiphonKit Fixes | `MetVictim0405` true/false; `GeneratorDoorB1` open vs auto-grant | `SiphonedCount` duplicate safety (`1` not `2`); `StartingBatteryPercent` `55f` vs `100f` | Room 0405 skipped × B1 entry; Bà Sáu branch × Generator unlock/pry | Full playthroughs (Accept & Refuse), B1 anti-soft-lock, explicit `SiphonKit` step | `D7_E2ESim:sim.story_playthrough_*`, `sim.b1_anti_softlock`, `sim.siphonkit_explicit` |
| 5 | Pure-C# Core Contracts | Existing 4 Core types vs planned 6 M1 contracts (`VCLSaveState`, `VCLAudioCatalog`, `VCLKeybinds`, `VCLNetworkProtocol`, `VCLHudViewModel`, `VCLFirearmSpec`) | `UseBattery` empty/partial/full/clamp (`0..1` vs `0..100`); `MaxLoadoutConsumables=3` (`0/2/3/4`); `planarSpeed` `0.24` vs `0.25` | 2×2 vision (blackout/lit × flashlight/dark); `LonBia` priority (`2.8/2.81`, `3.2/3.21`); 6 weapons durability exhaustion | Full combat-stealth-distraction lifecycle, `Alert` reachability, `Chase`/`Attack` `Tick(dt)` decay, 6-beat checkpoint roundtrip | `D7_E2ESim:sim.*`, `contract.*` |
| 6 | URP 17 Shaders Fix & Upgrade | All 5 HLSL shaders; texture vs scalar `Properties` | `pow(base, exp)` `eps > 0` guard vs `0.0`/negative overshoot; `Cull Back` vs `Off` | Multi-floor planar Y (F6/B1) × UV Y-flip (`UNITY_UV_STARTS_AT_TOP`); general-axis wet glass | `PC_Renderer.asset` `FullScreenPassRendererFeature` → `.mat` → `VCLVolumetricFog.shader.meta` chain | `D5_ShadersPostFX:shaders.*`, `shader.*`, `urp.pc_renderer_fog`, `urp.pc_rpasset` |
| 7 | ACES Post-FX & Dynamic Mood | `Tonemapping` & `Bloom` YAML docs (with negative `fileID` anchors) | `mode == 2` (ACES); Bloom `threshold = 1.1 ± 0.05`, `intensity = 0.10 ± 0.03` | `active: 1` × override values; `m_RequireDepthTexture: 1` × `m_UseSRPBatcher: 1` | End-to-end URP volume profile & depth-texture pipeline check | `D5_ShadersPostFX:postfx.sample_profile`, `urp.pc_rpasset` |
| 8 | Planar Reflection & Rain/Particles | Device types (`Null` vs GPU), quality tiers (`0` vs `>0`), CLI verify mode | Floor plane Y F6 (`16.404`/`16.434`) vs B1 (`-3.393`); interior cutoff | `GL.invertCulling` × `GL.GetGPUProjectionMatrix` × multi-floor switching | Floor 6 wet terrace/hallway → B1 puddle reflection & dry interior rain cutoff | `D5_ShadersPostFX:planar.script`, `D8_StaticRegressions:reg.rain`, `D2_CodeCompile:verify.auto_disable_guards` |
| 9 | Atmosphere Blackout & Tapered Flashlight | Playing/Paused/Menu states; battery `0` vs `>0`; Cylinder vs tapered cone | `battery == 0` blocks enable; blackout dims interior/hall lights | `HallLight_1..10` × `IT_DeskWarmFill` × `BalconyCoolBounce` × `Balcony wall light` | Night 2 blackout transition with flashlight exhaustion & `--verify-*` auto-disable | `D8_StaticRegressions:reg.atmosphere`, `reg.home_visual_upgrade`, `D2_CodeCompile:verify.auto_disable_guards` |
| 10 | Idempotent Editor Baker & Runtime Bootstrap | `VCLHomeVisualUpgrade` selectors, colliders, zombie spawner, `InstallAll()` | Planar overlay offset vs F6 hallway `Y=16.400` (not +39 mm floating) | Selective `MeshCollider` (excludes puddles/markings/signs) × `_OcclusionMap` binding | Single idempotent `InstallAll()` bake + `VCLVerticalSliceBootstrap` `--verify-*` guard | `D8_StaticRegressions:reg.home_visual_upgrade`, `D2_CodeCompile:verify.auto_disable_guards` |
| 11 | Apartment 0603 & F6 Visual Upgrade GLB | Binary GLB v2 chunks, images/buffers embedded vs external URI | `NORMAL` present on 100% prims; `TEXCOORD_0` on 100% textured prims | `KHR_materials_emissive_strength` advisory × ACES bloom | Per-triangle SAT stairwell route clearance on `Home0603-VisualUpgrade.glb` | `D4_GLBSpatial:glb.integrity`, `glb.emissive_strength`, `spatial.stairwell_vu` |
| 12 | Room 0405 & Basement B1 Spatial Fixes | `Room0405` slab/interior vs F4 slabs, facade glass, louvers; `B1_StairEntry`; `B1_ExitRamp` | Coplanar Y tol `0.02 m`; stair gap `<= 0.25 m`; `dist_pt_to_aabb <= radius` | `Chapter1-BasementB1.glb` × `Hien-Nam-Optimized.glb` full 4×4 TRS hierarchy | Walk path from 0603 → Stairwell → 0405 → B1 → H08 → Siphon → ExitRamp | `D4_GLBSpatial:spatial.room0405_clearance`, `spatial.b1_stair_connect`, `spatial.b1_exit_ramp`, `spatial.stairwell_b1`, `spatial.slice_coords` |
| 13 | Distinct Mỹ & Zombie 3D Models + Bà Sáu | Rigged characters (`Thien`, `My`, 3 zombies) & `BaSau-Silhouette.glb` | `Thien` height `[1.60, 1.95]`, `My` `[1.38, 1.68]`; skins `>= 1`, clips `>= 5/6` (zombies `>= 4`) | Body + FPS arms pairing per character; GLB integrity × textured UVs | Non-capsule zombie spawning & full cast asset readiness | `D4_GLBSpatial:char.*`, `D8_StaticRegressions:reg.home_visual_upgrade` |
| 14 | 3D Weapon & Pickup Models | 5 melee weapons + 8 key/consumable/distraction pickups (13 GLBs) | Non-corrupt GLB v2, embedded textures, normals & UVs present | Weapon IDs in `VCLWeaponCatalog` × GLB assets on disk | Pickup/equip visual asset completeness for full Ch. 1 | `D4_GLBSpatial:weapons.glbs` |
| 15 | 5-Channel Audio Manager & Footstep Surfaces | `VCLAudioBus` (`Master`, `SFX`, `Music`, `Ambience`, `Voice`); `VCLAudioManager` | Cooldowns `>= 0`; `--verify-*` mute guard | 5 buses × 18+ core event IDs × 5-bus Settings menu sliders | Cross-module `VCLAudioCatalog` → `VCLAudioManager` → `VCLSettingsMenu` check | `D7_E2ESim:contract.audio_catalog`, `D8_StaticRegressions:reg.runtime_managers`, `reg.settings_menu`, `D2_CodeCompile:verify.auto_disable_guards` |
| 16 | Horror/Combat/Story/B1/UI WAV Library | RIFF/WAVE PCM (`1`) or float (`3`), chunk-safe parsing; preserved `Audio/Home` vs M4 WAVs | `duration > 0.02s`, `RMS > 1e-4`, clipping `< 5%`; Home `22050 Hz` vs M4 `44100/48000 Hz` | 9 preserved Home WAVs × 17 required M4 SFX categories | Full horror soundscape coverage from rain/blackout to siphon/H08/UI | `D6_AudioUIFonts:audio.wav_integrity`, `audio.home_preserved`, `audio.m4_categories` |
| 17 | UI Icons, Masks, Portraits & Brand Lockup | PNG magic, RGBA alpha channel, non-flat pixel variance | Icons/portraits `>= 256×256`, vignettes/masks `>= 512`, non-zero alpha | 6 weapons + 9 item families + logo + peephole/vignette + Thiên/Mỹ portraits | Full HUD/Inventory/Peephole/Menu visual asset audit | `D6_AudioUIFonts:ui.icons_dir`, `ui.png_quality`, `ui.required_assets` |
| 18 | OFL Vietnamese Fonts | TrueType (`0x00010000`) & OTF (`OTTO`); `cmap` Format 4 & Format 12 | **134/134** Vietnamese diacritics + **95/95** printable ASCII (`0` missing) | `VCLMenuFont.ttf` fallback preserved × OFL `Be Vietnam Pro` & `Barlow Condensed` (not proprietary Segoe UI) | Complete Vietnamese typography coverage across all UI screens | `D6_AudioUIFonts:fonts.legacy_fallback`, `fonts.ofl_vn` |
| 19 | FPS Arms Motion & Player Mechanics | FPS vs TPS melee; `UseHealing`/`UseWater`/`UseBattery`; downed/revive state | `VCLMotion` `strength` bound to `reduce`; stamina/HP clamp at `0` & `Max` | `CharacterSpec.WalkSpeed/RunSpeed/HearingBonus` × melee hit mask (excludes Layer 8) | Smooth FPS arms blend + TPS combat + survival loop | `D8_StaticRegressions:reg.motion_arms`, `reg.player`, `D7_E2ESim:sim.character_specs`, `sim.consumables_bva` |
| 20 | Collision-Aware Zombies & Smart Companion Mỹ | `CharacterController` vs raw `transform.position +=`; floor-aware vs 3D noise | Cross-floor `|dy|` filter (F6 `16.4` vs F4 `10.3` = `6.1 m`); disconnect recovery | `session.Authoritative` × steering × crouch/flashlight/revive/warning | Zombie stealth/patrol/chase/decay & co-op AI takeover on disconnect | `D8_StaticRegressions:reg.zombie_controller`, `reg.companion_ai`, `D7_E2ESim:sim.zombie_*` |
| 21 | Vertical Slice & Story Bugfixes/Staging | 10 `SliceInteractable` IDs; `Fridge` one-shot loot; `GeneratorDoorB1` gate | `Peephole0603` XZ dist (not 3D sphere `0.676 m`); siphon noise cooldown | `OpenedGeneratorRoom` × item grant; partial/blocked siphon feedback | Full 0603 → B1 gameplay loop with zero infinite loot / invisible prompts / frame spikes | `D8_StaticRegressions:reg.story_director`, `reg.vertical_slice`, `D4_GLBSpatial:spatial.siphon_props_linked` |
| 22 | Expanded Co-op Network & Atomic Checkpoint Save | `VCLNetworkProtocol` versioned fields; `VCLSaveManager` & `VCLSaveState` | TCP `Port = 28760`; JSON roundtrip preserves exact ints/floats/bools | `HIỂN NAM` zero-hit scan × `VCLCheckpointData` reload edge cases | Multi-beat JSON save/load & full co-op sync contract check | `D3_SacredVerify:verify.network_port`, `D2_CodeCompile:typo.hien_nam`, `D7_E2ESim:contract.network_protocol`, `contract.save_state`, `sim.checkpoint_roundtrip`, `D8_StaticRegressions:reg.runtime_managers` |
| 23 | Main Menu, Co-op Lobby & Cinematic Camera | `VCLUIManager` + `VCLSession.ExternalUIActive` + `VCLScreenState` (12 screens) | `--verify-*` auto-disable guard on `VCLUIManager` | Responsive layout validator × `1920×1080`, `1366×768`, `1024×768` | Clean handoff from legacy boxes to Vietnamese dark-horror uGUI shell | `D7_E2ESim:contract.hud_viewmodel`, `D8_StaticRegressions:reg.runtime_managers`, `D2_CodeCompile:verify.auto_disable_guards` |
| 24 | Expanded Settings Menu & Bugfixes | Draft vs immediate `SetSensitivity`; 5-bus audio sliders; keybind conflict check | `fov = 78` default; `sensitivity = .14f`; `volume = .8f`; `PrefKey` | Duplicate binding (`Journal`=`E` vs `Interact`=`E`) × conflict detection × JSON roundtrip | Settings open/edit/cancel/apply/revert workflow without mutating prefs prematurely | `D8_StaticRegressions:reg.settings_menu`, `D7_E2ESim:contract.keybinds`, `D3_SacredVerify:verify.settings_defaults`, `D2_CodeCompile:typo.hien_nam` |
| 25 | Minimalist Diegetic HUD & Unified Prompts | `VCLPromptState` fields; legacy `OnGUI` vs `VCLUIManager` (`ExternalUIActive`) | Actual 2D AABB rect intersection (`stats ∩ subtitle`, `stats ∩ toast`, `subtitle ∩ toast`) | `ActivePrompt` × all 10 `SliceInteractable`s; VN font loading | Zero overlapping HUD elements across 3 target resolutions | `D8_StaticRegressions:reg.ongui_overlap`, `reg.story_director`, `reg.vertical_slice`, `D7_E2ESim:contract.hud_viewmodel` |
| 26 | Inventory, Journal/Map, Peephole & Overlays | `VCLScreenState` overlays (`Inventory`, `Journal`, `Map`, `Peephole`, `Paused`, `GameOver`, `Ending`, `Loading`) | `Ending` stats DTO & `OnVerticalSliceCompleted` hook; `VCLControllerChecks` `1.65f` eye alignment | `Peephole0603` XZ trigger × `Peephole` overlay asset (`>=512px`) | Complete overlay screen coverage from pause/inventory to Ending Stats | `D7_E2ESim:contract.hud_viewmodel`, `D8_StaticRegressions:reg.vertical_slice`, `reg.controller_checks_eye`, `D6_AudioUIFonts:ui.required_assets` |
| 27 | E2E Requirement-Driven Test Suite (Tiers 1–4) | 8 verification domains + JSON/CLI outputs | Exit code `1` on `FAIL > 0`, `0` on `0 FAIL` | `--root` isolation test without mutating live repo | Self-contained verification suite (`TEST_INFRA.md` + `TEST_READY.md` + `Tools/VCLE2E/`) | `run_e2e.py` (Domains 1–8) |
| 28 | Final Integration & Tier-5 Adversarial Hardening | Whole-project cross-check across M1–M6 | 0 FAIL, 0 orphan `.meta`, 0 missing shaders/GLBs/WAVs/fonts/icons | All sacred invariants + all Core/contract/static/spatial gates simultaneously green | Final pre-Jan-9 Unity 6 vertical slice readiness gate | Full `python3 Tools/VCLE2E/run_e2e.py` exit `0` |
