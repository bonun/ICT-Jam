using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Main menu over the intro video, which waits frozen on the "Huss Huss Huss" phone screen.
/// Bottom-centre stack:
///   @username   : the name on the online scroll leaderboard (saved in PlayerPrefs).
///   START : the buttons fade away, the video plays on once to its end (with sound), then the
///           screen fades to black, the game loads and fades in (SceneFader). Level 1 loading
///           starts a leaderboard run (RunTracker).
///   LEADERBOARD : the live board (LeaderboardPanel).
///   EXIT  : fade to black and quit (no cutscene). In WebGL a page can't close itself, so
///           there EXIT is hidden.
/// START is focused on open, so keyboard (Enter/Space), mouse and gamepad (South button) all work
/// and the focused button is the one that fires. Buttons sit inside the device safe area.
/// The video plays from StreamingAssets/menu.mp4 by URL, which also works in WebGL builds; its
/// sound only starts after START (a click), so browsers allow it.
/// </summary>
public class MainMenu : MonoBehaviour
{
    public string gameScene = "LevelGameScene";
    public string videoFile = "menu.mp4";
    public Font font;
    public Font fontBold;
    [Range(0f, 1f)] public float videoVolume = 0.8f;
    [Tooltip("Seconds into the video where it waits (the \"Huss Huss Huss\" phone screen).")]
    public float holdTime = 0.35f;
    public float menuFadeTime = 0.35f;

    enum Stage { Holding, Playing, Leaving }

    VideoPlayer video;
    RenderTexture rt;
    float playStarted;
    bool videoFailed;
    Stage stage = Stage.Holding;
    RectTransform videoRect, canvasRect, safeRect;
    Button startButton;
    Vector4 appliedInsets = new Vector4(-1, -1, -1, -1);

    void Start()
    {
        if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (!fontBold) fontBold = font;
        BuildUI();
        StartVideo();
        FocusStart();
    }

    void Update()
    {
        if (video)
        {
            video.SetDirectAudioVolume(0, videoVolume * AudioListener.volume);
            // Freeze on the "Huss Huss Huss" screen until START.
            if (stage == Stage.Holding && video.isPlaying && video.time >= holdTime) video.Pause();
        }
        // A click on empty space clears the selection; put focus back so keyboard and gamepad still work.
        if (stage == Stage.Holding && EventSystem.current && !EventSystem.current.currentSelectedGameObject) FocusStart();
        // Safety net: if the video never reports its end, go on anyway.
        if (stage == Stage.Playing && Time.unscaledTime - playStarted > VideoLength() + 2f) Leave();
        IdleMotion();
    }

    // Cover the screen with the video, keeping its 854:480 shape (crops the long side).
    void LateUpdate()
    {
        ApplySafeArea();
        if (!videoRect || !canvasRect) return;
        Vector2 screen = canvasRect.rect.size;
        float k = Mathf.Max(screen.x / 854f, screen.y / 480f);
        videoRect.sizeDelta = new Vector2(854f, 480f) * k;
    }

    float VideoLength() => video && video.length > 0 ? (float)video.length : 5f;

    void OnDestroy()
    {
        if (rt) { rt.Release(); Destroy(rt); }
    }

    // ------------------------------------------------------------------ video

    void StartVideo()
    {
        rt = new RenderTexture(854, 480, 0) { name = "MenuVideo" };
        video = gameObject.AddComponent<VideoPlayer>();
        video.playOnAwake = false;
        video.source = VideoSource.Url;
        video.url = Path.Combine(Application.streamingAssetsPath, videoFile);
        video.isLooping = false;               // plays through once, after START
        video.renderMode = VideoRenderMode.RenderTexture;
        video.targetTexture = rt;
        video.audioOutputMode = VideoAudioOutputMode.Direct;
        video.controlledAudioTrackCount = 1;
        video.EnableAudioTrack(0, true);
        video.SetDirectAudioMute(0, true);     // silent while it waits on the title frame
        video.prepareCompleted += v => v.Play();      // runs to holdTime, then Update pauses it
        video.loopPointReached += v => { if (stage == Stage.Playing) Leave(); };
        video.errorReceived += (v, msg) => { videoFailed = true; Debug.LogWarning("Menu video: " + msg); };
        video.Prepare();
    }

    // Video finished: fade to black, load the game, fade in.
    void Leave()
    {
        if (stage == Stage.Leaving) return;
        stage = Stage.Leaving;
        SceneFader.FadeToScene(gameScene);
    }

