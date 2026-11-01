using UnityEditor;
using UnityEngine;

/// <summary>Menu: Tools > Runner > Apply Mobile Settings. Portrait lock, 60 fps-friendly defaults.</summary>
public static class RunnerProjectSettings
{
    [MenuItem("Tools/Runner/Apply Mobile Settings")]
    public static void Apply()
    {
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.allowedAutorotateToPortrait = true;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = false;
        PlayerSettings.allowedAutorotateToLandscapeRight = false;
        QualitySettings.vSyncCount = 0;   // Application.targetFrameRate (60) takes over
        Debug.Log("Runner: mobile settings applied (portrait, 60 fps target).");
    }
}
