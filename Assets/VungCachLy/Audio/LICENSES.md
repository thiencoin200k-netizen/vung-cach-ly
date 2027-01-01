# Audio Asset Provenance & Licenses — Vùng Cách Ly

## Newly Generated Vertical Slice Audio Library (64 WAV files)

- **Author / Source:** 100% original procedural synthesis generated locally by `Tools/generate_unity_audio.py` (pure Python 3.12 standard library).
- **Third-Party Samples:** **None.** Zero copyrighted recordings, external sound libraries, or downloaded samples are used.
- **License:** Project-owned original work (free for commercial and non-commercial distribution inside *Vùng Cách Ly*).
- **Technical Format:** 44,100 Hz, 16-bit signed PCM WAV (`compressionFormat: 1` Vorbis in Unity import settings, `loadType: 2` Streaming + `loadInBackground: 1` for long stereo loops `>3s` in `Ambience/`, `loadType: 0` DecompressOnLoad + `preloadAudioData: 1` for one-shots/SFX/UI).
- **Determinism:** Every clip uses a deterministic SHA-256-derived PRNG seed; re-running `python3 Tools/generate_unity_audio.py` reproduces identical byte-for-byte WAVs and `.meta` files.

| Path | Channels | Mode | Synthesis Notes |
|---|---|---|---|
| `Assets/VungCachLy/Audio/Ambience/rain_glass.wav` | Stereo | Stream Loop | 10s stereo seamless loop — window-muffled rain + glass droplet taps |
| `Assets/VungCachLy/Audio/Ambience/rain_storm.wav` | Stereo | Stream Loop | 10s stereo seamless loop — heavy balcony monsoon downpour + wind gusts |
| `Assets/VungCachLy/Audio/Ambience/thunder.wav` | Stereo | Decompress One-Shot | 6s stereo one-shot — distant lightning crack + rolling river-valley echo |
| `Assets/VungCachLy/Audio/Ambience/hum_fluorescent.wav` | Stereo | Stream Loop | 6s stereo seamless loop — 100 Hz (50 Hz VN mains) ballast hum + tube flicker |
| `Assets/VungCachLy/Audio/Ambience/blackout_drone.wav` | Stereo | Stream Loop | 10s stereo seamless loop — eerie sub-bass beating + dissonant dark ambient pad |
| `Assets/VungCachLy/Audio/Ambience/b1_drip.wav` | Mono | Decompress One-Shot | 1.6s mono one-shot — Minnaert bubble plink + cavernous B1 concrete reverb |
| `Assets/VungCachLy/Audio/Ambience/menu_rain_drone.wav` | Stereo | Stream Loop | 12s stereo seamless loop — rainy balcony bed + D-minor add9 dark cello pad |
| `Assets/VungCachLy/Audio/Ambience/distant_city_siren.wav` | Stereo | Stream Loop | 10s stereo seamless loop — faint Doppler-muffled VN emergency siren behind rain |
| `Assets/VungCachLy/Audio/Footsteps/footstep_wood_01.wav` | Mono | Decompress One-Shot | mono footstep variant 1 — apartment parquet/wood plank |
| `Assets/VungCachLy/Audio/Footsteps/footstep_wood_02.wav` | Mono | Decompress One-Shot | mono footstep variant 2 — apartment parquet/wood plank |
| `Assets/VungCachLy/Audio/Footsteps/footstep_wood_03.wav` | Mono | Decompress One-Shot | mono footstep variant 3 — apartment parquet/wood plank |
| `Assets/VungCachLy/Audio/Footsteps/footstep_tile_01.wav` | Mono | Decompress One-Shot | mono footstep variant 1 — hallway porcelain/gach bong tile |
| `Assets/VungCachLy/Audio/Footsteps/footstep_tile_02.wav` | Mono | Decompress One-Shot | mono footstep variant 2 — hallway porcelain/gach bong tile |
| `Assets/VungCachLy/Audio/Footsteps/footstep_tile_03.wav` | Mono | Decompress One-Shot | mono footstep variant 3 — hallway porcelain/gach bong tile |
| `Assets/VungCachLy/Audio/Footsteps/footstep_terrazzo_01.wav` | Mono | Decompress One-Shot | mono footstep variant 1 — balcony dense wet terrazzo stone |
| `Assets/VungCachLy/Audio/Footsteps/footstep_terrazzo_02.wav` | Mono | Decompress One-Shot | mono footstep variant 2 — balcony dense wet terrazzo stone |
| `Assets/VungCachLy/Audio/Footsteps/footstep_terrazzo_03.wav` | Mono | Decompress One-Shot | mono footstep variant 3 — balcony dense wet terrazzo stone |
| `Assets/VungCachLy/Audio/Footsteps/footstep_concrete_01.wav` | Mono | Decompress One-Shot | mono footstep variant 1 — B1 garage dusty concrete + grit |
| `Assets/VungCachLy/Audio/Footsteps/footstep_concrete_02.wav` | Mono | Decompress One-Shot | mono footstep variant 2 — B1 garage dusty concrete + grit |
| `Assets/VungCachLy/Audio/Footsteps/footstep_concrete_03.wav` | Mono | Decompress One-Shot | mono footstep variant 3 — B1 garage dusty concrete + grit |
| `Assets/VungCachLy/Audio/Footsteps/footstep_puddle_01.wav` | Mono | Decompress One-Shot | mono footstep variant 1 — wet puddle splash + bubble droplets |
| `Assets/VungCachLy/Audio/Footsteps/footstep_puddle_02.wav` | Mono | Decompress One-Shot | mono footstep variant 2 — wet puddle splash + bubble droplets |
| `Assets/VungCachLy/Audio/Footsteps/footstep_puddle_03.wav` | Mono | Decompress One-Shot | mono footstep variant 3 — wet puddle splash + bubble droplets |
| `Assets/VungCachLy/Audio/Footsteps/footstep_metal_01.wav` | Mono | Decompress One-Shot | mono footstep variant 1 — stairwell iron grating + rattle |
| `Assets/VungCachLy/Audio/Footsteps/footstep_metal_02.wav` | Mono | Decompress One-Shot | mono footstep variant 2 — stairwell iron grating + rattle |
| `Assets/VungCachLy/Audio/Footsteps/footstep_metal_03.wav` | Mono | Decompress One-Shot | mono footstep variant 3 — stairwell iron grating + rattle |
| `Assets/VungCachLy/Audio/Combat/melee_swing.wav` | Mono | Decompress One-Shot | mono weapon swing whoosh |
| `Assets/VungCachLy/Audio/Combat/melee_hit_flesh.wav` | Mono | Decompress One-Shot | mono visceral thud + wet crunch impact |
| `Assets/VungCachLy/Audio/Combat/melee_clang_metal.wav` | Mono | Decompress One-Shot | mono metallic skillet/crowbar clang |
| `Assets/VungCachLy/Audio/Combat/melee_hit_wood.wav` | Mono | Decompress One-Shot | mono blunt wooden impact |
| `Assets/VungCachLy/Audio/Combat/melee_break.wav` | Mono | Decompress One-Shot | mono handle snap + splinter clatter |
| `Assets/VungCachLy/Audio/Combat/can_throw.wav` | Mono | Decompress One-Shot | mono light toss air zip + aluminum flick |
| `Assets/VungCachLy/Audio/Combat/can_bounce_01.wav` | Mono | Decompress One-Shot | mono empty beer can bounce variant 1 |
| `Assets/VungCachLy/Audio/Combat/can_bounce_02.wav` | Mono | Decompress One-Shot | mono empty beer can skitter bounce variant 2 |
| `Assets/VungCachLy/Audio/Combat/pccc_spray.wav` | Mono | Decompress One-Shot | mono fire extinguisher valve + pressurized blast |
| `Assets/VungCachLy/Audio/Combat/flashlight_click.wav` | Mono | Decompress One-Shot | mono dual-stage tactile thumb switch click |
| `Assets/VungCachLy/Audio/Combat/pickup.wav` | Mono | Decompress One-Shot | mono rustle + muted confirmation tap |
| `Assets/VungCachLy/Audio/Combat/heal.wav` | Mono | Decompress One-Shot | mono medkit latch, zipper, gauze wraps, soft swell |
| `Assets/VungCachLy/Audio/Combat/drink.wav` | Mono | Decompress One-Shot | mono bottle cap pop + 3 water gulps |
| `Assets/VungCachLy/Audio/Combat/battery_swap.wav` | Mono | Decompress One-Shot | mono battery cover slide, AA spring snaps, capacitor whine |
| `Assets/VungCachLy/Audio/Zombies/zombie_groan_01.wav` | Mono | Decompress One-Shot | mono formant/fry undead groan variant 1 |
| `Assets/VungCachLy/Audio/Zombies/zombie_groan_02.wav` | Mono | Decompress One-Shot | mono deeper guttural undead moan variant 2 |
| `Assets/VungCachLy/Audio/Zombies/zombie_alert.wav` | Mono | Decompress One-Shot | mono startled gasp-intake + rising snarl |
| `Assets/VungCachLy/Audio/Zombies/zombie_chase.wav` | Mono | Decompress One-Shot | mono aggressive tearing shriek-roar |
| `Assets/VungCachLy/Audio/Zombies/zombie_attack.wav` | Mono | Decompress One-Shot | mono lunging bark + jaw-snap swipe |
| `Assets/VungCachLy/Audio/Zombies/zombie_stagger.wav` | Mono | Decompress One-Shot | mono choked impact recoil grunt-cough |
| `Assets/VungCachLy/Audio/Zombies/zombie_death.wav` | Mono | Decompress One-Shot | mono decaying rattle + concrete collapse thud |
| `Assets/VungCachLy/Audio/Story/door_iron_creak.wav` | Mono | Decompress One-Shot | mono stairwell iron latch + stick-slip rusted creak |
| `Assets/VungCachLy/Audio/Story/breaker_pop.wav` | Mono | Decompress One-Shot | mono electrical short arc + spring breaker clack + power drop |
| `Assets/VungCachLy/Audio/Story/peephole_latch.wav` | Mono | Decompress One-Shot | mono brass door peephole pivot + flick |
| `Assets/VungCachLy/Audio/Story/basau_knock.wav` | Mono | Decompress One-Shot | mono urgent 3+1 apartment wooden door knock |
| `Assets/VungCachLy/Audio/Story/alarm_siren.wav` | Mono | Decompress One-Shot | mono echoing VN motorbike piezo anti-theft alarm |
| `Assets/VungCachLy/Audio/Story/padlock_pry.wav` | Mono | Decompress One-Shot | mono crowbar scrape, tension groan, shackle snap, clink |
| `Assets/VungCachLy/Audio/Story/siphon_glug.wav` | Mono | Decompress One-Shot | mono rising petrol bubble glugs + 5L plastic jug resonance |
| `Assets/VungCachLy/Audio/Story/h08_sputter.wav` | Mono | Decompress One-Shot | mono weak starter crank + dry-tank misfires |
| `Assets/VungCachLy/Audio/Story/h08_start.wav` | Mono | Decompress One-Shot | mono starter crank + ignition roar + B1 garage idle |
| `Assets/VungCachLy/Audio/UI/ui_hover.wav` | Stereo | Decompress One-Shot | stereo subtle dark-slate micro-tick |
| `Assets/VungCachLy/Audio/UI/ui_click.wav` | Stereo | Decompress One-Shot | stereo crisp tactile dark-brass click |
| `Assets/VungCachLy/Audio/UI/ui_confirm.wav` | Stereo | Decompress One-Shot | stereo warm aged-brass D4->A4 confirmation |
| `Assets/VungCachLy/Audio/UI/ui_cancel.wav` | Stereo | Decompress One-Shot | stereo muted downward F4->C4 cancel step |
| `Assets/VungCachLy/Audio/UI/ui_objective.wav` | Stereo | Decompress One-Shot | stereo D-minor atmospheric mission cue |
| `Assets/VungCachLy/Audio/UI/heartbeat.wav` | Stereo | Decompress One-Shot | stereo tense lub-dub heartbeat |
| `Assets/VungCachLy/Audio/UI/sting.wav` | Stereo | Decompress One-Shot | stereo dissonant horror discovery sting + sub drop |
| `Assets/VungCachLy/Audio/UI/ping_chime.wav` | Stereo | Decompress One-Shot | stereo co-op tactical radar/brass ping |

