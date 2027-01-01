using System;
using UnityEngine;

namespace UnityEngine.Rendering
{
    public enum ShadowCastingMode
    {
        Off,
        On,
        TwoSided,
        ShadowsOnly
    }

    public enum AmbientMode
    {
        Skybox,
        Trilight,
        Flat = 3,
        Custom = 4
    }

    public enum IndexFormat
    {
        UInt16,
        UInt32
    }

    public enum GraphicsDeviceType
    {
        Direct3D11 = 2,
        Null = 4,
        OpenGLES3 = 11,
        Metal = 16,
        Direct3D12 = 18,
        Vulkan = 21
    }

    public enum ReflectionProbeMode
    {
        Baked,
        Realtime,
        Custom
    }

    public enum ReflectionProbeRefreshMode
    {
        OnAwake,
        EveryFrame,
        ViaScripting
    }

    public struct ScriptableRenderContext { }

    public abstract class RenderPipelineAsset : ScriptableObject { }

    public abstract class RenderPipeline
    {
        public interface RequestData { }
        public static bool SupportsRenderRequest<T>(Camera camera, T data) where T : RequestData => false;
        public static void SubmitRenderRequest<T>(Camera camera, T data) where T : RequestData { }
    }

    public static class GraphicsSettings
    {
        public static RenderPipelineAsset currentRenderPipeline { get; set; }
    }

    public static class RenderPipelineManager
    {
        public static event Action<ScriptableRenderContext, Camera> beginCameraRendering;
    }

    public class VolumeParameter<T>
    {
        public bool overrideState { get; set; }
        public T value { get; set; }
        public void Override(T x) { overrideState = true; value = x; }
    }

    public sealed class ClampedFloatParameter : VolumeParameter<float> { }
    public sealed class FloatParameter : VolumeParameter<float> { }
    public sealed class ColorParameter : VolumeParameter<Color> { }
    public sealed class BoolParameter : VolumeParameter<bool> { }

    public abstract class VolumeComponent : ScriptableObject
    {
        public bool active { get; set; } = true;
    }

    public sealed class VolumeProfile : ScriptableObject
    {
        public bool TryGet<T>(out T component) where T : VolumeComponent { component = default; return false; }
        public T Add<T>(bool overrides = false) where T : VolumeComponent => default;
    }

    public sealed class Volume : MonoBehaviour
    {
        public bool isGlobal { get; set; }
        public float priority { get; set; }
        public float weight { get; set; } = 1f;
        public VolumeProfile sharedProfile { get; set; }
        public VolumeProfile profile { get; set; }
    }
}

namespace UnityEngine.Rendering.Universal
{
    public enum CameraOverrideOption
    {
        Off,
        On,
        UsePipelineSettings
    }

    public enum FilmGrainLookup
    {
        Thin1,
        Thin2,
        Medium1,
        Medium2,
        Large01,
        Large02
    }

    public enum TonemappingMode
    {
        None,
        Neutral,
        ACES
    }

    public sealed class UniversalRenderPipelineAsset : RenderPipelineAsset
    {
        public float renderScale { get; set; } = 1f;
        public float shadowDistance { get; set; } = 50f;
        public int msaaSampleCount { get; set; } = 4;
    }

    public static class UniversalRenderPipeline
    {
        public sealed class SingleCameraRequest : RenderPipeline.RequestData
        {
            public RenderTexture destination { get; set; }
        }
    }

    public sealed class UniversalAdditionalCameraData : MonoBehaviour
    {
        public bool renderPostProcessing { get; set; }
        public bool renderShadows { get; set; } = true;
        public CameraOverrideOption requiresColorOption { get; set; }
        public CameraOverrideOption requiresDepthOption { get; set; }
    }

    public static class CameraExtensions
    {
        public static UniversalAdditionalCameraData GetUniversalAdditionalCameraData(this Camera camera) => null;
    }

    public sealed class Bloom : VolumeComponent
    {
        public FloatParameter intensity { get; } = new FloatParameter();
        public FloatParameter threshold { get; } = new FloatParameter();
        public ClampedFloatParameter scatter { get; } = new ClampedFloatParameter();
    }

    public sealed class MotionBlur : VolumeComponent
    {
        public ClampedFloatParameter intensity { get; } = new ClampedFloatParameter();
    }

    public sealed class FilmGrain : VolumeComponent
    {
        public VolumeParameter<FilmGrainLookup> type { get; } = new VolumeParameter<FilmGrainLookup>();
        public ClampedFloatParameter intensity { get; } = new ClampedFloatParameter();
        public ClampedFloatParameter response { get; } = new ClampedFloatParameter();
    }

    public sealed class Vignette : VolumeComponent
    {
        public ClampedFloatParameter intensity { get; } = new ClampedFloatParameter();
        public ClampedFloatParameter smoothness { get; } = new ClampedFloatParameter();
        public ColorParameter color { get; } = new ColorParameter();
    }

    public sealed class ChromaticAberration : VolumeComponent
    {
        public ClampedFloatParameter intensity { get; } = new ClampedFloatParameter();
    }

    public sealed class Tonemapping : VolumeComponent
    {
        public VolumeParameter<TonemappingMode> mode { get; } = new VolumeParameter<TonemappingMode>();
    }

    public sealed class SplitToning : VolumeComponent
    {
        public ColorParameter shadows { get; } = new ColorParameter();
        public ColorParameter highlights { get; } = new ColorParameter();
        public ClampedFloatParameter balance { get; } = new ClampedFloatParameter();
    }

    public sealed class ColorAdjustments : VolumeComponent
    {
        public FloatParameter postExposure { get; } = new FloatParameter();
        public ClampedFloatParameter contrast { get; } = new ClampedFloatParameter();
        public ClampedFloatParameter saturation { get; } = new ClampedFloatParameter();
        public ColorParameter colorFilter { get; } = new ColorParameter();
    }

    public sealed class DepthOfField : VolumeComponent
    {
        public FloatParameter focusDistance { get; } = new FloatParameter();
        public FloatParameter aperture { get; } = new FloatParameter();
    }
}
