using System;
using System.Collections.Generic;
using UnityEngine;
using VungCachLy.Audio;
using VungCachLy.Core;

namespace VungCachLy
{
    /// <summary>
    /// Chapter 1 zombie AI MonoBehaviour wrapping pure C# VCLZombieBrain.
    /// Uses CharacterController for gravity & collision (zero wall-ghosting), floor-aware noise,
    /// obstacle whisker steering, cached references, rigged animation clips, and audio cues.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VCLZombieController : MonoBehaviour
    {
        public string zombieId = "";
        public string storyTag = "";
        public VCLInfectedArchetype archetype = VCLInfectedArchetype.Walker;
        public float maxHp = 85f;
        public float moveSpeed = 1.65f;
        public float chaseSpeed = 2.65f;
        public float attackCooldown = 1.35f;
        public Vector3[] patrolPoints = new Vector3[0];
        public VCLZombieBrain Brain { get; private set; }

        static readonly List<VCLZombieController> Active = new List<VCLZombieController>();
        public static IReadOnlyList<VCLZombieController> AllActive => Active;

        CharacterController controller;
        Animation rigAnim;
        VCLAtmosphereController cachedAtmo;
        VCLStoryDirector cachedDirector;
        float nextAtmoRefresh;
        float nextAttack;
        float attackWindup;
        float nextGroanTime;
        float verticalVel;
        Vector3 knockVel;
        int patrolIndex;
        float patrolPause;
        string activeClip = "";
        VCLZombieState prevState = VCLZombieState.Idle;

        void Awake()
        {
            if (string.IsNullOrEmpty(zombieId)) zombieId = gameObject.name;
            var prof = VCLInfectedProfile.ForArchetype(archetype);
            if (archetype != VCLInfectedArchetype.Walker)
            {
                maxHp = prof.MaxHp;
                moveSpeed *= prof.MoveSpeedMult;
                chaseSpeed *= prof.ChaseSpeedMult;
                Brain = new VCLZombieBrain(archetype);
            }
            else
            {
                Brain = new VCLZombieBrain(maxHp);
            }
            controller = GetComponent<CharacterController>();
            if (controller == null)
            {
                controller = gameObject.AddComponent<CharacterController>();
                controller.radius = 0.30f;
                controller.height = 1.72f;
                controller.center = new Vector3(0f, 0.86f, 0f);
                controller.stepOffset = 0.28f;
                controller.slopeLimit = 48f;
                controller.skinWidth = 0.02f;
            }
            rigAnim = GetComponentInChildren<Animation>();
            if (rigAnim != null)
            {
                foreach (AnimationState st in rigAnim)
                {
                    st.wrapMode = (st.name == "Attack" || st.name == "Stagger" || st.name == "Down")
                        ? WrapMode.ClampForever
                        : WrapMode.Loop;
                }
            }
            nextGroanTime = Time.time + UnityEngine.Random.Range(3f, 9f);
        }

        void Start()
        {
            cachedAtmo = FindAnyObjectByType<VCLAtmosphereController>();
            cachedDirector = FindAnyObjectByType<VCLStoryDirector>();
        }

        void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        void OnDisable() { Active.Remove(this); }

        public static void EmitNoise(Vector3 pos, float radius, bool highPriority = false)
        {
            var session = VCLSession.Instance;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var z = Active[i];
                if (!z || z.Brain == null || z.Brain.State == VCLZombieState.Downed) continue;
                // Floor-height isolation prevents noise leaking between Floor 6, Floor 4, Floor 3, and Basement B1.
                if (Mathf.Abs(z.transform.position.y - pos.y) > 2.2f) continue;

                float dist = Vector3.Distance(z.transform.position, pos);
                float pDist = 99f;
                if (session != null)
                {
                    foreach (var p in session.Players.Values)
                    {
                        if (!p || p.hp <= 0f || p.IsDowned) continue;
                        if (Mathf.Abs(z.transform.position.y - p.transform.position.y) > 2.2f) continue;
                        pDist = Mathf.Min(pDist, Vector3.Distance(z.transform.position, p.transform.position));
                    }
                }
                z.Brain.OnHearNoise(pos.x, pos.z, radius, dist, highPriority, pDist);
            }
        }