## Preserved Pre-Existing Apartment 0603 Clips (9 WAV files — unmodified)

The following legacy mono 22,050 Hz 16-bit PCM clips pre-existed in the repository and are preserved byte-for-byte alongside their original `.meta` files (referenced by `Assets/VungCachLy/Editor/VCLHomeFurnishings.cs`):

| Path | Preserved? | Notes |
|---|---|---|
| `Assets/VungCachLy/Audio/Home/Chime.wav` | Yes (byte-identical) | Pre-existing repo asset |
| `Assets/VungCachLy/Audio/Home/Drawer.wav` | Yes (byte-identical) | Pre-existing repo asset |
| `Assets/VungCachLy/Audio/Home/Fan.wav` | Yes (byte-identical) | Pre-existing repo asset |
| `Assets/VungCachLy/Audio/Home/Flush.wav` | Yes (byte-identical) | Pre-existing repo asset |
| `Assets/VungCachLy/Audio/Home/Fridge.wav` | Yes (byte-identical) | Pre-existing repo asset |
| `Assets/VungCachLy/Audio/Home/Latch.wav` | Yes (byte-identical) | Pre-existing repo asset |
| `Assets/VungCachLy/Audio/Home/Switch.wav` | Yes (byte-identical) | Pre-existing repo asset |
| `Assets/VungCachLy/Audio/Home/Tap.wav` | Yes (byte-identical) | Pre-existing repo asset |
| `Assets/VungCachLy/Audio/Home/Water.wav` | Yes (byte-identical) | Pre-existing repo asset |
