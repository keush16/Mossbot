using UnityEngine;
#if !MOSS_CHECK
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#endif

namespace MossBot
{
    /// <summary>URP-specific runtime bits (camera data + global post-processing volume).</summary>
    public static class UrpSetup
    {
#if !MOSS_CHECK
        static ColorAdjustments colorAdj;
        static Vignette vignette;
        static Bloom bloom;
#endif

        public static void SetupCamera(Camera cam)
        {
#if !MOSS_CHECK
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
                data.renderShadows = true;
            }
#endif
        }

        public static void CreateVolume(Transform parent)
        {
#if !MOSS_CHECK
            var go = new GameObject("PostVolume");
            go.transform.SetParent(parent, false);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();

            var tm = prof.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.Neutral);

            bloom = prof.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.22f);
            bloom.scatter.Override(0.55f);
            bloom.tint.Override(new Color(1f, 0.93f, 0.82f));

            colorAdj = prof.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(-0.12f);
            colorAdj.contrast.Override(16f);
            colorAdj.saturation.Override(-6f);
            colorAdj.colorFilter.Override(new Color(1f, 0.985f, 0.96f));

            var wb = prof.Add<WhiteBalance>(true);
            wb.temperature.Override(8f);

            vignette = prof.Add<Vignette>(true);
            vignette.intensity.Override(0.2f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(new Color(0.18f, 0.12f, 0.08f));

            var smh = prof.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.97f, 0.98f, 1.04f, 0f));
            smh.highlights.Override(new Vector4(1.03f, 1.0f, 0.95f, 0f));

            vol.sharedProfile = prof;
#endif
        }

        /// <summary>0 = dusty and desaturated, 1 = fully restored (warmer, more saturated).</summary>
        public static void SetRestoreGrade(float t)
        {
#if !MOSS_CHECK
            if (colorAdj != null)
            {
                colorAdj.saturation.Override(Mathf.Lerp(-6f, 16f, t));
                colorAdj.postExposure.Override(Mathf.Lerp(-0.12f, -0.04f, t));
            }
#endif
        }

        public static void SetVignetteBoost(float extra)
        {
#if !MOSS_CHECK
            if (vignette != null) vignette.intensity.Override(0.2f + extra);
#endif
        }
    }
}
