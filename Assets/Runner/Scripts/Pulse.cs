using UnityEngine;

/// <summary>Gently pulses a UI element's scale (used on "tap to run").</summary>
public class Pulse : MonoBehaviour
{
    void Update() => transform.localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(Time.unscaledTime * 4f));
}
