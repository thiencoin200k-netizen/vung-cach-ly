using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using VungCachLy.Core;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace VungCachLy.Audio
{
    [Serializable]
    public sealed class VCLAudioClipEntry
    {
        public string eventId;
        public AudioClip[] clips;
    }

    /// <summary>
    /// 5-bus spatial audio runtime manager for Vùng Cách Ly Chapter 1.
    /// Routes all events through VungCachLy.Core.VCLAudioCatalog (plus 5 extra M4 WAV events),
    /// pools 3D/2D one-shots, crossfades ambient beds, handles tension/voice ducking,
    /// avoids double Master attenuation with VCLSettings, and stays silent under --verify-*.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public sealed class VCLAudioManager : MonoBehaviour
    {
        const int Pool3DSize = 16;
        const int Pool2DSize = 4;
        const float CrossfadeSeconds = 1.35f;
        const float DuckSpeed = 3.2f;
        const string AudioRootFolder = "Assets/VungCachLy/Audio";
        const string HomeAudioPrefix = "Assets/VungCachLy/Audio/Home/";

        // Extra M4 WAV events not listed in the 45-event VCLAudioCatalog.
        const string EvMeleeHitWood = "melee_hit_wood";
        const string EvPcccSpray = "pccc_spray";
        const string EvMenuRainDrone = "menu_rain_drone";
        const string EvDistantCitySiren = "distant_city_siren";
        const string EvPingChime = "ping_chime";

        sealed class OneShotSlot
        {
            public AudioSource source;
            public VCLAudioBus bus;
            public float defaultVolume;
            public float volumeScale;
            public double startedAt;
            public bool active;
        }

        sealed class LoopChannel
        {
            public AudioSource source;
            public VCLAudioBus bus;
            public string eventId;
            public float defaultVolume;
            public float currentWeight;
            public float targetWeight;
            public float pitch = 1f;
        }

        public static VCLAudioManager Instance { get; private set; }

        public List<VCLAudioClipEntry> clipBank = new List<VCLAudioClipEntry>();

        public bool IsMutedForVerification { get; private set; }
        public int RegisteredEventCount { get { return runtimeClips.Count; } }
        public string CurrentZoneId { get; private set; } = "main_menu";
        public bool CurrentBlackout { get; private set; }
        public float CurrentTension { get; private set; }

        static readonly Dictionary<string, string> EventAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "melee_hit_flesh", VCLAudioCatalog.MeleeHit },
            { "melee_clang_metal", VCLAudioCatalog.MeleeClang },
            { "beer_can_throw", VCLAudioCatalog.CanThrow },
            { "beer_can_bounce", VCLAudioCatalog.CanBounce },
            { "can_clink", VCLAudioCatalog.CanBounce },
            { "door_creak", VCLAudioCatalog.DoorIronCreak },
            { "knock", VCLAudioCatalog.BaSauKnock },
            { "basau_knock_door", VCLAudioCatalog.BaSauKnock },
            { "siphon", VCLAudioCatalog.SiphonGlug },
            { "alarm", VCLAudioCatalog.AlarmSiren },
            { "h08_engine_start", VCLAudioCatalog.H08Start },
            { "h08_engine_sputter", VCLAudioCatalog.H08Sputter },
            { "battery", VCLAudioCatalog.BatterySwap },
            { "medkit", VCLAudioCatalog.Heal },
            { "water_drink", VCLAudioCatalog.Drink },
            { "ui_select", VCLAudioCatalog.UiClick }
        };

        static readonly Dictionary<string, string> HomeFallbackAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "switch", VCLAudioCatalog.FlashlightClick },
            { "latch", VCLAudioCatalog.PeepholeLatch },
            { "chime", EvPingChime }
        };

        static readonly Dictionary<string, VCLAudioEventSpec> ExtraSpecs = BuildExtraSpecs();

        readonly Dictionary<string, List<AudioClip>> runtimeClips = new Dictionary<string, List<AudioClip>>(StringComparer.Ordinal);
        readonly Dictionary<string, int> lastVariantIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        readonly Dictionary<string, double> lastPlayedCatalog = new Dictionary<string, double>(StringComparer.Ordinal);
        readonly Dictionary<string, double> lastPlayedExtra = new Dictionary<string, double>(StringComparer.Ordinal);

        OneShotSlot[] pool3D;
        OneShotSlot[] pool2D;
        LoopChannel rainLoopA;
        LoopChannel rainLoopB;
        LoopChannel humLoop;
        LoopChannel droneLoop;
        LoopChannel sirenLoop;
        LoopChannel heartbeatLoop;
        LoopChannel[] allLoops;
        int activeRainSlot;
        bool initialized;

        float masterVol = 0.8f;
        float sfxVol = 1.0f;
        float musicVol = 0.7f;
        float ambienceVol = 0.85f;
        float voiceVol = 1.0f;

        float ambienceDuck = 1.0f;
        float musicDuck = 1.0f;
        bool explicitVoiceActive;
        float voiceDuckUntil;

        static Dictionary<string, VCLAudioEventSpec> BuildExtraSpecs()
        {
            var dict = new Dictionary<string, VCLAudioEventSpec>(StringComparer.Ordinal);
            dict[EvMeleeHitWood] = new VCLAudioEventSpec(EvMeleeHitWood, VCLAudioBus.SFX, 0.80f, 0.10f, false, true, 14f, 0.08f, "Assets/VungCachLy/Audio/Combat/melee_hit_wood.wav");
            dict[EvPcccSpray] = new VCLAudioEventSpec(EvPcccSpray, VCLAudioBus.SFX, 0.85f, 0.35f, false, true, 18f, 0.06f, "Assets/VungCachLy/Audio/Combat/pccc_spray.wav");
            dict[EvMenuRainDrone] = new VCLAudioEventSpec(EvMenuRainDrone, VCLAudioBus.Ambience, 0.55f, 0f, true, false, 0f, 0f, "Assets/VungCachLy/Audio/Ambience/menu_rain_drone.wav");
            dict[EvDistantCitySiren] = new VCLAudioEventSpec(EvDistantCitySiren, VCLAudioBus.Ambience, 0.22f, 0f, true, false, 0f, 0f, "Assets/VungCachLy/Audio/Ambience/distant_city_siren.wav");
            dict[EvPingChime] = new VCLAudioEventSpec(EvPingChime, VCLAudioBus.SFX, 0.65f, 0.25f, false, false, 0f, 0.02f, "Assets/VungCachLy/Audio/UI/ping_chime.wav");
            return dict;
        }

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            IsMutedForVerification = args != null && args.Any(a => a != null && a.StartsWith("--verify-", StringComparison.Ordinal));

            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            if (IsMutedForVerification)
                return;

            // Read existing AudioListener.volume without overwriting it (VCLSettings owns master AudioListener.volume).
            masterVol = SanitizeUnit(AudioListener.volume, 0.8f);

            BuildAudioSources();
            IngestSerializedClipBank();
