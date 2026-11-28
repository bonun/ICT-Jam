using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Main menu over the intro video, which waits frozen on the "Huss Huss Huss" phone screen.
/// Two buttons:
///   START : the buttons fade away, the video plays on once to its end (with sound), then the
///           screen fades to black, the game loads and fades in (SceneFader). Enter does the same.
///   EXIT  : fade to black and quit (no cutscene). In WebGL a page can't close itself, so
///           there EXIT is hidden.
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
    RectTransform videoRect, canvasRect;

    void Start()
    {
        if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (!fontBold) fontBold = font;
        BuildUI();
        StartVideo();
    }

    void Update()
    {
        if (video)
        {
            video.SetDirectAudioVolume(0, videoVolume * AudioListener.volume);
            // Freeze on the "Huss Huss Huss" screen until START.
            if (stage == Stage.Holding && video.isPlaying && video.time >= holdTime) video.Pause();
        }
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (stage == Stage.Holding && kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            StartGame();
        // Safety net: if the video never reports its end, go on anyway.
        if (stage == Stage.Playing && Time.unscaledTime - playStarted > VideoLength() + 2f) Leave();
    }

    // Cover the screen with the video, keeping its 854:480 shape (crops the long side).
    void LateUpdate()
    {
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

    void StartGame()
    {
        if (stage != Stage.Holding || SceneFader.Busy) return;
        stage = Stage.Playing;
        playStarted = Time.unscaledTime;
        StartCoroutine(FadeMenuAway());

        if (videoFailed || !video || !video.isPrepared) { Leave(); return; }
        video.SetDirectAudioMute(0, false);          // START was a click, so browsers allow sound
        video.Play();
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

        // START and EXIT, beside the phone in the video (left side).
        var buttons = (RectTransform)new GameObject("Buttons", typeof(RectTransform)).transform;
        buttons.SetParent(canvasRect, false);
        buttons.anchorMin = buttons.anchorMax = new Vector2(0, 0.5f);
        buttons.pivot = new Vector2(0, 0.5f);
        buttons.anchoredPosition = new Vector2(160, -40);
        buttons.sizeDelta = new Vector2(380, 200);

        MakeButton(buttons, "Start", "START", new Vector2(0, 50), new Vector2(380, 96), new Color(1f, 0.33f, 0.4f), 44, StartGame);
#if !UNITY_WEBGL || UNITY_EDITOR
        MakeButton(buttons, "Exit", "EXIT", new Vector2(0, -60), new Vector2(380, 76), new Color(0, 0, 0, 0.65f), 34, ExitGame);
#endif
    }

    void MakeButton(RectTransform parent, string name, string label, Vector2 pos, Vector2 size, Color color, int fontSize, UnityEngine.Events.UnityAction onClick)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0, 0.5f);
        r.pivot = new Vector2(0, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        r.gameObject.AddComponent<Image>().color = color;
        r.gameObject.AddComponent<Button>().onClick.AddListener(onClick);

        var lr = (RectTransform)new GameObject("Label", typeof(RectTransform)).transform;
        lr.SetParent(r, false);
        lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one;
        lr.offsetMin = lr.offsetMax = Vector2.zero;
        var t = lr.gameObject.AddComponent<Text>();
        t.font = fontBold; t.text = label; t.fontSize = fontSize; t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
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
