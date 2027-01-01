using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using VungCachLy;

// Exercises the normal Input System -> Update -> FixedUpdate -> LateUpdate path in ChapterOne.
public static class VCLControllerChecks
{
    public static string Status = "Not run";
    static readonly List<string> results = new List<string>();
    static Keyboard keyboard;
    static Mouse mouse;
    static Key[] keys = Array.Empty<Key>();
    static float mouseRate, queuedPixels;
    static int failures;
    static string reportFilename = "ControllerChecks.txt";

    public static void Begin()
    {
        if (!EditorApplication.isPlaying || (Status == "Running" && keyboard != null)) return;
        results.Clear();
        reportFilename = "ControllerChecks.txt";
        failures = 0;
        var session = UnityEngine.Object.FindFirstObjectByType<VCLSession>();
        session.Solo();
        Status = "Running";
        session.StartCoroutine(Guard(Run(session)));
    }

    static void FeedInput()
    {
        if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        float pixels = mouseRate * Time.unscaledDeltaTime;
        queuedPixels += pixels;
        InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(pixels,0) });
    }

    static IEnumerator Guard(IEnumerator routine)
    {
        bool completed = false;
        try
        {
            while (routine.MoveNext()) yield return routine.Current;
            completed = true;
        }
        finally
        {
            (routine as IDisposable)?.Dispose();
            InputSystem.onBeforeUpdate -= FeedInput;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            keyboard = null;
            mouse = null;
            Status = completed ? (failures == 0 ? "PASS" : "FAIL " + failures) : "Interrupted";
            results.Add(Status);
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath,"../Captures"));
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder,reportFilename), results);
            Debug.Log("VCL CONTROLLER CHECKS " + Status);
        }
    }

    static void Check(bool condition, string description)
    {
        string result = (condition ? "PASS " : "FAIL ") + description;
        results.Add(result);
        Debug.Log(result);
        if (!condition) failures++;
    }

    static IEnumerator Wait(float seconds)
    {
        float until = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < until) yield return null;
    }

    public static void BeginHands()
    {
        if (!EditorApplication.isPlaying || (Status=="Running" && keyboard!=null)) return;
        var session=UnityEngine.Object.FindFirstObjectByType<VCLSession>();
        session.Solo();
        results.Clear();
        failures=0;
        reportFilename="HandsChecks.txt";
        Status="Running";
        session.StartCoroutine(Guard(Hands(session)));
    }

    public static void BeginApartment()
    {
        if (!EditorApplication.isPlaying || Status == "Running") return;
        var session = UnityEngine.Object.FindAnyObjectByType<VCLSession>();
        session.Solo();
        results.Clear();
        failures = 0;
        reportFilename = "ApartmentTPSChecks.txt";
        Status = "Running";
        session.StartCoroutine(Guard(Apartment(session)));
    }

    static IEnumerator Apartment(VCLSession session)
    {
        var player = session.Players[session.localId];
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        keyboard.MakeCurrent();
        mouse.MakeCurrent();
        InputSystem.onBeforeUpdate += FeedInput;
        session.SetPause(false);
        player.Teleport(new Vector3(-7.75f,16.5f,3));
        player.yaw = 180;
        player.pitch = -3;
        player.thirdPerson = true;
        try
        {
            yield return Wait(.6f);
            var face = player.visual.GetComponentsInChildren<Renderer>().First(r => r.name.StartsWith("SM_Face"));
            var glasses = player.visual.GetComponentsInChildren<Renderer>().First(r => r.name.Contains("Glasses • bridge"));
            var forward = Vector3.ProjectOnPlane(glasses.bounds.center - face.bounds.center,Vector3.up).normalized;
            var cameraForward = Vector3.ProjectOnPlane(player.view.transform.forward,Vector3.up).normalized;
            Check(Vector3.Dot(forward,cameraForward) > .95f,"authored character face points forward in TPS");
            Check(Vector3.Dot(player.view.transform.position-player.visual.position,player.visual.forward) < 0,
                "TPS camera stays behind the character");
            Capture(player.view,"optimized-apartment-tps");
            var before = player.transform.position;
            keys = new[] {Key.W};
            yield return Wait(1);
            keys = Array.Empty<Key>();
            var movement = Vector3.ProjectOnPlane(player.transform.position-before,Vector3.up);
            Check(movement.magnitude > .7f && Vector3.Dot(movement.normalized,forward) > .95f,
                "normal W input moves toward the character face");
            keys = new[] {Key.V};
            yield return null;
            keys = Array.Empty<Key>();
            yield return Wait(.4f);
            Check(!player.thirdPerson,"V switches TPS to FPS");
            Check(!Physics.CheckSphere(player.view.transform.position,.095f,1,QueryTriggerInteraction.Ignore),
                "FPS camera remains outside corridor walls");
            Capture(player.view,"optimized-apartment-fps");
            keys = new[] {Key.Escape};
            yield return null;
            keys = Array.Empty<Key>();
            yield return Wait(.15f);
            Check(session.Paused && Cursor.lockState == CursorLockMode.None,"Esc releases mouse and pauses");
            before = player.transform.position;
            keys = new[] {Key.W};
            yield return Wait(.2f);
            keys = Array.Empty<Key>();
            Check(Vector3.Distance(before,player.transform.position)<.01f,"menu blocks player movement");
            session.SetPause(false);
            player.Teleport(new Vector3(-6,16.5f,17.4f));
            var legacy = session.GetComponent<VCLVerification>();
            session.Interactions["LightSwitch"].SetState(true,false);
            session.Interactions["Tap"].SetState(false,false);
            session.Interactions["ApartmentDoor"].SetState(true,false);
            legacy.Begin("solo");
            while (legacy.result.StartsWith("running")) yield return null;
            Check(legacy.failures == 0,"doors, props, new lobby route and stair ascent");
            bool clear = true;
            foreach (var target in new[] {new Vector2(-7.35f,-6.05f),new Vector2(-5.45f,-6.05f),
                new Vector2(-5.45f,-.85f),new Vector2(-7.75f,-.85f),new Vector2(-7.75f,2.3f)})
            {
                float until = Time.time+12;
                while (Time.time<until)
                {
                    var delta = target-new Vector2(player.transform.position.x,player.transform.position.z);
                    if (delta.magnitude<.08f) break;
                    player.yaw = Mathf.Atan2(delta.x,delta.y)*Mathf.Rad2Deg;
                    keys = new[] {Key.W};
                    clear &= !Physics.CheckSphere(player.view.transform.position,.095f,1,QueryTriggerInteraction.Ignore);
                    yield return null;
                }
                Check(Vector2.Distance(target,new Vector2(player.transform.position.x,player.transform.position.z))<.16f,
                    "new stair descent route "+target);
            }
            keys = Array.Empty<Key>();
            yield return Wait(.3f);
            Check(Mathf.Abs(player.transform.position.y-16.4f)<.1f,"returns to floor six grounded");
            Check(clear,"camera remains outside geometry through stair descent");
        }
        finally
        {
            player.local = true;
            player.thirdPerson = false;
            player.Teleport(new Vector3(-6,16.5f,17.4f));
            player.yaw = 50;
            player.pitch = -3;
            keys = Array.Empty<Key>();
            session.SetPause(false);
        }
    }

    public static void BeginHandsPose()
    {
        var session=UnityEngine.Object.FindFirstObjectByType<VCLSession>();
        session.Solo();
        results.Clear();
        failures=0;
        reportFilename="HandsPoseChecks.txt";
        Status="Running";
        session.StartCoroutine(Guard(PreviewPoses(session)));
    }

    static IEnumerator PreviewPoses(VCLSession session)
    {
        var player=session.Players[session.localId];
        player.Teleport(new Vector3(-7.65f,16.5f,19));
        yield return null;
        session.SetPause(true);
        player.enabled=false;
        player.view.transform.SetPositionAndRotation(player.transform.position+Vector3.up*1.65f,
            Quaternion.Euler(-3,180,0));
        var field=typeof(VCLPlayer).GetField("arms",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        var arms=field.GetValue(player);
        var draw=arms.GetType().GetMethod("Draw");
        var rig=player.view.GetComponentsInChildren<Transform>(true);
        var shoulder=Array.Find(rig,b=>b.name=="UpperArm.L");
        var wrist=Array.Find(rig,b=>b.name=="Hand.L");
        var idle=Array.Empty<Vector3>();
        try
        {
            foreach(string mode in new[]{"idle","walk","run","shove","settled"})
            {
                if(mode=="shove") arms.GetType().GetMethod("TryPush").Invoke(arms,null);
                float speed=mode=="walk" ? session.motion.walk : mode=="run" ? session.motion.run : 0;
                int count=mode=="shove" ? 18 : 90;
                float shortest=float.MaxValue,longest=0;
                Vector3 startHand=Vector3.zero;
                for(int frame=0;frame<count;frame++)
                {
                    draw.Invoke(arms,new object[]{true,Vector3.forward*speed,Vector2.zero,true,0f,1f,1f/60,false});
                    if(frame==60) startHand=HandsInView(player)[0];
                    if(frame>=60)
                    {
                        float radius=Vector3.Distance(shoulder.position,wrist.position);
                        shortest=Mathf.Min(shortest,radius);
                        longest=Mathf.Max(longest,radius);
                    }
                    yield return null;
                }
                var hands=HandsInView(player);
                Capture(player.view,"hands-"+mode+"-arc");
                results.Add(mode+" wrist camera positions "+hands[0]+" / "+hands[1]);
                if(mode=="idle") idle=hands;
                if(mode=="idle"||mode=="walk")
                    Check(hands[0].y<-.55f && hands[1].y<-.55f,mode+" empty hands lowered");
                if(mode=="run")
                {
                    Check(hands[0].x*hands[1].x<0 && hands[0].y>idle[0].y+.15f &&
                        hands[1].y>idle[1].y+.15f,"run hands are gently raised at the sides");
                    Check(Vector3.Distance(startHand,hands[0])>.001f,"run has visible alternating arm movement");
                    Check(longest-shortest<.02f,"wrist follows shoulder arc with controlled elbow flex");
                }
                if(mode=="shove")
                    Check(hands[0].z>idle[0].z+.25f && hands[1].z>idle[1].z+.25f,"shove extends both arms");
                if(mode=="settled")
                    Check(Vector3.Distance(hands[0],idle[0])<.02f && Vector3.Distance(hands[1],idle[1])<.02f,
                        "arms settle back to lowered rest");
            }
        }
        finally
        {
            player.enabled=true;
            session.SetPause(true);
        }
    }

    static Vector3[] HandsInView(VCLPlayer player)
    {
        var camera=player.view.transform;
        var bones=camera.GetComponentsInChildren<Transform>(true);
        var left=Array.Find(bones,b=>b.name=="Hand.L");
        var right=Array.Find(bones,b=>b.name=="Hand.R");
        return new[]{camera.InverseTransformPoint(left.position),camera.InverseTransformPoint(right.position)};
    }

    static void Capture(Camera camera,string name)
    {
        var target=RenderTexture.GetTemporary(960,540,24);
        var oldTarget=camera.targetTexture;
        var oldActive=RenderTexture.active;
        var image=new Texture2D(960,540,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture=target;
            camera.Render();
            RenderTexture.active=target;
            image.ReadPixels(new Rect(0,0,960,540),0,0);
            image.Apply();
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../Captures"));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture=oldTarget;
            RenderTexture.active=oldActive;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(image);
        }
    }

    static IEnumerator Hands(VCLSession session)
    {
        var player=session.Players[session.localId];
        var settings=VCLSettings.Instance;
        var saved=settings.Current.Copy();
        keyboard=InputSystem.AddDevice<Keyboard>();
        mouse=InputSystem.AddDevice<Mouse>();
        keyboard.MakeCurrent();
        mouse.MakeCurrent();
        keys=Array.Empty<Key>();
        mouseRate=0;
        InputSystem.onBeforeUpdate+=FeedInput;
        yield return Wait(.5f);
        session.SetPause(false);
        player.Teleport(new Vector3(-7.65f,16.5f,19));
        player.yaw=180;
        player.pitch=-3;
        player.thirdPerson=false;
        try
        {
            yield return Wait(.5f);
            var idle=HandsInView(player);
            Capture(player.view,"hands-idle-low");
            Check(idle[0].y<-.55f && idle[1].y<-.55f,"empty hands hang below camera at rest");
            keys=new[]{Key.W};
            yield return Wait(.7f);
            var walk=HandsInView(player);
            Capture(player.view,"hands-walk-low");
            Check(walk[0].y<-.55f && walk[1].y<-.55f,"walking keeps empty hands lowered");
            keys=new[]{Key.W,Key.LeftShift};
            yield return Wait(.7f);
            var run=HandsInView(player);
            Capture(player.view,"hands-run-sides");
            Check(run[0].x*run[1].x<0 && run[0].y>idle[0].y+.15f && run[1].y>idle[1].y+.15f,
                "running raises both arms at opposite sides");
            var before=run;
            yield return Wait(.16f);
            run=HandsInView(player);
            Check(Vector3.Distance(before[0],run[0])>.001f,"run arms swing");
            var rig=player.view.GetComponentsInChildren<Transform>(true);
            var shoulder=Array.Find(rig,b=>b.name=="UpperArm.L");
            var wrist=Array.Find(rig,b=>b.name=="Hand.L");
            float shortest=float.MaxValue,longest=0;
            for(int frame=0;frame<35;frame++)
            {
                float radius=Vector3.Distance(shoulder.position,wrist.position);
                shortest=Mathf.Min(shortest,radius);
                longest=Mathf.Max(longest,radius);
                yield return null;
            }
            Check(longest-shortest<.02f,"hand follows shoulder arc with controlled elbow flex");
            keys=Array.Empty<Key>();
            yield return Wait(.7f);
            keys=new[]{Key.F};
            yield return null;
            yield return Wait(.27f);
            keys=Array.Empty<Key>();
            var push=HandsInView(player);
            Capture(player.view,"hands-shove");
            Check(push[0].z>idle[0].z+.25f && push[1].z>idle[1].z+.25f,
                "dedicated F input extends both arms for shove");
            yield return Wait(.8f);
            var settled=HandsInView(player);
            Check(Vector3.Distance(settled[0],idle[0])<.02f &&
                Vector3.Distance(settled[1],idle[1])<.02f,"shove returns to lowered idle pose");
            Check(Mathf.Abs(player.view.transform.eulerAngles.z)<.01f,"arm motion leaves camera roll stable");
        }
        finally
        {
            keys=Array.Empty<Key>();
            player.Teleport(new Vector3(-6,16.5f,17.4f));
            player.yaw=50;
            player.pitch=-3;
            settings.SetSensitivity(.14f);
            settings.Current.smoothMouse=saved.smoothMouse;
            session.SetPause(false);
        }
    }

    static IEnumerator Run(VCLSession session)
    {
        var player = session.Players[session.localId];
        var settings = VCLSettings.Instance;
        var saved = settings.Current.Copy();
        int oldFps = Application.targetFrameRate, oldVsync = QualitySettings.vSyncCount;
        bool oldRunInBackground = Application.runInBackground;
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        keyboard.MakeCurrent();
        mouse.MakeCurrent();
        InputSystem.onBeforeUpdate += FeedInput;
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        yield return Wait(.5f);
        session.SetPause(false);
        try
        {
            Check(player.HeldItemSocket != null, "IT hands and held-item socket created");
            foreach (int cap in new[] {30,60,120})
            {
                Application.targetFrameRate = cap;
                float straight = 0, diagonal = 0;
                for (int trial=0; trial<3; trial++)
                {
                    keys = Array.Empty<Key>();
                    player.Teleport(new Vector3(-7.65f,16.5f,19));
                    player.yaw = trial == 1 ? 135 : 180;
                    yield return Wait(.35f);
                    keys = trial == 1 ? new[]{Key.W,Key.D} : trial == 2 ? new[]{Key.W,Key.LeftShift} : new[]{Key.W};
                    yield return Wait(.5f);
                    var start = player.transform.position;
                    float started = Time.time;
                    int frameStart = Time.frameCount;
                    yield return Wait(1.5f);
                    float seconds = Time.time-started;
                    var delta = player.transform.position-start;
                    float speed = new Vector2(delta.x,delta.z).magnitude/seconds;
                    if (trial==0) straight=speed;
                    if (trial==1) diagonal=speed;
                    float target = trial==2 ? session.motion.run : session.motion.walk;
                    Check(Mathf.Abs(speed-target)<.09f,
                        $"cap {cap}, trial {trial}, speed {speed:F3} m/s, observed {(Time.frameCount-frameStart)/seconds:F1} FPS");
                    keys = Array.Empty<Key>();
                    yield return Wait(.4f);
                    start = player.transform.position;
                    yield return Wait(.2f);
                    Check(Vector3.Distance(start,player.transform.position)<.01f,"stops without drift");
                }
                Check(Mathf.Abs(straight-diagonal)<.05f,$"diagonal equals straight at cap {cap}");
                foreach(bool smooth in new[]{false,true})
                {
                    session.SetPause(false);
                    settings.Current.smoothMouse=smooth;
                    player.yaw=0;
                    player.ResumeLook();
                    yield return Wait(.15f);
                    queuedPixels=0;
                    mouseRate=80;
                    yield return Wait(1);
                    mouseRate=0;
                    yield return Wait(.2f);
                    float expected=queuedPixels*settings.Current.sensitivity;
                    Check(Mathf.Abs(Mathf.DeltaAngle(player.yaw,expected))<.15f,
                        $"mouse cap {cap}, smoothing {smooth}, yaw {player.yaw:F3}, expected {expected:F3}");
                }
            }
            keys = new[]{Key.W};
            yield return Wait(.25f);
            session.SetPause(true);
            var pausedPosition=player.transform.position;
            float pausedYaw=player.yaw;
            mouseRate=800;
            yield return Wait(.3f);
            Check(Vector3.Distance(pausedPosition,player.transform.position)<.001f && player.yaw==pausedYaw,
                "pause blocks movement and look while input continues");
            mouseRate=0;
            keys=Array.Empty<Key>();
            session.SetPause(false);
            yield return Wait(.25f);
            Check(Mathf.Abs(Mathf.DeltaAngle(pausedYaw,player.yaw))<.01f,"resume discards pending mouse input");
            settings.Open();
            Check(session.Paused && Cursor.lockState==CursorLockMode.None,"settings releases mouse and pauses player");
            settings.SetSensitivity(.21f);
            Check(settings.Current.sensitivity==.21f && Mathf.Abs(JsonUtility.FromJson<VCLSettingsData>(
                PlayerPrefs.GetString("VCL.Settings.v1")).sensitivity-.21f)<.0001f,
                "sensitivity applies and saves immediately");
            settings.Close();
            session.SetPause(false);
            player.Teleport(new Vector3(-6,16.5f,17.4f));
            yield return Wait(.25f);
            bool collisionFree=true;
            player.thirdPerson=true;
            for(int angle=0; angle<360; angle+=15)
            {
                player.yaw=angle;
                yield return Wait(.04f);
                collisionFree &= !Physics.CheckSphere(player.view.transform.position,.095f,1,QueryTriggerInteraction.Ignore);
            }
            Check(collisionFree,"TPS full orbit at apartment spawn clears environment");
            float yawBefore=player.yaw;
            player.thirdPerson=false;
            yield return Wait(.7f);
            Check(player.yaw==yawBefore && Vector3.Distance(player.view.transform.position,
                player.transform.position+Vector3.up*1.65f)<.03f,"FPS switch preserves heading and returns to eye");
            var handMotion = player.view.transform.Find("FirstPersonMotion");
            var idlePosition = handMotion.localPosition;
            yield return Wait(.3f);
            Check(Vector3.Distance(idlePosition,handMotion.localPosition)>.0001f,"idle breathing animates arms");
            player.Teleport(new Vector3(-7.65f,17.5f,19));
            yield return Wait(.1f);
            Check(player.transform.position.y>16.6f,"fall begins above hallway floor");
            yield return Wait(.8f);
            Check(player.GetComponent<CharacterController>().isGrounded && Mathf.Abs(player.transform.position.y-16.42f)<.1f,
                "fall lands on map floor");
            float fov=player.view.fieldOfView;
            player.view.fieldOfView=120;
            player.pitch=-69;
            yield return Wait(.2f);
            Check(!Physics.CheckSphere(player.view.transform.position,.1f,1,QueryTriggerInteraction.Ignore),
                "looking up under hallway ceiling keeps camera clear at maximum FOV");
            player.pitch=-3;
            player.view.fieldOfView=fov;

            // Closed apartment door, then the existing route test opens it and climbs to level 7.
            player.Teleport(new Vector3(-5.18f,16.5f,19.85f));
            player.yaw=-45;
            keys=new[]{Key.W,Key.D};
            yield return Wait(1);
            keys=Array.Empty<Key>();
            Check(!Physics.CheckSphere(player.view.transform.position,.095f,1,QueryTriggerInteraction.Ignore),
                "FPS eye stays outside wall when pushing diagonally at door");
            player.Teleport(new Vector3(-6,16.5f,17.4f));
            var legacy=session.GetComponent<VCLVerification>();
            session.Interactions["LightSwitch"].SetState(true,false);
            session.Interactions["Tap"].SetState(false,false);
            session.Interactions["ApartmentDoor"].SetState(true,false);
            yield return Wait(.4f);
            legacy.Begin("solo");
            while(legacy.result.StartsWith("running")) yield return null;
            Check(legacy.failures==0,"existing door, interaction, hallway and stairs regression suite");

            // Descend the same stairwell through the normal controller.
            bool stairsCameraClear=true;
            foreach(var target in new[]{new Vector2(-7.35f,-6.05f),new Vector2(-5.45f,-6.05f),
                new Vector2(-5.45f,-1f),new Vector2(-7.62f,-.94f),new Vector2(-7.65f,2.3f)})
            {
                float until=Time.realtimeSinceStartup+12;
                while(Time.realtimeSinceStartup<until)
                {
                    var delta=target-new Vector2(player.transform.position.x,player.transform.position.z);
                    if(delta.magnitude<.08f) break;
                    player.yaw=Mathf.Atan2(delta.x,delta.y)*Mathf.Rad2Deg;
                    keys=new[]{Key.W};
                    stairsCameraClear &= !Physics.CheckSphere(player.view.transform.position,.095f,1,QueryTriggerInteraction.Ignore);
                    yield return null;
                }
                Check(Vector2.Distance(target,new Vector2(player.transform.position.x,player.transform.position.z))<.16f,
                    "descending stairs waypoint "+target);
            }
            keys=Array.Empty<Key>();
            yield return Wait(.4f);
            Check(Mathf.Abs(player.transform.position.y-16.42f)<.1f,"returns to level 6 grounded");
            Check(stairsCameraClear,"camera remains clear throughout descent in normal local control");
            player.local=true;
        }
        finally
        {
            player.local=true;
            keys=Array.Empty<Key>();
            mouseRate=0;
            player.Teleport(new Vector3(-6,16.5f,17.4f));
            player.yaw=50;
            player.pitch=-3;
            session.SetPause(false);
            settings.Open();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(saved),settings.Draft);
            settings.Apply();
            if(settings.Confirming) settings.Commit();
            settings.Close();
            Application.targetFrameRate=oldFps;
            QualitySettings.vSyncCount=oldVsync;
            Application.runInBackground=oldRunInBackground;
        }
    }
}

