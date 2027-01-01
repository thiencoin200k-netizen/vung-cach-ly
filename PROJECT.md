# Project: Vùng Cách Ly — Unity 6 Vertical Slice

## Vision & Target
Deliver a complete, cohesive, high-quality **Unity 6 (`6000.6.11f1`, URP `17.6.0`, Input System `1.20.1`, glTFast `6.21.0`)** 2-player co-op survival horror vertical slice set in Cần Thơ, Vietnam (2030) — **Thiên** (1.77 m, eye 1.65 m) & **Mỹ** (1.53 m, eye 1.42 m), Hybrid Solo AI Mỹ / Co-op 2-player Takeover — playable end-to-end from **Main Menu → Apartment 0603 (3 shelter beats) → Floor 6 Hallway → Stairwell Blackout → Room 0405 (Floor 4) → Basement B1 parking garage (`Y = -3.40`, siphon fuel → refuel `H08` → `ExitRamp`) → Ending Stats**.

- **100% focus on the main Unity 6 repo.** Do NOT modify or continue `vung_cach_ly_3d_preview.html`.
- **Visual bar:** Match or exceed the approved preview (warm/cool chiaroscuro, high-res PBR textures, planar floor/puddle reflections, wet raindrop glass, volumetric flashlight & fog, blackout contrast, glowing Vietnamese screens & emerald PCCC EXIT signs, overcast rainy Cần Thơ skyline, articulated characters/zombies/weapons).
- **Environment constraint:** No Unity Editor on this VM (**Blender 4.0.2 headless** supported via `apt` for brand-new character/hero modeling & Cycles baking). Strict **C# 9**, verified via `Tools/VCLTests` + `Tools/VCLCompileCheck` + `Tools/VCLE2E` + Blender renders / headless GLB inspection + static Unity/URP/shader/audio/font/`.meta` audits.
- **Keep `node_modules` OUT of the Unity repo.** (`THREE_NM=/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/a193a90d-e9c8-4f2d-8930-9c2d9f5f9ca6/scratch/vcl3d/node_modules`)

---

## Architecture

```
                         ┌──────────────────────────────┐
                         │  Runtime/Core/ (Pure C# 9)   │  M1 (0 Unity deps; VCLTests)
                         │ Specs, Weapons, Firearms*,   │
                         │ Combat/Stealth, Story, Save, │
                         │ AudioCatalog, HudViewModel,  │
                         │ Keybinds, NetworkProtocol    │
                         └──────────────┬───────────────┘
        ┌───────────────────┬───────────┴──────────┬──────────────────────┐
        ▼                   ▼                      ▼                      ▼
┌──────────────┐   ┌────────────────┐   ┌──────────────────┐   ┌─────────────────┐
│ M2 Rendering │   │ M4 Audio & UI  │   │ M5 Gameplay, AI, │   │ M6 Vietnamese   │
│ Shaders (5), │   │ Assets + 5-bus │   │ Player, Combat,  │   │ UI/UX/GUI +     │
│ PostFX, VFX, │   │ AudioManager,  │   │ Co-op, Story,    │   │ Settings Menu   │
│ PlanarRefl,  │   │ OFL VN Fonts,  │   │ SaveManager,     │   │ (uGUI Canvas,   │
│ Rain, Atmo,  │   │ 256px Icons    │   │ Bootstrap hooks  │   │ zero overlap)   │
│ Editor Bake  │   └────────────────┘   └──────────────────┘   └─────────────────┘
└──────┬───────┘                                ▲
       │        ┌───────────────────────┐       │
       └───────►│ M3 3D GLBs & PBR Maps │───────┘
                │ Home0603, Room0405+B1,│
                │ My, 3 Zombies, BaSau, │
                │ Weapons & Pickups     │
                └───────────────────────┘
```
*(`VCLFirearmSpec` is an optional extensible interface gated OFF in Chapter 1 per Master Plan lore.)*