    // ------------------------------------------------------------------ buttons

    void FocusStart()
    {
        if (EventSystem.current && startButton) EventSystem.current.SetSelectedGameObject(startButton.gameObject);
    }

    // Keeps the button group inside the device safe area (notches, rounded corners, home bar).
    // Insets are in canvas units: screen pixels times canvas height / screen height.
    void ApplySafeArea()
    {
        if (!safeRect || !canvasRect || Screen.height <= 0) return;
        Rect s = Screen.safeArea;
        float k = canvasRect.rect.height / Screen.height;
        var insets = new Vector4(s.xMin * k, s.yMin * k, (Screen.width - s.xMax) * k, (Screen.height - s.yMax) * k);
        if (insets == appliedInsets) return;
        appliedInsets = insets;
        safeRect.offsetMin = new Vector2(insets.x, insets.y);
        safeRect.offsetMax = new Vector2(-insets.z, -insets.w);
    }

    void StartGame()
    {
        if (stage != Stage.Holding || SceneFader.Busy || LeaderboardPanel.IsOpen) return;
        SaveName();                                  // the run is sent under this name (RunTracker)
        stage = Stage.Playing;
        playStarted = Time.unscaledTime;
        StartCoroutine(FadeMenuAway());
        GameMusic.FadeOut();                         // the menu song gives way to the intro video's sound

        if (videoFailed || !video || !video.isPrepared) { Leave(); return; }
        video.SetDirectAudioMute(0, false);          // START was a click, so browsers allow sound
        video.Play();
    }

    void OpenBoard()
    {
        if (stage != Stage.Holding || SceneFader.Busy) return;
        SaveName();
        LeaderboardPanel.Open(FocusStart);
    }

    // ------------------------------------------------------------------ username

    InputField nameField;

    void SaveName()
    {
        if (!nameField) return;
        LeaderboardClient.PlayerName = nameField.text;              // too short / empty: keeps the old one
        nameField.text = LeaderboardClient.PlayerName;
    }

    // Glass pill: a muted "@" then the name. ASCII letters, digits, _ and . only (also what the
    // server accepts; Thai IME input doesn't work in WebGL text fields anyway). Saved on end edit.
    InputField NameField(RectTransform rt)
    {
        var bg = IgUI.Panel(rt, new Color(0, 0, 0, 0.55f), 28, raycast: true);
        var at = IgUI.Label(rt, "@", IgUI.SizeBody + 2, IgUI.TextMuted, true, TextAnchor.MiddleLeft, "At");
        ((RectTransform)at.transform).offsetMin = new Vector2(26, 0);

        var area = IgUI.Rect("Text Area", rt);
        area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one;
        area.offsetMin = new Vector2(56, 0); area.offsetMax = new Vector2(-24, 0);
        var text = Field(area, "Text", IgUI.Text, true);
        var placeholder = Field(area, "Placeholder", IgUI.TextMuted, false);
        placeholder.text = "username";

        var f = rt.gameObject.AddComponent<InputField>();
        f.targetGraphic = bg;
        f.textComponent = text;
        f.placeholder = placeholder;
        f.characterLimit = 16;
        f.lineType = InputField.LineType.SingleLine;
        f.caretColor = Color.white;
        f.selectionColor = new Color(1f, 1f, 1f, 0.25f);
        f.onValidateInput = (s, i, c) => LeaderboardClient.IsNameChar(c) ? c : '\0';
        f.text = LeaderboardClient.PlayerName;
        f.onEndEdit.AddListener(_ => SaveName());
        var c2 = f.colors; c2.highlightedColor = new Color(0.9f, 0.9f, 0.9f); c2.selectedColor = Color.white; f.colors = c2;

        // Focus ring like the buttons (keyboard / gamepad).
        var ring = rt.gameObject.AddComponent<Outline>();
        ring.effectColor = Color.white;
        ring.effectDistance = new Vector2(3, -3);
        rt.gameObject.AddComponent<MenuFocusRing>();
        return f;
    }

    static Text Field(RectTransform parent, string name, Color color, bool bold)
    {
        var rt = IgUI.Stretch(IgUI.Rect(name, parent));
        var t = rt.gameObject.AddComponent<Text>();
        t.font = bold ? IgUI.Bold : IgUI.Regular;
        t.fontSize = IgUI.SizeBody + 2;
        t.color = color;
        t.alignment = TextAnchor.MiddleLeft;
        t.supportRichText = false;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        return t;
    }

