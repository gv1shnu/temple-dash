using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Game flow: menu -> 3-2-1 -> run -> (pause) -> death (hit-stop, shake) -> game over.
/// Also owns score and coins, saved bests, floating-origin resets, mobile housekeeping and the
/// F1 tuning menu. Every other runtime system is created from here, so the scene only needs
/// Player, Track, Game and the camera.
/// </summary>
public class RunnerGame : MonoBehaviour
{
    public PlayerRunner player;
    public TrackManager track;

    [Header("Feel")]
    public float hitStopSeconds = 0.12f;
    public float gameOverDelay = 1.1f;

    [Header("Floating origin")]
    public float originResetDistance = 400f;

    enum State { Menu, Countdown, Running, Paused, Dead }
    State state;

    const string BestKey = "runner.best", CoinsKey = "runner.totalCoins", ShakeKey = "runner.shake";

    Vector3 spawnPosition;
    CameraFollow cameraFollow;
    Chaser chaser;
    RunnerUI ui;
    RunnerAudio sound;
    RunnerPowerUps powerUps;
    int coins;
    float best;
    int totalCoins;
    bool canConfirm;
    bool tuningOpen;
    Coroutine countdown;
    float fps;

    void Awake()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // The browser sets the pace: a fixed target would run on a timer and stutter.
        Application.targetFrameRate = -1;
        // The mobile quality level renders at 80%. Computers can afford every pixel.
        if (!Application.isMobilePlatform) UniversalRenderPipeline.asset.renderScale = 1f;
#else
        Application.targetFrameRate = 60;
#endif
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        gameObject.AddComponent<RunnerAtmosphere>();
    }

    void Start()
    {
        spawnPosition = player.transform.position;
        Pickup.Player = player.transform;

        powerUps = gameObject.AddComponent<RunnerPowerUps>();
        powerUps.runner = player;
        powerUps.OnActivated += HandlePowerUp;

        sound = gameObject.AddComponent<RunnerAudio>();
        sound.runner = player;

        var fx = new GameObject("FX").AddComponent<RunnerFX>();
        fx.runner = player;
        fx.powerUps = powerUps;

        chaser = new GameObject("Chaser").AddComponent<Chaser>();
        chaser.runner = player;

        Camera cam = Camera.main;
        cameraFollow = cam.GetComponent<CameraFollow>();
        if (cameraFollow == null) cameraFollow = cam.gameObject.AddComponent<CameraFollow>();
        cameraFollow.target = player.transform;
        cameraFollow.runner = player;
        cameraFollow.shakeScale = PlayerPrefs.GetInt(ShakeKey, 1) == 1 ? 1f : 0f;

        ui = gameObject.AddComponent<RunnerUI>();
        ui.PlayPressed += () => { if (state == State.Menu) StartRun(); };
        ui.PausePressed += () => { if (state == State.Running) Pause(); };
        ui.ResumePressed += Resume;
        ui.RestartPressed += StartRun;
        ui.MenuPressed += GoToMenu;
        ui.Clicked += sound.Click;
        ui.GetMusic = () => sound.MusicVolume;
        ui.SetMusic = v => sound.MusicVolume = v;
        ui.GetSfx = () => sound.SfxVolume;
        ui.SetSfx = v => sound.SfxVolume = v;
        ui.GetShake = () => cameraFollow.shakeScale > 0f;
        ui.SetShake = on => { cameraFollow.shakeScale = on ? 1f : 0f; PlayerPrefs.SetInt(ShakeKey, on ? 1 : 0); };

        player.OnDied += HandleDied;
        player.OnShieldBroken += () => { cameraFollow.AddTrauma(0.55f); ui.Toast("SHIELD BROKEN", new Color(0.4f, 0.9f, 1f)); Vibrate(); };
        player.OnLand += impact => { if (impact > 18f) cameraFollow.AddTrauma(0.12f); };
        Pickup.Collected += HandlePickup;

        best = PlayerPrefs.GetFloat(BestKey, 0f);
        totalCoins = PlayerPrefs.GetInt(CoinsKey, 0);

        GoToMenu();
    }

    void OnDestroy() => Pickup.Collected -= HandlePickup;

    void Update()
    {
        fps = Mathf.Lerp(fps, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 0.05f);
        if (RunnerInput.DebugPressed()) tuningOpen = !tuningOpen;

        switch (state)
        {
            case State.Menu:
                if (RunnerInput.ConfirmPressed()) StartRun();
                break;

            case State.Dead:
                if (canConfirm && RunnerInput.ConfirmPressed()) StartRun();
                break;

            case State.Running:
                if (RunnerInput.PausePressed()) { Pause(); break; }
                ui.SetHud(player.Distance, coins, powerUps, player.HasShield);
                if (player.transform.position.z > originResetDistance) ShiftOrigin();
                break;

            case State.Paused:
                if (RunnerInput.PausePressed()) Resume();
                break;
        }
    }

    // ---------- flow ----------

    void GoToMenu()
    {
        StopCountdown();
        Time.timeScale = 1f;
        ResetWorld();
        state = State.Menu;
        ui.ShowMenu(best, totalCoins);
        sound.SetMusicLevel(0.7f);
    }

    void StartRun()
    {
        StopCountdown();
        Time.timeScale = 1f;
        ResetWorld();
        state = State.Countdown;
        ui.ShowRunning();
        ui.SetHud(0f, 0, powerUps, false);
        sound.SetMusicLevel(1f);
        countdown = StartCoroutine(Countdown(false));
    }

    void Pause()
    {
        state = State.Paused;
        Time.timeScale = 0f;
        ui.ShowPause();
        sound.SetMusicLevel(0.35f);
    }

    void Resume()
    {
        if (state != State.Paused) return;
        state = State.Countdown;
        ui.ShowRunning();
        sound.SetMusicLevel(1f);
        countdown = StartCoroutine(Countdown(true));
    }

    IEnumerator Countdown(bool resuming)
    {
        float step = resuming ? 0.45f : 0.55f;
        for (int n = 3; n >= 1; n--)
        {
            ui.SetCountdown(n.ToString());
            sound.Beep(false);
            yield return new WaitForSecondsRealtime(step);
        }
        ui.SetCountdown("GO!");
        sound.Beep(true);
        Time.timeScale = 1f;
        player.IsRunning = true;
        state = State.Running;
        yield return new WaitForSecondsRealtime(0.45f);
        ui.SetCountdown("");
        countdown = null;
    }

    void StopCountdown()
    {
        if (countdown != null) StopCoroutine(countdown);
        countdown = null;
        if (ui != null) ui.SetCountdown("");
    }

    void ResetWorld()
    {
        canConfirm = false;
        coins = 0;
        track.ResetTrack();
        player.ResetRun(spawnPosition);
        powerUps.ResetAll();
        cameraFollow.Snap();
    }

    void HandleDied()
    {
        state = State.Dead;
        float distance = player.Distance;
        bool newBest = distance > best + 0.5f;
        if (newBest) best = distance;
        totalCoins += coins;
        PlayerPrefs.SetFloat(BestKey, best);
        PlayerPrefs.SetInt(CoinsKey, totalCoins);
        PlayerPrefs.Save();
        StartCoroutine(DeathSequence(distance, newBest));
    }

    IEnumerator DeathSequence(float distance, bool newBest)
    {
        cameraFollow.AddTrauma(0.9f);
        Vibrate();
        Time.timeScale = 0.05f;                                  // hit-stop
        yield return new WaitForSecondsRealtime(hitStopSeconds);
        if (state == State.Dead) Time.timeScale = 1f;
        sound.SetMusicLevel(0.4f);
        yield return new WaitForSecondsRealtime(gameOverDelay);
        if (state != State.Dead) yield break;
        ui.ShowGameOver(distance, coins, best, newBest);
        canConfirm = true;
    }

    void HandlePickup(PickupKind kind, Vector3 _)
    {
        if (kind == PickupKind.Coin && state == State.Running) coins += powerUps.CoinMultiplier;
    }

    void HandlePowerUp(PickupKind kind)
    {
        switch (kind)
        {
            case PickupKind.Magnet:     ui.Toast("MAGNET!", new Color(0.95f, 0.4f, 0.85f)); break;
            case PickupKind.Shield:     ui.Toast("SHIELD!", new Color(0.4f, 0.9f, 1f)); break;
            case PickupKind.Multiplier: ui.Toast("x2 COINS!", new Color(0.4f, 0.95f, 0.45f)); break;
        }
    }

    /// <summary>Large Z values lose float precision and cause jitter, so periodically move everything back.</summary>
    void ShiftOrigin()
    {
        float dz = -player.transform.position.z;
        player.ShiftZ(dz);
        track.ShiftZ(dz);
        cameraFollow.ShiftZ(dz);
        chaser.ShiftZ(dz);
    }

    // ---------- mobile ----------

    void OnApplicationPause(bool paused)
    {
        if (paused && state == State.Running) Pause();
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && !Application.isEditor && state == State.Running) Pause();
    }

    static void Vibrate()
    {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
        Handheld.Vibrate();
#endif
    }

    // ---------- testing hooks (used by Tools > Runner > Testing) ----------

    public RunnerPowerUps PowerUps => powerUps;
    public bool IsRunningState => state == State.Running;
    public void TestStart() { if (state == State.Menu || state == State.Dead) StartRun(); }
    public void TestTogglePause() { if (state == State.Running) Pause(); else if (state == State.Paused) Resume(); }
    public void TestMenu() => GoToMenu();
    public void TestKill() { if (state == State.Running) player.Die(); }

    // ---------- F1 tuning menu ----------

    Vector2 tuningScroll;

    void OnGUI()
    {
        if (!tuningOpen) return;
        float scale = Mathf.Max(1f, Screen.height / 900f);
        GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
        // Right side, below the pause button, so it doesn't cover the HUD
        GUILayout.BeginArea(new Rect(Screen.width / scale - 350f, 90f, 340f, 640f), GUI.skin.box);
        tuningScroll = GUILayout.BeginScrollView(tuningScroll);
        GUILayout.Label($"<b>Tuning (F1)</b>   {fps:0} fps   {player.Speed:0.0} m/s   difficulty {track.Difficulty:0.00}");
        player.startSpeed      = SliderRow("Start speed", player.startSpeed, 5f, 25f);
        player.maxSpeed        = SliderRow("Max speed", player.maxSpeed, 10f, 45f);
        player.acceleration    = SliderRow("Acceleration", player.acceleration, 0f, 2f);
        player.laneChangeSpeed = SliderRow("Lane change speed", player.laneChangeSpeed, 5f, 40f);
        player.jumpHeight      = SliderRow("Jump height", player.jumpHeight, 1f, 4f);
        player.gravity         = SliderRow("Gravity", player.gravity, -80f, -10f);
        player.slideDuration   = SliderRow("Slide time", player.slideDuration, 0.3f, 1.5f);
        player.coyoteTime      = SliderRow("Coyote time", player.coyoteTime, 0f, 0.3f);
        cameraFollow.shakeScale = SliderRow("Camera shake", cameraFollow.shakeScale, 0f, 2f);
        player.invincible = GUILayout.Toggle(player.invincible, " Invincible (smash obstacles)");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Shield")) powerUps.Activate(PickupKind.Shield);
        if (GUILayout.Button("Magnet")) powerUps.Activate(PickupKind.Magnet);
        if (GUILayout.Button("x2")) powerUps.Activate(PickupKind.Multiplier);
        GUILayout.EndHorizontal();
        if (GUILayout.Button("+250 m (harder patterns)")) player.AddDistance(250f);
        if (GUILayout.Button("Reset saved best and coins"))
        {
            best = 0f; totalCoins = 0;
            PlayerPrefs.DeleteKey(BestKey); PlayerPrefs.DeleteKey(CoinsKey);
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    static float SliderRow(string label, float value, float min, float max)
    {
        GUILayout.Label($"{label}: {value:0.00}");
        return GUILayout.HorizontalSlider(value, min, max);
    }
}