### Dual-Path Scene Wiring (Safe Without Unity Editor)
Because `ChapterOne.unity` (202k lines) must not be corrupted by blind YAML editing on a Unity-less VM:
1. **Baked Editor Path (`Editor/VCLHomeVisualUpgrade.cs` → `InstallAll()`):** Single idempotent menu command `Vung Cach Ly/Install Full Vertical Slice` that applies PBR materials (`_OcclusionMap` wired, `"Vữa"` + hallway tile selectors fixed), instantiates upgraded GLBs, zombies, weapons, atmosphere/reflection/rain/post-FX/particles, audio manager, story/companion/slice, UI manager, and validates via `Editor/VCLSceneCheck.cs`.
2. **Automatic Editor-Play Fallback (`Runtime/VCLVerticalSliceBootstrap.cs`):** `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` checks for ANY `--verify-*` CLI arg first (**returns immediately if present**). Otherwise idempotently spawns missing runtime managers (`VCLAudioManager`, `VCLSaveManager`, `VCLAtmosphereController`, `VCLPlanarReflection`, `VCLRainSystem`, `VCLPostFXDirector`, `VCLParticles`, `VCLStoryDirector`, `VCLCompanionAI`, `VCLChapter1VerticalSlice`, `VCLUIManager`) and in `#if UNITY_EDITOR` loads GLB prefabs via `AssetDatabase.LoadAssetAtPath` if not yet baked into the scene — so clicking Play on Jan 9 works out-of-the-box!

---

## Code Layout & Exclusive File Ownership

| Area | Paths | Owner |
|---|---|---|
| Pure C# Core | `Assets/VungCachLy/Runtime/Core/*.cs` | M1 |
| Core Unit Tests & Compile Harness | `Tools/VCLTests/**`, `Tools/VCLCompileCheck/**` | M1 |
| Meta Generator & Project Settings | `Tools/generate_unity_metas.py`, `.gitignore`, `Assets/_Recovery.meta` (delete), `ProjectSettings/{TagManager,GraphicsSettings,EditorBuildSettings}.asset` | M1 (+ Final Milestone re-runs `generate_unity_metas.py`) |
| Shaders, URP Settings, Lighting, VFX & Editor Baker | `Assets/VungCachLy/Shaders/**`, `Assets/VungCachLy/Materials/**`, `Assets/Settings/{PC_Renderer,SampleSceneProfile,PC_RPAsset}.asset`, `Assets/VungCachLy/Runtime/{VCLAtmosphereController,VCLPlanarReflection,VCLRainSystem,VCLPostFXDirector,VCLParticles,VCLVerticalSliceBootstrap}.cs`, `Assets/VungCachLy/Editor/{VCLHomeVisualUpgrade,VCLTextureImporter,VCLSceneCheck}.cs` | M2 |
| 3D GLBs & PBR Textures | `Tools/generate_unity_{visual_upgrade,basement_b1,weapons_and_props,characters,pbr_textures}.{mjs,py}`, `Assets/VungCachLy/Art/{Home0603-VisualUpgrade,Chapter1-BasementB1}.glb*`, `Assets/VungCachLy/Art/Characters/**`, `Assets/VungCachLy/Art/Weapons/**`, `Assets/VungCachLy/Textures/PBR/**` | M3 |
| Audio Assets/System, UI Icons & Fonts | `Tools/generate_unity_{audio,ui_icons}.py`, `Assets/VungCachLy/Audio/**` (keep existing `Home/*.wav`), `Assets/VungCachLy/Textures/UI/**`, `Assets/VungCachLy/Resources/Fonts/**`, `Assets/VungCachLy/Runtime/Audio/*.cs` | M4 |
| Player, Motion, Combat, AI, Co-op, Story, Save | `Assets/VungCachLy/Runtime/{VCLPlayer,VCLMotion,VCLNetwork,VCLSession}.cs`, `Assets/VungCachLy/Runtime/Gameplay/*.cs`, `Assets/VungCachLy/Runtime/Story/*.cs`, `Assets/VungCachLy/Runtime/Save/*.cs`, `Assets/VungCachLy/Editor/VCLControllerChecks.cs` (`1.61f→1.65f` alignment only) | M5 |
| UI/UX/GUI & Settings | `Assets/VungCachLy/Runtime/UI/*.cs`, `Assets/VungCachLy/Runtime/{VCLSettings,VCLSettingsMenu}.cs` | M6 |
| E2E Test Suite | `TEST_INFRA.md`, `TEST_READY.md`, `Tools/VCLE2E/**` | E2E Track |
| Untouched / Preserved | `Assets/VungCachLy/Scenes/ChapterOne.unity`, `Assets/VungCachLy/Prefabs/ChapterOne.prefab`, `Assets/VungCachLy/Runtime/{VCLVerification.cs,VCLVerification.Home.cs,VCLInteractable.cs,VCLHomeAction.cs}`, `Assets/VungCachLy/Resources/VCLMenuFont.ttf` (kept as fallback while OFL fonts are added in `Resources/Fonts/`) | PRESERVED |

