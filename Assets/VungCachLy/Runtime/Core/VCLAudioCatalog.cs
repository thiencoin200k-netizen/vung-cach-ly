using System;
using System.Collections.Generic;

namespace VungCachLy.Core
{
    public enum VCLAudioBus
    {
        Master = 0,
        SFX = 1,
        Music = 2,
        Ambience = 3,
        Voice = 4
    }

    public enum VCLSurfaceType
    {
        Wood,
        Tile,
        Terrazzo,
        Concrete,
        Puddle,
        Metal
    }

    public sealed class VCLAudioEventSpec
    {
        public string Id { get; }
        public VCLAudioBus Bus { get; }
        public float DefaultVolume { get; }
        public float CooldownSeconds { get; }
        public bool Loop { get; }
        public bool Is3D { get; }
        public float MaxDistance { get; }
        public float PitchJitter { get; }
        public string DefaultClipPath { get; }

        public VCLAudioEventSpec(
            string id,
            VCLAudioBus bus,
            float defaultVolume,
            float cooldownSeconds,
            bool loop,
            bool is3D,
            float maxDistance,
            float pitchJitter,
            string defaultClipPath)
        {
            Id = id;
            Bus = bus;
            DefaultVolume = Math.Max(0f, Math.Min(1f, defaultVolume));
            CooldownSeconds = Math.Max(0f, cooldownSeconds);
            Loop = loop;
            Is3D = is3D;
            MaxDistance = Math.Max(0f, maxDistance);
            PitchJitter = Math.Max(0f, Math.Min(0.5f, pitchJitter));
            DefaultClipPath = defaultClipPath ?? string.Empty;
        }
    }

    /// <summary>
    /// Shared pure-C# audio contract listing all 45 canonical Chapter 1 event IDs,
    /// bus mappings, cooldowns, surface footstep routing, and volume clamping math.
    /// </summary>
    public static class VCLAudioCatalog
    {
        // Ambience (6)
        public const string RainGlass = "rain_glass";
        public const string RainStorm = "rain_storm";
        public const string Thunder = "thunder";
        public const string HumFluorescent = "hum_fluorescent";
        public const string BlackoutDrone = "blackout_drone";
        public const string B1Drip = "b1_drip";

        // Music (2)
        public const string Heartbeat = "heartbeat";
        public const string Sting = "sting";

        // Voice (6)
        public const string ZombieGroan = "zombie_groan";
        public const string ZombieAlert = "zombie_alert";
        public const string ZombieChase = "zombie_chase";
        public const string ZombieAttack = "zombie_attack";
        public const string ZombieStagger = "zombie_stagger";
        public const string ZombieDeath = "zombie_death";

        // SFX - Footsteps (6)
        public const string FootstepWood = "footstep_wood";
        public const string FootstepTile = "footstep_tile";
        public const string FootstepTerrazzo = "footstep_terrazzo";
        public const string FootstepConcrete = "footstep_concrete";
        public const string FootstepPuddle = "footstep_puddle";
        public const string FootstepMetal = "footstep_metal";

        // SFX - Melee (4)
        public const string MeleeSwing = "melee_swing";
        public const string MeleeHit = "melee_hit";
        public const string MeleeClang = "melee_clang";
        public const string MeleeBreak = "melee_break";

        // SFX - Distraction (2)
        public const string CanThrow = "can_throw";
        public const string CanBounce = "can_bounce";

        // SFX - World / Story / B1 (14)
        public const string DoorIronCreak = "door_iron_creak";
        public const string BreakerPop = "breaker_pop";
        public const string PeepholeLatch = "peephole_latch";
        public const string BaSauKnock = "basau_knock";
        public const string AlarmSiren = "alarm_siren";
        public const string PadlockPry = "padlock_pry";
        public const string SiphonGlug = "siphon_glug";
        public const string H08Sputter = "h08_sputter";
        public const string H08Start = "h08_start";
        public const string FlashlightClick = "flashlight_click";
        public const string Pickup = "pickup";
        public const string Heal = "heal";
        public const string Drink = "drink";
        public const string BatterySwap = "battery_swap";

        // SFX - UI (5)
        public const string UiHover = "ui_hover";
        public const string UiClick = "ui_click";
        public const string UiConfirm = "ui_confirm";
        public const string UiCancel = "ui_cancel";
        public const string UiObjective = "ui_objective";

        public static readonly Dictionary<string, VCLAudioEventSpec> Events = BuildEvents();

