using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VungCachLy
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class VCLPlayer : MonoBehaviour
    {
        public int playerId;
        public bool local;
        public Transform visual;
        public Animation locomotion;
        public Camera view;
        public Vector2 intent;
        public float yaw;
        public bool sprint;
        public float lastInputTime;
        public bool thirdPerson;
        public float pitch = -3f;
        CharacterController body;
        VCLMotion tuning;
        VCLArms arms;
        public Transform HeldItemSocket => arms?.grip;
        public VCLHomeAction Seat {get; private set;}
        Vector3 standPosition;
        Transform[] thighs,shins,ankles;
        Transform pelvis;
        public bool CanStand()
        {
            return !Physics.CheckCapsule(standPosition+Vector3.up*.255f,standPosition+Vector3.up*1.475f,.22f,1,QueryTriggerInteraction.Ignore)
                && !VCLSession.Instance.Players.Values.Any(p=>p!=this && (p.transform.position-standPosition).sqrMagnitude<.50f*.50f);
        }
        public void TakeSeat(VCLHomeAction seat)
        {
            standPosition=transform.position; Seat=seat;
            body.height=.93f;body.center=Vector3.up*.465f;
            var oldEye=eyeHeight;Teleport(seat.seatSurface+Vector3.up*.012f);eyeHeight=oldEye;
            yaw=seat.seatHeading;intent=Vector2.zero; sprint=false;
        }
        public void LeaveSeat()
        {
            Seat=null;body.height=1.72f;body.center=Vector3.up*.86f;
            var oldEye=eyeHeight;Teleport(standPosition);eyeHeight=oldEye;
        }
        void SeatedPose()
        {
            if(!Seat || !pelvis)return;
            var ahead=Quaternion.Euler(0,Seat.seatHeading,0)*Vector3.forward;
            visual.rotation=Quaternion.LookRotation(ahead);
            for(int i=0;i<2;i++)
            {
                if(!thighs[i] || !shins[i] || !ankles[i])continue;
                thighs[i].rotation=Quaternion.FromToRotation(shins[i].position-thighs[i].position,ahead-Vector3.up*.12f)*thighs[i].rotation;
                shins[i].rotation=Quaternion.FromToRotation(ankles[i].position-shins[i].position,Vector3.down-ahead*.07f)*shins[i].rotation;
            }
            visual.position+=Seat.seatSurface+Vector3.up*.12f-pelvis.position;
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
            body = GetComponent<CharacterController>();
            body.radius = .23f;
            body.height = 1.72f;
            body.center = Vector3.up * .86f;
            body.stepOffset = .25f;
            body.skinWidth = .015f;
            body.slopeLimit = 50f;
            body.minMoveDistance = 0;
            visual = Instantiate(avatar, transform).transform;
            // The current Thien model already faces Unity +Z after glTF import.
            visual.localRotation = Quaternion.identity;
            locomotion = visual.GetComponentInChildren<Animation>();
            var bones=visual.GetComponentsInChildren<Transform>();
            pelvis=bones.FirstOrDefault(b=>b.name=="Hips");
            thighs=new[]{"Thigh.L","Thigh.R"}.Select(n=>bones.FirstOrDefault(b=>b.name==n)).ToArray();
            shins=new[]{"Shin.L","Shin.R"}.Select(n=>bones.FirstOrDefault(b=>b.name==n)).ToArray();
            ankles=shins.Select(b=>b && b.childCount>0?b.GetChild(0):null).ToArray();
            foreach (AnimationState state in locomotion)
                state.wrapMode = state.name == "Jump" ? WrapMode.Once : WrapMode.Loop;
            tuning = VCLSession.Instance.motion;
            previous = fixedStart = transform.position;
            eyeHeight = transform.position.y + 1.61f;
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
            // Pause takes priority regardless of the order in which Unity runs Update callbacks.
            if (local && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                intent = Vector2.zero;
                sprint = false;
                ResumeLook();
                return;
            }
            if (local)
            {
                intent = Vector2.zero;
                sprint = false;
                lookRate = Vector2.zero;
                if (Captured)
                {
                    var keyboard = Keyboard.current;
                    if (keyboard != null)
                    {
                        intent = Vector2.ClampMagnitude(new Vector2(
                            (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                            (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0)), 1);
                        var config = VCLSettings.Instance.Current;
                        if (keyboard.leftShiftKey.wasPressedThisFrame || keyboard.rightShiftKey.wasPressedThisFrame) runLatched = !runLatched;
                        sprint = config.toggleRun ? runLatched : keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
                        if (keyboard.fKey.wasPressedThisFrame && !thirdPerson) arms.TryPush();
                        if (keyboard.vKey.wasPressedThisFrame)
                        {
                            thirdPerson = !thirdPerson;
                            UpdateVisibility();
                        }
                    }
                    if (Mouse.current != null)
                    {
                        var delta = Mouse.current.delta.ReadValue();
                        if (discardMouse) discardMouse = false;
                        else
                        {
                            var config = VCLSettings.Instance.Current;
                            float dt = Mathf.Max(.0001f, Time.unscaledDeltaTime);
                            // Keep the unconsumed displacement so smoothing preserves total rotation.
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
                else { discardMouse = true; smoothDelta = Vector2.zero; runLatched = false; }
                lastInputTime = Time.unscaledTime;
                session.SendControls(this);
            }
            if (!session.Authoritative && hasSnapshot)
            {
                transform.position = Vector3.Lerp(transform.position, snapshot, 1 - Mathf.Exp(-24 * Time.deltaTime));
                if (!local) yaw = snapshotYaw;
            }
            if (!session.Authoritative)
            {
                actual = (transform.position - previous) / Mathf.Max(.0001f,Time.deltaTime);
                grounded = Physics.Raycast(transform.position + Vector3.up * .08f, Vector3.down,
                    .16f, 1, QueryTriggerInteraction.Ignore);
            }
            previous = transform.position;
            float speed = new Vector2(actual.x,actual.z).magnitude;
            if (speed > .1f)
            {
                string next = speed > (tuning.walk + tuning.run)*.5f ? "Run" : "Walk";
                if (clip != next) { locomotion.CrossFade(next, .15f); clip = next; }
                locomotion[next].speed = Mathf.Clamp(speed / (next == "Run" ? 2.787f : 1.159f), .25f, 1.8f);
            }
            else if (clip != "Idle")
            {
                locomotion.CrossFade("Idle", .2f);
                clip = "Idle";
            }
        }

        void FixedUpdate()
        {
            var session = VCLSession.Instance;
            if (session == null || !session.Playing || !session.Authoritative) return;
            if (Time.unscaledTime - lastInputTime > .5f) { intent = Vector2.zero; sprint = false; }
            if (Seat) { intent=Vector2.zero; actual=planar=Vector3.zero; grounded=true; return; }
            float dt = Time.fixedDeltaTime;
            fixedStart = transform.position;
            bool supported = body.isGrounded;
            float vertical = supported ? -Mathf.Max(2, planar.magnitude) : fall.y - 18 * dt;
            var target = Quaternion.Euler(0,yaw,0) * Vector3.ClampMagnitude(new Vector3(intent.x,0,intent.y),1)
                * (sprint ? tuning.run : tuning.walk);
            planar = Vector3.MoveTowards(planar,target,(target.sqrMagnitude > 0 ? tuning.acceleration : tuning.braking)*dt);
            if (local && !Captured) planar = Vector3.zero;
            var flags = body.Move((planar + Vector3.up * vertical)*dt);
            grounded = (flags & CollisionFlags.Below) != 0;
            fall.y = grounded || (flags & CollisionFlags.Above) != 0 ? 0 : vertical;
            if (!supported && grounded) landing = Mathf.Max(landing,-vertical);
            actual = (transform.position-fixedStart)/dt;
            if (transform.position.y < -4) Teleport(new Vector3(-6, 16.5f, 17.4f));
        }

        void LateUpdate()
        {
            var session = VCLSession.Instance;
            if (!session || !session.Playing) return;
            float fraction = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            Vector3 feet = session.Authoritative ? Vector3.Lerp(fixedStart,transform.position,fraction) : transform.position;
            visual.SetPositionAndRotation(feet,Quaternion.Euler(0,yaw,0));
            SeatedPose();
            if (!local || !view) return;
            var rotation = Quaternion.Euler(pitch,yaw,0);
            var config = VCLSettings.Instance.Current;
            float nearHeight = view.nearClipPlane * Mathf.Tan(.5f * view.fieldOfView * Mathf.Deg2Rad);
            float radius = Mathf.Max(.105f, new Vector3(nearHeight*view.aspect,nearHeight,view.nearClipPlane).magnitude);
            Vector3 basePoint = feet + Vector3.up*(Seat ? .55f:1f);
            float dt = session.Paused ? 0 : Time.deltaTime;
            float desiredHeight = feet.y + (Seat ? .84f : 1.61f);
            if (dt > 0)
                eyeHeight = grounded ? Mathf.SmoothDamp(eyeHeight, desiredHeight, ref eyeHeightVelocity,
                    tuning.stairSmoothing, 20, dt) : desiredHeight;
            float rise = Mathf.Max(0, eyeHeight - basePoint.y);
            if (!thirdPerson && config.headBob && !config.reduceMotion && grounded)
                rise += Mathf.Sin(Time.time*(sprint ? 14 : 9))*.012f*Mathf.Clamp01(actual.magnitude/tuning.walk);
            if (Physics.SphereCast(basePoint,radius,Vector3.up,out var ceiling,rise,1,QueryTriggerInteraction.Ignore))
                rise = Mathf.Max(0,ceiling.distance-.015f);
            Vector3 eye = basePoint + Vector3.up * rise;
            Vector3 back = rotation * Vector3.back;
            float limit = thirdPerson ? config.distance : 0;
            if (Physics.SphereCast(eye,radius,back,out var hit,limit,1,QueryTriggerInteraction.Ignore))
                limit = Mathf.Max(0,hit.distance-.025f);
            if (limit < distance) obstructionUntil = Time.time + .12f;
            if (limit < distance || !thirdPerson || Time.time >= obstructionUntil)
                distance = Mathf.Lerp(distance,limit,1-Mathf.Exp(-tuning.cameraRecovery*dt));
            if (thirdPerson) distance = Mathf.Min(distance,limit);
            else if (distance > .001f && Physics.SphereCast(eye,radius,back,out hit,distance,1,QueryTriggerInteraction.Ignore))
                distance = Mathf.Min(distance,Mathf.Max(0,hit.distance-.025f));
            view.transform.SetPositionAndRotation(eye+back*distance,rotation);
            bool fullBody = distance > .42f;
            if (bodyVisible != fullBody) { bodyVisible = fullBody; UpdateVisibility(); }
            float clearance = Physics.SphereCast(eye,.09f,-back,out var wall,.6f,1,QueryTriggerInteraction.Ignore)
                ? Mathf.InverseLerp(.12f,.6f,wall.distance) : 1;
            arms.Draw(!thirdPerson && distance < .15f,Quaternion.Inverse(Quaternion.Euler(0,yaw,0))*actual,
                lookRate,grounded,landing,clearance,dt,config.reduceMotion);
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

        void OnDestroy() { if (view) Destroy(view.gameObject); }


        public void ResumeLook() { resumeFrame = Time.frameCount; planar = Vector3.zero; discardMouse = true; runLatched = false; smoothDelta = Vector2.zero; }
        public void Receive(Vector3 position, float heading)
        {
            snapshot = position; snapshotYaw = heading; hasSnapshot = true;
        }
        public void Teleport(Vector3 position)
        {
            body.enabled = false;
            transform.position = position;
            body.enabled = true;
            fall = Vector3.zero;
            fixedStart = previous = position;
            eyeHeight = position.y + 1.61f;
            eyeHeightVelocity = 0;
            actual = planar = Vector3.zero;
            landing = distance = 0;
        }
    }
}

