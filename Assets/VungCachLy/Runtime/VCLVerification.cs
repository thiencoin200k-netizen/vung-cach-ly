using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace VungCachLy
{
    public sealed partial class VCLVerification : MonoBehaviour
    {
        public string result = "not run";
        public int failures;
        bool quit;
        VCLSession session;

        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            foreach (string mode in new[] {"solo","host","client","settings","home"})
            {
                if (!args.Contains("--verify-" + mode)) continue;
                quit = true;
                Begin(mode);
                return;
            }
        }
        public void Begin(string mode)
        {
            session = GetComponent<VCLSession>();
            failures = 0;
            result = "running " + mode;
            StartCoroutine(mode == "home" ? Household() : mode == "settings" ? Settings() : mode == "solo" ? Solo() : Network(mode == "host"));
        }
        IEnumerator Settings()
        {
            session.Solo();
            yield return Wait(.8f);
            session.SetPause(true);
            var settings = GetComponent<VCLSettings>();
            var original = settings.Current.Copy();
            settings.Open();
            Check(settings.IsOpen && session.Paused, "settings opens while paused");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                Check(settings.Backdrop, "scene camera preview captured");
            settings.Draft.fov = 100;
            settings.Draft.volume = .25f;
            settings.Draft.vsync = false;
            settings.Draft.fps = 30;
            settings.Draft.renderScale = .75f;
            settings.Draft.invertY = true;
            settings.Draft.crosshair = false;
            Check(settings.Dirty, "draft changes tracked");
            settings.Apply();
            Check(Mathf.Abs(session.Players[1].view.fieldOfView - 100) < .1f, "FOV applied to player camera");
            Check(Mathf.Abs(AudioListener.volume - .25f) < .01f, "master volume applied");
            Check(QualitySettings.vSyncCount == 0 && Application.targetFrameRate == 30, "VSync and FPS cap applied");
            var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            Check(pipeline && Mathf.Abs(pipeline.renderScale - .75f) < .01f, "URP render scale applied");
            Check(settings.Current.invertY && !settings.Current.crosshair && !settings.Dirty, "input and HUD options committed");
            settings.Draft.fov = 80;
            settings.Cancel();
            Check(settings.Draft.fov == 100, "cancel restores committed draft");
            settings.RestoreDefaults();
            Check(settings.Draft.fov == 78 && settings.Current.fov == 100, "defaults wait for apply");
            settings.Cancel();
            settings.Draft.windowMode = settings.Current.windowMode == 2 ? 1 : 2;
            settings.Apply();
            Check(settings.Confirming, "display confirmation begins");
            yield return Wait(16);
            Check(!settings.Confirming && settings.Current.windowMode == settings.Draft.windowMode, "display change times out and rolls back");
            settings.Draft.fov = original.fov;
            settings.Draft.volume = original.volume;
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(original), settings.Draft);
            settings.Apply();
            if (settings.Confirming) settings.Commit();
            yield return Wait(.5f);
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath, "../settings-in-game.png"));
            yield return Wait(1);
            settings.Close();
            session.SetPause(false);
            Check(!settings.IsOpen && !session.Paused && Time.timeScale == 1, "resume after settings");
            Finish();
        }
        void Check(bool value, string label)
        {
            Debug.Log((value ? "PASS " : "FAIL ") + label);
            if (!value) failures++;
        }
        IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }
        IEnumerator Solo()
        {
            if (!session.Playing) session.Solo();
            session.SetPause(false);
            yield return Wait(.4f);
            var player = session.Players[1];
            Check(session.Interactions.Values.Count(t=>t.isDoor)==11 && new[]{"LightSwitch","Tap","Computer","Parcels"}.All(session.Interactions.ContainsKey),"11 authored doors and four original props");
            Check(player.GetComponent<CharacterController>().isGrounded,"grounded");
            Check(player.locomotion.GetClip("Walk") && player.locomotion.GetClip("Run"),"walk/run clips");
            var before = player.transform.position;
            session.SetPause(true);
            yield return Wait(.2f);
            Check(Time.timeScale == 0 && player.transform.position == before,"solo pause freezes same actor");
            session.SetPause(false);
            Check(Time.timeScale == 1 && session.Players[1] == player,"resume preserves actor");

            yield return UseAt(new Vector3(-5.4f,16.5f,21.5f),new Vector3(-6.4f,17.75f,21.89f),"LightSwitch",false);
            yield return UseAt(new Vector3(-1.58f,16.5f,22.65f),new Vector3(-1.58f,17.58f,23.64f),"Tap",true);
            yield return UseAt(new Vector3(-5.18f,16.5f,19.85f),new Vector3(-6.03f,17.96f,20.78f),"ApartmentDoor",false);
            yield return UseAt(new Vector3(-5.27f,16.5f,21.3f),new Vector3(-6.60f,17.65f,21.3f),"ApartmentDoor",true);
            Check(session.Interactions["Computer"].inspection.Contains("Bản tin Cần Thơ"),"computer content");

            // Run through the normal controller's gravity/collision path, using deterministic intent.
            player.local = false;
            player.Teleport(new Vector3(-5.9f,16.5f,21.25f));
            yield return Wait(.15f);
            foreach (var target in new[] {new Vector2(-7.65f,21.25f),new Vector2(-7.65f,2.3f),
                new Vector2(-7.75f,-.85f),new Vector2(-5.45f,-.85f),new Vector2(-5.45f,-6.05f),
                new Vector2(-7.35f,-6.05f),new Vector2(-7.35f,-1.1f)})
                yield return Travel(player,target);
            Check(Mathf.Abs(player.transform.position.y-19.45f)<.1f,"level 7 landing");
            player.local = true;
            Finish();
        }
        IEnumerator UseAt(Vector3 position,Vector3 point,string id,bool state)
        {
            var player = session.Players[1];
            player.Teleport(position);
            yield return new WaitForSeconds(.25f);
            Check(session.CanReach(player,session.Interactions[id],point),"reach "+id);
            Check(session.Interact(1,id,point),"interact "+id);
            yield return new WaitForSeconds(.4f);
            Check(session.Interactions[id].state == state,"state "+id);
        }
        IEnumerator Travel(VCLPlayer player,Vector2 target)
        {
            float until = Time.time + 18f;
            while (Time.time < until)
            {
                Vector2 delta = target-new Vector2(player.transform.position.x,player.transform.position.z);
                if (delta.magnitude < .075f) break;
                player.yaw = Mathf.Atan2(delta.x,delta.y)*Mathf.Rad2Deg;
                player.intent = Vector2.up;
                player.lastInputTime = Time.unscaledTime;
                yield return null;
            }
            player.intent = Vector2.zero;
            player.lastInputTime = Time.unscaledTime;
            Check(Vector2.Distance(target,new Vector2(player.transform.position.x,player.transform.position.z))<.15f,
                "route "+target+" at "+player.transform.position);
        }
        IEnumerator Network(bool server)
        {
            if (server)
            {
                session.Host();
                session.Interactions["Tap"].SetState(true,false);
                session.Interactions["Fridge"].SetState(true,false);
                Check(TryUse(session.Players[1],session.Interactions["Phone"]),"host picks up phone before join");
                session.Interactions["LightSwitch"].SetState(false,false);
            }
            else session.Join();
            float until = Time.realtimeSinceStartup+15f;
            while (session.Players.Count<2 && Time.realtimeSinceStartup<until) yield return null;
            Check(session.Players.Count==2,"two actors");
            if (session.Players.Count!=2){Finish();yield break;}
            yield return Wait(1f);
            if (!server)
            {
                Check(session.Interactions["Tap"].state && !session.Interactions["LightSwitch"].state,"late join prop states");
                var phone=session.Interactions["Phone"];
                Check(session.Interactions["Fridge"].state && session.Interactions["Fridge"].household.linkedLight.enabled,"late join fridge and light");
                Check(phone.state && phone.household.owner==1 && phone.household.portableVisual.IsChildOf(session.Players[1].visual),"late join phone ownership and visible remote prop");
                Check(Vector3.Distance(session.Players[2].transform.position,new Vector3(-4.15f,16.44f,20.52f))<.3f,"authoritative position");
            }
            session.SetPause(true);
            Check(Time.timeScale==1 && session.Paused && session.Players.Count==2,"online local pause");
            session.SetPause(false);
            yield return Wait(server ? 3 : 1);
            Finish();
        }
        void Finish()
        {
            result = failures == 0 ? "PASS" : "FAIL "+failures;
            Debug.Log("VCL VERIFICATION "+result);
            if (quit) Application.Quit(failures == 0 ? 0 : 1);
        }
    }
}