---

## Feature Inventory (Complete Cross-Check — Every Item Assigned)

| # | Feature | Description | Milestone | Source |
|---|---------|-------------|-----------|--------|
| 1 | C# 9 Stub Compile-Check Harness | Compile ALL Runtime & Editor `.cs` under `net8.0` / `LangVersion=9.0` | M1 | Survey 1 |
| 2 | `.meta` Determinism & Orphan Cleanup | Valid unique `.meta` for all 82+ missing entries; delete `Assets/_Recovery.meta`; `.gitignore` caches | M1 (final sync in Final) | Survey 1/2/3 |
| 3 | Layer Tags & Always-Included Shaders | Name Layer 8 `Player`, Layer 9 `Zombie`, Layer 10 `Interactable`; add custom shaders + `Particles/Unlit` to `GraphicsSettings.asset` | M1 | Survey 1/2 |
| 4 | Story B1 Soft-Lock & SiphonKit Fixes | Allow entering B1 without `MetVictim0405` hard-lock; make `SiphonKit` step reachable/consistent | M1 | Survey 1/3 |
| 5 | Pure-C# Core Contracts | `VCLSaveState`, `VCLAudioCatalog`, `VCLHudViewModel`, `VCLKeybinds`, `VCLNetworkProtocol`, `UseBattery`, `VCLFirearmSpec` (gated OFF Ch.1), `VCLZombieBrain` chase decay | M1 | Survey 1/3 |
| 6 | URP 17 Shaders Fix & Upgrade | Fix SRP Batcher, Y-flip, NaN `pow`, multi-floor planar overlay (F6+B1), general-axis wet window, tapered depth-faded volumetric beam, smooth volumetric fog wired in `PC_Renderer.asset` | M2 | Survey 1/2 |
| 7 | ACES Post-FX & Dynamic Mood | `SampleSceneProfile.asset` ACES (`mode: 2`), Bloom `1.1`/`0.10`, `VCLPostFXDirector` (low-HP/chase/peephole/blackout) | M2 | Survey 2/3 |
| 8 | Planar Reflection & Rain/Particles | `GL.invertCulling`, `GL.GetGPUProjectionMatrix`, `quality==0`/Null/`--verify-*` guards, F6+B1 switching, rain interior cutoff, dust/sparks/drips/blood particles | M2 | Survey 1/2 |
| 9 | Atmosphere Blackout & Tapered Flashlight | Dim `HallLight_1..5/7..10`, `IT_DeskWarmFill`, `BalconyCoolBounce`; battery==0 guard; `--verify-*` & Playing/Paused guards; tapered cone mesh | M2 | Survey 1/2 |
| 10 | Idempotent Editor Baker & Runtime Bootstrap | Fix `VCLHomeVisualUpgrade.cs` selectors (`"Vữa"`, hallway tiles, planar Y, `_OcclusionMap`, selective `MeshCollider`, `InstallAll()`), `VCLSceneCheck.cs`, `VCLVerticalSliceBootstrap.cs` | M2 | Survey 1/2/3 |
| 11 | Apartment 0603 & F6 Visual Upgrade GLB | Layered city trees, F6 neighbor storytelling props, skyline mist/bridge cue, reduce/handle `KHR_materials_emissive_strength`, hero PBR maps upgraded | M3 | Survey 2/3 |
| 12 | Room 0405 & Basement B1 Spatial Fixes | Fix `Room0405` Y=10.30 z-fighting & facade glass overlap; connect `B1_StairEntry` ↔ Stair A F1; clear `B1_ExitRamp` vs `Sân lát`; upgrade slumped victim, sedans, VN motorbikes, generator/drums/grime | M3 | Survey 2/3 |
| 13 | Distinct Mỹ & Zombie 3D Models + Bà Sáu | `My-v1-SoftMotion.glb` (1.53m) + `My-FPS-Arms.glb`; 3 civilian zombie archetypes (Idle/Shamble/Chase/Attack/Stagger/Down); `BaSau-Silhouette.glb` | M3 | Survey 2/3 |
| 14 | 3D Weapon & Pickup Models | `DaoBep`, `ChaoGang`, `CayLauNha`, `XaBeng`, `BinhPCCC`, `LonBia`, `NuocUong`, `DenPin`, `HopSoCuu`, `CanXang`, `OngHutXang`, `ChiaKhoa`, `BanDo` | M3 | Survey 2/3 |
| 15 | 5-Channel Audio Manager & Footstep Surfaces | `Master/SFX/Music/Ambience/Voice` routing, pooled 3D one-shots, dual ambient crossfade, tension ducking, surface footsteps, `--verify-*` mute guard | M4 | Survey 1/3 |
| 16 | Horror/Combat/Story/B1/UI WAV Library | 44.1 kHz WAVs: rain, thunder, hum, blackout drone, B1 drip, 5-surface footsteps, melee hits, beer can clink, zombie vocals, alarm siren, siphon glug, H08 sputter/start, breaker pop, peephole, knock, heartbeat, UI SFX | M4 | Survey 2/3 |
| 17 | UI Icons, Masks, Portraits & Brand Lockup | Crisp 256px icons (6 weapons, 11 items, HUD glyphs), 1024px peephole/blood vignettes, Thiên/Mỹ portraits, "VÙNG CÁCH LY" logo | M4 | Survey 2/3 |
| 18 | OFL Vietnamese Fonts | Bundle OFL `Be Vietnam Pro` + `Barlow Condensed` (134/134 VN diacritics verified); keep `VCLMenuFont.ttf` untouched as legacy fallback | M4 | Survey 2/3 |
| 19 | FPS Arms Motion & Player Mechanics | Fix `VCLMotion.cs` (`FP_Idle`/`strength=0`), wire `CharacterSpec` speeds/hearing, TPS+FPS melee, filtered hit mask, `NuocUong` hotkey, quick-slots `1–4`, 3D weapon equip, curved physics-arc `LonBia`, stamina hysteresis, downed/revive/death, ping, input buffering | M5 | Survey 1/3 |
| 20 | Collision-Aware Zombies & Smart Companion Mỹ | `CharacterController`+gravity+wall/door/sedan steering, floor-aware noise, attack telegraph, animated models, Mỹ steering/crouch/flashlight/revive/warning/disconnect recovery | M5 | Survey 1/3 |
| 21 | Vertical Slice & Story Bugfixes/Staging | Fix infinite `Fridge` loot, premature `GeneratorDoorB1` grant, `Peephole0603` horizontal trigger, expose all 10 slice prompts to UI, place `CayLauNha`/`XaBeng`/`BinhPCCC`, stage Bà Sáu peephole + blackout cut + ending stats trigger | M5 | Survey 1/3 |
| 22 | Expanded Co-op Network & Atomic Checkpoint Save | Fix `"HIỂN NAM"` in `VCLSession`, expand TCP `28760` JSON sync (pitch/crouch/anim/HP/revive/flashlight/weapon/throw/zombies/story/slice/ping/late-join), `VCLSaveManager` atomic full-state save/restore | M5 | Survey 1/3 |
| 23 | Main Menu, Co-op Lobby & Cinematic Camera | Vietnamese dark-horror Main Menu (`#142420`/`#F1E6D0`/`#CAAA70`/`#C35A47`), animated rainy 0603 camera, Continue/Solo/Host/Join/Ready/Role/Settings/Controls/Credits/Quit | M6 | Survey 3 |
| 24 | Expanded Settings Menu & Bugfixes | Fix `"HIỂN NAM"` & sensitivity Draft bypass; 5 tabs (Display/Graphics+15s revert, Controls+FOV 78+Rebindable Keys, 5-channel Audio, Gameplay/Co-op, Accessibility/Subtitles/Horror intensity) | M6 | Survey 1/3 |
| 25 | Minimalist Diegetic HUD & Unified Prompts | Zero-overlap HUD (HP/stamina/flashlight/weapon durability/quick slots/stealth eye/noise meter/objective pill/subtitles+speaker tag/radial Hold-E ring for ALL interactables/partner status/ping/revive bar) | M6 | Survey 1/3 |
| 26 | Inventory, Journal/Map, Peephole & Overlays | `Tab` Inventory (Use/Equip/Give/Drop), `J`/`M` Journal/Notes/F6+B1 Map, Peephole fisheye overlay + Bà Sáu `[1]/[2]` card, Pause Menu (Checkpoint/Menu/Quit), Game Over/Retry, Ending Stats screen, Loading/Transition fade | M6 | Survey 3 |
| 27 | E2E Requirement-Driven Test Suite (Tiers 1–4) | Full `Tools/VCLE2E/` + `TEST_INFRA.md` + `TEST_READY.md` covering gameplay simulation, C# 9 compile, `.meta`, GLBs, spatial bounds, shaders, audio, fonts, icons, UI layout math, verification invariants | E2E Track | Dual Track |
| 28 | Final Integration & Tier-5 Adversarial Hardening | Final `.meta` sync, 100% E2E pass, whole-project audit, Tier-5 Challenger→Worker→Reviewer hardening loop | Final | Dual Track |

