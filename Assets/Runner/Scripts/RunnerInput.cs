using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public enum RunnerAction { None, Left, Right, Jump, Slide }

/// <summary>
/// Keyboard (A/D or arrows, Space/W/Up to jump, S/Down to slide) + swipes (touch or mouse).
/// Poll() is cached per frame, so any number of scripts can call it safely.
/// </summary>
public static class RunnerInput
{
    const float MinSwipePixels = 50f;
    static Vector2 pressStart;
    static bool pressing;
    static int cachedFrame = -1;
    static RunnerAction cached;

    public static RunnerAction Poll()
    {
        if (cachedFrame == Time.frameCount) return cached;
        cachedFrame = Time.frameCount;
        cached = Read();
        return cached;
    }

    /// <summary>Escape / P toggles pause.</summary>
    public static bool PausePressed()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        return kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
#endif
    }

    /// <summary>F1 toggles the tuning menu.</summary>
    public static bool DebugPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        return kb != null && kb.f1Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F1);
#endif
    }

    /// <summary>Space / Enter, used to start a run from the menus.</summary>
    public static bool ConfirmPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        return kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
#endif
    }

    static RunnerAction Read()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) return RunnerAction.Left;
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) return RunnerAction.Right;
            if (kb.spaceKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) return RunnerAction.Jump;
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) return RunnerAction.Slide;
        }

        var pointer = Pointer.current;
        if (pointer != null)
        {
            if (pointer.press.wasPressedThisFrame)
            {
                pressStart = pointer.position.ReadValue();
                pressing = true;
            }
            else if (pressing && pointer.press.wasReleasedThisFrame)
            {
                pressing = false;
                return FromSwipe(pointer.position.ReadValue() - pressStart);
            }
        }
#else
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) return RunnerAction.Left;
        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) return RunnerAction.Right;
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) return RunnerAction.Jump;
        if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) return RunnerAction.Slide;

        if (Input.GetMouseButtonDown(0))
        {
            pressStart = Input.mousePosition;
            pressing = true;
        }
        else if (pressing && Input.GetMouseButtonUp(0))
        {
            pressing = false;
            return FromSwipe((Vector2)Input.mousePosition - pressStart);
        }
#endif
        return RunnerAction.None;
    }

    static RunnerAction FromSwipe(Vector2 delta)
    {
        if (delta.magnitude < MinSwipePixels) return RunnerAction.None;
        if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
            return delta.x < 0 ? RunnerAction.Left : RunnerAction.Right;
        return delta.y > 0 ? RunnerAction.Jump : RunnerAction.Slide;
    }
}
