using System;
using UnityEngine;

/// <summary>
/// All sound is synthesised at startup, so there are no audio files to import: jump, land,
/// footsteps, lane whoosh, slide, coin (pitch climbs on streaks), power-up, shield break, hit,
/// countdown beeps, UI click, and a looping percussion-and-marimba music track that speeds up
/// slightly with the run.
/// </summary>
public class RunnerAudio : MonoBehaviour
{
    public PlayerRunner runner;

    const int Rate = 44100;
    const string MusicKey = "runner.musicVolume", SfxKey = "runner.sfxVolume";

    AudioSource music, sfx, steps;
    AudioClip jump, land, step, whoosh, slide, coin, powerUp, shieldBreak, hit, beep, go, click;
    float stepTimer;
    float coinStreakTime;
    int coinStreak;
    float musicTarget = 1f;

    public float MusicVolume
    {
        get => PlayerPrefs.GetFloat(MusicKey, 0.6f);
        set { PlayerPrefs.SetFloat(MusicKey, value); ApplyVolumes(); }
    }

    public float SfxVolume
    {
        get => PlayerPrefs.GetFloat(SfxKey, 0.9f);
        set { PlayerPrefs.SetFloat(SfxKey, value); ApplyVolumes(); }
    }

    void Awake()
    {
        music = gameObject.AddComponent<AudioSource>();
        music.loop = true;
        music.playOnAwake = false;
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        steps = gameObject.AddComponent<AudioSource>();
        steps.playOnAwake = false;

        BuildClips();
        music.clip = BuildMusic();
        ApplyVolumes();
        music.Play();
    }

    void Start()
    {
        if (runner == null) return;
        runner.OnJump += () => Play(jump, 0.55f, UnityEngine.Random.Range(0.95f, 1.08f));
        runner.OnLand += impact => { if (impact > 6f) Play(land, Mathf.Clamp01(impact / 25f) * 0.8f + 0.2f, UnityEngine.Random.Range(0.9f, 1.05f)); };
        runner.OnLaneChange += _ => Play(whoosh, 0.35f, UnityEngine.Random.Range(0.9f, 1.15f));
        runner.OnSlide += () => Play(slide, 0.5f, 1f);
        runner.OnShieldBroken += () => Play(shieldBreak, 0.9f, 1f);
        runner.OnDied += () => Play(hit, 1f, 1f);
        Pickup.Collected += HandlePickup;
    }

    void OnDestroy() => Pickup.Collected -= HandlePickup;

    void Update()
    {
        // Footsteps in time with the run
        if (runner != null && runner.IsRunning && runner.IsGrounded && !runner.IsSliding)
        {
            stepTimer -= Time.deltaTime;
            if (stepTimer <= 0f)
            {
                stepTimer = 0.34f * runner.startSpeed / Mathf.Max(1f, runner.Speed);
                steps.pitch = UnityEngine.Random.Range(0.85f, 1.15f);
                steps.PlayOneShot(step, 0.35f);
            }
        }

        if (Time.unscaledTime > coinStreakTime) coinStreak = 0;

        float speed01 = runner != null ? Mathf.InverseLerp(runner.startSpeed, runner.maxSpeed, runner.Speed) : 0f;
        float targetPitch = runner != null && runner.IsDead ? 0.8f : 1f + 0.08f * speed01;
        music.pitch = Mathf.MoveTowards(music.pitch, targetPitch, Time.unscaledDeltaTime * 0.5f);
        music.volume = Mathf.MoveTowards(music.volume, MusicVolume * musicTarget, Time.unscaledDeltaTime);
    }

    /// <summary>1 = full music, lower values duck it (pause menu, game over).</summary>
    public void SetMusicLevel(float level) => musicTarget = level;

    public void Beep(bool final) => Play(final ? go : beep, 0.6f, 1f);
    public void Click() => Play(click, 0.5f, 1f);

    void HandlePickup(PickupKind kind, Vector3 _)
    {
        if (kind == PickupKind.Coin)
        {
            coinStreak = Mathf.Min(coinStreak + 1, 12);
            coinStreakTime = Time.unscaledTime + 0.6f;
            Play(coin, 0.45f, 1f + coinStreak * 0.04f);
        }
        else Play(powerUp, 0.7f, 1f);
    }