#if UNITY_EDITOR
            DiscoverEditorClips();
#endif
            initialized = true;
            UpdateAmbienceTargets(CurrentZoneId, CurrentBlackout, CurrentTension, true);
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            if (IsMutedForVerification || !initialized)
                return;

            float dt = Time.unscaledDeltaTime;
            if (!VCLMiniJson.IsFinite(dt) || dt <= 0f)
                return;
            if (dt > 0.25f)
                dt = 0.25f;

            // Smooth tension ducking for ambience and voice ducking for music.
            float targetAmbDuck = Mathf.Lerp(1f, 0.58f, CurrentTension);
            bool voiceActive = explicitVoiceActive || Time.unscaledTime < voiceDuckUntil;
            float targetMusicDuck = voiceActive ? 0.72f : 1f;

            ambienceDuck = Mathf.MoveTowards(ambienceDuck, targetAmbDuck, DuckSpeed * dt);
            musicDuck = Mathf.MoveTowards(musicDuck, targetMusicDuck, DuckSpeed * dt);

            float fadeStep = dt / CrossfadeSeconds;
            for (int i = 0; i < allLoops.Length; i++)
            {
                LoopChannel ch = allLoops[i];
                ch.currentWeight = Mathf.MoveTowards(ch.currentWeight, ch.targetWeight, fadeStep);

                if (ch.currentWeight <= 0.0005f && ch.targetWeight <= 0.0005f)
                {
                    ch.currentWeight = 0f;
                    if (ch.source.isPlaying)
                        ch.source.Stop();
                    ch.source.volume = 0f;
                    continue;
                }

                if (ch.source.clip != null && !ch.source.isPlaying && ch.targetWeight > 0.0005f)
                    ch.source.Play();

                ch.source.pitch = ch.pitch;
                ch.source.volume = ComputeSourceVolume(ch.bus, ch.defaultVolume, ch.currentWeight);
            }

            RefreshPoolTrackingAndVolumes(pool3D);
            RefreshPoolTrackingAndVolumes(pool2D);
        }

        public void ApplyBusVolumes(float master, float sfx, float music, float ambience, float voice)
        {
            if (IsMutedForVerification)
                return;

            masterVol = SanitizeUnit(master, masterVol);
            sfxVol = SanitizeUnit(sfx, sfxVol);
            musicVol = SanitizeUnit(music, musicVol);
            ambienceVol = SanitizeUnit(ambience, ambienceVol);
            voiceVol = SanitizeUnit(voice, voiceVol);

            // Single source of truth for Master attenuation; per-source gains pass master = 1f.
            AudioListener.volume = masterVol;

            if (!initialized)
                return;

            for (int i = 0; i < allLoops.Length; i++)
            {
                LoopChannel ch = allLoops[i];
                ch.source.volume = ComputeSourceVolume(ch.bus, ch.defaultVolume, ch.currentWeight);
            }

            RefreshPoolTrackingAndVolumes(pool3D);
            RefreshPoolTrackingAndVolumes(pool2D);
        }

        public void SetVoiceActive(bool active)
        {
            if (IsMutedForVerification)
                return;
            explicitVoiceActive = active;
        }

        public void Play(string eventId, Vector3? worldPos = null, float volumeScale = 1f, float pitchJitter = 0.05f)
        {
            if (IsMutedForVerification || !initialized)
                return;
            PlayInternal(eventId, worldPos, volumeScale, pitchJitter, 1f, false, null);
        }

        public void PlayFootstep(string surfaceTag, float speedRatio, bool crouching, Vector3 pos)
        {
            if (IsMutedForVerification || !initialized)
                return;

            string eventId = VCLAudioCatalog.GetFootstepEventId(surfaceTag);
            float ratio = SanitizeUnit(speedRatio, 0f);
            float volScale = crouching ? 0.35f : Mathf.Lerp(0.45f, 1.0f, ratio);
            float basePitch = crouching ? 0.92f : 1.0f;
            PlayInternal(eventId, pos, volScale, 0.08f, basePitch, false, null);
        }

        public void SetAmbienceZone(string zoneId, bool blackout, float tension01)
        {
            if (IsMutedForVerification)
                return;

            string normalizedZone = string.IsNullOrWhiteSpace(zoneId)
                ? "apartment_0603"
                : zoneId.Trim().ToLowerInvariant();
            float clampedTension = SanitizeUnit(tension01, 0f);

            CurrentZoneId = normalizedZone;
            CurrentBlackout = blackout;
            CurrentTension = clampedTension;

            if (initialized)
                UpdateAmbienceTargets(normalizedZone, blackout, clampedTension, false);
        }

        public void TestBus(VCLAudioBus bus)
        {
            if (IsMutedForVerification || !initialized)
                return;

            string eventId;
            switch (bus)
            {
                case VCLAudioBus.Master:
                    eventId = VCLAudioCatalog.UiConfirm;
                    break;
                case VCLAudioBus.SFX:
                    eventId = VCLAudioCatalog.UiClick;
                    break;
                case VCLAudioBus.Music:
                    eventId = HasEvent(VCLAudioCatalog.UiObjective) ? VCLAudioCatalog.UiObjective : VCLAudioCatalog.Sting;
                    break;
                case VCLAudioBus.Ambience:
                    eventId = VCLAudioCatalog.Thunder;
                    break;
                case VCLAudioBus.Voice:
                    eventId = VCLAudioCatalog.ZombieGroan;
                    break;
                default:
                    eventId = VCLAudioCatalog.UiClick;
                    break;
            }

            PlayInternal(eventId, null, 1f, 0f, 1f, true, bus);
        }

        public void RegisterClip(string eventId, AudioClip clip)
        {
            if (IsMutedForVerification || clip == null)
                return;

            string canonical = NormalizeEventId(eventId);
            if (string.IsNullOrEmpty(canonical))
                return;

            List<AudioClip> list;
            if (!runtimeClips.TryGetValue(canonical, out list))
            {
                list = new List<AudioClip>();
                runtimeClips[canonical] = list;
            }
            if (!list.Contains(clip))
                list.Add(clip);

            if (initialized && IsLoopBedEvent(canonical))
                UpdateAmbienceTargets(CurrentZoneId, CurrentBlackout, CurrentTension, false);
        }

        public void RegisterClips(string eventId, AudioClip[] clips)
        {
            if (IsMutedForVerification || clips == null || clips.Length == 0)
                return;

            string canonical = NormalizeEventId(eventId);
            if (string.IsNullOrEmpty(canonical))
                return;

            List<AudioClip> list;
            if (!runtimeClips.TryGetValue(canonical, out list))
            {
                list = new List<AudioClip>();
                runtimeClips[canonical] = list;
            }

            bool added = false;
            for (int i = 0; i < clips.Length; i++)
            {
                AudioClip c = clips[i];
                if (c != null && !list.Contains(c))
                {
                    list.Add(c);
                    added = true;
                }
            }

            if (added && initialized && IsLoopBedEvent(canonical))
                UpdateAmbienceTargets(CurrentZoneId, CurrentBlackout, CurrentTension, false);
        }

        public bool HasEvent(string eventId)
        {
            string canonical = NormalizeEventId(eventId);
            if (string.IsNullOrEmpty(canonical))
                return false;
            List<AudioClip> list;
            return runtimeClips.TryGetValue(canonical, out list) && list != null && list.Count > 0;
        }

        public static string NormalizeEventId(string rawEventId)
        {
            if (string.IsNullOrWhiteSpace(rawEventId))
                return string.Empty;

            string trimmed = rawEventId.Trim().ToLowerInvariant().Replace('-', '_').Replace(' ', '_');
            string stripped = StripTrailingVariantSuffix(trimmed);

            string aliased;
            if (EventAliases.TryGetValue(stripped, out aliased))
                return aliased;
            if (EventAliases.TryGetValue(trimmed, out aliased))
                return aliased;

            return stripped;
        }

        static string StripTrailingVariantSuffix(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= 3)
                return value;

            int len = value.Length;
            if (value[len - 3] == '_' && char.IsDigit(value[len - 2]) && char.IsDigit(value[len - 1]))
                return value.Substring(0, len - 3);

            return value;
        }

        static bool IsLoopBedEvent(string canonical)
        {
            return canonical == VCLAudioCatalog.RainGlass
                || canonical == VCLAudioCatalog.RainStorm
                || canonical == EvMenuRainDrone
                || canonical == VCLAudioCatalog.HumFluorescent
                || canonical == VCLAudioCatalog.BlackoutDrone
                || canonical == EvDistantCitySiren
                || canonical == VCLAudioCatalog.Heartbeat;
        }

        static bool TryGetSpec(string canonical, out VCLAudioEventSpec spec, out bool isCatalogEvent)
        {
            if (VCLAudioCatalog.TryGet(canonical, out spec))
            {
                isCatalogEvent = true;
                return true;
            }
            if (ExtraSpecs.TryGetValue(canonical, out spec))
            {
                isCatalogEvent = false;
                return true;
            }
            spec = null;
            isCatalogEvent = false;
            return false;
        }

        void PlayInternal(
            string eventId,
            Vector3? worldPos,
            float volumeScale,
            float pitchJitter,
            float basePitch,
            bool ignoreCooldown,
            VCLAudioBus? busOverride)
        {
            string canonical = NormalizeEventId(eventId);
            if (string.IsNullOrEmpty(canonical))
                return;

            VCLAudioEventSpec spec;
            bool isCatalog;
            if (!TryGetSpec(canonical, out spec, out isCatalog))
                return;

            if (!VCLMiniJson.IsFinite(volumeScale) || volumeScale <= 0f)
                return;

            AudioClip clip = PickClip(canonical);
            if (clip == null)
                return;

            double now = Time.unscaledTime;
            if (!ignoreCooldown)
            {
                bool allowed = isCatalog
                    ? VCLAudioCatalog.TryConsumeCooldown(canonical, now, lastPlayedCatalog)
                    : TryConsumeExtraCooldown(canonical, spec.CooldownSeconds, now);
                if (!allowed)
                    return;
            }

            VCLAudioBus bus = busOverride.HasValue ? busOverride.Value : spec.Bus;
            float effectiveVol = ComputeSourceVolume(bus, spec.DefaultVolume, volumeScale);
            if (effectiveVol <= 0.0001f)
                return;

            bool use3D = spec.Is3D && worldPos.HasValue && !busOverride.HasValue;
            OneShotSlot slot = AcquireSlot(use3D ? pool3D : pool2D, now);
            AudioSource src = slot.source;
            src.Stop();

            if (use3D)
            {
                src.transform.position = worldPos.Value;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.dopplerLevel = 0f;
                src.minDistance = 1.5f;
                src.maxDistance = spec.MaxDistance > 0f ? spec.MaxDistance : 24f;
            }
            else
            {
                src.spatialBlend = 0f;
                src.dopplerLevel = 0f;
            }

            float jitter = 0f;
            if (spec.PitchJitter > 0f && VCLMiniJson.IsFinite(pitchJitter) && pitchJitter > 0f)
                jitter = Mathf.Clamp(Mathf.Min(pitchJitter, spec.PitchJitter), 0f, 0.5f);

            float safeBasePitch = VCLMiniJson.IsFinite(basePitch) ? basePitch : 1f;
            float pitch = jitter > 0f
                ? Mathf.Clamp(safeBasePitch + UnityEngine.Random.Range(-jitter, jitter), 0.5f, 1.5f)
                : Mathf.Clamp(safeBasePitch, 0.5f, 1.5f);

            slot.bus = bus;
            slot.defaultVolume = spec.DefaultVolume;
            slot.volumeScale = Mathf.Clamp(volumeScale, 0f, 2f);
            slot.startedAt = now;
            slot.active = true;

            src.clip = clip;
            src.loop = false;
            src.pitch = pitch;
            src.volume = effectiveVol;
            src.Play();

            if (bus == VCLAudioBus.Voice && !busOverride.HasValue)
            {
                float clipDur = clip.length > 0f ? clip.length : 1.0f;
                voiceDuckUntil = Mathf.Max(voiceDuckUntil, Time.unscaledTime + Mathf.Clamp(clipDur, 0.4f, 4.0f));
            }
        }

        bool TryConsumeExtraCooldown(string eventId, float cooldownSeconds, double nowSeconds)
        {
            if (!VCLMiniJson.IsFinite(nowSeconds))
                return false;

            double last;
            if (lastPlayedExtra.TryGetValue(eventId, out last) && VCLMiniJson.IsFinite(last))
            {
                if (nowSeconds >= last && (nowSeconds - last) < cooldownSeconds)
                    return false;
            }

            lastPlayedExtra[eventId] = nowSeconds;
            return true;
        }

        AudioClip PickClip(string canonical)
        {
            List<AudioClip> list;
            if (!runtimeClips.TryGetValue(canonical, out list) || list == null || list.Count == 0)
                return null;

            if (list.Count == 1)
                return list[0];

            int lastIdx;
            if (!lastVariantIndex.TryGetValue(canonical, out lastIdx))
                lastIdx = -1;

            int idx = UnityEngine.Random.Range(0, list.Count);
            if (idx == lastIdx)
                idx = (idx + 1) % list.Count;

            lastVariantIndex[canonical] = idx;
            return list[idx];
        }

        OneShotSlot AcquireSlot(OneShotSlot[] pool, double now)
        {
            int oldestIdx = 0;
            double oldestTime = double.MaxValue;

            for (int i = 0; i < pool.Length; i++)
            {
                OneShotSlot slot = pool[i];
                if (!slot.source.isPlaying)
                    return slot;

                if (slot.startedAt < oldestTime)
                {
                    oldestTime = slot.startedAt;
                    oldestIdx = i;
                }
            }

            return pool[oldestIdx];
        }

        void RefreshPoolTrackingAndVolumes(OneShotSlot[] pool)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                OneShotSlot slot = pool[i];
                if (!slot.active)
                    continue;
                if (!slot.source.isPlaying)
                {
                    slot.active = false;
                    continue;
                }
                slot.source.volume = ComputeSourceVolume(slot.bus, slot.defaultVolume, slot.volumeScale);
            }
        }

        float ComputeSourceVolume(VCLAudioBus bus, float defaultVolume, float volumeScale)
        {
            float busGain = GetBusVolume(bus) * GetDuckMultiplier(bus);
            return VCLAudioCatalog.ComputeEffectiveVolume(1f, busGain, defaultVolume, volumeScale);
        }

        float GetBusVolume(VCLAudioBus bus)
        {
            switch (bus)
            {
                case VCLAudioBus.Master: return 1f; // Applied once at AudioListener.volume.
                case VCLAudioBus.SFX: return sfxVol;
                case VCLAudioBus.Music: return musicVol;
                case VCLAudioBus.Ambience: return ambienceVol;
                case VCLAudioBus.Voice: return voiceVol;
                default: return 1f;
            }
        }

        float GetDuckMultiplier(VCLAudioBus bus)
        {
            if (bus == VCLAudioBus.Ambience)
                return ambienceDuck;
            if (bus == VCLAudioBus.Music)
                return musicDuck;
            return 1f;
        }

        static float SanitizeUnit(float value, float fallback)
        {
            if (!VCLMiniJson.IsFinite(value))
                return Mathf.Clamp01(fallback);
            return Mathf.Clamp01(value);
        }

        void BuildAudioSources()
        {
            var root = new GameObject("VCL_AudioSources");
            root.transform.SetParent(transform, false);

            pool3D = new OneShotSlot[Pool3DSize];
            for (int i = 0; i < Pool3DSize; i++)
            {
                var go = new GameObject("Pool3D_" + i);
                go.transform.SetParent(root.transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.dopplerLevel = 0f;
                src.minDistance = 1.5f;
                src.maxDistance = 24f;
                pool3D[i] = new OneShotSlot { source = src };
            }

            pool2D = new OneShotSlot[Pool2DSize];
            for (int i = 0; i < Pool2DSize; i++)
            {
                var go = new GameObject("Pool2D_" + i);
                go.transform.SetParent(root.transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.dopplerLevel = 0f;
                pool2D[i] = new OneShotSlot { source = src };
            }

            rainLoopA = CreateLoopChannel(root.transform, "Loop_RainA", VCLAudioBus.Ambience, VCLAudioCatalog.RainGlass, 0.55f);
            rainLoopB = CreateLoopChannel(root.transform, "Loop_RainB", VCLAudioBus.Ambience, VCLAudioCatalog.RainStorm, 0.65f);
            humLoop = CreateLoopChannel(root.transform, "Loop_Hum", VCLAudioBus.Ambience, VCLAudioCatalog.HumFluorescent, 0.25f);
            droneLoop = CreateLoopChannel(root.transform, "Loop_BlackoutDrone", VCLAudioBus.Ambience, VCLAudioCatalog.BlackoutDrone, 0.48f);
            sirenLoop = CreateLoopChannel(root.transform, "Loop_CitySiren", VCLAudioBus.Ambience, EvDistantCitySiren, 0.22f);
            heartbeatLoop = CreateLoopChannel(root.transform, "Loop_Heartbeat", VCLAudioBus.Music, VCLAudioCatalog.Heartbeat, 0.65f);

            allLoops = new LoopChannel[] { rainLoopA, rainLoopB, humLoop, droneLoop, sirenLoop, heartbeatLoop };
        }

        static LoopChannel CreateLoopChannel(Transform parent, string name, VCLAudioBus bus, string eventId, float defaultVol)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.dopplerLevel = 0f;
            src.volume = 0f;
            return new LoopChannel
            {
                source = src,
                bus = bus,
                eventId = eventId,
                defaultVolume = defaultVol
            };
        }

        void UpdateAmbienceTargets(string zoneId, bool blackout, float tension01, bool immediate)
        {
            string rainEvent = VCLAudioCatalog.RainGlass;
            float rainWeight = 0f;
            float humWeight = 0f;
            float droneWeight = 0f;
            float sirenWeight = 0f;

            switch (zoneId)
            {
                case "main_menu":
                    rainEvent = HasEvent(EvMenuRainDrone) ? EvMenuRainDrone : VCLAudioCatalog.RainGlass;
                    rainWeight = 0.95f;
                    sirenWeight = 0.45f;
                    humWeight = 0f;
                    droneWeight = 0.15f;
                    break;
                case "balcony":
                    rainEvent = HasEvent(VCLAudioCatalog.RainStorm) ? VCLAudioCatalog.RainStorm : VCLAudioCatalog.RainGlass;
                    rainWeight = 1.0f;
                    sirenWeight = 0.55f;
                    humWeight = 0f;
                    droneWeight = blackout ? 0.35f : 0.05f;
                    break;
                case "apartment_0603":
                    rainEvent = VCLAudioCatalog.RainGlass;
                    rainWeight = 0.85f;
                    sirenWeight = 0.20f;
                    humWeight = blackout ? 0f : 0.65f;
                    droneWeight = blackout ? 0.55f : 0f;
                    break;
                case "hallway_floor6":
                    rainEvent = VCLAudioCatalog.RainGlass;
                    rainWeight = 0.35f;
                    sirenWeight = 0.08f;
                    humWeight = blackout ? 0f : 0.85f;
                    droneWeight = blackout ? 0.80f : 0.12f;
                    break;
                case "stairwell":
                    rainEvent = VCLAudioCatalog.RainGlass;
                    rainWeight = 0.15f;
                    sirenWeight = 0f;
                    humWeight = blackout ? 0f : 0.45f;
                    droneWeight = blackout ? 0.92f : 0.45f;
                    break;
                case "room_0405":
                    rainEvent = VCLAudioCatalog.RainGlass;
                    rainWeight = 0.22f;
                    sirenWeight = 0f;
                    humWeight = blackout ? 0f : 0.30f;
                    droneWeight = blackout ? 0.88f : 0.35f;
                    break;
                case "basement_b1":
                    rainEvent = VCLAudioCatalog.RainGlass;
                    rainWeight = 0f;
                    sirenWeight = 0f;
                    humWeight = 0f;
                    droneWeight = 1.0f;
                    break;
                default:
                    rainEvent = VCLAudioCatalog.RainGlass;
                    rainWeight = 0.45f;
                    sirenWeight = 0.10f;
                    humWeight = blackout ? 0f : 0.40f;
                    droneWeight = blackout ? 0.70f : 0.10f;
                    break;
            }

            CrossfadeRainBed(rainEvent, rainWeight, immediate);
            AssignLoopTarget(humLoop, VCLAudioCatalog.HumFluorescent, humWeight, 1f, immediate);
            AssignLoopTarget(droneLoop, VCLAudioCatalog.BlackoutDrone, droneWeight, 1f, immediate);
            AssignLoopTarget(sirenLoop, EvDistantCitySiren, sirenWeight, 1f, immediate);

            float heartbeatWeight = tension01 <= 0.25f ? 0f : Mathf.InverseLerp(0.25f, 1.0f, tension01);
            float heartbeatPitch = Mathf.Lerp(0.92f, 1.28f, tension01);
            AssignLoopTarget(heartbeatLoop, VCLAudioCatalog.Heartbeat, heartbeatWeight, heartbeatPitch, immediate);
        }

        void CrossfadeRainBed(string targetEventId, float targetWeight, bool immediate)
        {
            AudioClip clip = GetFirstClip(targetEventId);
            VCLAudioEventSpec spec;
            bool unusedCatalog;
            float defVol = TryGetSpec(targetEventId, out spec, out unusedCatalog) ? spec.DefaultVolume : 0.55f;

            LoopChannel active = activeRainSlot == 0 ? rainLoopA : rainLoopB;
            LoopChannel other = activeRainSlot == 0 ? rainLoopB : rainLoopA;

            if (active.eventId == targetEventId && (active.source.clip == clip || clip == null))
            {
                active.defaultVolume = defVol;
                active.targetWeight = clip != null ? targetWeight : 0f;
                other.targetWeight = 0f;
            }
            else if (other.eventId == targetEventId && other.source.clip == clip && clip != null)
            {
                activeRainSlot = activeRainSlot == 0 ? 1 : 0;
                other.defaultVolume = defVol;
                other.targetWeight = targetWeight;
                active.targetWeight = 0f;
            }
            else
            {
                LoopChannel targetSlot = other;
                LoopChannel fadeOutSlot = active;
                if (active.currentWeight < other.currentWeight)
                {
                    targetSlot = active;
                    fadeOutSlot = other;
                }
                else
                {
                    activeRainSlot = activeRainSlot == 0 ? 1 : 0;
                }

                targetSlot.eventId = targetEventId;
                targetSlot.defaultVolume = defVol;
                targetSlot.source.Stop();
                targetSlot.source.clip = clip;
                targetSlot.currentWeight = immediate ? targetWeight : 0f;
                targetSlot.targetWeight = clip != null ? targetWeight : 0f;
                fadeOutSlot.targetWeight = 0f;

                if (clip != null && targetSlot.targetWeight > 0.0005f)
                    targetSlot.source.Play();
            }

            if (immediate)
            {
                for (int i = 0; i < 2; i++)
                {
                    LoopChannel ch = i == 0 ? rainLoopA : rainLoopB;
                    ch.currentWeight = ch.targetWeight;
                    ch.source.volume = ComputeSourceVolume(ch.bus, ch.defaultVolume, ch.currentWeight);
                    if (ch.currentWeight <= 0.0005f && ch.source.isPlaying)
                        ch.source.Stop();
                }
            }
        }

        void AssignLoopTarget(LoopChannel ch, string eventId, float targetWeight, float pitch, bool immediate)
        {
            AudioClip clip = GetFirstClip(eventId);
            ch.eventId = eventId;
            ch.pitch = pitch;

            if (ch.source.clip != clip)
            {
                ch.source.Stop();
                ch.source.clip = clip;
            }

            ch.targetWeight = clip != null ? Mathf.Clamp01(targetWeight) : 0f;
            if (immediate)
            {
                ch.currentWeight = ch.targetWeight;
                ch.source.pitch = ch.pitch;
                ch.source.volume = ComputeSourceVolume(ch.bus, ch.defaultVolume, ch.currentWeight);
                if (ch.currentWeight > 0.0005f && clip != null && !ch.source.isPlaying)
                    ch.source.Play();
                else if (ch.currentWeight <= 0.0005f && ch.source.isPlaying)
                    ch.source.Stop();
            }
            else if (ch.targetWeight > 0.0005f && clip != null && !ch.source.isPlaying)
            {
                ch.source.pitch = ch.pitch;
                ch.source.volume = ComputeSourceVolume(ch.bus, ch.defaultVolume, ch.currentWeight);
                ch.source.Play();
            }
        }

        AudioClip GetFirstClip(string canonical)
        {
            List<AudioClip> list;
            if (runtimeClips.TryGetValue(canonical, out list) && list != null && list.Count > 0)
                return list[0];
            return null;
        }

        void IngestSerializedClipBank()
        {
            if (clipBank == null)
                return;

            for (int i = 0; i < clipBank.Count; i++)
            {
                VCLAudioClipEntry entry = clipBank[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.eventId) || entry.clips == null)
                    continue;
                RegisterClips(entry.eventId, entry.clips);
            }
        }

