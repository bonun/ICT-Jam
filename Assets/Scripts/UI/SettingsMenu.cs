using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Settings button in the top-left corner; Esc opens and closes it too.
///   Sound volume slider: AudioListener.volume (every sound), remembered between visits.
///   In a level : Retry (fade), Main Menu and Exit Game (both play the exit cutscene)
///   Main menu  : Exit Game (plain fade, no cutscene)
/// Created automatically in any scene with phones (not the main menu); no scene setup needed.
/// </summary>
public class SettingsMenu : MonoBehaviour
{
    const string VolumeKey = "settings_volume";

    public static SettingsMenu Instance { get; private set; }

    Font font;
    GameObject panel;
    Text valueText;
    bool inLevel;

    // Apply the saved volume before anything plays.
    // Also hooks scene loads, so the button appears in every scene (menu -> game).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplySavedVolume()
    {
        AudioListener.volume = SavedVolume();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => Bootstrap();

    static void Bootstrap()
    {
        if (Instance) return;
        if (FindAnyObjectByType<PhoneScreen>() == null) return;          // levels only (the menu has Start / Exit)
        new GameObject("SettingsMenu").AddComponent<SettingsMenu>();
    }

    static float SavedVolume()
    {
        try { return Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f)); } catch { return 1f; }
    }

    static void SaveVolume(float v)
    {
        try { PlayerPrefs.SetFloat(VolumeKey, v); PlayerPrefs.Save(); } catch { }
    }

    void Awake() => Instance = this;

    void Start()
    {
        var anyText = FindAnyObjectByType<Text>();
        font = anyText ? anyText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        inLevel = FindAnyObjectByType<PhoneScreen>() != null;
        BuildUI();
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !SceneFader.Busy && panel)
            Toggle();
    }

    void Retry() { panel.SetActive(false); SceneFader.FadeToScene(SceneManager.GetActiveScene().name); }
    void ToMainMenu() { panel.SetActive(false); SceneFader.CutsceneToScene(SceneFader.MenuScene); }
    void ExitGame() { panel.SetActive(false); SceneFader.Quit(cutscene: inLevel); }

    void SetVolume(float v)
    {
        AudioListener.volume = v;
        SaveVolume(v);
        if (valueText) valueText.text = Mathf.RoundToInt(v * 100f) + "%";
    }

    void Toggle()
    {
        if (SceneFader.Busy) return;
        panel.SetActive(!panel.activeSelf);
    }

    // ------------------------------------------------------------------ UI

    void BuildUI()
    {
        var canvasGO = new GameObject("SettingsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 510;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var root = (RectTransform)canvasGO.transform;

        // Button, top-left.
        var button = Box("SettingsButton", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -24), new Vector2(200, 64), new Color(0, 0, 0, 0.6f));
        button.gameObject.AddComponent<Button>().onClick.AddListener(Toggle);
        Label(button, "Settings", 26, TextAnchor.MiddleCenter);

        // Dim the game behind the open panel (and catch clicks there).
        var dim = Box("Dim", root, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.5f));
        dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;

        // Panel, centre of the screen. Level: 3 buttons; main menu: Exit only.
        var actions = inLevel
            ? new (string, UnityEngine.Events.UnityAction)[] { ("Retry", Retry), ("Main Menu", ToMainMenu), ("Exit Game", ExitGame) }
            : new (string, UnityEngine.Events.UnityAction)[] { ("Exit Game", ExitGame) };
        float height = 230 + actions.Length * 76 + 30;
        var p = Box("SettingsPanel", dim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600, height), new Color(0.06f, 0.07f, 0.1f, 0.97f));
        panel = dim.gameObject;
        dim.gameObject.AddComponent<Button>().onClick.AddListener(Toggle);          // click outside = close
        p.gameObject.AddComponent<Button>().transition = Selectable.Transition.None; // clicks on the panel stay there

        Label(Child("Title", p, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(520, 50)), "SETTINGS", 32, TextAnchor.MiddleCenter)
            .fontStyle = FontStyle.Bold;

        var close = Box("Close", p, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -16), new Vector2(56, 56), new Color(1, 1, 1, 0.12f));
        close.gameObject.AddComponent<Button>().onClick.AddListener(Toggle);
        Label(close, "X", 28, TextAnchor.MiddleCenter);

        Label(Child("VolumeLabel", p, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -96), new Vector2(300, 40)), "Sound volume", 26, TextAnchor.MiddleLeft);
        valueText = Label(Child("VolumeValue", p, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -96), new Vector2(120, 40)), "", 26, TextAnchor.MiddleRight);

        var slider = MakeSlider(Child("VolumeSlider", p, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -146), new Vector2(520, 44)));
        slider.value = AudioListener.volume;
        SetVolume(slider.value);
        slider.onValueChanged.AddListener(SetVolume);

        for (int i = 0; i < actions.Length; i++)
        {
            var (label, act) = actions[i];
            bool exit = label == "Exit Game";
            var b = Box(label, p, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -230 - i * 76), new Vector2(440, 64),
                        exit ? new Color(0.75f, 0.2f, 0.25f) : new Color(1, 1, 1, 0.14f));
            b.gameObject.AddComponent<Button>().onClick.AddListener(act);
            Label(b, label, 28, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
        }

        panel.SetActive(false);
    }

    // Track (dark), fill (white) and a round-ish handle; 0..1.
    Slider MakeSlider(RectTransform r)
    {
        var bg = Child("Background", r, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
        bg.anchorMin = new Vector2(0, 0.35f); bg.anchorMax = new Vector2(1, 0.65f); bg.offsetMin = bg.offsetMax = Vector2.zero;
        bg.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.2f);

        var fillArea = Child("Fill Area", r, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        fillArea.anchorMin = new Vector2(0, 0.35f); fillArea.anchorMax = new Vector2(1, 0.65f); fillArea.offsetMin = fillArea.offsetMax = Vector2.zero;
        var fill = Child("Fill", fillArea, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
        fill.gameObject.AddComponent<Image>().color = new Color(1f, 0.33f, 0.4f);

        var handleArea = Child("Handle Slide Area", r, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        handleArea.anchorMin = Vector2.zero; handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(16, 0); handleArea.offsetMax = new Vector2(-16, 0);
        var handle = Child("Handle", handleArea, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(32, 0));
        handle.anchorMin = new Vector2(0, 0); handle.anchorMax = new Vector2(0, 1); handle.sizeDelta = new Vector2(32, 0);
        var hi = handle.gameObject.AddComponent<Image>();
        hi.color = Color.white;

        var s = r.gameObject.AddComponent<Slider>();
        s.fillRect = fill;
        s.handleRect = handle;
        s.targetGraphic = hi;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = 0f; s.maxValue = 1f;
        return s;
    }

    RectTransform Box(string name, RectTransform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
    {
        var rt = Child(name, parent, anchor, pivot, pos, size);
        rt.gameObject.AddComponent<Image>().color = color;
        return rt;
    }

    static RectTransform Child(string name, RectTransform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    Text Label(RectTransform parent, string text, int size, TextAnchor align)
    {
        var rt = (RectTransform)new GameObject("Label", typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font; t.text = text; t.fontSize = size; t.alignment = align;
        t.color = Color.white; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
}