        static Dictionary<string, VCLAudioEventSpec> BuildEvents()
        {
            var dict = new Dictionary<string, VCLAudioEventSpec>(StringComparer.Ordinal);
            void Add(VCLAudioEventSpec spec) => dict[spec.Id] = spec;

            // Ambience (6)
            Add(new VCLAudioEventSpec(RainGlass, VCLAudioBus.Ambience, 0.55f, 0f, true, false, 0f, 0f, "Assets/VungCachLy/Audio/Ambience/RainGlass.wav"));
            Add(new VCLAudioEventSpec(RainStorm, VCLAudioBus.Ambience, 0.65f, 0f, true, false, 0f, 0f, "Assets/VungCachLy/Audio/Ambience/RainStorm.wav"));
            Add(new VCLAudioEventSpec(Thunder, VCLAudioBus.Ambience, 0.85f, 4.0f, false, false, 0f, 0.08f, "Assets/VungCachLy/Audio/Ambience/Thunder.wav"));
            Add(new VCLAudioEventSpec(HumFluorescent, VCLAudioBus.Ambience, 0.25f, 0f, true, true, 12f, 0f, "Assets/VungCachLy/Audio/Ambience/HumFluorescent.wav"));
            Add(new VCLAudioEventSpec(BlackoutDrone, VCLAudioBus.Ambience, 0.48f, 0f, true, false, 0f, 0f, "Assets/VungCachLy/Audio/Ambience/BlackoutDrone.wav"));
            Add(new VCLAudioEventSpec(B1Drip, VCLAudioBus.Ambience, 0.45f, 1.2f, false, true, 14f, 0.12f, "Assets/VungCachLy/Audio/Ambience/B1Drip.wav"));

            // Music (2)
            Add(new VCLAudioEventSpec(Heartbeat, VCLAudioBus.Music, 0.65f, 0f, true, false, 0f, 0f, "Assets/VungCachLy/Audio/Music/Heartbeat.wav"));
            Add(new VCLAudioEventSpec(Sting, VCLAudioBus.Music, 0.78f, 2.5f, false, false, 0f, 0.03f, "Assets/VungCachLy/Audio/Music/Sting.wav"));

            // Voice (6)
            Add(new VCLAudioEventSpec(ZombieGroan, VCLAudioBus.Voice, 0.62f, 1.8f, false, true, 18f, 0.10f, "Assets/VungCachLy/Audio/Voice/ZombieGroan.wav"));
            Add(new VCLAudioEventSpec(ZombieAlert, VCLAudioBus.Voice, 0.78f, 1.2f, false, true, 22f, 0.08f, "Assets/VungCachLy/Audio/Voice/ZombieAlert.wav"));
            Add(new VCLAudioEventSpec(ZombieChase, VCLAudioBus.Voice, 0.85f, 1.4f, false, true, 24f, 0.08f, "Assets/VungCachLy/Audio/Voice/ZombieChase.wav"));
            Add(new VCLAudioEventSpec(ZombieAttack, VCLAudioBus.Voice, 0.90f, 0.55f, false, true, 16f, 0.08f, "Assets/VungCachLy/Audio/Voice/ZombieAttack.wav"));
            Add(new VCLAudioEventSpec(ZombieStagger, VCLAudioBus.Voice, 0.82f, 0.35f, false, true, 16f, 0.10f, "Assets/VungCachLy/Audio/Voice/ZombieStagger.wav"));
            Add(new VCLAudioEventSpec(ZombieDeath, VCLAudioBus.Voice, 0.88f, 0.25f, false, true, 18f, 0.06f, "Assets/VungCachLy/Audio/Voice/ZombieDeath.wav"));

            // SFX - Footsteps (6)
            Add(new VCLAudioEventSpec(FootstepWood, VCLAudioBus.SFX, 0.42f, 0.18f, false, true, 12f, 0.09f, "Assets/VungCachLy/Audio/SFX/FootstepWood.wav"));
            Add(new VCLAudioEventSpec(FootstepTile, VCLAudioBus.SFX, 0.44f, 0.18f, false, true, 12f, 0.09f, "Assets/VungCachLy/Audio/SFX/FootstepTile.wav"));
            Add(new VCLAudioEventSpec(FootstepTerrazzo, VCLAudioBus.SFX, 0.46f, 0.18f, false, true, 12f, 0.09f, "Assets/VungCachLy/Audio/SFX/FootstepTerrazzo.wav"));
            Add(new VCLAudioEventSpec(FootstepConcrete, VCLAudioBus.SFX, 0.48f, 0.18f, false, true, 14f, 0.09f, "Assets/VungCachLy/Audio/SFX/FootstepConcrete.wav"));
            Add(new VCLAudioEventSpec(FootstepPuddle, VCLAudioBus.SFX, 0.54f, 0.18f, false, true, 14f, 0.10f, "Assets/VungCachLy/Audio/SFX/FootstepPuddle.wav"));
            Add(new VCLAudioEventSpec(FootstepMetal, VCLAudioBus.SFX, 0.56f, 0.18f, false, true, 18f, 0.08f, "Assets/VungCachLy/Audio/SFX/FootstepMetal.wav"));

            // SFX - Melee (4)
            Add(new VCLAudioEventSpec(MeleeSwing, VCLAudioBus.SFX, 0.60f, 0.15f, false, true, 10f, 0.08f, "Assets/VungCachLy/Audio/SFX/MeleeSwing.wav"));
            Add(new VCLAudioEventSpec(MeleeHit, VCLAudioBus.SFX, 0.85f, 0.08f, false, true, 14f, 0.08f, "Assets/VungCachLy/Audio/SFX/MeleeHit.wav"));
            Add(new VCLAudioEventSpec(MeleeClang, VCLAudioBus.SFX, 0.88f, 0.10f, false, true, 18f, 0.08f, "Assets/VungCachLy/Audio/SFX/MeleeClang.wav"));
            Add(new VCLAudioEventSpec(MeleeBreak, VCLAudioBus.SFX, 0.90f, 0.25f, false, true, 14f, 0.05f, "Assets/VungCachLy/Audio/SFX/MeleeBreak.wav"));

            // SFX - Distraction (2)
            Add(new VCLAudioEventSpec(CanThrow, VCLAudioBus.SFX, 0.55f, 0.20f, false, true, 10f, 0.08f, "Assets/VungCachLy/Audio/SFX/CanThrow.wav"));
            Add(new VCLAudioEventSpec(CanBounce, VCLAudioBus.SFX, 0.86f, 0.12f, false, true, 22f, 0.12f, "Assets/VungCachLy/Audio/SFX/CanBounce.wav"));

            // SFX - World / Story / B1 (14)
            Add(new VCLAudioEventSpec(DoorIronCreak, VCLAudioBus.SFX, 0.82f, 0.50f, false, true, 20f, 0.05f, "Assets/VungCachLy/Audio/SFX/DoorIronCreak.wav"));
            Add(new VCLAudioEventSpec(BreakerPop, VCLAudioBus.SFX, 0.92f, 0.80f, false, true, 22f, 0.04f, "Assets/VungCachLy/Audio/SFX/BreakerPop.wav"));
            Add(new VCLAudioEventSpec(PeepholeLatch, VCLAudioBus.SFX, 0.62f, 0.25f, false, true, 8f, 0.04f, "Assets/VungCachLy/Audio/SFX/PeepholeLatch.wav"));
            Add(new VCLAudioEventSpec(BaSauKnock, VCLAudioBus.SFX, 0.85f, 0.80f, false, true, 18f, 0.04f, "Assets/VungCachLy/Audio/SFX/BaSauKnock.wav"));
            Add(new VCLAudioEventSpec(AlarmSiren, VCLAudioBus.SFX, 0.92f, 2.00f, false, true, 32f, 0.02f, "Assets/VungCachLy/Audio/SFX/AlarmSiren.wav"));
            Add(new VCLAudioEventSpec(PadlockPry, VCLAudioBus.SFX, 0.88f, 0.60f, false, true, 24f, 0.05f, "Assets/VungCachLy/Audio/SFX/PadlockPry.wav"));
            Add(new VCLAudioEventSpec(SiphonGlug, VCLAudioBus.SFX, 0.72f, 0.45f, false, true, 16f, 0.06f, "Assets/VungCachLy/Audio/SFX/SiphonGlug.wav"));
            Add(new VCLAudioEventSpec(H08Sputter, VCLAudioBus.SFX, 0.82f, 0.80f, false, true, 22f, 0.04f, "Assets/VungCachLy/Audio/SFX/H08Sputter.wav"));
            Add(new VCLAudioEventSpec(H08Start, VCLAudioBus.SFX, 0.92f, 1.00f, false, true, 28f, 0.03f, "Assets/VungCachLy/Audio/SFX/H08Start.wav"));
            Add(new VCLAudioEventSpec(FlashlightClick, VCLAudioBus.SFX, 0.58f, 0.12f, false, true, 8f, 0.05f, "Assets/VungCachLy/Audio/SFX/FlashlightClick.wav"));
            Add(new VCLAudioEventSpec(Pickup, VCLAudioBus.SFX, 0.66f, 0.12f, false, false, 0f, 0.05f, "Assets/VungCachLy/Audio/SFX/Pickup.wav"));
            Add(new VCLAudioEventSpec(Heal, VCLAudioBus.SFX, 0.72f, 0.35f, false, false, 0f, 0.03f, "Assets/VungCachLy/Audio/SFX/Heal.wav"));
            Add(new VCLAudioEventSpec(Drink, VCLAudioBus.SFX, 0.68f, 0.35f, false, false, 0f, 0.04f, "Assets/VungCachLy/Audio/SFX/Drink.wav"));
            Add(new VCLAudioEventSpec(BatterySwap, VCLAudioBus.SFX, 0.66f, 0.25f, false, false, 0f, 0.04f, "Assets/VungCachLy/Audio/SFX/BatterySwap.wav"));

            // SFX - UI (5)
            Add(new VCLAudioEventSpec(UiHover, VCLAudioBus.SFX, 0.35f, 0.05f, false, false, 0f, 0.03f, "Assets/VungCachLy/Audio/UI/UiHover.wav"));
            Add(new VCLAudioEventSpec(UiClick, VCLAudioBus.SFX, 0.52f, 0.05f, false, false, 0f, 0.02f, "Assets/VungCachLy/Audio/UI/UiClick.wav"));
            Add(new VCLAudioEventSpec(UiConfirm, VCLAudioBus.SFX, 0.60f, 0.08f, false, false, 0f, 0.02f, "Assets/VungCachLy/Audio/UI/UiConfirm.wav"));
            Add(new VCLAudioEventSpec(UiCancel, VCLAudioBus.SFX, 0.50f, 0.08f, false, false, 0f, 0.02f, "Assets/VungCachLy/Audio/UI/UiCancel.wav"));
            Add(new VCLAudioEventSpec(UiObjective, VCLAudioBus.SFX, 0.65f, 0.30f, false, false, 0f, 0.01f, "Assets/VungCachLy/Audio/UI/UiObjective.wav"));

            return dict;
        }

