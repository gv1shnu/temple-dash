using System;
using UnityEngine;

/// <summary>
/// Auto-runs along +Z on 3 lanes. Jump (with buffer + coyote time), slide (shrinks the
/// controller to pass under bars), fast-fall when sliding mid-air, and a one-hit shield.
/// The game decides when the run starts (IsRunning).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerRunner : MonoBehaviour
{
    [Header("Forward speed")]
    public float startSpeed = 12f;
    public float maxSpeed = 28f;
    public float acceleration = 0.3f;      // m/s gained per second

    [Header("Lanes")]
    public float laneWidth = 3f;
    public float laneChangeSpeed = 20f;    // sideways m/s

    [Header("Jump")]
    public float jumpHeight = 2.2f;
    public float gravity = -30f;
    public float jumpBuffer = 0.15f;       // press slightly before landing still jumps
    public float coyoteTime = 0.1f;        // press slightly after leaving an edge still jumps

    [Header("Slide")]
    public float slideDuration = 0.75f;
    public float slideHeight = 0.8f;
    public float fastFallSpeed = -35f;     // slide pressed mid-air slams you down

    [Header("Death")]
    public float fallDeathY = -3f;
    public bool invincible;                // tuning menu: obstacles are smashed instead of killing you

    public event Action OnDied;
    public event Action OnReset;
    public event Action OnJump;
    public event Action<float> OnLand;          // impact speed (positive)
    public event Action<int> OnLaneChange;      // -1 left, +1 right
    public event Action OnSlide;
    public event Action OnShieldBroken;

    public float Speed { get; private set; }
    public bool IsDead { get; private set; }
    public bool IsRunning { get; set; }
    public bool IsSliding => slideTimer > 0f;
    public bool HasShield { get; set; }
    public string LastHit { get; private set; } = "";
    public bool IsGrounded => controller != null && controller.isGrounded;
    public int Lane => lane;
    public float VerticalVelocity => verticalVelocity;
    public float Distance => transform.position.z - startZ;

    CharacterController controller;
    int lane;               // -1 = left, 0 = middle, 1 = right
    float verticalVelocity;
    float jumpBufferTimer;
    float lastGroundedTime = -10f;
    bool jumpedSinceGrounded;
    bool wasGrounded = true;
    float slideTimer;
    bool slideQueued;
    float startZ;
    float baseHeight;
    Vector3 baseCenter;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        baseHeight = controller.height;
        baseCenter = controller.center;
        Speed = startSpeed;
        startZ = transform.position.z;
    }

    void Update()
    {
        if (IsDead || Time.timeScale == 0f) return;   // paused or counting down after a pause
        float dt = Time.deltaTime;

        if (IsRunning) Command(RunnerInput.Poll());

        bool grounded = controller.isGrounded;
        if (grounded)
        {
            if (!wasGrounded)
            {
                OnLand?.Invoke(-verticalVelocity);
                if (slideQueued) { slideQueued = false; StartSlide(); }
            }
            lastGroundedTime = Time.time;
            jumpedSinceGrounded = false;
            if (verticalVelocity < 0f) verticalVelocity = -2f;
        }
        wasGrounded = grounded;

        // Jump: buffered press + coyote window
        jumpBufferTimer -= dt;
        bool canJump = !jumpedSinceGrounded && (grounded || Time.time - lastGroundedTime <= coyoteTime);
        if (jumpBufferTimer > 0f && canJump)
        {
            if (IsSliding) EndSlide();
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            jumpBufferTimer = 0f;
            jumpedSinceGrounded = true;
            OnJump?.Invoke();
        }
        verticalVelocity += gravity * dt;

        // Slide timer
        if (slideTimer > 0f)
        {
            slideTimer -= dt;
            if (slideTimer <= 0f) EndSlide();
        }

        float dx = 0f, dz = 0f;
        if (IsRunning)
        {
            Speed = Mathf.Min(maxSpeed, Speed + acceleration * dt);
            float targetX = lane * laneWidth;
            float newX = Mathf.MoveTowards(transform.position.x, targetX, laneChangeSpeed * dt);
            dx = newX - transform.position.x;
            dz = Speed * dt;
        }

        controller.Move(new Vector3(dx, verticalVelocity * dt, dz));

        if (transform.position.y < fallDeathY) { LastHit = "fell into a gap"; Die(); }
    }

    /// <summary>Apply one action (from input, or from the autopilot used for testing).</summary>
    public void Command(RunnerAction action)
    {
        if (!IsRunning || IsDead) return;
        switch (action)
        {
            case RunnerAction.Left:
                if (lane > -1) { lane--; OnLaneChange?.Invoke(-1); }
                break;
            case RunnerAction.Right:
                if (lane < 1) { lane++; OnLaneChange?.Invoke(1); }
                break;
            case RunnerAction.Jump:
                jumpBufferTimer = jumpBuffer;
                break;
            case RunnerAction.Slide:
                if (controller.isGrounded) StartSlide();
                else { verticalVelocity = Mathf.Min(verticalVelocity, fastFallSpeed); slideQueued = true; }
                break;
        }
    }

    void StartSlide()
    {
        slideTimer = slideDuration;
        float bottom = baseCenter.y - baseHeight * 0.5f;
        controller.height = slideHeight;
        controller.center = new Vector3(baseCenter.x, bottom + slideHeight * 0.5f, baseCenter.z);
        OnSlide?.Invoke();
    }

    void EndSlide()
    {
        slideTimer = 0f;
        controller.height = baseHeight;
        controller.center = baseCenter;
    }

    /// <summary>Called by obstacles. The shield absorbs one hit.</summary>
    public void Hit(Obstacle obstacle)
    {
        if (IsDead || !IsRunning) return;
        LastHit = $"{obstacle.kind} at lane {Mathf.RoundToInt(obstacle.transform.position.x / laneWidth)}, z+{obstacle.transform.position.z - transform.position.z:0.0}, player x {transform.position.x:0.0} y {transform.position.y:0.0}, sliding {IsSliding}";
        if (invincible) { obstacle.Smash(); return; }
        if (HasShield)
        {
            HasShield = false;
            obstacle.Smash();
            OnShieldBroken?.Invoke();
            return;
        }
        Die();
    }

    public void Die()
    {
        if (IsDead) return;
        IsDead = true;
        IsRunning = false;
        EndSlide();
        OnDied?.Invoke();
    }

    /// <summary>Floating origin: move the player back by dz without changing Distance.</summary>
    public void ShiftZ(float dz)
    {
        controller.enabled = false;
        transform.position += new Vector3(0f, 0f, dz);
        controller.enabled = true;
        startZ += dz;
    }

    /// <summary>Tuning menu: pretend you've already run further (unlocks harder patterns).</summary>
    public void AddDistance(float metres) => startZ -= metres;

    public void ResetRun(Vector3 spawnPosition)
    {
        controller.enabled = false;            // CharacterController overrides teleports otherwise
        transform.position = spawnPosition;
        controller.enabled = true;

        EndSlide();
        lane = 0;
        verticalVelocity = 0f;
        jumpBufferTimer = 0f;
        slideQueued = false;
        jumpedSinceGrounded = false;
        wasGrounded = true;
        Speed = startSpeed;
        startZ = spawnPosition.z;
        HasShield = false;
        LastHit = "";
        IsDead = false;
        IsRunning = false;
        OnReset?.Invoke();
    }
}
