using System;

namespace VungCachLy.Core
{
    public enum VCLZombieState
    {
        Idle,
        Investigate,
        Alert,
        Chase,
        Attack,
        Staggered,
        Downed
    }

    public readonly struct VCLHitOutcome
    {
        public readonly float DamageApplied;
        public readonly float Knockback;
        public readonly bool TriggeredStagger;
        public readonly bool BecameDowned;
        public readonly bool WeaponBroke;
        public readonly float NoiseRadius;

        public VCLHitOutcome(float damage, float knockback, bool staggered, bool downed, bool broke, float noiseRadius)
        {
            DamageApplied = damage;
            Knockback = knockback;
            TriggeredStagger = staggered;
            BecameDowned = downed;
            WeaponBroke = broke;
            NoiseRadius = noiseRadius;
        }
    }

    public static class VCLStealthRules
    {
        public const float CrouchNoise = 1.8f;
        public const float WalkNoise = 4.5f;
        public const float SprintNoise = 11.0f;
        public const float LockPryNoise = 16.0f;
        public const float MotorbikeAlarmNoise = 22.0f;
        public const float SiphonNoise = 7.5f;
        public const float BeerCanNoise = 14.0f;

        public static float GetMoveNoiseRadius(bool crouching, bool sprinting, float planarSpeed)
        {
            if (planarSpeed < 0.25f) return 0f;
            if (crouching) return CrouchNoise;
            if (sprinting) return SprintNoise;
            return WalkNoise;
        }
    }

    /// <summary>
    /// Pure C# combat & stealth AI state machine for Chapter 1 zombies.
    /// Encodes noise reaction, flashlight/blackout vision scaling, stagger, and infection rule.
    /// </summary>
    public sealed class VCLZombieBrain
    {
        public const float ChaseLossDuration = 5.0f;
        public const float AlertDuration = 3.5f;
        public const float PostAlertInvestigateDuration = 4.0f;

        public VCLZombieState State { get; private set; } = VCLZombieState.Idle;
        public float Hp { get; private set; }
        public float MaxHp { get; }
        public float StaggerAccum { get; private set; }
        public float StaggerThreshold { get; }
        public float StaggerTimer { get; private set; }
        public float StateTimer { get; private set; }
        public float AlertLevel { get; private set; }
        public float LastHeardX { get; private set; }
        public float LastHeardZ { get; private set; }
        public bool HasNoiseTarget { get; private set; }
        public bool IsHighPriorityTarget { get; private set; }
        public float AttackRange { get; } = 1.35f;
        public float BiteDamage { get; } = 28f;

        public VCLZombieBrain(float maxHp = 85f, float staggerThreshold = 45f)
        {
            MaxHp = maxHp;
            Hp = maxHp;
            StaggerThreshold = staggerThreshold;
        }

        public static bool EvaluateNoiseHeard(float noiseRadius, float distance)
        {
            return !float.IsNaN(noiseRadius) && !float.IsInfinity(noiseRadius)
                && !float.IsNaN(distance) && !float.IsInfinity(distance)
                && noiseRadius > 0f && distance >= 0f && distance <= noiseRadius;
        }

        public static float ComputeVisionRange(bool isBlackout, bool playerFlashlightOnTarget)
        {
            if (isBlackout) return playerFlashlightOnTarget ? 11.5f : 3.2f;
            return playerFlashlightOnTarget ? 12.5f : 8.5f;
        }

        public bool OnHearNoise(float noiseX, float noiseZ, float noiseRadius, float distance, bool highPriority = false, float distanceToPlayer = 99f)
        {
            if (State == VCLZombieState.Downed || State == VCLZombieState.Attack)
                return false;
            if (State == VCLZombieState.Chase && !(highPriority && distanceToPlayer > 2.8f))
                return false;
            if (!EvaluateNoiseHeard(noiseRadius, distance)) return false;
            LastHeardX = noiseX;
            LastHeardZ = noiseZ;
            HasNoiseTarget = true;
            IsHighPriorityTarget = highPriority;
            AlertLevel = Math.Min(1f, Math.Max(AlertLevel, highPriority ? 0.92f : 0.58f));
            State = VCLZombieState.Investigate;
            StateTimer = highPriority ? 10.5f : 6.5f;
            return true;
        }

        void TransitionFromCombatLoss()
        {
            State = VCLZombieState.Alert;
            StateTimer = AlertDuration;
            AlertLevel = Math.Max(AlertLevel, 0.65f);
        }

        public void TriggerAlert(float duration = AlertDuration, float alertLevel = 0.7f)
        {
            if (State == VCLZombieState.Downed || State == VCLZombieState.Staggered
                || State == VCLZombieState.Chase || State == VCLZombieState.Attack)
                return;
            if (float.IsNaN(duration) || float.IsInfinity(duration)) return;
            if (float.IsNaN(alertLevel) || float.IsInfinity(alertLevel)) return;
            State = VCLZombieState.Alert;
            StateTimer = Math.Max(0.1f, duration);
            AlertLevel = Math.Min(1f, Math.Max(AlertLevel, alertLevel));
        }

        public void OnVisualCheck(bool seesPlayer, float distanceToPlayer)
        {
            if (State == VCLZombieState.Downed || State == VCLZombieState.Staggered) return;
            if (seesPlayer)
            {
                if (IsHighPriorityTarget && State == VCLZombieState.Investigate && distanceToPlayer > 3.2f)
                    return; // Strong alarm/beer distraction buys a stealth window!
                IsHighPriorityTarget = false;
                AlertLevel = 1f;
                State = distanceToPlayer <= AttackRange ? VCLZombieState.Attack : VCLZombieState.Chase;
                StateTimer = ChaseLossDuration;
            }
            else if ((State == VCLZombieState.Chase || State == VCLZombieState.Attack) && StateTimer <= 0f)
            {
                TransitionFromCombatLoss();
            }
        }