---

## Milestones

| # | Name | Scope | Dependencies | Status |
|---|------|-------|-------------|--------|
| M1 | Foundation, Core Logic & Compile Harness | Features #1–#5 | none | IN_PROGRESS |
| M2 | URP 17 Shaders, Lighting, VFX & Editor Baker | Features #6–#10 | M1, M3 | PLANNED |
| M3 | 3D GLBs, Characters, Zombies, Weapons & PBR | Features #11–#14 | none | IN_PROGRESS |
| M4 | Audio System/WAVs, UI Icons & OFL VN Fonts | Features #15–#18 | M1 (contract) | IN_PROGRESS |
| M5 | Player, Combat, Stealth, AI, Co-op, Story & Save | Features #19–#22 | M1, M3, M4 | PLANNED |
| M6 | Vietnamese UI/UX/GUI & Settings Menu | Features #23–#26 | M1, M4, M5 | PLANNED |
| E2E | E2E Testing Track (`TEST_INFRA.md`, `TEST_READY.md`) | Feature #27 | none (parallel) | IN_PROGRESS |
| Final | Final Integration, Tiers 1–4 Pass & Tier-5 Hardening | Feature #28 | M1–M6, E2E | PLANNED |

---

## Interface Contracts

### `Core` (`VungCachLy.Core`) — M1 Exports
- `VCLCharacterSpecs`: unchanged public API (`Thien`: height `1.77`, eye `1.65`, walk `2.3`, run `4.5`; `My`: height `1.53`, eye `1.42`, scale `0.865`, walk `2.35`, run `4.65`, hearing `1.45f`).
- `VCLWeaponCatalog`: keeps all 6 melee weapons & 11 items; adds `UseBattery(ref float battery, float restore = 0.55f)` and optional `VCLFirearmSpec` (`IsEnabledInChapterOne = false`).
- `VCLCombatLogic`: keeps `VCLZombieState`, `VCLStealthRules`, `VCLZombieBrain`; adds `Alert` timer transition and `Chase`/`Attack` decay when unrefreshed.
- `VCLStoryChapterOne`: keeps all `VCLChapter1Beat` & `VCLCheckpointData`; fixes B1 soft-lock (`EnterZone("basement_b1")` proceeds smoothly with warning note even if `MetVictim0405` was skipped) and ensures `SiphonKit` interactable works cleanly.
- `VCLSaveState`: serializable DTO holding `VCLCheckpointData Story`, player pos/yaw/HP/stamina/battery/equippedWeapon/crouch, inventory counts, door states `Dictionary<string,bool>`, light states, zombie snapshots, companion state, `ElapsedSeconds`, `ZombiesDefeated`, `ZombiesBypassed`, `DamageTaken`, `EndingReached`.
- `VCLAudioCatalog`: enum `VCLAudioBus { Master, SFX, Music, Ambience, Voice }`, event IDs (`rain_glass`, `rain_storm`, `thunder`, `hum_fluorescent`, `blackout_drone`, `b1_drip`, `footstep_{wood,tile,terrazzo,concrete,puddle,metal}`, `melee_{swing,hit,clang,break}`, `can_{throw,bounce}`, `zombie_{groan,alert,chase,attack,stagger,death}`, `door_iron_creak`, `breaker_pop`, `peephole_latch`, `basau_knock`, `alarm_siren`, `padlock_pry`, `siphon_glug`, `h08_{sputter,start}`, `flashlight_click`, `pickup`, `heal`, `drink`, `battery_swap`, `heartbeat`, `sting`, `ui_{hover,click,confirm,cancel,objective}`), cooldowns & default bus mappings.
- `VCLKeybinds`: `VCLAction` enum (`MoveFwd/Back/Left/Right`, `Sprint`, `Crouch`, `Interact`, `Melee`, `ThrowCan`, `Flashlight`, `Heal`, `Drink`, `Battery`, `ToggleView`, `Inventory`, `Journal`, `Map`, `Ping`, `Pause`, `Choice1`, `Choice2`, `Slot1..4`, `Respawn`), default bindings preserving existing controls (`E`, `LMB`/`F`, `G`, `L`/`T`, `H`, `B`, `V`, `C`/`Ctrl`, `J`, `R`, `1`/`2`, `Esc`), JSON serialize/deserialize + conflict detection.
- `VCLHudViewModel`: pure-C# prompt model (`VCLPromptState { Active, KeyLabel, VerbLabel, HoldProgress, Distance, IsBlocked, BlockedReason }`), subtitle queue, partner status (`VCLPartnerHudState`), ending stats (`VCLEndingStats`), menu screens (`VCLScreenState { MainMenu, Lobby, Playing, Paused, Settings, Inventory, Journal, Map, Peephole, GameOver, Ending, Loading }`), responsive non-overlapping rect validator.
- `VCLNetworkProtocol`: versioned JSON packet fields covering `spawn`, `pose` (`x,y,z,yaw,pitch,crouch,anim`), `input`, `initial`/`state`, `message`, `combat` (`swing,hit,weapon,throw`), `vitals` (`hp,stamina,downed,reviveProgress,flashlightOn,battery`), `slice` (`id,state,owner`), `zombie` (`id,state,x,y,z,yaw,hp`), `story` (`beat,flag,choice`), `ping` (`x,y,z,label,playerId`).

