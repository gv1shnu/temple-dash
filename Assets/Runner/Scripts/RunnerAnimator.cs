using UnityEngine;

/// <summary>
/// Drives the character model from PlayerRunner: idle/run, jump/fall, death, plus procedural
/// squash-and-stretch, a lean into lane changes, and a lean-back pose for slides (the robot has
/// no slide clip). Sits on the model, a child of the Player. Root motion is off.
/// </summary>
[RequireComponent(typeof(Animator))]
public class RunnerAnimator : MonoBehaviour
{
    public PlayerRunner runner;
    public float groundedGrace = 0.1f;   // ignores CharacterController's one-frame grounded flicker
    public float lean = 10f;             // degrees of roll into lane changes
    public float slidePitch = -65f;      // degrees of lean-back while sliding

    static readonly int GroundedId = Animator.StringToHash("Grounded");
    static readonly int DeadId     = Animator.StringToHash("Dead");
    static readonly int SpeedId    = Animator.StringToHash("RunSpeed");
    static readonly int RunningId  = Animator.StringToHash("Running");

    Animator animator;
    bool hasRunningParam;
    float lastGroundedTime;
    float lastX;
    float pitch;
    Quaternion baseRotation;
    Vector3 baseScale;
    Vector3 squash = Vector3.one;      // current squash/stretch multiplier
    Vector3 squashVel;

    void Awake()
    {
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        if (runner == null) runner = GetComponentInParent<PlayerRunner>();
        baseRotation = transform.localRotation;
        baseScale = transform.localScale;
        foreach (var p in animator.parameters) if (p.nameHash == RunningId) hasRunningParam = true;
    }

    void OnEnable()
    {
        if (runner == null) return;
        runner.OnDied  += HandleDied;
        runner.OnReset += HandleReset;
        runner.OnJump  += HandleJump;
        runner.OnLand  += HandleLand;
    }

    void OnDisable()
    {
        if (runner == null) return;
        runner.OnDied  -= HandleDied;
        runner.OnReset -= HandleReset;
        runner.OnJump  -= HandleJump;
        runner.OnLand  -= HandleLand;
    }

    void Update()
    {
        if (runner == null) return;
        float dt = Time.deltaTime;

        if (!runner.IsDead)
        {
            if (runner.IsGrounded) lastGroundedTime = Time.time;
            animator.SetBool(GroundedId, Time.time - lastGroundedTime <= groundedGrace || !runner.IsRunning);
            animator.SetFloat(SpeedId, runner.IsRunning ? runner.Speed / Mathf.Max(0.01f, runner.startSpeed) : 1f);
            if (hasRunningParam) animator.SetBool(RunningId, runner.IsRunning);
        }

        // Lean into lane changes
        float x = runner.transform.position.x;
        float vx = (x - lastX) / Mathf.Max(dt, 0.0001f);
        lastX = x;
        float roll = runner.IsDead ? 0f : Mathf.Clamp(-vx / Mathf.Max(0.01f, runner.laneChangeSpeed), -1f, 1f) * lean;

        // Slide pose
        float targetPitch = runner.IsSliding ? slidePitch : 0f;
        pitch = Mathf.Lerp(pitch, targetPitch, 1f - Mathf.Exp(-18f * dt));

        transform.localRotation = Quaternion.Slerp(transform.localRotation,
            baseRotation * Quaternion.Euler(pitch, 0f, roll), 1f - Mathf.Exp(-14f * dt));

        // Squash and stretch: springs back to 1
        squash = Vector3.SmoothDamp(squash, Vector3.one, ref squashVel, 0.09f, Mathf.Infinity, dt);
        transform.localScale = Vector3.Scale(baseScale, squash);
    }

    void HandleJump()  => squash = new Vector3(0.82f, 1.25f, 0.82f);

    void HandleLand(float impact)
    {
        float k = Mathf.Clamp01(impact / 20f);
        squash = new Vector3(1f + 0.3f * k, 1f - 0.35f * k, 1f + 0.3f * k);
    }

    void HandleDied() => animator.SetTrigger(DeadId);

    void HandleReset()
    {
        animator.Rebind();
        animator.Update(0f);
        transform.localRotation = baseRotation;
        transform.localScale = baseScale;
        squash = Vector3.one;
        squashVel = Vector3.zero;
        pitch = 0f;
        lastX = runner.transform.position.x;
        lastGroundedTime = Time.time;
    }
}
