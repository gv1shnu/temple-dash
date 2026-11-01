using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Warm jungle-temple mood: haze fog that hides where the track pops in, a matching sky colour,
/// a low golden sun with soft shadows, and URP post-processing (bloom, vignette, grading).
/// </summary>
public class RunnerAtmosphere : MonoBehaviour
{
    public Color hazeColor = new Color(0.93f, 0.78f, 0.58f);
    public float fogStart = 30f;
    public float fogEnd = 105f;

    void Awake()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = hazeColor;
        RenderSettings.fogStartDistance = fogStart;
        RenderSettings.fogEndDistance = fogEnd;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.78f, 0.74f, 0.70f);
        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.52f, 0.42f);
        RenderSettings.ambientGroundColor = new Color(0.25f, 0.28f, 0.20f);

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = hazeColor;
            cam.farClipPlane = fogEnd + 20f;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;
        }

        foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
        {
            if (light.type != LightType.Directional) continue;
            light.color = new Color(1f, 0.89f, 0.72f);
            light.intensity = 1.6f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.75f;
            light.transform.rotation = Quaternion.Euler(42f, -38f, 0f);
        }

        SetUpPostProcessing();
    }

    void SetUpPostProcessing()
    {
        var volume = FindAnyObjectByType<Volume>();
        if (volume == null)
        {
            volume = new GameObject("Runner Volume").AddComponent<Volume>();
            volume.isGlobal = true;
        }
        // .profile makes a runtime copy, so the project's asset isn't modified.
        VolumeProfile profile = volume.profile != null ? volume.profile : (volume.profile = ScriptableObject.CreateInstance<VolumeProfile>());

        var bloom = Get<Bloom>(profile);
        bloom.intensity.Override(0.7f);
        bloom.threshold.Override(0.95f);
        bloom.scatter.Override(0.6f);

        var vignette = Get<Vignette>(profile);
        vignette.intensity.Override(0.28f);
        vignette.smoothness.Override(0.45f);

        var grading = Get<ColorAdjustments>(profile);
        grading.saturation.Override(12f);
        grading.contrast.Override(8f);
        grading.postExposure.Override(0.1f);

        var tonemap = Get<Tonemapping>(profile);
        tonemap.mode.Override(TonemappingMode.Neutral);
    }

    static T Get<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (!profile.TryGet(out T component)) component = profile.Add<T>(true);
        component.active = true;
        return component;
    }
}