### `VCLAudioManager` (`VungCachLy.Audio`) — M4 ↔ M5/M6
- `static VCLAudioManager Instance { get; }`
- `void ApplyBusVolumes(float master, float sfx, float music, float ambience, float voice)`
- `void Play(string eventId, Vector3? worldPos = null, float volumeScale = 1f, float pitchJitter = 0.05f)`
- `void PlayFootstep(string surfaceTag, float speedRatio, bool crouching, Vector3 pos)`
- `void SetAmbienceZone(string zoneId, bool blackout, float tension01)`
- `void TestBus(VCLAudioBus bus)`

### Gameplay Hooks (`VCLSession`, `VCLPlayer`, `VCLStoryDirector`, `VCLChapter1VerticalSlice`) — M5 ↔ M6
- `VCLSession`: `bool ExternalUIActive { get; set; }` (when `true`, `VCLSession.OnGUI` suppresses legacy boxes!), `void StartSolo()`, `void StartHost(int port = 28760)`, `void StartJoin(string host, int port = 28760)`, `void ContinueFromSave()`, `void ReturnToMainMenu()`, `void RestartCheckpoint()`, `void QuitGame()`, `event Action<bool> OnMenuStateChanged`.
- `VCLChapter1VerticalSlice`: `VCLPromptState ActivePrompt { get; }`, `VCLEndingStats GetEndingStats()`, `bool SliceCompleted { get; }`, `event Action<VCLEndingStats> OnVerticalSliceCompleted`.
- `VCLStoryDirector`: `bool ExternalUIActive { get; set; }`, `string ActiveObjectiveTitle { get; }`, `string ActiveObjectiveDetail { get; }`, `string CurrentSubtitleSpeaker { get; }`, `string CurrentSubtitleText { get; }`, `bool PeepholeActive { get; set; }`, `string[] PendingChoices { get; }`, `IReadOnlyList<string> JournalNotes { get; }`.
- `VCLPlayer`: `event Action<VCLPingData> OnPingEmitted`, `bool IsDowned { get; }`, `float BleedoutRemaining { get; }`, `float ReviveProgress { get; }`, `string ActiveWeaponId { get; }`, `float ActiveWeaponDurability01 { get; }`, `bool TrySelectSlot(int index)`, `bool TryDrinkWater()`, `bool TryGiveItemToPartner(string itemId)`, `bool TryDropItem(string itemId)`.
- `VCLSettings` / `VCLSettingsMenu`: preserves `Draft`, `Apply()`, `Cancel()`, `RestoreDefaults()` (setting `fov = 78f`), `windowMode` 15s revert confirmation, `ExternalUIActive` flag so `VCLSettingsMenu` yields rendering cleanly to `VCLSettingsUI` without breaking `--verify-settings`!

