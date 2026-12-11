using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VungCachLy
{
    [Serializable]
    public sealed class VCLSettingsData
    {
        public float fov = 78, distance = 2.1f, sensitivity = .14f, volume = .8f;
        public bool invertX, invertY, smoothMouse, toggleRun, headBob;
        public bool crosshair = true, hints = true, tutorial = true, autoHide;
        public bool reduceMotion, showFps, showStats, vsync = true;
        public float crosshairSize = 1, uiScale = 1, renderScale = 1;
        public int fps = 60, quality = 2, texture, shadows = 2, aa = 1;
        public float shadowDistance = 50, lod = 1, viewDistance = 180;
        public bool bloom = true, motionBlur, grain, vignette = true, aberration;
        public float brightness;
        public int width, height;
        public int windowMode;
        public VCLSettingsData Copy() => JsonUtility.FromJson<VCLSettingsData>(JsonUtility.ToJson(this));
    }

    [DefaultExecutionOrder(-100)]
    public sealed class VCLSettings : MonoBehaviour
    {
        const string PrefKey = "VCL.Settings.v1";
        public static VCLSettings Instance { get; private set; }
        public VCLSettingsData Current { get; private set; }
        public VCLSettingsData Draft { get; private set; }
        public bool IsOpen { get; private set; }
        public bool Confirming => confirmUntil > 0;
        public bool Dirty => IsOpen && JsonUtility.ToJson(Draft) != JsonUtility.ToJson(Current);
        public string Status { get; private set; } = "";
        public float ConfirmationSeconds => Mathf.Max(0, confirmUntil - Time.realtimeSinceStartup);
        public Texture2D Backdrop { get; private set; }
        float confirmUntil, frameAverage;
        VCLSettingsData previous;
        UniversalRenderPipelineAsset pipeline, originalPipeline;
        Volume volume;
        VolumeProfile profile;
        VCLSession session;
        Light[] lights;
        LightShadows[] initialShadows;

        void Awake()
        {
            Instance = this;
            session = GetComponent<VCLSession>();
            lights = session.GetComponentsInChildren<Light>(true);
            initialShadows = new LightShadows[lights.Length];
            for (int i = 0; i < lights.Length; i++) initialShadows[i] = lights[i].shadows;
            Current = Defaults();
            try
            {
                if (PlayerPrefs.HasKey(PrefKey))
                    JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(PrefKey), Current);
            }
            catch (ArgumentException) { Status = "Đã khôi phục cấu hình mặc định."; }
            Validate(Current);
            ApplyRuntime(Current, false);
        }

        public static VCLSettingsData Defaults() => new VCLSettingsData
        {
            width = Screen.width, height = Screen.height,
            windowMode = Screen.fullScreen ? 0 : 2
        };

        static void Validate(VCLSettingsData d)
        {
            d.fov = Safe(d.fov, 60, 120, 78);
            d.distance = Safe(d.distance, 1, 4, 2.1f);
            d.sensitivity = Safe(d.sensitivity, .02f, .5f, .14f);
            d.volume = Safe(d.volume, 0, 1, .8f);
            d.renderScale = Safe(d.renderScale, .5f, 1.5f, 1);
            d.shadowDistance = Safe(d.shadowDistance, 0, 100, 50);
            d.lod = Safe(d.lod, .5f, 2, 1);
            d.viewDistance = Safe(d.viewDistance, 60, 500, 180);
            d.brightness = Safe(d.brightness, -1, 1, 0);
            d.crosshairSize = Safe(d.crosshairSize, .5f, 2, 1);
            d.uiScale = Safe(d.uiScale, .8f, 1.3f, 1);
            d.width = Mathf.Clamp(d.width, 640, 7680);
            d.height = Mathf.Clamp(d.height, 480, 4320);
            d.windowMode = Mathf.Clamp(d.windowMode, 0, 2);
            d.quality = Mathf.Clamp(d.quality, 0, 3);
            d.texture = Mathf.Clamp(d.texture, 0, 2);
            d.shadows = Mathf.Clamp(d.shadows, 0, 2);
            d.aa = Mathf.Clamp(d.aa, 0, 2);
            if (d.fps != -1 && d.fps != 30 && d.fps != 60 && d.fps != 120) d.fps = 60;
        }

        static float Safe(float v, float min, float max, float fallback) =>
            float.IsNaN(v) || float.IsInfinity(v) ? fallback : Mathf.Clamp(v, min, max);

        // Sensitivity changes take effect immediately and persist independently of display confirmation.
        public void SetSensitivity(float value)
        {
            value = Safe(value, .02f, .5f, .14f);
            if (Current.sensitivity == value) return;
            Current.sensitivity = value;
            if (Draft != null) Draft.sensitivity = value;
            if (previous != null) previous.sensitivity = value;
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(Current));
            PlayerPrefs.Save();
        }

        public void Open()
        {
            if (session.Playing && !session.Paused) session.SetPause(true);
            Draft = Current.Copy();
            IsOpen = true;
            Status = "";
            if (!Backdrop && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && session.Players.TryGetValue(session.localId, out var actor) && actor.view)
            {
                // Capture only the scene camera so the menu has no embedded gameplay HUD.
                var camera = actor.view;
                var target = RenderTexture.GetTemporary(480, 270, 24);
                var oldTarget = camera.targetTexture;
                var oldActive = RenderTexture.active;
                try
                {
                    camera.targetTexture = target;
                    camera.Render();
                    RenderTexture.active = target;
                    Backdrop = new Texture2D(480, 270, TextureFormat.RGB24, false);
                    Backdrop.ReadPixels(new Rect(0, 0, 480, 270), 0, 0);
                    Backdrop.Apply();
                }
                finally
                {
                    camera.targetTexture = oldTarget;
                    RenderTexture.active = oldActive;
                    RenderTexture.ReleaseTemporary(target);
                }
            }
        }

        public void Close()
        {
            if (Confirming) RevertDisplay();
            IsOpen = false;
            if (Backdrop) Destroy(Backdrop);
            Backdrop = null;
        }

        public void Cancel() { Draft = Current.Copy(); Status = "Đã hủy thay đổi."; }
        public void RestoreDefaults() { Draft = Defaults(); Status = "Chọn Áp dụng để lưu mặc định."; }
        public void Apply()
        {
            if (Confirming) return;
            Validate(Draft);
            previous = Current.Copy();
            bool display = Draft.width != Current.width || Draft.height != Current.height || Draft.windowMode != Current.windowMode;
            ApplyRuntime(Draft, display);
            if (display) confirmUntil = Time.realtimeSinceStartup + 15;
            else Commit();
        }

        public void Commit()
        {
            Current = Draft.Copy();
            confirmUntil = 0;
            previous = null;
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(Current));
            PlayerPrefs.Save();
            Status = "Đã áp dụng và lưu.";
        }

        public void RevertDisplay()
        {
            if (previous == null) return;
            ApplyRuntime(previous, true);
            Draft = previous.Copy();
            previous = null;
            confirmUntil = 0;
            Status = "Đã khôi phục cấu hình trước đó.";
        }

        void Update()
        {
            frameAverage = Mathf.Lerp(frameAverage, Time.unscaledDeltaTime, .05f);
            if (Confirming && Time.realtimeSinceStartup >= confirmUntil) RevertDisplay();
        }

        public void ApplyRuntime(VCLSettingsData d, bool display)
        {
            AudioListener.volume = d.volume;
            QualitySettings.vSyncCount = d.vsync ? 1 : 0;
            Application.targetFrameRate = d.fps;
            QualitySettings.globalTextureMipmapLimit = d.texture;
            QualitySettings.lodBias = d.lod;
            QualitySettings.shadows = d.shadows == 0 ? UnityEngine.ShadowQuality.Disable : d.shadows == 1 ? UnityEngine.ShadowQuality.HardOnly : UnityEngine.ShadowQuality.All;
            QualitySettings.shadowDistance = d.shadowDistance;
            for (int i = 0; i < lights.Length; i++)
                if (lights[i] && initialShadows[i] != LightShadows.None)
                    lights[i].shadows = d.shadows == 0 ? LightShadows.None : d.shadows == 1 ? LightShadows.Hard : LightShadows.Soft;
            if (!pipeline && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset source)
            {
                originalPipeline = source;
                pipeline = Instantiate(source);
                QualitySettings.renderPipeline = pipeline;
            }
            if (pipeline)
            {
                pipeline.renderScale = d.renderScale;
                pipeline.shadowDistance = d.shadows == 0 ? 0 : d.shadowDistance;
                pipeline.msaaSampleCount = d.aa == 0 ? 1 : d.aa == 1 ? 2 : 4;
            }
            if (!profile)
            {
                var obj = new GameObject("Settings post processing");
                obj.transform.SetParent(transform);
                volume = obj.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 100;
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                volume.sharedProfile = profile;
            }
            SetEffect<Bloom>(d.bloom);
            SetEffect<MotionBlur>(d.motionBlur && !d.reduceMotion);
            SetEffect<FilmGrain>(d.grain);
            SetEffect<Vignette>(d.vignette);
            SetEffect<ChromaticAberration>(d.aberration && !d.reduceMotion);
            var exposure = profile.TryGet<ColorAdjustments>(out var color) ? color : profile.Add<ColorAdjustments>();
            exposure.postExposure.Override(d.brightness);
            if (display) Screen.SetResolution(d.width, d.height, Mode(d.windowMode));
            foreach (var actor in session.Players.Values) if (actor.local) ConfigureCamera(actor.view, d);
        }

        void SetEffect<T>(bool enabled) where T : VolumeComponent
        {
            var effect = profile.TryGet<T>(out var value) ? value : profile.Add<T>();
            effect.active = enabled;
            if (effect is Bloom bloom) bloom.intensity.Override(enabled ? .25f : 0);
            if (effect is MotionBlur blur) blur.intensity.Override(enabled ? .15f : 0);
            if (effect is FilmGrain grain) grain.intensity.Override(enabled ? .1f : 0);
            if (effect is Vignette vignette) vignette.intensity.Override(enabled ? .18f : 0);
            if (effect is ChromaticAberration aberration) aberration.intensity.Override(enabled ? .08f : 0);
        }

        public static FullScreenMode Mode(int value) => value == 2 ? FullScreenMode.Windowed : value == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.ExclusiveFullScreen;
        public void ConfigureCamera(Camera camera, VCLSettingsData data = null)
        {
            if (!camera) return;
            var d = data ?? Current;
            camera.fieldOfView = d.fov;
            camera.farClipPlane = d.viewDistance;
            camera.allowMSAA = d.aa > 0;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        void OnGUI()
        {
            if (!Current.showFps && !Current.showStats) return;
            GUI.matrix = Matrix4x4.identity;
            string text = Mathf.RoundToInt(1 / Mathf.Max(.001f, frameAverage)) + " FPS";
            if (Current.showStats) text += "  ·  " + (frameAverage * 1000).ToString("F1") + " ms  ·  " + Screen.width + " × " + Screen.height;
            GUI.Label(new Rect(Screen.width - 350, 10, 340, 24), text);
        }

        void OnApplicationFocus(bool focus) { if (!focus && Confirming) RevertDisplay(); }
        void OnDestroy()
        {
            if (pipeline) { QualitySettings.renderPipeline = originalPipeline; Destroy(pipeline); }
            if (profile) Destroy(profile);
            if (Backdrop) Destroy(Backdrop);
            if (Instance == this) Instance = null;
        }
    }
}
