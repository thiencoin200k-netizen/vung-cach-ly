using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using VungCachLy.Audio;
using VungCachLy.Core;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace VungCachLy
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class VCLPlayer : MonoBehaviour
    {
        public int playerId;
        public bool local;
        public bool isCompanionAI;
        public Transform visual;
        public Animation locomotion;
        public Camera view;
        public Vector2 intent;
        public float yaw;
        public bool sprint;
        public float lastInputTime;
        public bool thirdPerson;
        public float pitch = -3f;
        public VCLCharacterSpec CharacterSpec { get; private set; } = VCLCharacterSpec.Thien;
        public float StandEyeOffset => CharacterSpec != null ? CharacterSpec.StandEyeOffset : 1.65f;
        public float SeatEyeOffset => CharacterSpec != null ? CharacterSpec.SeatEyeOffset : 0.84f;
        public float EffectiveHearingRadius => 12f * (CharacterSpec != null ? CharacterSpec.HearingBonus : 1f);
        public float hp = 100f;
        public float stamina = 100f;
        public float flashlightBattery = 100f;
        public float currentNoiseRadius;
        public float holdProgress;
        public bool crouching;
        public bool IsDowned { get; private set; }
        public float BleedoutRemaining { get; private set; }
        public float ReviveProgress { get; set; }
        public int TimesDowned { get; private set; }
        public float TotalDamageTaken { get; private set; }
        public int BeerCansThrown { get; private set; }
        public int SelectedQuickSlot { get; private set; } = 1;
        public string ActiveWeaponId => Inventory.EquippedWeapon.ToString();
        public float ActiveWeaponDurability01
        {
            get
            {
                var w = Inventory.EquippedWeapon;
                if (w == VCLWeaponId.TayKhong) return 1f;
                var spec = VCLWeaponCatalog.GetWeapon(w);
                if (spec == null || spec.MaxDurability <= 0) return 1f;
                return Mathf.Clamp01((float)Inventory.GetDurability(w) / spec.MaxDurability);
            }
        }
        public event Action<VCLPingData> OnPingEmitted;
        public readonly VCLInventoryState Inventory = new VCLInventoryState();

        float nextMeleeTime;
        float nextNoiseTime;
        float nextPingTime;
        float stepDistanceAccum;
        bool staminaExhausted;
        bool bufferedMelee;
        float bufferedMeleeUntil;
        GameObject equippedWeaponVisual;
        VCLWeaponId lastVisualWeapon = VCLWeaponId.TayKhong;
        VCLStoryDirector cachedDirector;
        CharacterController body;
        VCLMotion tuning;
        VCLArms arms;
        public Transform HeldItemSocket => arms?.grip;
        public VCLHomeAction Seat { get; private set; }
        Vector3 standPosition;
        Transform[] thighs, shins, ankles;
        Transform pelvis;

        public bool CanStand()
        {
            float top = CharacterSpec != null ? CharacterSpec.CapsuleHeight - 0.245f : 1.475f;
            return !Physics.CheckCapsule(standPosition + Vector3.up * .255f, standPosition + Vector3.up * top, .22f, 1, QueryTriggerInteraction.Ignore)
                && !VCLSession.Instance.Players.Values.Any(p => p != this && (p.transform.position - standPosition).sqrMagnitude < .50f * .50f);
        }

        public void TakeSeat(VCLHomeAction seat)
        {
            standPosition = transform.position;
            Seat = seat;
            body.height = .93f;
            body.center = Vector3.up * .465f;
            var oldEye = eyeHeight;
            Teleport(seat.seatSurface + Vector3.up * .012f);
            eyeHeight = oldEye;
            yaw = seat.seatHeading;
            intent = Vector2.zero;
            sprint = false;
        }

        public void LeaveSeat()
        {
            float ch = CharacterSpec != null ? CharacterSpec.CapsuleHeight : 1.72f;
            Seat = null;
            body.height = ch;
            body.center = Vector3.up * (ch * .5f);
            var oldEye = eyeHeight;
            Teleport(standPosition);
            eyeHeight = oldEye;
        }

        void SeatedPose()
        {
            if (!Seat || !pelvis) return;
            var ahead = Quaternion.Euler(0, Seat.seatHeading, 0) * Vector3.forward;
            visual.rotation = Quaternion.LookRotation(ahead);
            for (int i = 0; i < 2; i++)
            {
                if (!thighs[i] || !shins[i] || !ankles[i]) continue;
                thighs[i].rotation = Quaternion.FromToRotation(shins[i].position - thighs[i].position, ahead - Vector3.up * .12f) * thighs[i].rotation;
                shins[i].rotation = Quaternion.FromToRotation(ankles[i].position - shins[i].position, Vector3.down - ahead * .07f) * shins[i].rotation;
            }
            visual.position += Seat.seatSurface + Vector3.up * .12f - pelvis.position;
        }

        Vector3 planar, actual, fixedStart;
        Vector2 lookRate;
        float distance, landing, obstructionUntil;
        float eyeHeight, eyeHeightVelocity;
        bool grounded, bodyVisible;
        int resumeFrame = -1;
        public bool Captured => !VCLSession.Instance.Paused && !VCLSettings.Instance.IsOpen
            && Cursor.lockState == CursorLockMode.Locked && Time.frameCount != resumeFrame;
        Vector3 fall;
        Vector3 previous;
        string clip = "";
        Vector3 snapshot;
        float snapshotYaw;
        bool hasSnapshot;
        bool discardMouse = true;
        bool runLatched;
        Vector2 smoothDelta;

        public void Initialize(int id, bool isLocal, GameObject avatar)
        {
            playerId = id;
            local = isLocal;
            CharacterSpec = VCLCharacterSpec.ForPlayerId(id);
            hp = CharacterSpec.MaxHp;
            stamina = CharacterSpec.MaxStamina;
            body = GetComponent<CharacterController>();
            body.radius = .23f;
            body.height = CharacterSpec.CapsuleHeight;
            body.center = Vector3.up * (CharacterSpec.CapsuleHeight * .5f);
            body.stepOffset = .25f;
            body.skinWidth = .015f;
            body.slopeLimit = 50f;
            body.minMoveDistance = 0;
            visual = Instantiate(avatar, transform).transform;
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one * CharacterSpec.VisualScale;
            locomotion = visual.GetComponentInChildren<Animation>();
            var bones = visual.GetComponentsInChildren<Transform>();
            pelvis = bones.FirstOrDefault(b => b.name == "Hips");
            thighs = new[] { "Thigh.L", "Thigh.R" }.Select(n => bones.FirstOrDefault(b => b.name == n)).ToArray();
            shins = new[] { "Shin.L", "Shin.R" }.Select(n => bones.FirstOrDefault(b => b.name == n)).ToArray();
            ankles = shins.Select(b => b && b.childCount > 0 ? b.GetChild(0) : null).ToArray();
            if (locomotion)
            {
                foreach (AnimationState state in locomotion)
                    state.wrapMode = state.name == "Jump" ? WrapMode.Once : WrapMode.Loop;
            }
            tuning = VCLSession.Instance.motion;
            previous = fixedStart = transform.position;
            eyeHeight = transform.position.y + StandEyeOffset;
            if (!local) return;
            var cameraObject = new GameObject("PlayerCamera");
            view = cameraObject.AddComponent<Camera>();
            view.nearClipPlane = .035f;
            VCLSettings.Instance.ConfigureCamera(view);
            cameraObject.tag = "MainCamera";
            cameraObject.AddComponent<AudioListener>();
            arms = new VCLArms(view.transform, VCLSession.Instance.viewmodelPrefab, tuning);
            UpdateVisibility();
        }

        void Update()
        {
            var session = VCLSession.Instance;
            if (session == null || !session.Playing) return;
            if (cachedDirector == null) cachedDirector = FindAnyObjectByType<VCLStoryDirector>();

            if (local && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                intent = Vector2.zero;
                sprint = false;
                ResumeLook();
                return;
            }

            if (IsDowned && !session.Paused)
            {
                BleedoutRemaining = Mathf.Max(0f, BleedoutRemaining - Time.deltaTime);
            }

            if (local)
            {
                intent = Vector2.zero;
                sprint = false;
                lookRate = Vector2.zero;
                if (Captured && !IsDowned)
                {
                    var keyboard = Keyboard.current;
                    if (keyboard != null)
                    {
                        intent = Vector2.ClampMagnitude(new Vector2(
                            (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                            (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0)), 1);
                        var config = VCLSettings.Instance.Current;
                        if (keyboard.leftShiftKey.wasPressedThisFrame || keyboard.rightShiftKey.wasPressedThisFrame) runLatched = !runLatched;
                        bool wantSprint = config.toggleRun ? runLatched : keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
                        sprint = wantSprint && !staminaExhausted && !crouching;

                        // Melee works in BOTH FPS and TPS!
                        bool fPressed = keyboard.fKey.wasPressedThisFrame;
                        bool lmbPressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
                        if (fPressed)
                        {
                            if (!thirdPerson && arms != null)
                            {
                                if (Inventory.EquippedWeapon == VCLWeaponId.TayKhong) arms.TryPush();
                                else arms.TriggerMeleeSwing();
                            }
                            QueueOrExecuteMelee();
                        }
                        if (lmbPressed)
                        {
                            if (!thirdPerson && arms != null) arms.TriggerMeleeSwing();
                            QueueOrExecuteMelee();
                        }
                        if (bufferedMelee && Time.time <= bufferedMeleeUntil && Time.time >= nextMeleeTime)
                        {
                            bufferedMelee = false;
                            TryMeleeAttack();
                        }

                        if (keyboard.gKey.wasPressedThisFrame) TryThrowDistraction();
                        if (keyboard.cKey.wasPressedThisFrame) crouching = !crouching;
                        if (keyboard.leftCtrlKey.isPressed) crouching = true;
                        else if (keyboard.leftCtrlKey.wasReleasedThisFrame) crouching = false;

                        if (keyboard.hKey.wasPressedThisFrame) TryUseHealing();
                        if (keyboard.uKey.wasPressedThisFrame) TryDrinkWater();
                        if (keyboard.bKey.wasPressedThisFrame) TryUseBattery();

                        bool hasStoryChoice = cachedDirector != null && cachedDirector.Story != null && cachedDirector.Story.ActiveChoice != null;
                        if (!hasStoryChoice)
                        {
                            if (keyboard.digit1Key.wasPressedThisFrame) TrySelectSlot(1);
                            else if (keyboard.digit2Key.wasPressedThisFrame) TrySelectSlot(2);
                            else if (keyboard.digit3Key.wasPressedThisFrame) TrySelectSlot(3);
                            else if (keyboard.digit4Key.wasPressedThisFrame) TrySelectSlot(4);
                        }

                        if (keyboard.qKey.wasPressedThisFrame || (Mouse.current != null && Mouse.current.middleButton.wasPressedThisFrame))
                            TryEmitPing();

                        if (keyboard.vKey.wasPressedThisFrame)
                        {
                            thirdPerson = !thirdPerson;
                            UpdateVisibility();
                        }

                        // Co-op manual revive when holding E near downed partner
                        UpdatePartnerRevive(session, keyboard.eKey.isPressed);
                    }
                    if (Mouse.current != null)
                    {
                        var delta = Mouse.current.delta.ReadValue();
                        if (discardMouse) discardMouse = false;
                        else
                        {
                            var config = VCLSettings.Instance.Current;
                            float dt = Mathf.Max(.0001f, Time.unscaledDeltaTime);
                            smoothDelta += delta;
                            var consumed = config.smoothMouse ? smoothDelta * (1 - Mathf.Exp(-55 * dt)) : smoothDelta;
                            smoothDelta -= consumed;
                            lookRate = new Vector2(consumed.x * (config.invertX ? -1 : 1),
                                consumed.y * (config.invertY ? -1 : 1)) * (config.sensitivity / dt);
                            yaw += consumed.x * config.sensitivity * (config.invertX ? -1 : 1);
                            pitch = Mathf.Clamp(pitch - consumed.y * config.sensitivity * (config.invertY ? -1 : 1), -69f, 71f);
                        }
                    }
                }
                else
                {
                    discardMouse = true;
                    smoothDelta = Vector2.zero;
                    runLatched = false;
                }
                lastInputTime = Time.unscaledTime;
                session.SendControls(this);
                RefreshEquippedWeaponVisual();
            }

            if (!session.Authoritative && hasSnapshot)
            {
                transform.position = Vector3.Lerp(transform.position, snapshot, 1 - Mathf.Exp(-24 * Time.deltaTime));
                if (!local) yaw = snapshotYaw;
            }
            if (!session.Authoritative)
            {
                actual = (transform.position - previous) / Mathf.Max(.0001f, Time.deltaTime);
                grounded = Physics.Raycast(transform.position + Vector3.up * .08f, Vector3.down,
                    .16f, 1, QueryTriggerInteraction.Ignore);
            }
            previous = transform.position;
            float speed = new Vector2(actual.x, actual.z).magnitude;
            if (locomotion)
            {
                if (speed > .1f)
                {
                    string next = speed > (tuning.walk + tuning.run) * .5f ? "Run" : "Walk";
                    if (clip != next && locomotion.GetClip(next) != null) { locomotion.CrossFade(next, .15f); clip = next; }
                    if (locomotion[next] != null)
                        locomotion[next].speed = Mathf.Clamp(speed / (next == "Run" ? 2.787f : 1.159f), .25f, 1.8f);
                }
                else if (clip != "Idle")
                {
                    if (locomotion.GetClip("Idle") != null) locomotion.CrossFade("Idle", .2f);
                    clip = "Idle";
                }
            }
        }

        void FixedUpdate()
        {
            var session = VCLSession.Instance;
            if (session == null || !session.Playing || !session.Authoritative) return;
            if (Time.unscaledTime - lastInputTime > .5f) { intent = Vector2.zero; sprint = false; }
            if (IsDowned) { intent = Vector2.zero; sprint = false; planar = Vector3.zero; actual = Vector3.zero; return; }
            if (Seat) { intent = Vector2.zero; actual = planar = Vector3.zero; grounded = true; return; }

            float dt = Time.fixedDeltaTime;
            fixedStart = transform.position;
            bool supported = body.isGrounded;
            float vertical = supported ? -Mathf.Max(2, planar.magnitude) : fall.y - 18 * dt;

            // Wire CharacterSpec WalkSpeed & RunSpeed proportionally so Thiên matches tuning.walk/run
            // while Mỹ preserves her agility advantage from VCLCharacterSpec.
            float walkScale = CharacterSpec != null ? CharacterSpec.WalkSpeed / VCLCharacterSpec.Thien.WalkSpeed : 1f;
            float runScale = CharacterSpec != null ? CharacterSpec.RunSpeed / VCLCharacterSpec.Thien.RunSpeed : 1f;
            float walkSpd = tuning.walk * walkScale;
            float runSpd = tuning.run * runScale;
            float moveSpeed = crouching ? walkSpd * 0.58f : (sprint && !staminaExhausted ? runSpd : walkSpd);

            var target = Quaternion.Euler(0, yaw, 0) * Vector3.ClampMagnitude(new Vector3(intent.x, 0, intent.y), 1) * moveSpeed;
            planar = Vector3.MoveTowards(planar, target, (target.sqrMagnitude > 0 ? tuning.acceleration : tuning.braking) * dt);
            if (local && !Captured) planar = Vector3.zero;
            var flags = body.Move((planar + Vector3.up * vertical) * dt);
            grounded = (flags & CollisionFlags.Below) != 0;
            fall.y = grounded || (flags & CollisionFlags.Above) != 0 ? 0 : vertical;
            if (!supported && grounded) landing = Mathf.Max(landing, -vertical);
            actual = (transform.position - fixedStart) / dt;

            float planarSpd = new Vector2(actual.x, actual.z).magnitude;
            currentNoiseRadius = VCLStealthRules.GetMoveNoiseRadius(crouching, sprint && !crouching, planarSpd);
            if (currentNoiseRadius > 0.1f && Time.time >= nextNoiseTime)
            {
                nextNoiseTime = Time.time + 0.45f;
                VCLZombieController.EmitNoise(transform.position, currentNoiseRadius, false);
            }

            // Footstep SFX cadence
            if (grounded && planarSpd > 0.25f)
            {
                stepDistanceAccum += planarSpd * dt;
                float stride = sprint && !crouching ? 1.55f : (crouching ? 0.92f : 1.18f);
                if (stepDistanceAccum >= stride)
                {
                    stepDistanceAccum = 0f;
                    string surface = DetectSurfaceTag();
                    VCLAudioManager.Instance?.PlayFootstep(surface, Mathf.Clamp01(planarSpd / Mathf.Max(0.1f, runSpd)), crouching, transform.position);
                }
            }

            if (transform.position.y < -8f) Teleport(new Vector3(-6, 16.5f, 17.4f));
        }

        string DetectSurfaceTag()
        {
            if (Physics.Raycast(transform.position + Vector3.up * 0.25f, Vector3.down, out var hit, 0.8f, 1, QueryTriggerInteraction.Ignore))
            {
                var surf = hit.collider.GetComponent<VCLFootstepSurface>();
                if (surf != null && !string.IsNullOrEmpty(surf.surfaceTag)) return surf.surfaceTag;
                return hit.collider.name;
            }
            return transform.position.y < 0f ? "concrete" : "tile";
        }

        void LateUpdate()
        {
            var session = VCLSession.Instance;
            if (!session || !session.Playing) return;
            float fraction = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            Vector3 feet = session.Authoritative ? Vector3.Lerp(fixedStart, transform.position, fraction) : transform.position;
            visual.SetPositionAndRotation(feet, Quaternion.Euler(0, yaw, 0));
            SeatedPose();
            if (!local || !view) return;
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            var config = VCLSettings.Instance.Current;
            float nearHeight = view.nearClipPlane * Mathf.Tan(.5f * view.fieldOfView * Mathf.Deg2Rad);
            float radius = Mathf.Max(.105f, new Vector3(nearHeight * view.aspect, nearHeight, view.nearClipPlane).magnitude);
            Vector3 basePoint = feet + Vector3.up * (Seat ? .55f : 1f);
            float dt = session.Paused ? 0 : Time.deltaTime;
            float crouchDrop = (crouching || IsDowned) && !Seat ? -0.42f : 0f;
            float desiredHeight = feet.y + (Seat ? SeatEyeOffset : StandEyeOffset + crouchDrop);
            if (dt > 0)
            {
                float maxStam = CharacterSpec != null ? CharacterSpec.MaxStamina : 100f;
                if (sprint && !crouching && actual.sqrMagnitude > 0.25f)
                {
                    stamina = Mathf.Max(0f, stamina - dt * 16f);
                    if (stamina <= 0.5f) { staminaExhausted = true; sprint = false; runLatched = false; }
                }
                else
                {
                    stamina = Mathf.Min(maxStam, stamina + dt * 14f);
                    if (staminaExhausted && stamina >= 18f) staminaExhausted = false;
                }
                eyeHeight = grounded ? Mathf.SmoothDamp(eyeHeight, desiredHeight, ref eyeHeightVelocity,
                    tuning.stairSmoothing, 20, dt) : desiredHeight;
            }
            float rise = Mathf.Max(0, eyeHeight - basePoint.y);
            if (!thirdPerson && config.headBob && !config.reduceMotion && grounded && !IsDowned)
                rise += Mathf.Sin(Time.time * (sprint ? 14 : 9)) * .012f * Mathf.Clamp01(actual.magnitude / tuning.walk);
            if (Physics.SphereCast(basePoint, radius, Vector3.up, out var ceiling, rise, 1, QueryTriggerInteraction.Ignore))
                rise = Mathf.Max(0, ceiling.distance - .015f);
            Vector3 eye = basePoint + Vector3.up * rise;
            Vector3 back = rotation * Vector3.back;
            float limit = thirdPerson ? config.distance : 0;
            if (Physics.SphereCast(eye, radius, back, out var hit, limit, 1, QueryTriggerInteraction.Ignore))
                limit = Mathf.Max(0, hit.distance - .025f);
            if (limit < distance) obstructionUntil = Time.time + .12f;
            if (limit < distance || !thirdPerson || Time.time >= obstructionUntil)
                distance = Mathf.Lerp(distance, limit, 1 - Mathf.Exp(-tuning.cameraRecovery * dt));
            if (thirdPerson) distance = Mathf.Min(distance, limit);
            else if (distance > .001f && Physics.SphereCast(eye, radius, back, out hit, distance, 1, QueryTriggerInteraction.Ignore))
                distance = Mathf.Min(distance, Mathf.Max(0, hit.distance - .025f));
            view.transform.SetPositionAndRotation(eye + back * distance, rotation);
            bool fullBody = distance > .42f;
            if (bodyVisible != fullBody) { bodyVisible = fullBody; UpdateVisibility(); }
            float clearance = Physics.SphereCast(eye, .09f, -back, out var wall, .6f, 1, QueryTriggerInteraction.Ignore)
                ? Mathf.InverseLerp(.12f, .6f, wall.distance) : 1;
            arms.Draw(!thirdPerson && distance < .15f, Quaternion.Inverse(Quaternion.Euler(0, yaw, 0)) * actual,
                lookRate, grounded, landing, clearance, dt, config.reduceMotion);
            landing = 0;
        }

        void UpdateVisibility()
        {
            VCLSession.Instance.RefreshHeld(playerId);
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
            {
                string label = renderer.name.ToLowerInvariant();
                bool legs = label.Contains("trousers") || label.Contains("boot") || label.Contains("sole")
                    || label.Contains("knee") || label.Contains("lace");
                renderer.shadowCastingMode = bodyVisible || legs
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
        }

        void QueueOrExecuteMelee()
        {
            if (Time.time >= nextMeleeTime) TryMeleeAttack();
            else { bufferedMelee = true; bufferedMeleeUntil = Time.time + 0.18f; }
        }

        public void TryMeleeAttack()
        {
            if (!view || IsDowned || Time.time < nextMeleeTime) return;
            var spec = VCLWeaponCatalog.GetWeapon(Inventory.EquippedWeapon);
            if (stamina < spec.StaminaCost) return;
            stamina = Mathf.Max(0f, stamina - spec.StaminaCost);
            nextMeleeTime = Time.time + spec.SwingSeconds;
            VCLZombieController.EmitNoise(transform.position, spec.NoiseRadius);
            VCLAudioManager.Instance?.Play(VCLAudioCatalog.MeleeSwing, transform.position);

            // Exclude Layer 8 (Player) so melee never hits self or co-op partner.
            int hitMask = ~(1 << 8);
            Vector3 origin = thirdPerson ? transform.position + Vector3.up * StandEyeOffset : view.transform.position;
            Vector3 fwd = view.transform.forward;
            if (Physics.SphereCast(origin, 0.28f, fwd, out var hit, spec.Range, hitMask, QueryTriggerInteraction.Ignore))
            {
                var z = hit.collider.GetComponentInParent<VCLZombieController>();
                if (z)
                {
                    var outcome = z.ApplyMelee(spec, Inventory, fwd);
                    string hitEv = spec.Id == VCLWeaponId.ChaoGang || spec.Id == VCLWeaponId.XaBeng || spec.Id == VCLWeaponId.BinhPCCC
                        ? VCLAudioCatalog.MeleeClang : VCLAudioCatalog.MeleeHit;
                    VCLAudioManager.Instance?.Play(hitEv, hit.point);
                    VCLParticles.Instance?.SpawnBloodHit(hit.point, hit.normal);
                    if (outcome.WeaponBroke)
                    {
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.MeleeBreak, transform.position);
                        VCLSession.Instance?.ShowMessage(spec.DisplayName + " đã gãy — chuyển về tay không!");
                    }
                    VCLSession.Instance?.BroadcastCombat(playerId, true, true, spec.Id.ToString(), false, "", outcome.DamageApplied, fwd);
                    return;
                }
            }
            VCLSession.Instance?.BroadcastCombat(playerId, true, false, spec.Id.ToString(), false, "", 0f, fwd);
        }

        public void TryThrowDistraction()
        {
            if (!view || IsDowned || !Inventory.ConsumeItem(VCLItemId.LonBia, 1)) return;
            BeerCansThrown++;
            float radius = VCLWeaponCatalog.GetItem(VCLItemId.LonBia).NoiseRadius;
            VCLAudioManager.Instance?.Play(VCLAudioCatalog.CanThrow, view.transform.position);
            StartCoroutine(SimulateBeerCanArc(view.transform.position + view.transform.forward * 0.45f,
                view.transform.forward * 9.5f + Vector3.up * 2.8f, radius));
            VCLSession.Instance?.ShowMessage("Đã ném lon bia đánh lạc hướng (" + Mathf.RoundToInt(radius) + " m).");
            VCLSession.Instance?.BroadcastCombat(playerId, false, false, ActiveWeaponId, true, VCLItemId.LonBia.ToString(), 0f, view.transform.forward);
        }

        IEnumerator SimulateBeerCanArc(Vector3 startPos, Vector3 initialVel, float noiseRadius)
        {
            var can = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            can.name = "ThrownLonBia";
            can.transform.localScale = new Vector3(0.065f, 0.06f, 0.065f);
            can.transform.position = startPos;
            var col = can.GetComponent<Collider>();
            if (col) Destroy(col);
            var mr = can.GetComponent<MeshRenderer>();
            if (mr) mr.material.color = new Color(0.76f, 0.22f, 0.16f);

            Vector3 pos = startPos;
            Vector3 vel = initialVel;
            float elapsed = 0f;
            bool landed = false;
            int mask = ~(1 << 8);
            while (elapsed < 2.2f && !landed)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                vel += Vector3.down * (9.81f * dt);
                Vector3 step = vel * dt;
                if (Physics.Raycast(pos, step.normalized, out var hit, step.magnitude + 0.05f, mask, QueryTriggerInteraction.Ignore))
                {
                    pos = hit.point + hit.normal * 0.05f;
                    landed = true;
                }
                else
                {
                    pos += step;
                }
                if (can)
                {
                    can.transform.position = pos;
                    can.transform.Rotate(360f * dt, 180f * dt, 0f);
                }
                yield return null;
            }
            VCLAudioManager.Instance?.Play(VCLAudioCatalog.CanBounce, pos);
            VCLZombieController.EmitNoise(pos, noiseRadius, true);
            yield return new WaitForSeconds(6f);
            if (can) Destroy(can);
        }

        public bool TryUseHealing()
        {
            if (IsDowned) return false;
            if (!Inventory.UseHealing(ref hp, CharacterSpec.MaxHp)) return false;
            VCLAudioManager.Instance?.Play(VCLAudioCatalog.Heal, transform.position);
            VCLSession.Instance?.ShowMessage("Đã dùng hộp sơ cứu (+45 HP).");
            return true;
        }

        public bool TryDrinkWater()
        {
            if (IsDowned) return false;
            if (!Inventory.UseWater(ref stamina, CharacterSpec.MaxStamina)) return false;
            staminaExhausted = false;
            VCLAudioManager.Instance?.Play(VCLAudioCatalog.Drink, transform.position);
            VCLSession.Instance?.ShowMessage("Đã uống nước suối (+50 thể lực).");
            return true;
        }

        public bool TryUseBattery()
        {
            if (IsDowned) return false;
            float bat01 = Mathf.Clamp01(flashlightBattery / 100f);
            if (!Inventory.UseBattery(ref bat01, 0.55f)) return false;
            flashlightBattery = Mathf.Clamp(bat01 * 100f, 0f, 100f);
            VCLAudioManager.Instance?.Play(VCLAudioCatalog.BatterySwap, transform.position);
            VCLSession.Instance?.ShowMessage("Đã thay pin dự phòng (+55%).");
            return true;
        }

        public bool TrySelectSlot(int index)
        {
            if (index < 1 || index > 4) return false;
            SelectedQuickSlot = index;
            if (index == 1)
            {
                VCLAudioManager.Instance?.Play(VCLAudioCatalog.UiClick);
                return true;
            }
            if (index == 2)
            {
                TryThrowDistraction();
                return true;
            }
            if (index == 3) return TryUseHealing();
            if (index == 4) return TryDrinkWater();
            return false;
        }

        public bool TryGiveItemToPartner(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || !Enum.TryParse(itemId, false, out VCLItemId parsed)) return false;
            var session = VCLSession.Instance;
            if (!session) return false;
            var partner = session.Players.Values.FirstOrDefault(p => p && p != this);
            if (!partner) return false;
            if (Vector3.Distance(transform.position, partner.transform.position) > 4.0f)
            {
                session.ShowMessage("Lại gần " + partner.CharacterSpec.DisplayName + " hơn để đưa đồ.");
                return false;
            }
            if (!Inventory.ConsumeItem(parsed, 1)) return false;
            partner.Inventory.AddItem(parsed, 1);
            VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, partner.transform.position);
            session.ShowMessage("Đã đưa " + VCLWeaponCatalog.GetItem(parsed).DisplayName + " cho " + partner.CharacterSpec.DisplayName + ".");
            return true;
        }

        public bool TryDropItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || !Enum.TryParse(itemId, false, out VCLItemId parsed)) return false;
            var spec = VCLWeaponCatalog.GetItem(parsed);
            if (spec != null && spec.Category == VCLItemCategory.KeyItem)
            {
                VCLSession.Instance?.ShowMessage("Không thể bỏ vật phẩm cốt truyện quan trọng.");
                return false;
            }
            if (!Inventory.ConsumeItem(parsed, 1)) return false;
            VCLAudioManager.Instance?.Play(VCLAudioCatalog.UiCancel);
            VCLSession.Instance?.ShowMessage("Đã bỏ lại 1x " + spec.DisplayName + ".");
            return true;
        }

        void TryEmitPing()
        {
            if (!view || Time.time < nextPingTime) return;
            nextPingTime = Time.time + 1.0f;
            Vector3 pt = view.transform.position + view.transform.forward * 6f;
            string label = "Chú ý ở đây";
            if (Physics.Raycast(view.transform.position, view.transform.forward, out var hit, 25f, ~(1 << 8), QueryTriggerInteraction.Ignore))
            {
                pt = hit.point;
                if (hit.collider.GetComponentInParent<VCLZombieController>() != null) label = "Cảnh báo tụi nhiễm bệnh!";
                else if (hit.collider.GetComponentInParent<VCLInteractable>() != null) label = "Vật tương tác";
            }
            var ping = new VCLPingData(playerId, pt.x, pt.y, pt.z, label, Time.time + 6f);
            OnPingEmitted?.Invoke(ping);
            VCLAudioManager.Instance?.Play("ping_chime", pt);
            VCLSession.Instance?.BroadcastPing(ping);
        }

        void UpdatePartnerRevive(VCLSession session, bool holdingE)
        {
            var partner = session.Players.Values.FirstOrDefault(p => p && p != this && p.IsDowned);
            if (!partner) return;
            float d = Vector3.Distance(transform.position, partner.transform.position);
            if (holdingE && d <= 2.4f)
            {
                partner.ReviveProgress = Mathf.Clamp01(partner.ReviveProgress + Time.deltaTime / 3.5f);
                holdProgress = partner.ReviveProgress;
                if (partner.ReviveProgress >= 1f)
                {
                    partner.CompleteRevive(45f);
                    holdProgress = 0f;
                    session.ShowMessage("Đã đỡ " + partner.CharacterSpec.DisplayName + " đứng dậy!");
                }
            }
        }

        public void TakeDamage(float dmg)
        {
            if (dmg <= 0f || IsDowned) return;
            TotalDamageTaken += dmg;
            hp = Mathf.Max(0f, hp - dmg);
            VCLParticles.Instance?.SpawnBloodHit(transform.position + Vector3.up * 1.2f, -transform.forward);
            if (hp <= 0f)
            {
                IsDowned = true;
                TimesDowned++;
                BleedoutRemaining = 45f;
                ReviveProgress = 0f;
                sprint = false;
                intent = Vector2.zero;
                VCLAudioManager.Instance?.Play(VCLAudioCatalog.Sting);
                VCLSession.Instance?.ShowMessage(CharacterSpec.DisplayName + " đã gục — chờ đồng đội cứu hoặc bấm [R] tải checkpoint.");
            }
        }

        public void CompleteRevive(float restoredHp = 45f)
        {
            IsDowned = false;
            BleedoutRemaining = 0f;
            ReviveProgress = 0f;
            hp = Mathf.Clamp(restoredHp, 10f, CharacterSpec != null ? CharacterSpec.MaxHp : 100f);
            VCLAudioManager.Instance?.Play(VCLAudioCatalog.Heal, transform.position);
        }

        public void ClearDownedAndRestore(float newHp, float newStamina)
        {
            IsDowned = false;
            BleedoutRemaining = 0f;
            ReviveProgress = 0f;
            staminaExhausted = false;
            hp = Mathf.Clamp(newHp, 1f, CharacterSpec != null ? CharacterSpec.MaxHp : 100f);
            stamina = Mathf.Clamp(newStamina, 0f, CharacterSpec != null ? CharacterSpec.MaxStamina : 100f);
        }

        void RefreshEquippedWeaponVisual()
        {
            var cur = Inventory.EquippedWeapon;
            if (cur == lastVisualWeapon) return;
            lastVisualWeapon = cur;
            if (equippedWeaponVisual != null)
            {
                Destroy(equippedWeaponVisual);
                equippedWeaponVisual = null;
            }
            if (cur == VCLWeaponId.TayKhong || HeldItemSocket == null) return;
#if UNITY_EDITOR
            string path = "Assets/VungCachLy/Art/Weapons/" + cur.ToString() + ".glb";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
            {
                equippedWeaponVisual = Instantiate(prefab, HeldItemSocket);
                equippedWeaponVisual.name = "Equipped_" + cur.ToString();
                equippedWeaponVisual.transform.localPosition = new Vector3(0.02f, -0.02f, 0.06f);
                equippedWeaponVisual.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                equippedWeaponVisual.transform.localScale = Vector3.one * 0.85f;
                foreach (var c in equippedWeaponVisual.GetComponentsInChildren<Collider>()) Destroy(c);
                foreach (var r in equippedWeaponVisual.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
#endif
        }

        void OnDestroy() { if (view) Destroy(view.gameObject); }

        public void ResumeLook() { resumeFrame = Time.frameCount; planar = Vector3.zero; discardMouse = true; runLatched = false; smoothDelta = Vector2.zero; }

        public void Receive(Vector3 position, float heading)
        {
            snapshot = position;
            snapshotYaw = heading;
            hasSnapshot = true;
        }

        public void ReceivePose(Vector3 position, float heading, float remotePitch, bool remoteCrouch)
        {
            snapshot = position;
            snapshotYaw = heading;
            if (!local)
            {
                pitch = remotePitch;
                crouching = remoteCrouch;
            }
            hasSnapshot = true;
        }

        public void Teleport(Vector3 position)
        {
            body.enabled = false;
            transform.position = position;
            body.enabled = true;
            fall = Vector3.zero;
            fixedStart = previous = position;
            eyeHeight = position.y + StandEyeOffset;
            eyeHeightVelocity = 0;
            actual = planar = Vector3.zero;
            landing = distance = 0;
        }
    }
}