#if UNITY_EDITOR
        void DiscoverEditorClips()
        {
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new string[] { AudioRootFolder });
            if (guids == null || guids.Length == 0)
                return;

            var paths = new List<string>(guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!string.IsNullOrEmpty(path))
                    paths.Add(path.Replace('\\', '/'));
            }
            paths.Sort(StringComparer.OrdinalIgnoreCase);

            var homeFallbackPaths = new List<string>();
            for (int i = 0; i < paths.Count; i++)
            {
                string path = paths[i];
                if (path.StartsWith(HomeAudioPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    homeFallbackPaths.Add(path);
                    continue;
                }

                string stem = Path.GetFileNameWithoutExtension(path);
                string canonical = NormalizeEventId(stem);
                if (string.IsNullOrEmpty(canonical))
                    continue;

                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null)
                    RegisterClipInternal(canonical, clip);
            }

            // Preserved Assets/VungCachLy/Audio/Home/*.wav never shadow primary M4 WAVs.
            for (int i = 0; i < homeFallbackPaths.Count; i++)
            {
                string path = homeFallbackPaths[i];
                string stem = Path.GetFileNameWithoutExtension(path);
                string targetEvent;
                if (!HomeFallbackAliases.TryGetValue(stem, out targetEvent))
                    continue;

                if (HasEvent(targetEvent))
                    continue;

                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null)
                    RegisterClipInternal(targetEvent, clip);
            }
        }

        void RegisterClipInternal(string canonical, AudioClip clip)
        {
            List<AudioClip> list;
            if (!runtimeClips.TryGetValue(canonical, out list))
            {
                list = new List<AudioClip>();
                runtimeClips[canonical] = list;
            }
            if (!list.Contains(clip))
                list.Add(clip);
        }
#endif
    }
}