        public static bool HasEvent(string eventId) => !string.IsNullOrEmpty(eventId) && Events.ContainsKey(eventId);

        public static bool TryGet(string eventId, out VCLAudioEventSpec spec)
        {
            spec = null;
            if (string.IsNullOrEmpty(eventId)) return false;
            return Events.TryGetValue(eventId, out spec);
        }

        public static VCLAudioEventSpec Get(string eventId)
        {
            if (TryGet(eventId, out var spec)) return spec;
            throw new KeyNotFoundException("Unknown audio event id: " + (eventId ?? "<null>"));
        }

        public static List<VCLAudioEventSpec> GetByBus(VCLAudioBus bus)
        {
            var result = new List<VCLAudioEventSpec>();
            foreach (var kv in Events)
            {
                if (kv.Value.Bus == bus) result.Add(kv.Value);
            }
            return result;
        }

        public static string GetFootstepEventId(string surfaceTag)
        {
            if (string.IsNullOrWhiteSpace(surfaceTag)) return FootstepConcrete;
            string tag = surfaceTag.Trim().ToLowerInvariant();
            if (tag.Contains("puddle") || tag.Contains("water") || tag.Contains("nuoc") || tag.Contains("nước") || tag.Contains("vung nuoc") || tag.Contains("vũng nước"))
                return FootstepPuddle;
            if (tag.Contains("terrazzo"))
                return FootstepTerrazzo;
            if (tag.Contains("gach") || tag.Contains("gạch") || tag.Contains("porcelain") || tag.Contains("tile") || tag.Contains("ceramic"))
                return FootstepTile;
            if (tag.Contains("wood") || tag.Contains("go") || tag.Contains("gỗ") || tag.Contains("walnut") || tag.Contains("parquet"))
                return FootstepWood;
            if (tag.Contains("metal") || tag.Contains("steel") || tag.Contains("iron") || tag.Contains("stair") || tag.Contains("thep") || tag.Contains("thép") || tag.Contains("sat") || tag.Contains("sắt"))
                return FootstepMetal;
            return FootstepConcrete;
        }