    void ExitGame()
    {
        if (stage != Stage.Holding || SceneFader.Busy) return;
        SceneFader.Quit(cutscene: false);
    }

    // The buttons fade out together; the video stays.
    IEnumerator FadeMenuAway()
    {
        var groups = new List<CanvasGroup>();
        foreach (RectTransform child in canvasRect)
        {
            if (child == videoRect) continue;
            var g = child.GetComponent<CanvasGroup>();
            if (!g) g = child.gameObject.AddComponent<CanvasGroup>();
            g.interactable = false;
            g.blocksRaycasts = false;
            groups.Add(g);
        }
        for (float t = 0; t < menuFadeTime; t += Time.unscaledDeltaTime)
        {
            foreach (var g in groups) g.alpha = 1f - t / menuFadeTime;
            yield return null;
        }
        foreach (var g in groups) g.alpha = 0f;
    }

    // ------------------------------------------------------------------ UI

    void BuildUI()
    {
        var canvasGO = new GameObject("MenuCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect = (RectTransform)canvasGO.transform;

        // Video, filling the screen (cropped, never letterboxed).
        videoRect = (RectTransform)new GameObject("Video", typeof(RectTransform)).transform;
        videoRect.SetParent(canvasRect, false);
        videoRect.anchorMin = videoRect.anchorMax = new Vector2(0.5f, 0.5f);
        var raw = videoRect.gameObject.AddComponent<RawImage>();
        raw.raycastTarget = false;
        StartCoroutine(AssignTexture(raw));

        // Safe-area root: stretches over the canvas, shrunk to the device's safe area in ApplySafeArea.
        safeRect = (RectTransform)new GameObject("SafeArea", typeof(RectTransform)).transform;
        safeRect.SetParent(canvasRect, false);
        safeRect.anchorMin = Vector2.zero; safeRect.anchorMax = Vector2.one;
        safeRect.offsetMin = safeRect.offsetMax = Vector2.zero;

        IgUI.SetFonts(font, fontBold);

        // Soft shade rising from the bottom edge so the buttons read on any video frame.
        var shade = IgUI.Rect("Shade", canvasRect);
        shade.SetSiblingIndex(videoRect.GetSiblingIndex() + 1);
        shade.anchorMin = new Vector2(0, 0); shade.anchorMax = new Vector2(1, 0); shade.pivot = new Vector2(0.5f, 0);
        shade.offsetMin = Vector2.zero; shade.offsetMax = new Vector2(0, 440);
        var si = shade.gameObject.AddComponent<Image>();
        si.sprite = IgUI.FadeUp();
        si.color = new Color(0, 0, 0, 0.7f); si.raycastTarget = false;
        shadeGroup = shade.gameObject.AddComponent<CanvasGroup>();

        // Menu stack, bottom-centre of the safe area: primary START (IG gradient) on top, secondary
        // EXIT under it. One centre line, 16 apart.
        var column = IgUI.Place(IgUI.Rect("Menu", safeRect), new Vector2(0.5f, 0), new Vector2(0, 72), new Vector2(420, 340));
        float y = 0f;
        Button exit = null;
#if !UNITY_WEBGL || UNITY_EDITOR
        exit = IgUI.Button(Item(column, "Exit", ref y, 64, 16, 360), "EXIT", IgUI.Style.Secondary, ExitGame, 26);
        exit.gameObject.AddComponent<MenuButtonMotion>();
#endif
        // LEADERBOARD: secondary, between START and EXIT.
        var board = IgUI.Button(Item(column, "Leaderboard", ref y, 64, 16, 360), "LEADERBOARD", IgUI.Style.Secondary, OpenBoard, 26);
        board.gameObject.AddComponent<MenuButtonMotion>();
        // Halo behind START: the same gradient, larger and soft, breathing (idle motion).
        var startRow = Item(column, "Start", ref y, 84, 22);
        halo = IgUI.Place(IgUI.Rect("Halo", column), new Vector2(0.5f, 0), startRow.anchoredPosition, startRow.sizeDelta);
        halo.pivot = new Vector2(0.5f, 0.5f);
        halo.SetSiblingIndex(startRow.GetSiblingIndex());
        var hi = halo.gameObject.AddComponent<Image>();
        hi.sprite = IgUI.GradientPill(); hi.type = Image.Type.Sliced; hi.pixelsPerUnitMultiplier = 68f / 84f;
        hi.color = new Color(1, 1, 1, 0.35f); hi.raycastTarget = false;
        startButton = IgUI.Button(startRow, "START", IgUI.Style.Gradient, StartGame, 36);
        startButton.gameObject.AddComponent<MenuButtonMotion>().breathe = true;

        // "@username" for the leaderboard, on top of the stack.
        nameField = NameField(Item(column, "Username", ref y, 56, 0, 360));

        // Gamepad / keyboard: straight up-down through the stack, wrapping.
        var stack = new List<Selectable> { nameField, startButton, board };
        if (exit) stack.Add(exit);
        for (int i = 0; i < stack.Count; i++)
            stack[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = stack[(i - 1 + stack.Count) % stack.Count],
                selectOnDown = stack[(i + 1) % stack.Count],
            };

        // Entrance order: top to bottom (START, then EXIT).
        entrance.Clear();
        for (int i = column.childCount - 1; i >= 0; i--)
        {
            var c = (RectTransform)column.GetChild(i);
            if (c != halo) entrance.Add(c);
        }
        StartCoroutine(Entrance());
    }

    // ------------------------------------------------------------------ motion

    readonly List<RectTransform> entrance = new List<RectTransform>();
    RectTransform halo;
    CanvasGroup shadeGroup;
    bool entered;

    [Header("Motion")]
    public float entranceDelay = 0.35f;
    public float entranceStagger = 0.09f;
    public float entranceTime = 0.5f;
    public float entranceRise = 48f;

    // A child of the column, centred, stacked upwards from the bottom (y grows as items are added).
    static RectTransform Item(RectTransform column, string name, ref float y, float height, float gapAbove, float width = 420)
    {
        var rt = IgUI.Place(IgUI.Rect(name, column), new Vector2(0.5f, 0), new Vector2(0, y + height / 2f), new Vector2(width, height));
        rt.pivot = new Vector2(0.5f, 0.5f);                 // scale motion grows from the centre
        y += height + gapAbove;
        return rt;
    }

    // Items slide up and fade in one after another; the shade fades in under them.
    IEnumerator Entrance()
    {
        var rest = new Vector2[entrance.Count];
        var groups = new CanvasGroup[entrance.Count];
        for (int i = 0; i < entrance.Count; i++)
        {
            rest[i] = entrance[i].anchoredPosition;
            groups[i] = entrance[i].gameObject.AddComponent<CanvasGroup>();
            groups[i].alpha = 0f;
            entrance[i].anchoredPosition = rest[i] - new Vector2(0, entranceRise);
        }
        if (halo) halo.gameObject.SetActive(false);
        if (shadeGroup) shadeGroup.alpha = 0f;

        float t0 = Time.unscaledTime + entranceDelay;
        float end = entranceTime + entranceStagger * (entrance.Count - 1);
        for (float e = 0; e <= end + 0.01f; e = Time.unscaledTime - t0)
        {
            if (e >= 0f)
            {
                if (shadeGroup) shadeGroup.alpha = Mathf.Clamp01(e / 0.4f);
                for (int i = 0; i < entrance.Count; i++)
                {
                    float k = Mathf.Clamp01((e - i * entranceStagger) / entranceTime);
                    entrance[i].anchoredPosition = rest[i] - new Vector2(0, entranceRise * (1f - Tween.Evaluate(Ease.OutBack, k)));
                    groups[i].alpha = Mathf.Clamp01(k * 1.6f);
                }
            }
            yield return null;
        }
        for (int i = 0; i < entrance.Count; i++) { entrance[i].anchoredPosition = rest[i]; groups[i].alpha = 1f; }
        if (shadeGroup) shadeGroup.alpha = 1f;
        if (halo) halo.gameObject.SetActive(true);
        entered = true;
    }

    // Idle: the halo behind START breathes.
    void IdleMotion()
    {
        if (!entered || stage != Stage.Holding || !halo) return;
        float b = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.2f);
        halo.localScale = new Vector3(1f + 0.06f * b, 1f + 0.22f * b, 1f);
        halo.GetComponent<Image>().color = new Color(1, 1, 1, 0.18f + 0.22f * (1f - b));
    }

    // The RawImage shows the video's RenderTexture once the video is running.
    IEnumerator AssignTexture(RawImage raw)
    {
        raw.color = Color.black;
        while (!rt) yield return null;
        raw.texture = rt;
        while (video && !video.isPlaying) yield return null;
        raw.color = Color.white;
    }
}