        public void Tick(float dt)
        {
            if (State == VCLZombieState.Downed) return;
            if (dt < 0f || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            StateTimer = Math.Max(0f, StateTimer - dt);
            if (State == VCLZombieState.Staggered)
            {
                StaggerTimer = Math.Max(0f, StaggerTimer - dt);
                if (StaggerTimer <= 0f)
                {
                    StaggerAccum = 0f;
                    State = VCLZombieState.Chase;
                    StateTimer = 4.0f;
                }
            }
            else if ((State == VCLZombieState.Chase || State == VCLZombieState.Attack) && StateTimer <= 0f)
            {
                TransitionFromCombatLoss();
            }
            else if (State == VCLZombieState.Alert && StateTimer <= 0f)
            {
                if (HasNoiseTarget)
                {
                    State = VCLZombieState.Investigate;
                    StateTimer = PostAlertInvestigateDuration;
                }
                else
                {
                    IsHighPriorityTarget = false;
                    State = VCLZombieState.Idle;
                }
            }
            else if (State == VCLZombieState.Investigate && StateTimer <= 0f)
            {
                HasNoiseTarget = false;
                IsHighPriorityTarget = false;
                State = VCLZombieState.Idle;
            }
            else if (State == VCLZombieState.Idle && AlertLevel > 0f)
            {
                AlertLevel = Math.Max(0f, AlertLevel - dt * 0.14f);
            }

            if (State != VCLZombieState.Staggered && StaggerAccum > 0f)
            {
                StaggerAccum = Math.Max(0f, StaggerAccum - dt * 10f);
            }
        }

        public VCLHitOutcome ReceiveMeleeHit(VCLWeaponSpec weapon, VCLInventoryState attackerInv)
        {
            if (State == VCLZombieState.Downed || weapon == null)
                return new VCLHitOutcome(0f, 0f, false, false, false, 0f);

            float dmg = weapon.Damage;
            Hp = Math.Max(0f, Hp - dmg);
            bool broke = attackerInv != null && attackerInv.ConsumeWeaponDurability(1);

            if (Hp <= 0f)
            {
                State = VCLZombieState.Downed;
                HasNoiseTarget = false;
                IsHighPriorityTarget = false;
                return new VCLHitOutcome(dmg, weapon.Knockback, true, true, broke, weapon.NoiseRadius);
            }

            StaggerAccum += weapon.Stagger;
            bool staggered = StaggerAccum >= StaggerThreshold;
            if (staggered)
            {
                State = VCLZombieState.Staggered;
                StaggerTimer = weapon.Id == VCLWeaponId.BinhPCCC ? 2.1f : 1.4f;
                StaggerAccum = 0f;
            }
            else
            {
                State = VCLZombieState.Chase;
                StateTimer = ChaseLossDuration;
                AlertLevel = 1f;
                IsHighPriorityTarget = false;
            }
            return new VCLHitOutcome(dmg, weapon.Knockback, staggered, false, broke, weapon.NoiseRadius);
        }

        public void RestoreSnapshot(
            VCLZombieState state,
            float hp,
            float alertLevel = 0f,
            float stateTimer = 0f,
            float staggerTimer = 0f,
            float staggerAccum = 0f,
            bool hasNoiseTarget = false,
            float lastHeardX = 0f,
            float lastHeardZ = 0f,
            bool isHighPriorityTarget = false)
        {
            float safeHp = (float.IsNaN(hp) || float.IsInfinity(hp)) ? MaxHp : Math.Max(0f, Math.Min(MaxHp, hp));
            Hp = safeHp;
            if (Hp <= 0f)
            {
                State = VCLZombieState.Downed;
                HasNoiseTarget = false;
                IsHighPriorityTarget = false;
                StateTimer = 0f;
                StaggerTimer = 0f;
                StaggerAccum = 0f;
                AlertLevel = 0f;
                return;
            }

            State = Enum.IsDefined(typeof(VCLZombieState), state) ? state : VCLZombieState.Idle;
            AlertLevel = (float.IsNaN(alertLevel) || float.IsInfinity(alertLevel)) ? 0f : Math.Max(0f, Math.Min(1f, alertLevel));
            StateTimer = (float.IsNaN(stateTimer) || float.IsInfinity(stateTimer)) ? 0f : Math.Max(0f, stateTimer);
            StaggerTimer = (float.IsNaN(staggerTimer) || float.IsInfinity(staggerTimer)) ? 0f : Math.Max(0f, staggerTimer);
            StaggerAccum = (float.IsNaN(staggerAccum) || float.IsInfinity(staggerAccum)) ? 0f : Math.Max(0f, staggerAccum);
            HasNoiseTarget = hasNoiseTarget;
            LastHeardX = (float.IsNaN(lastHeardX) || float.IsInfinity(lastHeardX)) ? 0f : lastHeardX;
            LastHeardZ = (float.IsNaN(lastHeardZ) || float.IsInfinity(lastHeardZ)) ? 0f : lastHeardZ;
            IsHighPriorityTarget = isHighPriorityTarget;
        }

        /// <summary>Core lore rule taught in Room 0405: deep zombie bite is irreversible in Chapter 1.</summary>
        public static bool IsBiteFatalByLore(bool deepBite) => deepBite;
    }
}