    void Play(AudioClip clip, float volume, float pitch)
    {
        // PlayOneShot shares the source's pitch, so use a short-lived source for pitched one-shots.
        if (Mathf.Approximately(pitch, 1f)) { sfx.PlayOneShot(clip, volume); return; }
        var src = gameObject.AddComponent<AudioSource>();
        src.clip = clip;
        src.pitch = pitch;
        src.volume = volume * SfxVolume;
        src.Play();
        Destroy(src, clip.length / pitch + 0.1f);
    }

    void ApplyVolumes()
    {
        if (sfx != null) sfx.volume = SfxVolume;
        if (steps != null) steps.volume = SfxVolume;
        if (music != null) music.volume = MusicVolume * musicTarget;
    }

    // ---------- synthesis ----------

    static readonly System.Random Rng = new System.Random(7);
    static float Noise() => (float)(Rng.NextDouble() * 2.0 - 1.0);
    static float Square(float phase) => (phase % 1f) < 0.5f ? 1f : -1f;
    static float Tri(float phase) { float p = phase % 1f; return 4f * Mathf.Abs(p - 0.5f) - 1f; }

    static AudioClip Make(string name, float seconds, Func<float, float> f, int rate = Rate)
    {
        int n = Mathf.CeilToInt(seconds * rate);
        var data = new float[n];
        float peak = 0.0001f;
        for (int i = 0; i < n; i++) { data[i] = f(i / (float)rate); peak = Mathf.Max(peak, Mathf.Abs(data[i])); }
        float norm = 0.9f / peak;
        for (int i = 0; i < n; i++) data[i] *= norm;
        var clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static float Env(float t, float attack, float decay) => t < attack ? t / attack : Mathf.Exp(-(t - attack) / decay);

    void BuildClips()
    {
        // Rising chirp
        float ph = 0f;
        jump = Make("jump", 0.18f, t => { ph += Mathf.Lerp(320f, 820f, t / 0.18f) / Rate; return Square(ph) * 0.5f * Env(t, 0.005f, 0.06f); });

        // Thump + sand
        float lp = 0f; ph = 0f;
        land = Make("land", 0.2f, t => { lp += (Noise() - lp) * 0.15f; ph += Mathf.Lerp(120f, 50f, t / 0.2f) / Rate; return (lp * 1.2f + Mathf.Sin(ph * 6.283f)) * Env(t, 0.002f, 0.05f); });

        lp = 0f;
        step = Make("step", 0.06f, t => { lp += (Noise() - lp) * 0.3f; return lp * Env(t, 0.001f, 0.015f); });

        // Air whoosh: band of noise that swells and fades
        float lp2 = 0f; lp = 0f;
        whoosh = Make("whoosh", 0.22f, t => { lp += (Noise() - lp) * 0.25f; lp2 += (lp - lp2) * 0.25f; return (lp - lp2) * Mathf.Sin(Mathf.PI * t / 0.22f); });

        lp = 0f;
        slide = Make("slide", 0.35f, t => { lp += (Noise() - lp) * 0.08f; return lp * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t / 0.35f)); });

        // Two-note coin blip (B5 -> E6)
        float cph = 0f;
        coin = Make("coin", 0.16f, t => { cph += (t < 0.05f ? 988f : 1319f) / Rate; return Square(cph) * 0.4f * Env(t < 0.05f ? t : t - 0.05f, 0.002f, 0.05f); });

        // Arpeggio up
        float pph = 0f;
        float[] arp = { 523f, 659f, 784f, 1047f, 1319f };
        powerUp = Make("powerup", 0.45f, t => { int k = Mathf.Min(4, (int)(t / 0.07f)); pph += arp[k] / Rate; return Square(pph) * 0.35f * Env(t - k * 0.07f, 0.003f, 0.08f); });

        // Glassy shatter
        float sph = 0f; lp = 0f;
        shieldBreak = Make("shield", 0.5f, t => { lp += (Noise() - lp) * 0.6f; sph += Mathf.Lerp(2400f, 900f, t / 0.5f) / Rate; return (lp * 0.7f + Mathf.Sin(sph * 6.283f) * 0.5f) * Env(t, 0.002f, 0.12f); });

