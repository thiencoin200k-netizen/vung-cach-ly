using System;
using System.Linq;
using UnityEngine;
using VungCachLy.Core;

namespace VungCachLy
{
    /// <summary>
    /// Hybrid Solo AI Companion (Mỹ) ↔ Seamless Co-op 2-Player Takeover.
    /// Features obstacle whisker steering, stealth crouch sync, companion flashlight sync,
    /// automatic downed-player revive, zombie hearing-bonus warnings, and host disconnect recovery.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VCLCompanionAI : MonoBehaviour
    {
        public float followDistance = 2.0f;
        public float maxCatchupDistance = 5.5f;
        public bool IsAIActive => aiActive;
        public VCLPlayer CompanionPlayer => companion;
        public VCLCompanionOrder CurrentOrder { get; private set; } = VCLCompanionOrder.FollowClose;

        VCLPlayer companion;
        Light companionFlashlight;
        VCLAtmosphereController cachedAtmo;
        bool aiActive;
        bool verificationMode;
        float nextWarningTime;
        float nextShareTime;
        float stuckTimer;

        public void SetOrder(VCLCompanionOrder order) { CurrentOrder = order; }

        public string GetOrderLabel() => CurrentOrder switch
        {
            VCLCompanionOrder.HoldStealth => "Giữ vị trí & ẩn nấp",
            VCLCompanionOrder.CoverAndAlert => "Yểm trợ & cảnh giới",
            _ => "Đi sát bảo vệ"
        };

        public void CycleOrder(VCLSession session = null)
        {
            CurrentOrder = (VCLCompanionOrder)(((int)CurrentOrder + 1) % 3);
            session?.ShowMessage("Mỹ: Em chuyển sang chế độ \"" + GetOrderLabel() + "\" nha anh!");
        }

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            verificationMode = args.Any(a => a.StartsWith("--verify-"));
        }

        void Start()
        {
            var session = VCLSession.Instance;
            if (session) session.PlayerConnectionChanged += OnPlayerConnection;
            cachedAtmo = FindAnyObjectByType<VCLAtmosphereController>();
        }

        void OnDestroy()
        {
            var session = VCLSession.Instance;
            if (session) session.PlayerConnectionChanged -= OnPlayerConnection;
        }

        void OnPlayerConnection(int id, bool connected)
        {
            if (id != 2) return;
            var session = VCLSession.Instance;
            if (!session) return;
            if (connected && session.Players.TryGetValue(2, out var p2))
            {
                aiActive = false;
                p2.isCompanionAI = false;
                p2.intent = Vector2.zero;
                p2.sprint = false;
                companion = p2;
            }
            // Host stays authoritative after guest disconnects (Online remains true on host)
            else if (!connected && session.Playing && session.Authoritative && !verificationMode)
            {
                ActivateCompanion(session);
            }
        }

        void Update()
        {
            if (verificationMode) return;
            var session = VCLSession.Instance;
            if (!session || !session.Playing || session.Paused) return;
            if (!session.Online && !aiActive && session.Players.ContainsKey(1))
            {
                ActivateCompanion(session);
            }
            if (!aiActive || !companion || !session.Players.TryGetValue(1, out var lead) || !lead) return;

            // 1. Stealth crouch sync (HoldStealth forces crouch)
            companion.crouching = (CurrentOrder == VCLCompanionOrder.HoldStealth) || (lead.crouching && !lead.IsDowned);

            // 2. Flashlight sync during blackout (off during HoldStealth)
            if (cachedAtmo == null) cachedAtmo = FindAnyObjectByType<VCLAtmosphereController>();
            UpdateCompanionFlashlight(CurrentOrder != VCLCompanionOrder.HoldStealth && cachedAtmo != null && cachedAtmo.blackout && cachedAtmo.flashlightOn);

            // 3. Zombie proximity warning leveraging Mỹ's HearingBonus
            CheckZombieProximityWarning(session, lead);

            // 4. Priority: Rescue grabbed Thiên with immediate shove!
            if (lead.IsGrabbed)
            {
                Vector3 toLead = lead.transform.position - companion.transform.position;
                toLead.y = 0f;
                if (toLead.magnitude > 1.9f)
                {
                    Vector3 steerDir = SteerAroundObstacles(companion.transform.position, toLead.normalized);
                    companion.yaw = Mathf.Atan2(steerDir.x, steerDir.z) * Mathf.Rad2Deg;
                    companion.intent = Vector2.up;
                    companion.sprint = true;
                }
                else
                {
                    lead.ReleaseGrab(true);
                    session.ShowMessage("Mỹ: Tránh xa anh Thiên ra! Em đẩy nó rồi anh ơi!");
                }
                companion.lastInputTime = Time.unscaledTime;
                return;
            }

            // 5. Priority: Share bandage/water if Thiên is critically injured or bleeding
            if ((lead.IsBleeding || lead.hp < 35f) && Time.time >= nextShareTime && Vector3.Distance(companion.transform.position, lead.transform.position) < 3.6f)
            {
                nextShareTime = Time.time + 28f;
                if (lead.Inventory.GetItemCount(VCLItemId.BangGac) == 0)
                {
                    lead.Inventory.AddItem(VCLItemId.BangGac, 1);
                    session.ShowMessage("Mỹ: Anh cầm cuộn băng gạc dự phòng của em nè — bấm [N] băng lại liền đi anh!");
                }
                else if (lead.stamina < 25f && lead.Inventory.GetItemCount(VCLItemId.NuocUong) == 0)
                {
                    lead.Inventory.AddItem(VCLItemId.NuocUong, 1);
                    session.ShowMessage("Mỹ: Anh uống miếng nước cho lại sức đi anh!");
                }
            }

            // 6. Priority: Revive downed Thiên
            if (lead.IsDowned)
            {
                Vector3 toLead = lead.transform.position - companion.transform.position;
                toLead.y = 0f;
                float d = toLead.magnitude;
                if (d > 1.35f)
                {
                    Vector3 steerDir = SteerAroundObstacles(companion.transform.position, toLead.normalized);
                    companion.yaw = Mathf.Atan2(steerDir.x, steerDir.z) * Mathf.Rad2Deg;
                    companion.intent = Vector2.up;
                    companion.sprint = true;
                }
                else
                {
                    companion.intent = Vector2.zero;
                    companion.sprint = false;
                    companion.crouching = true;
                    lead.ReviveProgress = Mathf.Clamp01(lead.ReviveProgress + Time.deltaTime / 3.5f);
                    if (lead.ReviveProgress >= 1f)
                    {
                        lead.CompleteRevive(45f);
                        session.ShowMessage("Mỹ: Đứng dậy đi anh Thiên! Em đỡ anh rồi!");
                    }
                }
                companion.lastInputTime = Time.unscaledTime;
                return;
            }

            // HoldStealth holds position unless Thiên goes very far (> 14m)
            Vector3 delta = lead.transform.position - companion.transform.position;
            float dy = Mathf.Abs(delta.y);
            delta.y = 0f;
            float dist = delta.magnitude;

            if (CurrentOrder == VCLCompanionOrder.HoldStealth && dist < 14f && dy < 3.5f)
            {
                companion.intent = Vector2.zero;
                companion.sprint = false;
                companion.lastInputTime = Time.unscaledTime;
                return;
            }

            if (dist > 18f || (dy > 4.2f && dist > 8f))
            {
                stuckTimer += Time.deltaTime;
                if (stuckTimer > 3.0f)
                {
                    stuckTimer = 0f;
                    companion.Teleport(lead.transform.position - lead.transform.forward * 1.4f + Vector3.up * 0.1f);
                }
            }
            else stuckTimer = 0f;

            float desiredFollow = CurrentOrder == VCLCompanionOrder.CoverAndAlert ? 3.2f : followDistance;
            if (dist > desiredFollow)
            {
                Vector3 dir = SteerAroundObstacles(companion.transform.position, delta.normalized);
                companion.yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                companion.intent = Vector2.up;
                companion.sprint = !lead.crouching && dist > maxCatchupDistance;
            }
            else
            {
                companion.intent = Vector2.zero;
                companion.sprint = false;
                companion.yaw = Mathf.LerpAngle(companion.yaw, lead.yaw + (CurrentOrder == VCLCompanionOrder.CoverAndAlert ? 165f : 18f), Time.deltaTime * 2f);
            }
            companion.lastInputTime = Time.unscaledTime;
        }

