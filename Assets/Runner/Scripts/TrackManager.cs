using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Endless track made of recycled segments. Each segment is a strip of floor tiles (tiles are
/// switched off to make gaps), side pillars and trees. Obstacles, coins and power-ups come from
/// hand-authored "chunks", chosen by a difficulty curve, and are pooled rather than destroyed.
/// Everything is built from primitives, so no prefabs are needed.
/// </summary>
public class TrackManager : MonoBehaviour
{
    [Header("References")]
    public PlayerRunner player;

    [Header("Track")]
    public float segmentLength = 24f;
    public int segmentPool = 8;           // segments alive at once
    public int safeSegments = 3;          // obstacle-free segments at the start of a run
    public float tileLength = 1.5f;
    public float gapLength = 4.5f;

    [Header("Difficulty")]
    public float maxDifficultyDistance = 2000f;   // metres until difficulty reaches 1
    [Tooltip("Seconds between obstacle rows at difficulty 0 and 1 (converted to metres using speed).")]
    public Vector2 rowSecondsRange = new Vector2(1.1f, 0.62f);
    public float minRowSpacing = 11f;
    [Range(0f, 1f)] public float breatherChance = 0.25f;
    [Range(0f, 1f)] public float powerUpChance = 0.08f;

    public float Difficulty => player == null ? 0f : Mathf.Clamp01(player.Distance / maxDifficultyDistance);

    // ---------- chunk library ----------
    // One string per row, 3 chars = left/centre/right lane.
    // .  empty   o  coin trail   H  hurdle (jump)   h  hurdle with a coin arc
    // W  wall (change lane)      B  bar (slide)     G  gap across all lanes (jump)
    struct Chunk { public int tier; public string[] rows; public Chunk(int t, params string[] r) { tier = t; rows = r; } }

    static readonly Chunk[] Chunks =
    {
        // tier 0 — single rows
        new Chunk(0, "WoW"), new Chunk(0, "oWW"), new Chunk(0, "HHH"), new Chunk(0, "hoH"),
        new Chunk(0, "WWo"), new Chunk(0, "Ho."), new Chunk(0, "WhW"),
        // tier 1 — slides and two-row combos
        new Chunk(1, "BBB"), new Chunk(1, "WBW"), new Chunk(1, "WoW", "HHH"), new Chunk(1, "oWW", "WWo"),
        new Chunk(1, "hWW"), new Chunk(1, "HWo", "oWH"), new Chunk(1, "BoB"),
        // tier 2 — gaps and mixes
        new Chunk(2, "GGG"), new Chunk(2, "WoW", "GGG"), new Chunk(2, "HBH"), new Chunk(2, "BWo", "oWB"),
        new Chunk(2, "WWo", "BBB", "oWW"), new Chunk(2, "hhh", "WoW"),
        // tier 3 — long sequences
        new Chunk(3, "WHW", "BoB", "WWo"), new Chunk(3, "GGG", "WoW", "HHH"), new Chunk(3, "BWB", "WoW", "GGG"),
        new Chunk(3, "oWW", "WoW", "WWo"), new Chunk(3, "HBW", "GGG"), new Chunk(3, "WBW", "HWH", "BBB"),
    };

    static readonly float[] TierUnlockDistance = { 0f, 150f, 400f, 800f };

    // ---------- runtime state ----------
    class Segment
    {
        public Transform root;
        public float startZ;
        public GameObject[] tiles;
        public Transform[] pillars;
        public Transform[] trees;
        public readonly List<GameObject> spawned = new List<GameObject>();
    }

    struct Row { public float z; public string lanes; }

    readonly List<Segment> segments = new List<Segment>();   // ordered oldest -> newest
    readonly Queue<Row> pendingRows = new Queue<Row>();
    readonly List<Vector2> gaps = new List<Vector2>();       // (minZ, maxZ) in world space
    readonly Dictionary<string, Stack<GameObject>> pool = new Dictionary<string, Stack<GameObject>>();
    Transform poolRoot;

    float nextSegmentZ;
    float nextRowZ;
    int placedCount;

    Material floorMat, stoneMat, darkStoneMat, logMat, wallMat, barMat, coinMat,
             trunkMat, leafMat, groundMat, shieldMat, magnetMat, multiMat, voidMat;

    float LaneWidth => player != null ? player.laneWidth : 3f;
    float TrackWidth => LaneWidth * 3f;

    bool initialised;

    void Start()
    {
        if (!initialised) ResetTrack();
    }

    void Init()
    {
        initialised = true;
        CreateMaterials();
        poolRoot = new GameObject("Pool").transform;
        poolRoot.SetParent(transform, false);
        poolRoot.gameObject.SetActive(false);
        BuildGround();
    }

    void Update()
    {
        if (player == null || segments.Count == 0) return;

        Segment oldest = segments[0];
        if (player.transform.position.z > oldest.startZ + segmentLength * 2f)
        {
            segments.RemoveAt(0);
            segments.Add(oldest);
            PlaceSegment(oldest);
        }
    }

    public void ResetTrack()
    {
        if (!initialised) Init();
        if (segments.Count == 0)
            for (int i = 0; i < segmentPool; i++) segments.Add(BuildSegment());

        pendingRows.Clear();
        gaps.Clear();
        nextSegmentZ = -segmentLength;   // one segment behind spawn so the camera sees floor
        nextRowZ = 0f;
        placedCount = 0;
        foreach (var s in segments) PlaceSegment(s);
    }

    /// <summary>Floating origin: move the whole track back by dz.</summary>
    public void ShiftZ(float dz)
    {
        foreach (var s in segments) { s.startZ += dz; s.root.position += new Vector3(0f, 0f, dz); }
        nextSegmentZ += dz;
        nextRowZ += dz;
        for (int i = 0; i < gaps.Count; i++) gaps[i] += new Vector2(dz, dz);
        int n = pendingRows.Count;
        for (int i = 0; i < n; i++) { var r = pendingRows.Dequeue(); r.z += dz; pendingRows.Enqueue(r); }
    }

    // ---------- segment construction ----------

    Segment BuildSegment()
    {
        var seg = new Segment { root = new GameObject("Segment").transform };
        seg.root.SetParent(transform, false);

        int tileCount = Mathf.RoundToInt(segmentLength / tileLength);
        seg.tiles = new GameObject[tileCount];
        for (int i = 0; i < tileCount; i++)
        {
            seg.tiles[i] = Make("Tile", seg.root, new Vector3(0f, -0.5f, (i + 0.5f) * tileLength),
                                new Vector3(TrackWidth, 1f, tileLength), floorMat, true);
        }

        // Pillars along both edges, rising out of the chasm
        seg.pillars = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            float z = (i < 2 ? 0.25f : 0.75f) * segmentLength;
            var p = new GameObject("Pillar").transform;
            p.SetParent(seg.root, false);
            p.localPosition = new Vector3(side * (TrackWidth * 0.5f + 1.6f), 0f, z);
            Make("Shaft", p, new Vector3(0f, -4.5f, 0f), new Vector3(1.6f, 17f, 1.6f), stoneMat, false);
            Make("Cap", p, new Vector3(0f, 4.2f, 0f), new Vector3(2.1f, 0.5f, 2.1f), darkStoneMat, false);
            seg.pillars[i] = p;
        }

        // Jungle trees down in the chasm
        seg.trees = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            var t = new GameObject("Tree").transform;
            t.SetParent(seg.root, false);
            Make("Trunk", t, new Vector3(0f, -4f, 0f), new Vector3(1.2f, 8f, 1.2f), trunkMat, false, PrimitiveType.Cylinder);
            Make("Leaves", t, new Vector3(0f, 4.5f, 0f), new Vector3(7f, 5f, 7f), leafMat, false, PrimitiveType.Sphere);
            Make("Leaves", t, new Vector3(1.5f, 7f, 0.5f), new Vector3(4.5f, 3.5f, 4.5f), leafMat, false, PrimitiveType.Sphere);
            seg.trees[i] = t;
        }
        return seg;
    }

    void PlaceSegment(Segment seg)
    {
        foreach (var go in seg.spawned) Release(go);
        seg.spawned.Clear();

        seg.startZ = nextSegmentZ;
        seg.root.position = new Vector3(0f, 0f, nextSegmentZ);
        nextSegmentZ += segmentLength;
        float segEnd = seg.startZ + segmentLength;

        // Scenery variation
        for (int i = 0; i < seg.pillars.Length; i++)
        {
            bool broken = Random.value < 0.35f;
            seg.pillars[i].localScale = new Vector3(1f, broken ? 0.75f : 1f + Random.value * 0.25f, 1f);
        }
        for (int i = 0; i < seg.trees.Length; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            seg.trees[i].localPosition = new Vector3(side * Random.Range(12f, 26f), -7f + Random.Range(-2f, 1f),
                                                     Random.Range(0f, segmentLength));
            seg.trees[i].localScale = Vector3.one * Random.Range(0.8f, 1.3f);
        }

        foreach (var t in seg.tiles) t.SetActive(true);

        bool safe = placedCount < safeSegments;
        placedCount++;
        if (safe)
        {
            nextRowZ = Mathf.Max(nextRowZ, segEnd);
        }
        else
        {
            while (true)
            {
                if (pendingRows.Count == 0) QueueChunk();
                if (pendingRows.Peek().z >= segEnd) break;
                SpawnRow(seg, pendingRows.Dequeue());
            }
        }

        ApplyGaps();
    }

    // ---------- chunk / row generation ----------

    float RowSpacing()
    {
        float d = Difficulty;
        float speed = player != null ? player.Speed : 12f;
        return Mathf.Max(minRowSpacing, speed * Mathf.Lerp(rowSecondsRange.x, rowSecondsRange.y, d));
    }

    void QueueChunk()
    {
        float distance = player != null ? Mathf.Max(0f, player.Distance) : 0f;
        int maxTier = 0;
        for (int t = 0; t < TierUnlockDistance.Length; t++)
            if (distance >= TierUnlockDistance[t]) maxTier = t;

        // Bias toward the newest unlocked tier, but keep older patterns in the mix.
        int tier = Random.value < 0.55f ? maxTier : Random.Range(0, maxTier + 1);
        var options = new List<Chunk>();
        foreach (var c in Chunks) if (c.tier == tier) options.Add(c);
        Chunk chunk = options[Random.Range(0, options.Count)];
        bool mirror = Random.value < 0.5f;

        float spacing = RowSpacing();
        float speed = player != null ? player.Speed : 12f;
        foreach (string r in chunk.rows)
        {
            string lanes = mirror ? new string(new[] { r[2], r[1], r[0] }) : r;
            nextRowZ += spacing;
            pendingRows.Enqueue(new Row { z = nextRowZ, lanes = lanes });
            if (lanes[0] == 'G') nextRowZ += speed * 0.35f;   // landing room after a gap
        }
        if (Random.value < breatherChance) nextRowZ += spacing;
    }

    void SpawnRow(Segment seg, Row row)
    {
        if (row.lanes[0] == 'G')
        {
            gaps.Add(new Vector2(row.z - gapLength * 0.5f, row.z + gapLength * 0.5f));
            var marker = Get("GapMarker", BuildGapMarker, seg, new Vector3(0f, 0f, row.z - seg.startZ));
            seg.spawned.Add(marker);
            SpawnCoinArc(seg, Random.Range(-1, 2), row.z, 3.2f);
            return;
        }

        bool powerUpPlaced = false;
        for (int i = 0; i < 3; i++)
        {
            int lane = i - 1;
            char c = row.lanes[i];
            switch (c)
            {
                case 'H': SpawnObstacle(seg, ObstacleKind.Hurdle, lane, row.z); break;
                case 'h': SpawnObstacle(seg, ObstacleKind.Hurdle, lane, row.z); SpawnCoinArc(seg, lane, row.z, 2.2f); break;
                case 'W': SpawnObstacle(seg, ObstacleKind.Wall, lane, row.z); break;
                case 'B': SpawnObstacle(seg, ObstacleKind.Bar, lane, row.z); break;
                case 'o':
                    if (!powerUpPlaced && player != null && player.Distance > 120f && Random.value < powerUpChance)
                    {
                        powerUpPlaced = true;
                        var kind = (PickupKind)Random.Range(1, 4);
                        SpawnPickup(seg, kind, new Vector3(lane * LaneWidth, 1.1f, row.z));
                    }
                    else
                    {
                        for (int k = 0; k < 5; k++)
                            SpawnPickup(seg, PickupKind.Coin, new Vector3(lane * LaneWidth, 0.8f, row.z - k * 2f));
                    }
                    break;
            }
        }
    }

    void SpawnCoinArc(Segment seg, int lane, float z, float height)
    {
        const int count = 7;
        for (int k = 0; k < count; k++)
        {
            float t = k / (count - 1f);
            float y = 0.8f + Mathf.Sin(t * Mathf.PI) * height;
            SpawnPickup(seg, PickupKind.Coin, new Vector3(lane * LaneWidth, y, z + (t - 0.5f) * 9f));
        }
    }

    void ApplyGaps()
    {
        // Purge gaps well behind the player
        float behind = player != null ? player.transform.position.z - segmentLength * 3f : float.MinValue;
        gaps.RemoveAll(g => g.y < behind);

        foreach (var seg in segments)
        {
            for (int i = 0; i < seg.tiles.Length; i++)
            {
                float zc = seg.startZ + (i + 0.5f) * tileLength;
                foreach (var g in gaps)
                    if (zc > g.x && zc < g.y) { seg.tiles[i].SetActive(false); break; }
            }
        }
    }

    // ---------- pooled objects ----------

    void SpawnObstacle(Segment seg, ObstacleKind kind, int lane, float worldZ)
    {
        GameObject go = Get(kind.ToString(), () => BuildObstacle(kind), seg,
                            new Vector3(lane * LaneWidth, 0f, worldZ - seg.startZ));
        seg.spawned.Add(go);
    }

    void SpawnPickup(Segment seg, PickupKind kind, Vector3 worldPosXZ)
    {
        GameObject go = Get(kind.ToString(), () => BuildPickup(kind), seg,
                            new Vector3(worldPosXZ.x, worldPosXZ.y, worldPosXZ.z - seg.startZ));
        seg.spawned.Add(go);
    }

    GameObject Get(string key, System.Func<GameObject> build, Segment seg, Vector3 localPos)
    {
        if (!pool.TryGetValue(key, out var stack)) pool[key] = stack = new Stack<GameObject>();
        GameObject go = stack.Count > 0 ? stack.Pop() : build();
        go.SetActive(false);
        go.transform.SetParent(seg.root, false);
        go.transform.localPosition = localPos;
        go.SetActive(true);      // OnEnable sees the final position
        return go;
    }

    void Release(GameObject go)
    {
        if (go == null) return;
        go.SetActive(false);
        go.transform.SetParent(poolRoot, false);
        pool[go.name].Push(go);
    }

    GameObject BuildObstacle(ObstacleKind kind)
    {
        var root = new GameObject(kind.ToString());
        float w = LaneWidth;
        var box = root.AddComponent<BoxCollider>();
        box.isTrigger = true;
        switch (kind)
        {
            case ObstacleKind.Hurdle:      // fallen log: jump it
                box.center = new Vector3(0f, 0.35f, 0f);
                box.size = new Vector3(w * 0.8f, 0.6f, 0.4f);
                var log = Make("Log", root.transform, new Vector3(0f, 0.4f, 0f), new Vector3(0.8f, w * 0.45f, 0.8f), logMat, false, PrimitiveType.Cylinder);
                log.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                Make("Stone", root.transform, new Vector3(-w * 0.45f, 0.25f, 0f), new Vector3(0.5f, 0.5f, 0.9f), darkStoneMat, false);
                Make("Stone", root.transform, new Vector3(w * 0.45f, 0.25f, 0f), new Vector3(0.5f, 0.5f, 0.9f), darkStoneMat, false);
                break;
            case ObstacleKind.Wall:        // stone block: change lane
                box.center = new Vector3(0f, 1.5f, 0f);
                box.size = new Vector3(w * 0.8f, 3f, 0.8f);
                Make("Block", root.transform, new Vector3(0f, 1.5f, 0f), new Vector3(w * 0.92f, 3f, 1.1f), wallMat, false);
                Make("Cap", root.transform, new Vector3(0f, 3.15f, 0f), new Vector3(w * 0.98f, 0.3f, 1.3f), darkStoneMat, false);
                break;
            case ObstacleKind.Bar:         // low lintel: slide under
                box.center = new Vector3(0f, 2.9f, 0f);
                box.size = new Vector3(w * 0.85f, 3.4f, 0.6f);
                Make("Lintel", root.transform, new Vector3(0f, 2.95f, 0f), new Vector3(w * 0.96f, 3.3f, 0.8f), barMat, false);
                Make("Edge", root.transform, new Vector3(0f, 1.35f, 0f), new Vector3(w * 1.0f, 0.15f, 0.95f), darkStoneMat, false);
                // Side posts make it read as an archway you go under
                Make("PostL", root.transform, new Vector3(-w * 0.47f, 0.65f, 0f), new Vector3(0.22f, 1.3f, 0.5f), darkStoneMat, false);
                Make("PostR", root.transform, new Vector3(w * 0.47f, 0.65f, 0f), new Vector3(0.22f, 1.3f, 0.5f), darkStoneMat, false);
                break;
        }
        var rb = root.AddComponent<Rigidbody>();   // guarantees trigger events with the CharacterController
        rb.isKinematic = true;
        root.AddComponent<Obstacle>().kind = kind;
        return root;
    }

    GameObject BuildPickup(PickupKind kind)
    {
        var root = new GameObject(kind.ToString());
        var col = root.AddComponent<SphereCollider>();
        col.isTrigger = true;
        switch (kind)
        {
            case PickupKind.Coin:
                col.radius = 0.7f;
                var coin = Make("Coin", root.transform, Vector3.zero, new Vector3(0.65f, 0.06f, 0.65f), coinMat, false, PrimitiveType.Cylinder);
                coin.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                break;
            case PickupKind.Shield:
                col.radius = 0.9f;
                Make("Orb", root.transform, Vector3.zero, Vector3.one * 0.9f, shieldMat, false, PrimitiveType.Sphere);
                Make("Ring", root.transform, Vector3.zero, new Vector3(1.4f, 0.05f, 1.4f), coinMat, false, PrimitiveType.Cylinder);
                break;
            case PickupKind.Magnet:
                col.radius = 0.9f;
                Make("Left", root.transform, new Vector3(-0.3f, 0f, 0f), new Vector3(0.25f, 0.8f, 0.25f), magnetMat, false);
                Make("Right", root.transform, new Vector3(0.3f, 0f, 0f), new Vector3(0.25f, 0.8f, 0.25f), magnetMat, false);
                Make("Base", root.transform, new Vector3(0f, -0.4f, 0f), new Vector3(0.85f, 0.25f, 0.25f), magnetMat, false);
                Make("TipL", root.transform, new Vector3(-0.3f, 0.45f, 0f), new Vector3(0.27f, 0.15f, 0.27f), stoneMat, false);
                Make("TipR", root.transform, new Vector3(0.3f, 0.45f, 0f), new Vector3(0.27f, 0.15f, 0.27f), stoneMat, false);
                break;
            case PickupKind.Multiplier:
                col.radius = 0.9f;
                var gem = Make("Gem", root.transform, Vector3.zero, Vector3.one * 0.7f, multiMat, false);
                gem.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
                break;
        }
        var rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        root.AddComponent<Pickup>().kind = kind;
        return root;
    }

    /// <summary>Dark void under a gap plus raised stone lips on both edges, so gaps read clearly through the fog.</summary>
    GameObject BuildGapMarker()
    {
        var root = new GameObject("GapMarker");
        Make("Void", root.transform, new Vector3(0f, -1.6f, 0f), new Vector3(TrackWidth, 0.2f, gapLength), voidMat, false);
        Make("LipNear", root.transform, new Vector3(0f, 0.04f, -gapLength * 0.5f - 0.15f), new Vector3(TrackWidth, 0.1f, 0.3f), darkStoneMat, false);
        Make("LipFar", root.transform, new Vector3(0f, 0.04f, gapLength * 0.5f + 0.15f), new Vector3(TrackWidth, 0.1f, 0.3f), darkStoneMat, false);
        return root;
    }

    // ---------- scenery ----------

    void BuildGround()
    {
        var ground = Make("ChasmFloor", transform, new Vector3(0f, -13f, 0f), new Vector3(220f, 1f, 400f), groundMat, false);
        var follow = ground.AddComponent<FollowZ>();
        follow.target = player != null ? player.transform : null;
        follow.offsetZ = 120f;
    }

    // ---------- helpers ----------

    GameObject Make(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat,
                    bool keepCollider, PrimitiveType type = PrimitiveType.Cube)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!keepCollider) Destroy(go.GetComponent<Collider>());
        return go;
    }

    void CreateMaterials()
    {
        // Borrow the pipeline's default lit material (works in Built-in and URP).
        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Material baseMat = temp.GetComponent<Renderer>().sharedMaterial;
        DestroyImmediate(temp);

        floorMat = Tint(baseMat, Color.white);
        floorMat.mainTexture = MakeFloorTexture();
        stoneMat     = Tint(baseMat, new Color(0.56f, 0.50f, 0.42f));
        darkStoneMat = Tint(baseMat, new Color(0.34f, 0.30f, 0.26f));
        logMat       = Tint(baseMat, new Color(0.95f, 0.66f, 0.22f));   // amber = jump
        wallMat      = Tint(baseMat, new Color(0.74f, 0.25f, 0.21f));   // red = dodge
        barMat       = Tint(baseMat, new Color(0.20f, 0.55f, 0.62f));   // teal = slide
        coinMat      = Tint(baseMat, new Color(1.00f, 0.80f, 0.15f));
        trunkMat     = Tint(baseMat, new Color(0.36f, 0.25f, 0.16f));
        leafMat      = Tint(baseMat, new Color(0.22f, 0.45f, 0.20f));
        groundMat    = Tint(baseMat, new Color(0.18f, 0.30f, 0.17f));
        shieldMat    = Tint(baseMat, new Color(0.30f, 0.85f, 1.00f));
        magnetMat    = Tint(baseMat, new Color(0.85f, 0.20f, 0.75f));
        multiMat     = Tint(baseMat, new Color(0.30f, 0.90f, 0.35f));
        voidMat      = Tint(baseMat, new Color(0.05f, 0.04f, 0.04f));
        foreach (var m in new[] { coinMat, shieldMat, magnetMat, multiMat }) Emissive(m, 0.35f);
    }

    static Material Tint(Material source, Color color)
    {
        var m = new Material(source);
        m.color = color;
        return m;
    }

    static void Emissive(Material m, float strength)
    {
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", m.color * strength);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
    }

    /// <summary>Sandstone slab with two darker lane grooves. Mapped once across each tile's top face.</summary>
    static Texture2D MakeFloorTexture()
    {
        const int w = 96, h = 32;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var basec = new Color(0.66f, 0.55f, 0.42f);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float n = Mathf.PerlinNoise(x * 0.15f, y * 0.3f) * 0.12f - 0.06f;
            Color c = basec * (1f + n);
            bool groove = Mathf.Abs(x - w / 3) <= 0 || Mathf.Abs(x - 2 * w / 3) <= 0;
            bool seam = y == 0 || y == h - 1;
            bool edge = x <= 1 || x >= w - 2;
            if (groove) c *= 0.55f;
            else if (seam) c *= 0.8f;
            else if (edge) c *= 0.7f;
            c.a = 1f;
            px[y * w + x] = c;
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
}
