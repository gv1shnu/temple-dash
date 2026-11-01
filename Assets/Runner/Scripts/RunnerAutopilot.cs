using UnityEngine;

/// <summary>
/// A simple bot for playtesting: steers away from walls, jumps hurdles and gaps, slides under
/// bars. Toggle it from Tools > Runner > Testing > Toggle Autopilot (Play mode).
/// It plays through PlayerRunner.Command, exactly like real input.
/// </summary>
public class RunnerAutopilot : MonoBehaviour
{
    public PlayerRunner runner;
    float laneCooldown;
    float logTimer;
    int jumps, slides, laneChanges;
    readonly Collider[] hits = new Collider[32];

    void Awake()
    {
        if (runner == null) runner = GetComponent<PlayerRunner>();
        runner.OnJump += CountJump;
        runner.OnSlide += CountSlide;
        runner.OnLaneChange += CountLane;
        runner.OnDied += LogDeath;
    }

    void OnDestroy()
    {
        if (runner == null) return;
        runner.OnJump -= CountJump;
        runner.OnSlide -= CountSlide;
        runner.OnLaneChange -= CountLane;
        runner.OnDied -= LogDeath;
    }

    void CountJump() => jumps++;
    void CountSlide() => slides++;
    void CountLane(int _) => laneChanges++;
    void LogDeath() => Debug.Log($"[Autopilot] died at {runner.Distance:0} m, y={runner.transform.position.y:0.0}, lane {runner.Lane}, speed {runner.Speed:0.0} | jumps {jumps}, slides {slides}, lane changes {laneChanges} | hit: {runner.LastHit}");

    void Update()
    {
        if (runner == null || !runner.IsRunning || runner.IsDead || Time.timeScale == 0f) return;
        laneCooldown -= Time.deltaTime;
        logTimer -= Time.unscaledDeltaTime;
        if (logTimer <= 0f)
        {
            logTimer = 3f;
            Debug.Log($"[Autopilot] {runner.Distance:0} m, speed {runner.Speed:0.0}, lane {runner.Lane}, shield {runner.HasShield}, jumps {jumps}, slides {slides}, lane changes {laneChanges}, fps {1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime):0}");
        }

        Vector3 p = runner.transform.position;
        float speed = runner.Speed;
        float look = speed * 0.9f + 6f;
        int lane = runner.Lane;

        // 1) Pick the lane whose nearest wall is furthest away.
        float currentWall = NearestDistance(lane, p.z, look, ObstacleKind.Wall);
        if (currentWall < look && laneCooldown <= 0f)
        {
            int best = lane;
            float bestScore = currentWall;
            for (int l = -1; l <= 1; l++)
            {
                if (l == lane) continue;
                // Must be able to pass through the lane in between
                int step = l > lane ? 1 : -1;
                bool blocked = false;
                for (int k = lane + step; k != l; k += step)
                    if (NearestDistance(k, p.z, 4f, ObstacleKind.Wall) < 4f) blocked = true;
                if (blocked) continue;
                float score = NearestDistance(l, p.z, look, ObstacleKind.Wall) - Mathf.Abs(l - lane) * 0.5f;
                if (score > bestScore + 0.5f) { best = l; bestScore = score; }
            }
            if (best != lane)
            {
                runner.Command(best < lane ? RunnerAction.Left : RunnerAction.Right);
                laneCooldown = 0.12f;
            }
        }

        if (!runner.IsGrounded) return;

        // 2) Hurdles: jump just before them.
        float hurdle = NearestDistance(lane, p.z, look, ObstacleKind.Hurdle);
        if (hurdle < speed * 0.22f + 0.6f) { runner.Command(RunnerAction.Jump); return; }

        // 3) Bars: slide just before them.
        float bar = NearestDistance(lane, p.z, look, ObstacleKind.Bar);
        if (bar < speed * 0.1f + 1.2f && !runner.IsSliding) { runner.Command(RunnerAction.Slide); return; }

        // 4) Gaps: jump at the edge.
        float edge = speed * 0.08f + 0.9f;
        if (!FloorAt(lane, p.z + edge)) runner.Command(RunnerAction.Jump);
    }

    float NearestDistance(int lane, float z, float look, ObstacleKind kind)
    {
        float laneX = lane * runner.laneWidth;
        var center = new Vector3(laneX, 1.5f, z + look * 0.5f);
        int n = Physics.OverlapBoxNonAlloc(center, new Vector3(runner.laneWidth * 0.3f, 2f, look * 0.5f), hits,
                                           Quaternion.identity, ~0, QueryTriggerInteraction.Collide);
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var o = hits[i].GetComponent<Obstacle>();
            if (o == null || o.kind != kind) continue;
            float d = hits[i].transform.position.z - z;
            if (d > -0.3f && d < best) best = d;
        }
        return best;
    }

    bool FloorAt(int lane, float z)
    {
        var origin = new Vector3(lane * runner.laneWidth, 0.5f, z);
        return Physics.Raycast(origin, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore);
    }
}