        Vector3 SteerAroundObstacles(Vector3 origin, Vector3 desiredDir)
        {
            Vector3 chest = origin + Vector3.up * 0.85f;
            if (!Physics.Raycast(chest, desiredDir, 0.85f, 1, QueryTriggerInteraction.Ignore))
                return desiredDir;

            Vector3 left = Quaternion.Euler(0f, -35f, 0f) * desiredDir;
            Vector3 right = Quaternion.Euler(0f, 35f, 0f) * desiredDir;
            bool leftFree = !Physics.Raycast(chest, left, 1.1f, 1, QueryTriggerInteraction.Ignore);
            bool rightFree = !Physics.Raycast(chest, right, 1.1f, 1, QueryTriggerInteraction.Ignore);
            if (leftFree && !rightFree) return left;
            if (rightFree && !leftFree) return right;
            return Quaternion.Euler(0f, 65f, 0f) * desiredDir;
        }

        void UpdateCompanionFlashlight(bool shouldBeOn)
        {
            if (!companion) return;
            if (companionFlashlight == null)
            {
                var go = new GameObject("MyCompanionFlashlight");
                go.transform.SetParent(companion.transform, false);
                go.transform.localPosition = new Vector3(0.18f, 1.25f, 0.16f);
                companionFlashlight = go.AddComponent<Light>();
                companionFlashlight.type = LightType.Spot;
                companionFlashlight.range = 12f;
                companionFlashlight.spotAngle = 46f;
                companionFlashlight.intensity = 2.4f;
                companionFlashlight.color = new Color(1.0f, 0.93f, 0.80f);
                companionFlashlight.shadows = LightShadows.None;
            }
            companionFlashlight.enabled = shouldBeOn && companion.flashlightBattery > 0.5f;
            companionFlashlight.transform.rotation = Quaternion.Euler(4f, companion.yaw, 0f);
        }

        void CheckZombieProximityWarning(VCLSession session, VCLPlayer lead)
        {
            if (Time.time < nextWarningTime) return;
            float hearRange = companion.EffectiveHearingRadius;
            var all = VCLZombieController.AllActive;
            for (int i = 0; i < all.Count; i++)
            {
                var z = all[i];
                if (!z || z.Brain == null || z.Brain.State == VCLZombieState.Downed) continue;
                if (Mathf.Abs(z.transform.position.y - lead.transform.position.y) > 2.2f) continue;
                float d = Vector3.Distance(companion.transform.position, z.transform.position);
                if (d <= hearRange && d > 2.5f)
                {
                    nextWarningTime = Time.time + 14f;
                    session.ShowMessage("Mỹ (thính giác): Suỵt anh ơi! Em nghe tiếng tụi nhiễm bệnh gầm phía trước cách khoảng " + Mathf.RoundToInt(d) + " m!");
                    return;
                }
            }
        }

        void ActivateCompanion(VCLSession session)
        {
            if (!session.Authoritative) return;
            companion = session.Spawn(2);
            companion.isCompanionAI = true;
            aiActive = true;
        }
    }
}
