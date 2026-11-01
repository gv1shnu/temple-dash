using UnityEngine;

/// <summary>
/// A rolling temple boulder behind the runner. It starts close at the beginning of a run, drops
/// back out of view, lunges in again when your shield breaks, and catches up when you die.
/// </summary>
public class Chaser : MonoBehaviour
{
    public PlayerRunner runner;
    public float radius = 1.6f;
    public float closeGap = 5.5f;      // closest it gets while you're alive (stays below the camera's view line)
    public float farGap = 22f;         // comfortably off-screen

    float gap;
    float recoverRate;
    float spin;
    Transform ball;

    void Start()
    {
        ball = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
        Destroy(ball.GetComponent<Collider>());
        ball.SetParent(transform, false);
        ball.localScale = Vector3.one * radius * 2f;
        var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var mat = new Material(temp.GetComponent<Renderer>().sharedMaterial) { color = new Color(0.42f, 0.38f, 0.33f) };
        Destroy(temp);
        ball.GetComponent<Renderer>().sharedMaterial = mat;

        // A few chunky "carvings" so the roll is visible
        for (int i = 0; i < 6; i++)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            Destroy(c.GetComponent<Collider>());
            c.SetParent(ball, false);
            c.localRotation = Random.rotation;
            c.localPosition = c.localRotation * Vector3.forward * 0.42f;
            c.localScale = new Vector3(0.35f, 0.35f, 0.2f);
            c.GetComponent<Renderer>().sharedMaterial = mat;
        }

        runner.OnShieldBroken += () => Lunge(6f);
        runner.OnReset += () => { gap = closeGap; Lunge(3f); };
        gap = closeGap;
        recoverRate = (farGap - closeGap) / 3f;
    }

    public void Lunge(float recoverSeconds)
    {
        gap = closeGap;
        recoverRate = (farGap - closeGap) / Mathf.Max(0.1f, recoverSeconds);
    }

    public void ShiftZ(float dz) => transform.position += new Vector3(0f, 0f, dz);

    void Update()
    {
        if (runner == null || ball == null) return;
        float dt = Time.deltaTime;

        if (runner.IsDead)
            gap = Mathf.MoveTowards(gap, closeGap, 12f * dt);      // it catches up, but stays out of the camera's view of you
        else if (runner.IsRunning)
            gap = Mathf.MoveTowards(gap, farGap, recoverRate * dt);

        Vector3 p = runner.transform.position;
        float x = Mathf.Lerp(transform.position.x, p.x * 0.7f, 1f - Mathf.Exp(-3f * dt));
        Vector3 target = new Vector3(x, radius, p.z - gap);
        float moved = target.z - transform.position.z;
        transform.position = target;

        spin += moved / radius * Mathf.Rad2Deg;
        ball.localRotation = Quaternion.Euler(spin, 0f, 0f);
    }
}
