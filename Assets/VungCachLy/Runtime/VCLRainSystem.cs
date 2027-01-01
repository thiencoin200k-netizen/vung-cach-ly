using System;
using System.Linq;
using UnityEngine;

namespace VungCachLy
{
    /// <summary>
    /// Procedural outdoor rain streaks, balcony wet splashes, and cool volumetric shafts
    /// outside Căn 0603. Automatically cuts off rain particles when player descends indoors/Basement B1
    /// and disables itself during --verify-* automated runs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VCLRainSystem : MonoBehaviour
    {
        public bool raining = true;
        public float floorY = 16.435f;
        public float floorCutoffY = 14.2f;
        ParticleSystem rainPS, splashPS;
        GameObject shaftsRoot;
        bool verificationMode;
        bool currentlyEmitting;
        static readonly int IsRainId = Shader.PropertyToID("_VCLIsRaining");

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            verificationMode = args.Any(a => a.StartsWith("--verify-"));
        }

        void Start()
        {
            if (verificationMode) return;
            BuildRain();
            BuildSplashes();
            BuildWindowShafts();
            ApplyRainState(raining);
        }

        void Update()
        {
            if (verificationMode || !raining) return;
            var cam = Camera.main;
            if (!cam) return;
            Vector3 pos = cam.transform.position;
            bool inBasement = pos.y < 1.5f && pos.x <= 22.0f;
            bool inBalconyView = pos.y >= floorCutoffY && pos.x > -6.8f;
            bool inExteriorRamp = pos.y < 1.5f && pos.x > 22.0f;
            bool shouldEmit = !inBasement && (inBalconyView || inExteriorRamp);
            if (shouldEmit != currentlyEmitting)
            {
                currentlyEmitting = shouldEmit;
                if (rainPS) { if (shouldEmit) rainPS.Play(); else rainPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
                if (splashPS) { if (shouldEmit && inBalconyView) splashPS.Play(); else splashPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
                if (shaftsRoot) shaftsRoot.SetActive(inBalconyView);
            }
        }

        public void ApplyRainState(bool active)
        {
            raining = active;
            currentlyEmitting = active;
            Shader.SetGlobalFloat(IsRainId, active ? 1f : 0f);
            if (rainPS) { if (active) rainPS.Play(); else rainPS.Stop(); }
            if (splashPS) { if (active) splashPS.Play(); else splashPS.Stop(); }
            if (shaftsRoot) shaftsRoot.SetActive(active);
        }

        void BuildRain()
        {
            var go = new GameObject("VCL_RainStreaks");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(3.2f, floorY + 5.8f, 20.0f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, -14f);
            rainPS = go.AddComponent<ParticleSystem>();
            var main = rainPS.main;
            main.loop = true;
            bool mobile = Application.isMobilePlatform;
            main.maxParticles = mobile ? 700 : 1400;
            main.startLifetime = 0.85f;
            main.startSpeed = 14f;
            main.startSize = 0.025f;
            main.startColor = new Color(0.76f, 0.86f, 0.94f, 0.42f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = rainPS.emission;
            em.rateOverTime = mobile ? 600f : 1200f;
            var shape = rainPS.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(5.6f, 0.4f, 11.5f);
            var vel = rainPS.velocityOverLifetime;
            vel.enabled = true;
            vel.y = -13.5f;
            vel.x = -2.8f;
            var ren = go.GetComponent<ParticleSystemRenderer>();
            ren.renderMode = ParticleSystemRenderMode.Stretch;
            ren.lengthScale = 6.5f;
            ren.velocityScale = 0.08f;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh)
            {
                var mat = new Material(sh);
                mat.color = new Color(0.78f, 0.88f, 0.96f, 0.42f);
                ren.material = mat;
            }
        }

        void BuildSplashes()
        {
            var go = new GameObject("VCL_BalconySplashes");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0.72f, floorY + 0.02f, 20.0f);
            splashPS = go.AddComponent<ParticleSystem>();
            var main = splashPS.main;
            main.loop = true;
            bool mobile = Application.isMobilePlatform;
            main.maxParticles = mobile ? 90 : 180;
            main.startLifetime = 0.22f;
            main.startSpeed = 0.9f;
            main.startSize = 0.045f;
            main.gravityModifier = 0.8f;
            main.startColor = new Color(0.82f, 0.90f, 0.96f, 0.36f);
            var em = splashPS.emission;
            em.rateOverTime = mobile ? 70f : 140f;
            var shape = splashPS.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.25f, 0.05f, 7.6f);
            var ren = go.GetComponent<ParticleSystemRenderer>();
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh) ren.material = new Material(sh);
        }

        void BuildWindowShafts()
        {
            var beamShader = Shader.Find("VungCachLy/VolumetricBeam");
            if (!beamShader) return;
            shaftsRoot = new GameObject("VCL_WindowShafts");
            shaftsRoot.transform.SetParent(transform, false);
            var mat = new Material(beamShader);
            mat.SetColor("_BeamColor", new Color(0.64f, 0.78f, 0.92f, 0.09f));
            CreateShaft("BalconyShaft", new Vector3(-1.35f, floorY + 1.25f, 21.1f), new Vector3(1.8f, 3.0f, 2.2f), Quaternion.Euler(0, 0, -52f), mat);
            CreateShaft("BedroomShaft", new Vector3(-1.05f, floorY + 1.45f, 18.1f), new Vector3(1.2f, 2.4f, 1.8f), Quaternion.Euler(0, 0, -50f), mat);
        }

        void CreateShaft(string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            var q = new GameObject(name);
            q.transform.SetParent(shaftsRoot.transform, false);
            q.transform.SetPositionAndRotation(pos, rot);
            q.transform.localScale = scale;
            var mf = q.AddComponent<MeshFilter>();
            mf.sharedMesh = VCLAtmosphereController.BuildTaperedConeMesh(0.35f, 0.72f, 1.0f, 16);
            var r = q.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
