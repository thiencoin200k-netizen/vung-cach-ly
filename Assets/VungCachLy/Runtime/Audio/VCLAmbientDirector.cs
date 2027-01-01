using System;
using System.Linq;
using UnityEngine;
using VungCachLy.Core;

namespace VungCachLy.Audio
{
    /// <summary>
    /// Tracks player zone, blackout state, local HP, and throttled zombie proximity to drive
    /// VCLAudioManager ambience crossfades, tension ducking, heartbeat, thunder, and B1 water drips.
    /// Completely disabled under --verify-*.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VCLAmbientDirector : MonoBehaviour
    {
        const float ZonePollInterval = 0.25f;
        const float ZombiePollInterval = 0.60f;
        const float TensionDeltaThreshold = 0.04f;

        public bool IsMutedForVerification { get; private set; }

        VCLAtmosphereController cachedAtmo;
        VCLStoryDirector cachedDirector;
        float nextZonePoll;
        float nextZombiePoll;
        float nextThunderTime;
        float nextDripTime;
        float zombieTension;

        string lastZoneId = "";
        bool lastBlackout;
        float lastTension = -1f;
        bool hasAppliedInitial;

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            IsMutedForVerification = args != null && args.Any(a => a != null && a.StartsWith("--verify-", StringComparison.Ordinal));
            if (IsMutedForVerification)
                return;

            nextThunderTime = Time.unscaledTime + UnityEngine.Random.Range(12f, 26f);
            nextDripTime = Time.unscaledTime + UnityEngine.Random.Range(2.5f, 6.5f);
        }

        void Update()
        {
            if (IsMutedForVerification)
                return;

            var audio = VCLAudioManager.Instance;
            if (audio == null || audio.IsMutedForVerification)
                return;

            var session = VCLSession.Instance;
            bool isPlaying = session != null && session.Playing;
            bool soloPaused = isPlaying && session.Paused && !session.Online;

            float now = Time.unscaledTime;
            if (now >= nextZonePoll)
            {
                nextZonePoll = now + ZonePollInterval;
                EvaluateAndPushZone(audio, session, isPlaying, now);
            }

            if (!soloPaused)
                UpdateAmbientOneShots(audio, session, isPlaying, now);
        }

        void EvaluateAndPushZone(VCLAudioManager audio, VCLSession session, bool isPlaying, float now)
        {
            if (cachedAtmo == null)
                cachedAtmo = FindAnyObjectByType<VCLAtmosphereController>();
            if (cachedDirector == null)
                cachedDirector = FindAnyObjectByType<VCLStoryDirector>();

            bool blackout = (cachedAtmo != null && cachedAtmo.blackout)
                || (cachedDirector != null && cachedDirector.Story != null && cachedDirector.Story.RequiresBlackout);

            string zoneId = "main_menu";
            float tension01 = 0f;

            if (isPlaying)
            {
                VCLPlayer localPlayer = GetLocalPlayer(session);
                if (localPlayer != null)
                {
                    Vector3 pos = localPlayer.transform.position;
                    zoneId = ResolveZoneId(pos);

                    if (now >= nextZombiePoll)
                    {
                        nextZombiePoll = now + ZombiePollInterval;
                        zombieTension = ComputeZombieTension(pos);
                    }

                    float lowHpTension = localPlayer.hp < 40f
                        ? Mathf.InverseLerp(40f, 0f, Mathf.Max(0f, localPlayer.hp)) * 0.65f
                        : 0f;

                    tension01 = Mathf.Clamp01(Mathf.Max(zombieTension, lowHpTension));
                }
                else
                {
                    zoneId = "apartment_0603";
                    zombieTension = 0f;
                }
            }
            else
            {
                zombieTension = 0f;
            }

            if (!hasAppliedInitial
                || zoneId != lastZoneId
                || blackout != lastBlackout
                || Mathf.Abs(tension01 - lastTension) > TensionDeltaThreshold)
            {
                hasAppliedInitial = true;
                lastZoneId = zoneId;
                lastBlackout = blackout;
                lastTension = tension01;
                audio.SetAmbienceZone(zoneId, blackout, tension01);
            }
        }

