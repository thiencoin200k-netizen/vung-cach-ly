using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VungCachLy
{
    /// <summary>
    /// Dynamic URP post-processing director modulating vignette, chromatic aberration, saturation,
    /// and fog height according to player HP, zombie danger, peephole view, and menu blur.
    /// Automatically disables itself during --verify-* automated test runs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VCLPostFXDirector : MonoBehaviour
    {
        public static VCLPostFXDirector Instance { get; private set; }
        bool verificationMode;
        Volume volume;
        Vignette vignette;
        ChromaticAberration chromatic;
        ColorAdjustments colorAdj;

        float danger01;
        float hp01 = 1f;
        float horrorIntensity = 1f;
        bool peepholeActive;
        bool menuBlurActive;

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            verificationMode = args.Any(a => a.StartsWith("--verify-"));
            Instance = this;
        }

        void Start()
        {
            if (verificationMode) return;
            EnsureVolume();
        }

        void EnsureVolume()
        {
            if (volume) return;
            volume = gameObject.GetComponent<Volume>();
            if (!volume) volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            vignette = profile.Add<Vignette>(true);
            chromatic = profile.Add<ChromaticAberration>(true);
            colorAdj = profile.Add<ColorAdjustments>(true);
            volume.sharedProfile = profile;
        }

        public void SetDangerLevel(float value) => danger01 = Mathf.Clamp01(value);
        public void SetHealthRatio(float value) => hp01 = Mathf.Clamp01(value);
        public void SetPeepholeMode(bool active) => peepholeActive = active;
        public void SetMenuBlur(bool active) => menuBlurActive = active;
        public void SetHorrorIntensity(float value) => horrorIntensity = Mathf.Clamp01(value);

        void Update()
        {
            if (verificationMode || !volume) return;
            float lowHp = Mathf.Clamp01(1f - hp01);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (3.5f + lowHp * 6f));
            if (vignette != null)
            {
                float targetV = peepholeActive ? 0.62f : (0.16f + (danger01 * 0.16f + lowHp * 0.24f * (0.7f + 0.3f * pulse)) * horrorIntensity);
                vignette.intensity.Override(Mathf.Clamp(targetV, 0.12f, 0.72f));
                vignette.color.Override(lowHp > 0.35f ? new Color(0.28f, 0.02f, 0.02f, 1f) : Color.black);
            }
            if (chromatic != null)
            {
                chromatic.intensity.Override((danger01 * 0.22f + lowHp * 0.25f) * horrorIntensity);
            }
            if (colorAdj != null)
            {
                float sat = menuBlurActive ? -18f : (6f - lowHp * 34f * horrorIntensity - danger01 * 12f * horrorIntensity);
                colorAdj.saturation.Override(sat);
            }
        }
    }
}