        // Crash: noise burst + falling tone
        float hph = 0f; lp = 0f;
        hit = Make("hit", 0.7f, t => { lp += (Noise() - lp) * 0.35f; hph += Mathf.Lerp(220f, 40f, t / 0.7f) / Rate; return (lp * Env(t, 0.001f, 0.12f) + Mathf.Sin(hph * 6.283f) * Env(t, 0.002f, 0.25f)); });

        float bph = 0f;
        beep = Make("beep", 0.14f, t => { bph += 660f / Rate; return Mathf.Sin(bph * 6.283f) * Env(t, 0.004f, 0.05f); });
        float gph = 0f;
        go = Make("go", 0.35f, t => { gph += 990f / Rate; return (Mathf.Sin(gph * 6.283f) + 0.3f * Square(gph)) * Env(t, 0.004f, 0.12f); });
        float clph = 0f;
        click = Make("click", 0.05f, t => { clph += 1500f / Rate; return Mathf.Sin(clph * 6.283f) * Env(t, 0.001f, 0.012f); });
    }

    /// <summary>8 bars of A-minor-pentatonic marimba over drums and a triangle bass, ~16 s loop.</summary>
    static AudioClip BuildMusic()
    {
        const int rate = 22050;
        const float bpm = 116f;
        float beat = 60f / bpm;
        int bars = 8;
        int n = Mathf.RoundToInt(bars * 4 * beat * rate);
        var data = new float[n];

        float[] roots = { 110f, 110f, 87.31f, 87.31f, 98f, 98f, 82.41f, 110f };   // A A F F G G E A
        float[] scale = { 220f, 261.63f, 293.66f, 329.63f, 392f, 440f, 523.25f, 587.33f, 659.25f };
        var rng = new System.Random(42);
        int sixteenths = bars * 16;
        int[] melody = new int[sixteenths];
        int note = 4;
        for (int i = 0; i < sixteenths; i++)
        {
            if (i % 2 == 1 && rng.NextDouble() < 0.55) { melody[i] = -1; continue; }
            note = Mathf.Clamp(note + rng.Next(-2, 3), 0, scale.Length - 1);
            melody[i] = note;
        }
        // Repeat the first 2 bars' melody in bars 5-6 so the loop feels composed, not random
        for (int i = 0; i < 32; i++) melody[64 + i] = melody[i];

        float sixteenth = beat / 4f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            int s16 = Mathf.Min(sixteenths - 1, (int)(t / sixteenth));
            float tIn16 = t - s16 * sixteenth;
            int bar = s16 / 16;
            int stepInBar = s16 % 16;
            float v = 0f;

            // Kick on 1 and 3, low tom on the "and" of 4
            float beatT = t % beat;
            int beatIdx = (int)(t / beat) % 4;
            if (beatIdx == 0 || beatIdx == 2)
                v += Mathf.Sin(6.283f * (55f * beatT + 400f * (1f - Mathf.Exp(-beatT * 30f)) / 30f)) * Mathf.Exp(-beatT * 9f) * 0.9f;
            if (stepInBar == 14)
                v += Mathf.Sin(6.283f * 140f * tIn16) * Mathf.Exp(-tIn16 * 14f) * 0.35f;

            // Shaker on every 8th
            if (stepInBar % 2 == 0) v += Noise() * Mathf.Exp(-tIn16 * 60f) * 0.12f;

            // Bass: triangle on 8ths, root of the bar
            float eighthT = t % (beat / 2f);
            v += Tri(roots[bar] * t) * Mathf.Exp(-eighthT * 5f) * 0.35f;

            // Marimba-ish lead: sine + octave partial, quick decay
            int m = melody[s16];
            if (m >= 0)
            {
                float f = scale[m];
                v += (Mathf.Sin(6.283f * f * tIn16) + 0.3f * Mathf.Sin(6.283f * f * 4f * tIn16) * Mathf.Exp(-tIn16 * 40f))
                     * Mathf.Exp(-tIn16 * 9f) * 0.3f;
            }

            data[i] = v;
        }

        float peak = 0.0001f;
        foreach (float x in data) peak = Mathf.Max(peak, Mathf.Abs(x));
        for (int i = 0; i < n; i++) data[i] *= 0.8f / peak;

        var clip = AudioClip.Create("music", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