        static string ResolveZoneId(Vector3 pos)
        {
            float x = pos.x;
            float y = pos.y;
            float z = pos.z;

            if (y < -1f)
                return "basement_b1";
            if (y > 15f && x >= -0.07f && z >= 16f && z <= 24.5f)
                return "balcony";
            if (y > 15f && x >= -6.69f && x < -0.07f && z >= 15.9f && z <= 24.5f)
                return "apartment_0603";
            if (y > 15f && ((x < -6.69f && z >= -2.0f && z <= 24.5f) || (z < -6.69f && x >= -9.1f && x <= 24.5f)))
                return "hallway_floor6";
            if (y > 9f && y < 13.5f && z > -1.9f && z < 4.7f && x > -3.5f && x < 5.0f)
                return "room_0405";
            return "stairwell";
        }

        static float ComputeZombieTension(Vector3 playerPos)
        {
            VCLZombieController[] zombies = FindObjectsByType<VCLZombieController>(FindObjectsSortMode.None);
            if (zombies == null || zombies.Length == 0)
                return 0f;

            float maxTension = 0f;
            for (int i = 0; i < zombies.Length; i++)
            {
                VCLZombieController z = zombies[i];
                if (z == null || z.Brain == null)
                    continue;

                VCLZombieState state = z.Brain.State;
                if (state == VCLZombieState.Downed)
                    continue;

                Vector3 zPos = z.transform.position;
                if (Mathf.Abs(zPos.y - playerPos.y) > 3.5f)
                    continue;

                float dist = Vector3.Distance(zPos, playerPos);
                float proximity = Mathf.InverseLerp(18f, 2.2f, dist);
                float stateBonus = 0f;
                if (state == VCLZombieState.Attack)
                    stateBonus = 0.45f;
                else if (state == VCLZombieState.Chase)
                    stateBonus = 0.35f;
                else if (state == VCLZombieState.Alert)
                    stateBonus = 0.22f;
                else if (state == VCLZombieState.Investigate)
                    stateBonus = 0.12f;

                float t = Mathf.Clamp01(proximity * 0.72f + stateBonus);
                if (t > maxTension)
                    maxTension = t;
            }
            return maxTension;
        }

        void UpdateAmbientOneShots(VCLAudioManager audio, VCLSession session, bool isPlaying, float now)
        {
            string zone = string.IsNullOrEmpty(lastZoneId) ? audio.CurrentZoneId : lastZoneId;

            bool thunderZone = zone == "main_menu"
                || zone == "apartment_0603"
                || zone == "balcony"
                || zone == "hallway_floor6";

            if (thunderZone && now >= nextThunderTime)
            {
                nextThunderTime = now + UnityEngine.Random.Range(12f, 26f);
                float volScale = 0.55f;
                if (zone == "balcony")
                    volScale = 1.0f;
                else if (zone == "main_menu")
                    volScale = 0.62f;
                else if (zone == "hallway_floor6")
                    volScale = 0.38f;

                audio.Play(VCLAudioCatalog.Thunder, null, volScale, 0.08f);
            }

            if (zone == "basement_b1" || zone == "stairwell")
            {
                if (now >= nextDripTime)
                {
                    bool inB1 = zone == "basement_b1";
                    nextDripTime = now + (inB1
                        ? UnityEngine.Random.Range(2.5f, 6.5f)
                        : UnityEngine.Random.Range(8f, 16f));

                    Vector3 origin = Vector3.zero;
                    if (isPlaying)
                    {
                        VCLPlayer localPlayer = GetLocalPlayer(session);
                        if (localPlayer != null)
                            origin = localPlayer.transform.position;
                    }

                    Vector3 dripPos = new Vector3(
                        origin.x + UnityEngine.Random.Range(-6f, 6f),
                        origin.y + UnityEngine.Random.Range(1.8f, 3.0f),
                        origin.z + UnityEngine.Random.Range(-6f, 6f));

                    audio.Play(VCLAudioCatalog.B1Drip, dripPos, inB1 ? 0.90f : 0.62f, 0.12f);
                }
            }
        }

        static VCLPlayer GetLocalPlayer(VCLSession session)
        {
            if (session == null || session.Players == null)
                return null;
            VCLPlayer player;
            if (session.Players.TryGetValue(session.localId, out player))
                return player;
            return null;
        }
    }
}