        public static float ComputeEffectiveVolume(float master, float busVolume, float defaultVolume, float volumeScale = 1f)
        {
            if (!VCLMiniJson.IsFinite(master) || !VCLMiniJson.IsFinite(busVolume)
                || !VCLMiniJson.IsFinite(defaultVolume) || !VCLMiniJson.IsFinite(volumeScale))
            {
                return 0f;
            }
            float m = Math.Max(0f, Math.Min(1f, master));
            float b = Math.Max(0f, Math.Min(1f, busVolume));
            float d = Math.Max(0f, Math.Min(1f, defaultVolume));
            float s = Math.Max(0f, Math.Min(2f, volumeScale));
            return Math.Max(0f, Math.Min(1f, m * b * d * s));
        }

        public static bool TryConsumeCooldown(string eventId, double nowSeconds, Dictionary<string, double> lastPlayed)
        {
            if (!TryGet(eventId, out var spec)) return false;
            if (!VCLMiniJson.IsFinite(nowSeconds)) return false;
            if (lastPlayed == null) return true;

            if (lastPlayed.TryGetValue(eventId, out double last) && VCLMiniJson.IsFinite(last))
            {
                if (nowSeconds >= last && (nowSeconds - last) < spec.CooldownSeconds)
                    return false;
            }

            lastPlayed[eventId] = nowSeconds;
            return true;
        }
    }
}
