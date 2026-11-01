using UnityEngine;

/// <summary>
/// Visual effects, all generated in code: running dust, landing puffs, coin sparkles, obstacle
/// debris when the shield smashes something, and orbiting cubes that show active power-ups.
/// Particles are drawn as tiny lit cubes, which suits the low-poly look and needs no extra shaders.
/// </summary>
public class RunnerFX : MonoBehaviour
{
    public PlayerRunner runner;
    public RunnerPowerUps powerUps;

    ParticleSystem dust, puff, sparkle, debris, shieldBreak;
    Transform shieldRing, magnetRing, multiRing;
    Material baseMat;
    Mesh cube;

    void Start()
    {
        var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseMat = temp.GetComponent<Renderer>().sharedMaterial;
        cube = temp.GetComponent<MeshFilter>().sharedMesh;
        Destroy(temp);

        var sand = new Color(0.78f, 0.66f, 0.50f);
        dust        = MakeSystem("Dust", sand, new Vector2(0.25f, 0.55f), new Vector2(0.5f, 2f), new Vector2(0.06f, 0.16f), 0.3f);
        puff        = MakeSystem("LandPuff", sand, new Vector2(0.3f, 0.6f), new Vector2(2f, 5f), new Vector2(0.1f, 0.22f), 0.6f);
        sparkle     = MakeSystem("CoinSparkle", new Color(1f, 0.85f, 0.25f), new Vector2(0.25f, 0.45f), new Vector2(2f, 5f), new Vector2(0.06f, 0.14f), 0f, 1.2f);
        debris      = MakeSystem("Debris", new Color(0.55f, 0.48f, 0.40f), new Vector2(0.6f, 1.1f), new Vector2(4f, 10f), new Vector2(0.15f, 0.45f), 2.5f);
        shieldBreak = MakeSystem("ShieldBreak", new Color(0.35f, 0.9f, 1f), new Vector2(0.4f, 0.8f), new Vector2(5f, 10f), new Vector2(0.08f, 0.2f), 0.5f, 1.2f);

        var dustShape = dust.shape;
        dustShape.shapeType = ParticleSystemShapeType.Box;
        dustShape.scale = new Vector3(0.6f, 0.05f, 0.2f);
        dust.transform.SetParent(runner.transform, false);
        dust.transform.localPosition = new Vector3(0f, -0.95f, -0.3f);
        dust.transform.localRotation = Quaternion.Euler(-160f, 0f, 0f);   // kick back and up
        dust.Play();

        shieldRing = MakeRing("ShieldRing", new Color(0.35f, 0.9f, 1f), 8, 1.1f, 0.18f);
        magnetRing = MakeRing("MagnetRing", new Color(0.9f, 0.25f, 0.8f), 4, 0.8f, 0.14f);
        multiRing  = MakeRing("MultiRing", new Color(0.35f, 0.95f, 0.4f), 3, 0.6f, 0.16f);

        runner.OnLand += HandleLand;
        runner.OnSlide += HandleSlide;
        runner.OnShieldBroken += HandleShieldBroken;
        Pickup.Collected += HandlePickup;
        Obstacle.Smashed += HandleSmashed;
    }

    void OnDestroy()
    {
        if (runner != null)
        {
            runner.OnLand -= HandleLand;
            runner.OnSlide -= HandleSlide;
            runner.OnShieldBroken -= HandleShieldBroken;
        }
        Pickup.Collected -= HandlePickup;
        Obstacle.Smashed -= HandleSmashed;
    }

    void Update()
    {
        if (runner == null || dust == null) return;
        var em = dust.emission;
        bool running = runner.IsRunning && runner.IsGrounded;
        em.rateOverTime = running ? (runner.IsSliding ? 70f : 22f) : 0f;

        UpdateRing(shieldRing, powerUps != null && runner.HasShield, 2.2f, 0f);
        UpdateRing(magnetRing, powerUps != null && powerUps.MagnetTime > 0f, -4f, 0.6f);
        UpdateRing(multiRing, powerUps != null && powerUps.MultiplierTime > 0f, 3f, 1.3f);
    }

    void UpdateRing(Transform ring, bool on, float spin, float height)
    {
        if (ring.gameObject.activeSelf != on) ring.gameObject.SetActive(on);
        if (!on) return;
        ring.position = runner.transform.position + Vector3.up * (height - 0.2f);
        ring.Rotate(0f, spin * 60f * Time.deltaTime, 0f, Space.World);
    }

    void HandleLand(float impact)
    {
        if (impact < 6f) return;
        puff.transform.position = runner.transform.position + Vector3.down * 0.95f;
        puff.Emit(Mathf.RoundToInt(Mathf.Lerp(8, 22, Mathf.InverseLerp(6f, 25f, impact))));
    }

    void HandleSlide()
    {
        puff.transform.position = runner.transform.position + Vector3.down * 0.95f;
        puff.Emit(10);
    }

    void HandleShieldBroken()
    {
        shieldBreak.transform.position = runner.transform.position + Vector3.up * 0.3f;
        shieldBreak.Emit(40);
    }

    void HandlePickup(PickupKind kind, Vector3 pos)
    {
        sparkle.transform.position = pos;
        sparkle.Emit(kind == PickupKind.Coin ? 6 : 30);
    }

    void HandleSmashed(Vector3 pos, ObstacleKind kind)
    {
        debris.transform.position = pos + Vector3.up * (kind == ObstacleKind.Hurdle ? 0.4f : 1.5f);
        debris.Emit(30);
    }

    ParticleSystem MakeSystem(string name, Color color, Vector2 life, Vector2 speed, Vector2 size, float gravity, float spread = 0.6f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;
        main.scalingMode = ParticleSystemScalingMode.Shape;

        var emission = ps.emission;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = spread * 0.3f;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        var rol = ps.rotationOverLifetime;
        rol.enabled = true;
        rol.z = new ParticleSystem.MinMaxCurve(-4f, 4f);

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = cube;
        r.material = Tinted(color, color == new Color(1f, 0.85f, 0.25f) || name == "ShieldBreak" ? 0.8f : 0f);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    Transform MakeRing(string name, Color color, int count, float radius, float size)
    {
        var ring = new GameObject(name).transform;
        ring.SetParent(transform, false);
        var mat = Tinted(color, 0.6f);
        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2f / count;
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(ring, false);
            c.transform.localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            c.transform.localScale = Vector3.one * size;
            c.transform.localRotation = Quaternion.Euler(45f, a * Mathf.Rad2Deg, 45f);
            var rend = c.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        ring.gameObject.SetActive(false);
        return ring;
    }

    Material Tinted(Color c, float emission)
    {
        var m = new Material(baseMat) { color = c };
        if (emission > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
        }
        return m;
    }
}
