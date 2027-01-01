using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VungCachLy
{
    /// <summary>
    /// Controls rainy overcast 17:15 mood vs Night 2 blackout, random lightning flashes,
    /// dynamic multi-floor fog height, and player flashlight with procedural tapered volumetric cone.
    /// Guards --verify-* runs, Playing/Paused states, and empty flashlight battery.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VCLAtmosphereController : MonoBehaviour
    {
        public static VCLAtmosphereController Instance { get; private set; }
        public bool blackout;
        public bool flashlightOn;
        public Material skyMaterial;
        public Light sunLight;
        public Light[] interiorLights;
        public Light[] hallLights;
        public VCLRainSystem rainSystem;

        Light flashlight;
        GameObject flashCone;
        bool verificationMode;
        float nextLightning = 5.5f;
        float lightningFlash;
        float[] origInterior;
        float[] origHall;
        static readonly int LightningId = Shader.PropertyToID("_VCLLightning");
        static readonly int NightId = Shader.PropertyToID("_NightFactor");
        static readonly int FogBaseId = Shader.PropertyToID("_VCLFogBaseHeight");

        void Awake()
        {
            Instance = this;
            var args = Environment.GetCommandLineArgs();
            verificationMode = args.Any(a => a.StartsWith("--verify-"));
        }

        void Start()
        {
            if (verificationMode) return;
            CacheOriginalLights();
            ApplyMood(blackout);
        }

        void CacheOriginalLights()
        {
            if (interiorLights != null)
            {
                origInterior = new float[interiorLights.Length];
                for (int i = 0; i < interiorLights.Length; i++)
                    if (interiorLights[i]) origInterior[i] = interiorLights[i].intensity;
            }
            if (hallLights != null)
            {
                origHall = new float[hallLights.Length];
                for (int i = 0; i < hallLights.Length; i++)
                    if (hallLights[i]) origHall[i] = hallLights[i].intensity;
            }
        }

        void Update()
        {
            if (verificationMode) return;
            var session = VCLSession.Instance;
            if (!session || !session.Playing || session.Paused) return;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.pKey.wasPressedThisFrame) ApplyMood(!blackout);
                if (kb.lKey.wasPressedThisFrame || kb.tKey.wasPressedThisFrame) SetFlashlight(!flashlightOn);
            }

            // Enforce battery depletion cutoff on local player
            if (flashlightOn && session.Players.TryGetValue(session.localId, out var localP) && localP)
            {
                if (localP.flashlightBattery <= 0.01f) SetFlashlight(false);
            }

            UpdateLightning();
            UpdateFloorFogHeight();
            AttachFlashlightToLocalCamera();
        }

        void UpdateFloorFogHeight()
        {
            var cam = Camera.main;
            if (!cam) return;
            float y = cam.transform.position.y;
            float baseH = y < 0f ? -3.40f : (y < 9f ? 7.25f : (y < 14f ? 10.30f : 16.435f));
            Shader.SetGlobalFloat(FogBaseId, baseH);
        }

        void UpdateLightning()
        {
            nextLightning -= Time.deltaTime;
            if (nextLightning <= 0f)
            {
                TriggerLightning();
                nextLightning = UnityEngine.Random.Range(blackout ? 5f : 9f, blackout ? 14f : 22f);
            }
            lightningFlash = Mathf.MoveTowards(lightningFlash, 0f, Time.deltaTime * 3.8f);
            if (skyMaterial) skyMaterial.SetFloat(LightningId, lightningFlash);
            if (sunLight)
            {
                float baseSun = blackout ? 0.14f : 0.72f;
                sunLight.intensity = baseSun + lightningFlash * 1.4f;
            }
        }

        public void TriggerLightning()
        {
            lightningFlash = 1.6f;
        }

        public void TriggerBreakerSpark()
        {
            ApplyMood(true);
            var particles = FindAnyObjectByType<VCLParticles>();
            if (particles) particles.EmitBreakerSpark(new Vector3(-7.4f, 18.2f, 2.0f));
        }

        public void ApplyMood(bool isBlackout)
        {
            blackout = isBlackout;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = isBlackout ? new Color(0.05f, 0.08f, 0.12f) : new Color(0.36f, 0.44f, 0.50f);
            RenderSettings.fogDensity = isBlackout ? 0.028f : 0.015f;
            RenderSettings.ambientLight = isBlackout ? new Color(0.08f, 0.11f, 0.15f) : new Color(0.30f, 0.36f, 0.42f);

            if (skyMaterial)
            {
                RenderSettings.skybox = skyMaterial;
                skyMaterial.SetFloat(NightId, isBlackout ? 1f : 0f);
            }
            if (interiorLights != null && origInterior != null)
            {
                for (int i = 0; i < interiorLights.Length; i++)
                    if (interiorLights[i]) interiorLights[i].intensity = isBlackout ? origInterior[i] * 0.04f : origInterior[i];
            }
            if (hallLights != null && origHall != null)
            {
                for (int i = 0; i < hallLights.Length; i++)
                    if (hallLights[i]) hallLights[i].intensity = isBlackout ? origHall[i] * 0.12f : origHall[i];
            }
            if (isBlackout && !flashlightOn) SetFlashlight(true);
        }

        public void SetFlashlight(bool on)
        {
            var session = VCLSession.Instance;
            if (on && session && session.Players.TryGetValue(session.localId, out var p) && p && p.flashlightBattery <= 0.01f)
            {
                on = false;
            }
            flashlightOn = on;
            if (flashlight) flashlight.enabled = on;
            if (flashCone) flashCone.SetActive(on);
        }

        void AttachFlashlightToLocalCamera()
        {
            var cam = Camera.main;
            if (!cam) return;
            if (!flashlight)
            {
                var go = new GameObject("VCL_Flashlight");
                go.transform.SetParent(cam.transform, false);
                go.transform.localPosition = new Vector3(0.18f, -0.14f, 0.10f);
                flashlight = go.AddComponent<Light>();
                flashlight.type = LightType.Spot;
                flashlight.spotAngle = 46f;
                flashlight.innerSpotAngle = 22f;
                flashlight.range = 18f;
                flashlight.intensity = 6.5f;
                flashlight.color = new Color(1f, 0.94f, 0.82f);
                flashlight.shadows = LightShadows.Soft;
                flashlight.enabled = flashlightOn;

                var beamShader = Shader.Find("VungCachLy/VolumetricBeam");
                if (beamShader)
                {
                    flashCone = new GameObject("VCL_FlashlightCone");
                    flashCone.transform.SetParent(go.transform, false);
                    flashCone.transform.localPosition = new Vector3(0f, 0f, 0.12f);
                    flashCone.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    var mf = flashCone.AddComponent<MeshFilter>();
                    mf.sharedMesh = BuildTaperedConeMesh(0.045f, 1.35f, 4.4f, 20);
                    var mr = flashCone.AddComponent<MeshRenderer>();
                    var m = new Material(beamShader);
                    m.SetColor("_BeamColor", new Color(1f, 0.92f, 0.78f, 0.09f));
                    mr.sharedMaterial = m;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    flashCone.SetActive(flashlightOn);
                }
            }
            else if (flashlight.transform.parent != cam.transform)
            {
                flashlight.transform.SetParent(cam.transform, false);
            }
        }

        public static Mesh BuildTaperedConeMesh(float nearRadius, float farRadius, float length, int segments)
        {
            var mesh = new Mesh { name = "VCL_TaperedBeamCone" };
            int seg = Mathf.Max(8, segments);
            var verts = new Vector3[(seg + 1) * 2];
            var norms = new Vector3[(seg + 1) * 2];
            var uvs = new Vector2[(seg + 1) * 2];
            var tris = new int[seg * 6];
            float slope = (farRadius - nearRadius) / Mathf.Max(0.01f, length);
            for (int i = 0; i <= seg; i++)
            {
                float u = (float)i / seg;
                float a = u * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                Vector3 n = new Vector3(ca, -slope, sa).normalized;
                verts[i * 2] = new Vector3(ca * nearRadius, 0f, sa * nearRadius);
                verts[i * 2 + 1] = new Vector3(ca * farRadius, length, sa * farRadius);
                norms[i * 2] = n;
                norms[i * 2 + 1] = n;
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
            }
            for (int i = 0; i < seg; i++)
            {
                int b = i * 2;
                int t = i * 6;
                tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
            }
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