        public static void ResetAllToOrigin(Vector3[] origins)
        {
            for (int i = 0; i < Active.Count && i < origins.Length; i++)
            {
                var z = Active[i];
                if (!z) continue;
                z.Teleport(origins[i], 0f);
                z.Brain = new VCLZombieBrain(z.maxHp);
                z.knockVel = Vector3.zero;
                z.verticalVel = 0f;
                z.attackWindup = 0f;
                if (z.controller) z.controller.enabled = true;
            }
        }

        public void Teleport(Vector3 pos, float yawDeg)
        {
            if (controller) controller.enabled = false;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            if (controller && (Brain == null || Brain.State != VCLZombieState.Downed)) controller.enabled = true;
        }

        void Update()
        {
            var session = VCLSession.Instance;
            if (!session || !session.Playing || session.Paused || Brain == null) return;
            if (Brain.State == VCLZombieState.Downed)
            {
                PlayClip("Down");
                return;
            }

            float dt = Time.deltaTime;
            Brain.Tick(dt);

            if (cachedAtmo == null) cachedAtmo = VCLAtmosphereController.Instance;

            // Gravity & knockback resolved strictly through CharacterController
            if (controller && controller.enabled)
            {
                verticalVel = controller.isGrounded ? -2.0f : Mathf.Max(-18f, verticalVel - 18f * dt);
                Vector3 knockStep = Vector3.zero;
                if (knockVel.sqrMagnitude > 0.01f)
                {
                    knockStep = knockVel;
                    knockVel = Vector3.MoveTowards(knockVel, Vector3.zero, dt * 8f);
                }
                if (knockStep.sqrMagnitude > 0.0001f || !controller.isGrounded)
                {
                    controller.Move((knockStep + Vector3.up * verticalVel) * dt);
                }
            }

            bool blackout = cachedAtmo != null && cachedAtmo.blackout;
            bool flashOn = cachedAtmo != null && cachedAtmo.flashlightOn;
            VCLPlayer target = null;
            float bestDist = float.MaxValue;
            foreach (var p in session.Players.Values)
            {
                if (!p || p.hp <= 0f || p.IsDowned) continue;
                if (Mathf.Abs(transform.position.y - p.transform.position.y) > 2.2f) continue;
                float d = Vector3.Distance(transform.position, p.transform.position);
                float vr = VCLZombieBrain.ComputeVisionRange(
                    blackout,
                    flashOn && p.flashlightBattery > 0.5f && d < 12f,
                    p.crouching,
                    p.IsHiddenInCover,
                    Brain.Profile != null ? Brain.Profile.VisionMult : 1f);
                if (d < vr && d < bestDist)
                {
                    Vector3 eye = transform.position + Vector3.up * 1.45f;
                    Vector3 dir = (p.transform.position + Vector3.up * p.StandEyeOffset - eye).normalized;
                    if (!Physics.Raycast(eye, dir, Mathf.Max(0.05f, d - 0.35f), 1, QueryTriggerInteraction.Ignore))
                    {
                        bestDist = d;
                        target = p;
                    }
                }
            }

            Brain.OnVisualCheck(target != null, bestDist);

            // State-transition vocal audio cues
            if (Brain.State != prevState)
            {
                if (Brain.State == VCLZombieState.Chase)
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.ZombieChase, transform.position);
                else if (Brain.State == VCLZombieState.Alert || Brain.State == VCLZombieState.Investigate)
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.ZombieAlert, transform.position);
                prevState = Brain.State;
            }
            else if (Time.time >= nextGroanTime && Brain.State == VCLZombieState.Idle)
            {
                nextGroanTime = Time.time + UnityEngine.Random.Range(7f, 14f);
                VCLAudioManager.Instance?.Play(VCLAudioCatalog.ZombieGroan, transform.position, 0.7f);
            }

            if (Brain.State == VCLZombieState.Staggered)
            {
                attackWindup = 0f;
                PlayClip("Stagger");
                return;
            }

            if (Brain.State == VCLZombieState.Chase && target)
            {
                attackWindup = 0f;
                MoveToward(target.transform.position, chaseSpeed, dt);
                PlayClip("Chase");
            }
            else if (Brain.State == VCLZombieState.Investigate && Brain.HasNoiseTarget)
            {
                attackWindup = 0f;
                float spd = Brain.IsHighPriorityTarget ? moveSpeed * 1.15f : moveSpeed * 0.85f;
                MoveToward(new Vector3(Brain.LastHeardX, transform.position.y, Brain.LastHeardZ), spd, dt);
                PlayClip("Shamble");
            }
            else if (Brain.State == VCLZombieState.Idle && patrolPoints != null && patrolPoints.Length > 0)
            {
                attackWindup = 0f;
                if (patrolPause > 0f)
                {
                    patrolPause -= dt;
                    PlayClip("Idle");
                }
                else
                {
                    Vector3 dst = patrolPoints[patrolIndex % patrolPoints.Length];
                    dst.y = transform.position.y;
                    if (Vector3.Distance(transform.position, dst) < 0.5f)
                    {
                        patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
                        patrolPause = 1.6f;
                        PlayClip("Idle");
                    }
                    else
                    {
                        MoveToward(dst, moveSpeed * 0.58f, dt);
                        PlayClip("Shamble");
                    }
                }
            }
            else if (Brain.State == VCLZombieState.Attack && target)
            {
                Vector3 toTarget = target.transform.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toTarget.normalized), dt * 9f);

                if (Time.time >= nextAttack)
                {
                    // Short 0.28s attack telegraph so player can dodge or interrupt with melee
                    attackWindup += dt;
                    PlayClip("Attack");
                    if (attackWindup >= 0.28f)
                    {
                        attackWindup = 0f;
                        nextAttack = Time.time + attackCooldown;
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.ZombieAttack, transform.position);
                        if (Vector3.Distance(transform.position, target.transform.position) <= 2.0f)
                        {
                            target.TakeDamage(Brain.BiteDamage);
                            var prof = Brain.Profile;
                            if (prof != null)
                            {
                                if (UnityEngine.Random.value < prof.BleedChance) target.TryInflictBleed();
                                if (!target.IsGrabbed && UnityEngine.Random.value < prof.GrabChance) target.TryGrab(this);
                            }
                        }
                    }
                }
            }
            else
            {
                attackWindup = 0f;
                PlayClip("Idle");
            }
        }

        void MoveToward(Vector3 dst, float spd, float dt)
        {
            Vector3 d = dst - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.04f) return;
            Vector3 dir = d.normalized;

            // Obstacle whisker steering so zombies route around concrete pillars, sedans, and doorframes
            Vector3 chest = transform.position + Vector3.up * 0.95f;
            if (Physics.Raycast(chest, dir, 0.72f, 1, QueryTriggerInteraction.Ignore))
            {
                Vector3 left = Quaternion.Euler(0f, -38f, 0f) * dir;
                Vector3 right = Quaternion.Euler(0f, 38f, 0f) * dir;
                bool leftClear = !Physics.Raycast(chest, left, 0.95f, 1, QueryTriggerInteraction.Ignore);
                bool rightClear = !Physics.Raycast(chest, right, 0.95f, 1, QueryTriggerInteraction.Ignore);
                if (leftClear && !rightClear) dir = left;
                else if (rightClear && !leftClear) dir = right;
                else dir = Quaternion.Euler(0f, 65f, 0f) * dir;
            }

            if (controller && controller.enabled)
            {
                controller.Move((dir * spd + Vector3.up * verticalVel) * dt);
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 6f);
        }

        void PlayClip(string clipName)
        {
            if (rigAnim == null || activeClip == clipName) return;
            if (rigAnim.GetClip(clipName) != null)
            {
                rigAnim.CrossFade(clipName, 0.16f);
                activeClip = clipName;
            }
        }

        public VCLHitOutcome ApplyMelee(VCLWeaponSpec weapon, VCLInventoryState inv, Vector3 hitDir)
        {
            return ApplyMelee(weapon, inv, hitDir, VCLMeleeStrikeType.Light);
        }

        public VCLHitOutcome ApplyMelee(VCLWeaponSpec weapon, VCLInventoryState inv, Vector3 hitDir, VCLMeleeStrikeType strikeType)
        {
            var outcome = Brain.ReceiveMeleeHit(weapon, inv, strikeType);
            hitDir.y = 0f;
            if (hitDir.sqrMagnitude > 0.001f) knockVel = hitDir.normalized * outcome.Knockback;
            if (outcome.TriggeredStagger && !outcome.BecameDowned)
            {
                VCLAudioManager.Instance?.Play(VCLAudioCatalog.ZombieStagger, transform.position);
                PlayClip("Stagger");
            }
            if (outcome.BecameDowned)
            {
                VCLAudioManager.Instance?.Play(VCLAudioCatalog.ZombieDeath, transform.position);
                if (rigAnim != null && rigAnim.GetClip("Down") != null) PlayClip("Down");
                else transform.Rotate(82f, 0f, 0f);
                if (controller) controller.enabled = false;
                if (cachedDirector == null) cachedDirector = FindAnyObjectByType<VCLStoryDirector>();
                if (cachedDirector != null) cachedDirector.NotifyZombieDefeated(storyTag);
            }
            return outcome;
        }

        public VCLZombieSaveData ToSaveData()
        {
            return new VCLZombieSaveData
            {
                id = string.IsNullOrEmpty(zombieId) ? gameObject.name : zombieId,
                storyTag = storyTag ?? "",
                state = Brain != null ? Brain.State.ToString() : "Idle",
                posX = transform.position.x,
                posY = transform.position.y,
                posZ = transform.position.z,
                yaw = transform.eulerAngles.y,
                hp = Brain != null ? Brain.Hp : maxHp,
                alertLevel = Brain != null ? Brain.AlertLevel : 0f,
                stateTimer = Brain != null ? Brain.StateTimer : 0f,
                staggerTimer = Brain != null ? Brain.StaggerTimer : 0f,
                staggerAccum = Brain != null ? Brain.StaggerAccum : 0f,
                hasNoiseTarget = Brain != null && Brain.HasNoiseTarget,
                lastHeardX = Brain != null ? Brain.LastHeardX : 0f,
                lastHeardZ = Brain != null ? Brain.LastHeardZ : 0f,
                isHighPriorityTarget = Brain != null && Brain.IsHighPriorityTarget
            };
        }

        public void RestoreFromSaveData(VCLZombieSaveData data)
        {
            if (data == null) return;
            if (Brain == null) Brain = new VCLZombieBrain(maxHp);
            VCLZombieState parsed = VCLZombieState.Idle;
            Enum.TryParse(data.state, false, out parsed);
            Brain.RestoreSnapshot(parsed, data.hp, data.alertLevel, data.stateTimer, data.staggerTimer,
                data.staggerAccum, data.hasNoiseTarget, data.lastHeardX, data.lastHeardZ, data.isHighPriorityTarget);
            Teleport(new Vector3(data.posX, data.posY, data.posZ), data.yaw);
            if (controller) controller.enabled = Brain.State != VCLZombieState.Downed;
        }
    }
}
