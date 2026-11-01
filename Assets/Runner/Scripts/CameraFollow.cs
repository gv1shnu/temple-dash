using UnityEngine;

/// <summary>
/// Chase camera: locked to the runner on Z, smoothed on X/Y, looks ahead, widens its field of
/// view with speed, and shakes on impacts (trauma-based, so hits stack and fade smoothly).
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public PlayerRunner runner;

    [Header("Framing")]
    public Vector3 followOffset = new Vector3(0f, 5.4f, -8.5f);
    public float aimAhead = 9f;
    public float aimHeight = 0.5f;
    public float smoothing = 8f;

    [Header("Speed FOV")]
    public float baseFov = 58f;
    public float maxFov = 72f;

    [Header("Shake")]
    public float maxShakeOffset = 0.5f;
    public float maxShakeAngle = 3f;
    public float traumaDecay = 1.6f;
    public float shakeScale = 1f;          // tuning menu / settings can turn this down

    Camera cam;
    float trauma;
    Vector3 smoothPos;
    bool initialised;

    void Awake()
    {
        cam = GetComponent<Camera>();
        if (runner == null && target != null) runner = target.GetComponent<PlayerRunner>();
    }

    public void AddTrauma(float amount) => trauma = Mathf.Clamp01(trauma + amount);

    public void Snap()
    {
        if (target == null) return;
        smoothPos = target.position + followOffset;
        initialised = true;
    }

    public void ShiftZ(float dz) => smoothPos.z += dz;

    void LateUpdate()
    {
        if (target == null) return;
        if (!initialised) Snap();

        Vector3 desired = target.position + followOffset;
        float t = 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime);   // keeps easing during hit-stop
        smoothPos.x = Mathf.Lerp(smoothPos.x, desired.x, t);
        smoothPos.y = Mathf.Lerp(smoothPos.y, Mathf.Max(desired.y, followOffset.y - 4f), t);
        smoothPos.z = desired.z;                                        // no lag on the run axis

        Vector3 aim = new Vector3(target.position.x * 0.6f, Mathf.Max(target.position.y, 0f) + aimHeight,
                                  target.position.z + aimAhead);
        Quaternion look = Quaternion.LookRotation(aim - smoothPos, Vector3.up);

        // Shake: squared trauma feels better than linear
        trauma = Mathf.Max(0f, trauma - traumaDecay * Time.unscaledDeltaTime);
        float s = trauma * trauma * shakeScale;
        float time = Time.unscaledTime * 25f;
        Vector3 shakePos = new Vector3(Mathf.PerlinNoise(time, 0f) - 0.5f, Mathf.PerlinNoise(0f, time) - 0.5f, 0f) * 2f * maxShakeOffset * s;
        float roll = (Mathf.PerlinNoise(time, time) - 0.5f) * 2f * maxShakeAngle * s;

        transform.position = smoothPos + look * shakePos;
        transform.rotation = look * Quaternion.Euler(0f, 0f, roll);

        if (runner != null && cam != null)
        {
            float speed01 = Mathf.InverseLerp(runner.startSpeed, runner.maxSpeed, runner.Speed);
            float fov = runner.IsRunning ? Mathf.Lerp(baseFov, maxFov, speed01) : baseFov;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
        }
    }
}
