using UnityEditor;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Play-mode testing commands under Tools > Runner > Testing: start/pause/kill, give power-ups,
/// skip ahead to harder patterns, invincibility, and an autopilot bot that plays the game.
/// </summary>
public static class RunnerTestTools
{
    const string Root = "Tools/Runner/Testing/";

    static RunnerGame Game
    {
        get
        {
            if (!EditorApplication.isPlaying) return null;
            Application.runInBackground = true;   // keep Play mode ticking while the Editor isn't focused
            PlayerSettings.runInBackground = true;
            return Object.FindAnyObjectByType<RunnerGame>();
        }
    }

    [MenuItem(Root + "Start Run")]           static void Start()  => Game?.TestStart();
    [MenuItem(Root + "Pause or Resume")]     static void Pause()  => Game?.TestTogglePause();
    [MenuItem(Root + "Back To Menu")]        static void Menu()   => Game?.TestMenu();
    [MenuItem(Root + "Kill Player")]         static void Kill()   => Game?.TestKill();
    [MenuItem(Root + "Give Shield")]         static void Shield() => Game?.PowerUps.Activate(PickupKind.Shield);
    [MenuItem(Root + "Give Magnet")]         static void Magnet() => Game?.PowerUps.Activate(PickupKind.Magnet);
    [MenuItem(Root + "Give x2 Coins")]       static void Multi()  => Game?.PowerUps.Activate(PickupKind.Multiplier);
    [MenuItem(Root + "Add 250 m")]           static void Skip()   { if (Game != null) Game.player.AddDistance(250f); }

    [MenuItem(Root + "Toggle Invincible")]
    static void Invincible()
    {
        if (Game == null) return;
        Game.player.invincible = !Game.player.invincible;
        Debug.Log($"Runner testing: invincible {(Game.player.invincible ? "ON" : "OFF")}");
    }

    [MenuItem(Root + "Toggle Autopilot")]
    static void Autopilot()
    {
        if (Game == null) return;
        var pilot = Game.player.GetComponent<RunnerAutopilot>();
        if (pilot != null) { Object.Destroy(pilot); Debug.Log("Runner testing: autopilot OFF"); }
        else { Game.player.gameObject.AddComponent<RunnerAutopilot>(); Debug.Log("Runner testing: autopilot ON"); }
    }

    [MenuItem(Root + "Run In Background ON")]
    static void BackgroundOn()
    {
        PlayerSettings.runInBackground = true;
        Debug.Log("Runner testing: Run In Background ON (Play mode keeps ticking when the Editor isn't focused).");
    }

    [MenuItem(Root + "Run In Background OFF (restore)")]
    static void BackgroundOff()
    {
        PlayerSettings.runInBackground = false;
        Debug.Log("Runner testing: Run In Background OFF.");
    }

#if ENABLE_INPUT_SYSTEM
    [MenuItem(Root + "Input Works In Background")]
    static void InputInBackground()
    {
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        Debug.Log("Runner testing: input now reaches Play mode even when the Editor is in the background.");
    }

    [MenuItem(Root + "Restore Input Focus Settings")]
    static void RestoreInput()
    {
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.ResetAndDisableNonBackgroundDevices;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.PointersAndKeyboardsRespectGameViewFocus;
        Debug.Log("Runner testing: input focus settings restored to Unity defaults.");
    }
#endif
}
