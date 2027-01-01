using System;
using System.Linq;
using UnityEngine;

namespace VungCachLy
{
    /// <summary>
    /// Atmospheric micro-motion VFX: electrical breaker sparks, Basement B1 ceiling water drips,
    /// floating flashlight dust motes, and melee impact burst particles.
    /// Automatically disables itself during --verify-* runs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VCLParticles : MonoBehaviour
    {
        public static VCLParticles Instance { get; private set; }
        bool verificationMode;
        ParticleSystem sparkPS;
        ParticleSystem dripPS;
        ParticleSystem hitPS;

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            verificationMode = args.Any(a => a.StartsWith("--verify-"));
            Instance = this;
        }

        void Start()
        {
            if (verificationMode) return;
            sparkPS = MakeBurstSystem("VCL_BreakerSparks", new Color(1f, 0.85f, 0.45f, 0.95f), 0.045f, 0.55f, 4.5f, 1.4f);
            hitPS = MakeBurstSystem("VCL_MeleeHitBurst", new Color(0.55f, 0.08f, 0.06f, 0.9f), 0.055f, 0.35f, 2.8f, 1.0f);
            BuildBasementDrips();
        }

        ParticleSystem MakeBurstSystem(string goName, Color col, float size, float life, float speed, float grav)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = 96;
            main.startLifetime = life;
            main.startSpeed = speed;
            main.startSize = size;
            main.gravityModifier = grav;
            main.startColor = col;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (sh && ren) { var m = new Material(sh); m.color = col; ren.material = m; }
            return ps;
        }

        void BuildBasementDrips()
        {
            var go = new GameObject("VCL_BasementDrips");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(-2.4f, -0.55f, 5.4f);
            dripPS = go.AddComponent<ParticleSystem>();
            var main = dripPS.main;
            main.loop = true;
            main.maxParticles = 32;
            main.startLifetime = 0.75f;
            main.startSpeed = 0.4f;
            main.startSize = 0.03f;
            main.gravityModifier = 1.2f;
            main.startColor = new Color(0.68f, 0.80f, 0.88f, 0.55f);
            var em = dripPS.emission;
            em.rateOverTime = 4f;
            var shape = dripPS.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(12f, 0.1f, 10f);
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (sh && ren) { var m = new Material(sh); m.color = new Color(0.68f, 0.80f, 0.88f, 0.55f); ren.material = m; }
        }

        public void EmitBreakerSpark(Vector3 pos)
        {
            if (verificationMode || !sparkPS) return;
            sparkPS.transform.position = pos;
            sparkPS.Emit(24);
        }

        public void EmitMeleeHit(Vector3 pos)
        {
            if (verificationMode || !hitPS) return;
            hitPS.transform.position = pos;
            hitPS.Emit(14);
        }

        public void SpawnBloodHit(Vector3 pos, Vector3 normal)
        {
            EmitMeleeHit(pos);
        }
    }
}
