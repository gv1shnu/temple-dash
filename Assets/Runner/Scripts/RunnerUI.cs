using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// uGUI interface built entirely in code: start screen, 3-2-1 countdown, HUD (distance, coins,
/// active power-ups, pause), pause menu, settings (music, sound, camera shake) and game-over screen.
/// Laid out inside the device safe area so notches and home bars don't cover anything.
/// </summary>
public class RunnerUI : MonoBehaviour
{
    public event Action PlayPressed, PausePressed, ResumePressed, RestartPressed, MenuPressed;

    // Settings hooks (wired by RunnerGame)
    public Func<float> GetMusic, GetSfx;
    public Action<float> SetMusic, SetSfx;
    public Func<bool> GetShake;
    public Action<bool> SetShake;
    public Action Clicked;

    Font font;
    RectTransform safeRoot;
    GameObject menuPanel, hudPanel, pausePanel, settingsPanel, overPanel;
    Text distanceText, coinText, powerText, countdownText, toastText;
    Text menuStats, overTitle, overStats;
    Toggle shakeToggle;
    Slider musicSlider, sfxSlider;
    Rect lastSafeArea;
    float toastTime;
    float countdownPop;
    GameObject settingsReturnTo;

    static readonly Color Gold = new Color(1f, 0.82f, 0.25f);
    static readonly Color Panel = new Color(0.08f, 0.06f, 0.05f, 0.82f);
    static readonly Color ButtonColor = new Color(0.86f, 0.56f, 0.20f);

    void Awake()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        EnsureEventSystem();

        var canvasGo = new GameObject("Runner UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;

        safeRoot = MakeRect("SafeArea", canvasGo.transform, Vector2.zero, Vector2.one);
        ApplySafeArea();

        BuildHud();
        BuildMenu();
        BuildPause();
        BuildSettings();
        BuildGameOver();

        countdownText = Label(safeRoot, "", 260, Color.white, TextAnchor.MiddleCenter);
        Place(countdownText.rectTransform, new Vector2(0.5f, 0.55f), new Vector2(600, 400));
        AddOutline(countdownText, 6);
        toastText = Label(safeRoot, "", 80, Gold, TextAnchor.MiddleCenter);
        Place(toastText.rectTransform, new Vector2(0.5f, 0.68f), new Vector2(1000, 160));
        AddOutline(toastText, 4);
    }