### Rendering Hooks — M2 ↔ M5/M6
- `VCLAtmosphereController`: `void ApplyMood(bool blackout)`, `void SetFlashlight(bool on)`, `void TriggerBreakerSpark()`, `void TriggerLightning()`.
- `VCLPlanarReflection`: automatically switches reflection plane between Floor 6 (`16.435` / `16.404`) and B1 puddles (`-3.396`) or disables cleanly when unsupported/in-between floors/`--verify-*`.
- `VCLPostFXDirector`: `void SetDangerLevel(float danger01)`, `void SetHealthRatio(float hp01)`, `void SetPeepholeMode(bool active)`, `void SetMenuBlur(bool active)`, `void SetHorrorIntensity(float intensity01)`.

---

## Sacred Verification Invariants (DO NOT BREAK)
1. CLI args: `--verify-solo`, `--verify-host`, `--verify-client`, `--verify-settings`, `--verify-home` → auto-disable `VCLVerticalSliceBootstrap`, `VCLChapter1VerticalSlice`, `VCLCompanionAI`, `VCLStoryDirector`, `VCLAtmosphereController`, `VCLPlanarReflection`, `VCLRainSystem`, `VCLPostFXDirector`, `VCLParticles`, `VCLAudioManager`, and `VCLUIManager`.
2. Default `fov = 78f` (`VCLSettings.cs`), `sensitivity = .14f`, `volume = .8f`, PrefKey `"VCL.Settings.v1"`.
3. Player spawns: P1 `(-4.95, 16.5, 20.52)`, P2 `(-4.15, 16.5, 20.52)`, `yaw = 50`, `layer = 8`.
4. `Interactions.Values.Count(t => t.isDoor) == 11` (all except `StairDoor06`); keys `LightSwitch`, `Tap`, `Computer` (`"Bản tin Cần Thơ"`), `Parcels`.
5. `interactionReach = 2.35f`, `interactionLayers = 1`, exact `UseAt` coordinates & stairwell route ending `|y - 19.45| < 0.1f`.
6. TCP port `28760`, `Players.Count == 2` under host/client verify, online pause keeps `Time.timeScale == 1`, late-join state checks.
7. Solo pause sets `Time.timeScale == 0`; resume preserves `VCLPlayer` instance.
8. `VCLVerification.cs` and `VCLVerification.Home.cs` are **READ-ONLY / UNMODIFIED**.
9. Unity <-> glTF coordinates: `glTF (gx, gy, gz) = (-ux, uy, uz)`; `ry_gltf = -yaw_unity_rad`; PlaneGeometry UV flip `v = 1 - v`.
10. Zero `"HIỂN NAM"` typos anywhere (always `"HIÊN NAM"`).
