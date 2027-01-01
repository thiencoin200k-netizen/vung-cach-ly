using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VungCachLy
{
    /// <summary>
    /// URP planar reflection camera supporting Floor 6 (Căn 0603, hallway, balcony) and Basement B1 wet puddles.
    /// Includes GL.invertCulling, GPU projection matrix, quality==0 / Null / --verify-* guards.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VCLPlanarReflection : MonoBehaviour
    {
        public float floorY = 16.404f;
        public float f6FloorY = 16.404f;
        public float b1FloorY = -3.396f;
        [Range(0.25f, 1f)] public float resolutionScale = 0.5f;
        public float clipBias = 0.01f;
        public LayerMask reflectLayers = ~0;
        public Renderer floorOverlay;
        public Renderer b1Overlay;

        RenderTexture rt;
        Camera reflCam;
        bool verificationMode;
        static bool insideRender;
        static readonly int TexId = Shader.PropertyToID("_VCLPlanarReflectionTex");
        static readonly int MatId = Shader.PropertyToID("_VCLPlanarReflVP");
        static readonly int FloorYId = Shader.PropertyToID("_FloorY");

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            verificationMode = args.Any(a => a.StartsWith("--verify-"));
        }

        void OnEnable()
        {
            if (verificationMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            ReleaseResources();
        }

        void EnsureCameraAndRT(Camera src)
        {
            float effScale = Application.isMobilePlatform ? Mathf.Min(resolutionScale, 0.25f) : resolutionScale;
            int w = Mathf.Max(256, Mathf.RoundToInt(src.pixelWidth * effScale));
            int h = Mathf.Max(144, Mathf.RoundToInt(src.pixelHeight * effScale));
            if (Application.isMobilePlatform)
            {
                w = Mathf.Min(w, 384);
                h = Mathf.Min(h, 216);
            }
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt) rt.Release();
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR)
                {
                    name = "VCL_PlanarReflRT",
                    useMipMap = false,
                    autoGenerateMips = false,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                rt.Create();
            }
            if (!reflCam)
            {
                var go = new GameObject("VCL_PlanarReflCam") { hideFlags = HideFlags.HideAndDontSave };
                go.transform.SetParent(transform, false);
                reflCam = go.AddComponent<Camera>();
                reflCam.enabled = false;
                var data = reflCam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = false;
                data.renderShadows = false;
                data.requiresColorOption = CameraOverrideOption.Off;
                data.requiresDepthOption = CameraOverrideOption.Off;
            }
        }

        void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (verificationMode || insideRender || !cam || cam.cameraType != CameraType.Game || cam == reflCam) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var settings = VCLSettings.Instance;
            if (settings != null && settings.Current != null && settings.Current.quality == 0)
            {
                if (floorOverlay) floorOverlay.enabled = false;
                if (b1Overlay) b1Overlay.enabled = false;
                return;
            }

            float camY = cam.transform.position.y;
            bool onF6 = camY >= 15.0f && camY <= 20.5f;
            bool onB1 = camY <= -0.4f && camY >= -4.5f;
            if (!onF6 && !onB1)
            {
                if (floorOverlay) floorOverlay.enabled = false;
                if (b1Overlay) b1Overlay.enabled = false;
                return;
            }

            floorY = onB1 ? b1FloorY : f6FloorY;
            Shader.SetGlobalFloat(FloorYId, floorY);
            EnsureCameraAndRT(cam);
            insideRender = true;
            bool prevInvert = GL.invertCulling;
            try
            {
                if (floorOverlay) floorOverlay.enabled = false;
                if (b1Overlay) b1Overlay.enabled = false;

                Vector4 plane = new Vector4(0f, 1f, 0f, -floorY);
                Matrix4x4 reflMat = ReflectMatrix(plane);

                reflCam.CopyFrom(cam);
                reflCam.cullingMask = reflectLayers;
                reflCam.worldToCameraMatrix = cam.worldToCameraMatrix * reflMat;

                Vector4 clipPlane = CameraSpacePlane(reflCam, new Vector3(0f, floorY, 0f), Vector3.up, 1f);
                Matrix4x4 oblique = cam.CalculateObliqueMatrix(clipPlane);
                reflCam.projectionMatrix = oblique;
                reflCam.transform.position = reflMat.MultiplyPoint(cam.transform.position);
                Vector3 fwd = reflMat.MultiplyVector(cam.transform.forward);
                Vector3 up = reflMat.MultiplyVector(cam.transform.up);
                reflCam.transform.rotation = Quaternion.LookRotation(fwd, up);

                Matrix4x4 gpuProj = GL.GetGPUProjectionMatrix(oblique, true);
                Shader.SetGlobalTexture(TexId, rt);
                Shader.SetGlobalMatrix(MatId, gpuProj * reflCam.worldToCameraMatrix);

                GL.invertCulling = true;
                var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(reflCam, req))
                {
                    RenderPipeline.SubmitRenderRequest(reflCam, req);
                }
            }
            finally
            {
                GL.invertCulling = prevInvert;
                if (floorOverlay) floorOverlay.enabled = onF6;
                if (b1Overlay) b1Overlay.enabled = onB1;
                insideRender = false;
            }
        }

        static Matrix4x4 ReflectMatrix(Vector4 p)
        {
            Matrix4x4 m = Matrix4x4.identity;
            m.m00 = 1f - 2f * p.x * p.x; m.m01 = -2f * p.x * p.y;     m.m02 = -2f * p.x * p.z;     m.m03 = -2f * p.w * p.x;
            m.m10 = -2f * p.y * p.x;     m.m11 = 1f - 2f * p.y * p.y; m.m12 = -2f * p.y * p.z;     m.m13 = -2f * p.w * p.y;
            m.m20 = -2f * p.z * p.x;     m.m21 = -2f * p.z * p.y;     m.m22 = 1f - 2f * p.z * p.z; m.m23 = -2f * p.w * p.z;
            m.m30 = 0f;                  m.m31 = 0f;                  m.m32 = 0f;                  m.m33 = 1f;
            return m;
        }

        Vector4 CameraSpacePlane(Camera c, Vector3 pos, Vector3 normal, float sideSign)
        {
            Vector3 offset = pos + normal * clipBias;
            Matrix4x4 m = c.worldToCameraMatrix;
            Vector3 cp = m.MultiplyPoint(offset);
            Vector3 cn = m.MultiplyVector(normal).normalized * sideSign;
            return new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn));
        }

        void ReleaseResources()
        {
            if (rt) { rt.Release(); Destroy(rt); rt = null; }
            if (reflCam) { Destroy(reflCam.gameObject); reflCam = null; }
        }
    }
}