    void Update()
    {
        if (Screen.safeArea != lastSafeArea) ApplySafeArea();

        if (toastText.text.Length > 0)
        {
            float a = Mathf.Clamp01((toastTime - Time.unscaledTime) / 0.4f);
            toastText.color = new Color(toastText.color.r, toastText.color.g, toastText.color.b, a);
            toastText.rectTransform.localScale = Vector3.one * (1f + 0.15f * Mathf.Clamp01((toastTime - Time.unscaledTime - 0.8f) * 4f));
            if (a <= 0f) toastText.text = "";
        }

        if (countdownText.text.Length > 0)
        {
            countdownPop = Mathf.MoveTowards(countdownPop, 1f, Time.unscaledDeltaTime * 4f);
            countdownText.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, countdownPop);
        }
    }

    // ---------- public API ----------

    public void ShowMenu(float best, int totalCoins)
    {
        SetPanels(menu: true);
        menuStats.text = $"BEST  {best:0} m\nCOINS  {totalCoins}";
    }

    public void ShowRunning() => SetPanels(hud: true);

    public void ShowPause() => SetPanels(hud: true, pause: true);

    public void ShowGameOver(float distance, int coins, float best, bool newBest)
    {
        SetPanels(over: true);
        overTitle.text = newBest ? "NEW BEST!" : "GAME OVER";
        overTitle.color = newBest ? Gold : Color.white;
        overStats.text = $"{distance:0} m\n<color=#FFD24A>{coins} coins</color>\n\n<size=48>BEST  {best:0} m</size>";
    }

    public void SetCountdown(string text)
    {
        countdownText.text = text;
        countdownPop = 0f;
        if (text.Length > 0) hudPanel.SetActive(true);
    }

    public void SetHud(float distance, int coins, RunnerPowerUps p, bool shield)
    {
        distanceText.text = $"{Mathf.Max(0f, distance):0} m";
        coinText.text = coins.ToString();
        string s = "";
        if (shield) s += "<color=#5FE6FF>SHIELD</color>   ";
        if (p != null && p.MagnetTime > 0f) s += $"<color=#E35CCF>MAGNET {Mathf.CeilToInt(p.MagnetTime)}</color>   ";
        if (p != null && p.MultiplierTime > 0f) s += $"<color=#5CEB6A>x2 {Mathf.CeilToInt(p.MultiplierTime)}</color>";
        powerText.text = s;
    }

    public void Toast(string text, Color color)
    {
        toastText.text = text;
        toastText.color = color;
        toastTime = Time.unscaledTime + 1.3f;
    }

    // ---------- panels ----------

    void SetPanels(bool menu = false, bool hud = false, bool pause = false, bool over = false)
    {
        menuPanel.SetActive(menu);
        hudPanel.SetActive(hud);
        pausePanel.SetActive(pause);
        overPanel.SetActive(over);
        settingsPanel.SetActive(false);
    }

    void BuildHud()
    {
        hudPanel = MakeRect("HUD", safeRoot, Vector2.zero, Vector2.one).gameObject;
        var root = hudPanel.transform;

        distanceText = Label(root, "0 m", 84, Color.white, TextAnchor.UpperLeft);
        Corner(distanceText.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -30f), new Vector2(600, 110));
        AddOutline(distanceText, 4);

        var coinIcon = Img(root, Gold);
        Corner(coinIcon.rectTransform, new Vector2(0f, 1f), new Vector2(46f, -150f), new Vector2(44, 44));
        coinIcon.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        coinText = Label(root, "0", 60, Gold, TextAnchor.UpperLeft);
        Corner(coinText.rectTransform, new Vector2(0f, 1f), new Vector2(110f, -136f), new Vector2(400, 80));
        AddOutline(coinText, 3);

        powerText = Label(root, "", 44, Color.white, TextAnchor.UpperLeft);
        powerText.supportRichText = true;
        Corner(powerText.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -230f), new Vector2(900, 70));
        AddOutline(powerText, 3);

        var pause = MakeButton(root, "II", 64, () => PausePressed?.Invoke());
        Corner((RectTransform)pause.transform, new Vector2(1f, 1f), new Vector2(-150f, -30f), new Vector2(120, 120));
    }

    void BuildMenu()
    {
        menuPanel = MakeRect("Menu", safeRoot, Vector2.zero, Vector2.one).gameObject;
        var bg = menuPanel.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.35f);
        // The whole screen is the start button
        var tapArea = menuPanel.AddComponent<Button>();
        tapArea.transition = Selectable.Transition.None;
        tapArea.onClick.AddListener(() => { Clicked?.Invoke(); PlayPressed?.Invoke(); });

        var title = Label(menuPanel.transform, "TEMPLE\nDASH", 190, Gold, TextAnchor.MiddleCenter);
        title.lineSpacing = 0.85f;
        Place(title.rectTransform, new Vector2(0.5f, 0.74f), new Vector2(1000, 480));
        AddOutline(title, 8);

        menuStats = Label(menuPanel.transform, "", 56, Color.white, TextAnchor.MiddleCenter);
        Place(menuStats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(900, 180));
        AddOutline(menuStats, 3);

        var tap = Label(menuPanel.transform, "TAP OR PRESS SPACE TO RUN", 54, Color.white, TextAnchor.MiddleCenter);
        Place(tap.rectTransform, new Vector2(0.5f, 0.33f), new Vector2(1000, 90));
        AddOutline(tap, 3);
        tap.gameObject.AddComponent<Pulse>();

        // Words, not arrow signs: the font has none in a web build, and there is no system font to borrow from.
        var help = Label(menuPanel.transform, "Swipe or use the arrow keys\nSideways: change lane   Up: jump   Down: slide",
                         36, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleCenter);
        Place(help.rectTransform, new Vector2(0.5f, 0.22f), new Vector2(1000, 120));
        AddOutline(help, 2);

        var settings = MakeButton(menuPanel.transform, "SETTINGS", 44, () => OpenSettings(menuPanel));
        Place((RectTransform)settings.transform, new Vector2(0.5f, 0.1f), new Vector2(360, 110));
    }

    void BuildPause()
    {
        pausePanel = Overlay("Pause", out var box, 780);
        var t = Label(box, "PAUSED", 110, Color.white, TextAnchor.MiddleCenter);
        Place(t.rectTransform, new Vector2(0.5f, 0.86f), new Vector2(700, 150));
        AddStack(box, 0.64f,
            ("RESUME", () => ResumePressed?.Invoke()),
            ("RESTART", () => RestartPressed?.Invoke()),
            ("SETTINGS", () => OpenSettings(pausePanel)),
            ("MENU", () => MenuPressed?.Invoke()));
    }

    void BuildSettings()
    {
        settingsPanel = Overlay("Settings", out var box, 700);
        var t = Label(box, "SETTINGS", 96, Color.white, TextAnchor.MiddleCenter);
        Place(t.rectTransform, new Vector2(0.5f, 0.86f), new Vector2(700, 140));

        musicSlider = SliderRow(box, "Music", 0.66f, v => SetMusic?.Invoke(v));
        sfxSlider = SliderRow(box, "Sound", 0.5f, v => SetSfx?.Invoke(v));

        var row = Label(box, "Camera shake", 48, Color.white, TextAnchor.MiddleLeft);
        Place(row.rectTransform, new Vector2(0.4f, 0.34f), new Vector2(480, 80));
        shakeToggle = MakeToggle(box, new Vector2(0.8f, 0.34f), v => SetShake?.Invoke(v));

        var back = MakeButton(box, "BACK", 56, CloseSettings);
        Place((RectTransform)back.transform, new Vector2(0.5f, 0.13f), new Vector2(420, 120));
    }

    void BuildGameOver()
    {
        overPanel = Overlay("GameOver", out var box, 900);
        overTitle = Label(box, "GAME OVER", 110, Color.white, TextAnchor.MiddleCenter);
        Place(overTitle.rectTransform, new Vector2(0.5f, 0.87f), new Vector2(760, 150));
        overStats = Label(box, "", 76, Color.white, TextAnchor.MiddleCenter);
        overStats.supportRichText = true;
        Place(overStats.rectTransform, new Vector2(0.5f, 0.6f), new Vector2(760, 360));
        AddStack(box, 0.3f,
            ("RUN AGAIN", () => RestartPressed?.Invoke()),
            ("MENU", () => MenuPressed?.Invoke()));
    }

    void OpenSettings(GameObject from)
    {
        settingsReturnTo = from;
        from.SetActive(false);
        musicSlider.SetValueWithoutNotify(GetMusic != null ? GetMusic() : 1f);
        sfxSlider.SetValueWithoutNotify(GetSfx != null ? GetSfx() : 1f);
        shakeToggle.SetIsOnWithoutNotify(GetShake == null || GetShake());
        settingsPanel.SetActive(true);
    }

    void CloseSettings()
    {
        settingsPanel.SetActive(false);
        if (settingsReturnTo != null) settingsReturnTo.SetActive(true);
    }

    // ---------- building blocks ----------

    GameObject Overlay(string name, out RectTransform box, float height)
    {
        var panel = MakeRect(name, safeRoot, Vector2.zero, Vector2.one);
        var dim = panel.gameObject.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.45f);
        box = MakeRect("Box", panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        box.sizeDelta = new Vector2(820f, height);
        box.gameObject.AddComponent<Image>().color = Panel;
        panel.gameObject.SetActive(false);
        return panel.gameObject;
    }

    void AddStack(RectTransform box, float topY, params (string label, Action action)[] buttons)
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            var b = MakeButton(box, buttons[i].label, 56, buttons[i].action);
            float y = topY - i * (150f / box.sizeDelta.y);
            Place((RectTransform)b.transform, new Vector2(0.5f, y), new Vector2(560, 120));
        }
    }

    Slider SliderRow(RectTransform box, string label, float y, Action<float> onChange)
    {
        var l = Label(box, label, 48, Color.white, TextAnchor.MiddleLeft);
        Place(l.rectTransform, new Vector2(0.27f, y), new Vector2(260, 80));

        var root = MakeRect(label + "Slider", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        Place(root, new Vector2(0.64f, y), new Vector2(420, 50));
        var bg = root.gameObject.AddComponent<Image>();
        bg.color = new Color(1f, 1f, 1f, 0.15f);

        var fillArea = MakeRect("Fill Area", root, Vector2.zero, Vector2.one);
        var fill = MakeRect("Fill", fillArea, Vector2.zero, Vector2.one);
        fill.gameObject.AddComponent<Image>().color = ButtonColor;
        var handleArea = MakeRect("Handle Area", root, Vector2.zero, Vector2.one);
        var handle = MakeRect("Handle", handleArea, new Vector2(0f, 0f), new Vector2(0f, 1f));
        handle.sizeDelta = new Vector2(50f, 20f);
        handle.gameObject.AddComponent<Image>().color = Color.white;

        var s = root.gameObject.AddComponent<Slider>();
        s.fillRect = fill;
        s.handleRect = handle;
        s.targetGraphic = handle.GetComponent<Image>();
        s.minValue = 0f;
        s.maxValue = 1f;
        s.onValueChanged.AddListener(v => onChange(v));
        return s;
    }

    Toggle MakeToggle(RectTransform box, Vector2 anchor, Action<bool> onChange)
    {
        var root = MakeRect("Toggle", box, anchor, anchor);
        root.sizeDelta = new Vector2(80f, 80f);
        var bg = root.gameObject.AddComponent<Image>();
        bg.color = new Color(1f, 1f, 1f, 0.15f);
        var check = MakeRect("Check", root, new Vector2(0.2f, 0.2f), new Vector2(0.8f, 0.8f));
        var checkImg = check.gameObject.AddComponent<Image>();
        checkImg.color = ButtonColor;
        var t = root.gameObject.AddComponent<Toggle>();
        t.targetGraphic = bg;
        t.graphic = checkImg;
        t.onValueChanged.AddListener(v => { Clicked?.Invoke(); onChange(v); });
        return t;
    }

    Button MakeButton(Transform parent, string label, int size, Action onClick)
    {
        var rt = MakeRect(label + " Button", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        var img = rt.gameObject.AddComponent<Image>();
        img.color = ButtonColor;
        var b = rt.gameObject.AddComponent<Button>();
        var colors = b.colors;
        colors.highlightedColor = new Color(1f, 0.95f, 0.85f);
        colors.pressedColor = new Color(0.7f, 0.6f, 0.5f);
        b.colors = colors;
        b.onClick.AddListener(() => { Clicked?.Invoke(); onClick(); });
        var text = Label(rt, label, size, Color.white, TextAnchor.MiddleCenter);
        Stretch(text.rectTransform);
        AddOutline(text, 2);
        return b;
    }

    Text Label(Transform parent, string content, int size, Color color, TextAnchor anchor)
    {
        var rt = MakeRect("Text", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.text = content;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.color = color;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    Image Img(Transform parent, Color color)
    {
        var rt = MakeRect("Image", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return rt;
    }

    static void Place(RectTransform rt, Vector2 anchor, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = Vector2.zero;
    }

    static void Corner(RectTransform rt, Vector2 anchor, Vector2 offset, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = size;
        rt.anchoredPosition = offset;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static void AddOutline(Text t, float size)
    {
        var o = t.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0f, 0f, 0f, 0.6f);
        o.effectDistance = new Vector2(size, -size);
    }

    void ApplySafeArea()
    {
        lastSafeArea = Screen.safeArea;
        if (Screen.width <= 0 || Screen.height <= 0) return;
        safeRoot.anchorMin = new Vector2(lastSafeArea.xMin / Screen.width, lastSafeArea.yMin / Screen.height);
        safeRoot.anchorMax = new Vector2(lastSafeArea.xMax / Screen.width, lastSafeArea.yMax / Screen.height);
        safeRoot.offsetMin = safeRoot.offsetMax = Vector2.zero;
    }

    static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }
}
