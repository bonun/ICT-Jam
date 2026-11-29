using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Settings, Instagram style. A "☰ Settings" pill in the top-left HUD (Esc also opens/closes it)
/// opens a modal card over a dimmed screen:
///   header      : "Settings" + close
///   Sound volume: slider (AudioListener.volume, every sound), remembered between visits
///   Music volume: slider (GameMusic, the background song only), remembered too
///   Phone light : switch (ScreenGlow.LightOn), remembered too
///   actions     : Retry, Main Menu, Exit Game (red), as an Instagram action list.
///                 In a level Main Menu / Exit play the exit cutscene; on the menu only Exit shows.
/// Gamepad/keyboard: the slider is selected on open, up/down walks the rows (wrapping), left/right
/// moves the slider, Submit presses; focus stays inside the card. Clicking the dim area closes it.
/// Created automatically in any scene with phones; no scene setup needed.
/// </summary>
public class SettingsMenu : MonoBehaviour
{
    const string VolumeKey = "settings_volume";

    public static SettingsMenu Instance { get; private set; }

    GameObject panel;
    RectTransform card;
    Text valueText, musicText;
    Slider volume;
    Selectable first;
    bool inLevel;

    // Apply the saved volume before anything plays.
    // Also hooks scene loads, so the button appears in every scene (menu -> game).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplySavedVolume()
    {
        AudioListener.volume = SavedVolume();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) => Bootstrap();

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
        inLevel = FindAnyObjectByType<PhoneScreen>() != null;
        BuildUI();
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !SceneFader.Busy && panel)
            Toggle();
        // Keep keyboard/gamepad focus inside the open card (a click on nothing clears it).
        if (panel && panel.activeSelf && EventSystem.current)
        {
            var sel = EventSystem.current.currentSelectedGameObject;
            if (!sel || !sel.transform.IsChildOf(card)) Select(first);
        }
    }

    void Retry() { Close(); SceneFader.FadeToScene(SceneManager.GetActiveScene().name); }
    void ToMainMenu() { Close(); SceneFader.CutsceneToScene(SceneFader.MenuScene); }
    void ExitGame() { Close(); SceneFader.Quit(cutscene: inLevel); }

    void SetVolume(float v)
    {
        AudioListener.volume = v;
        SaveVolume(v);
        if (valueText) valueText.text = Mathf.RoundToInt(v * 100f) + "%";
    }

    void SetMusic(float v)
    {
        GameMusic.Volume = v;
        if (musicText) musicText.text = Mathf.RoundToInt(v * 100f) + "%";
    }

    void Toggle()
    {
        if (SceneFader.Busy) return;
        if (panel.activeSelf) Close(); else Open();
    }

    void Open()
    {
        panel.SetActive(true);
        Select(first);
        StopAllCoroutines();
        StartCoroutine(Pop());
    }

    void Close()
    {
        panel.SetActive(false);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
    }

    static void Select(Selectable s)
    {
        if (s && EventSystem.current) EventSystem.current.SetSelectedGameObject(s.gameObject);
    }

    // Card pops in (unscaled time: works during slow-mo too).
    IEnumerator Pop()
    {
        var g = card.GetComponent<CanvasGroup>();
        for (float e = 0; e < 0.18f; e += Time.unscaledDeltaTime)
        {
            float k = Tween.Evaluate(Ease.OutBack, e / 0.18f);
            card.localScale = Vector3.one * Mathf.LerpUnclamped(0.94f, 1f, k);
            g.alpha = Mathf.Clamp01(e / 0.12f);
            yield return null;
        }
        card.localScale = Vector3.one;
        g.alpha = 1f;
    }

    // ------------------------------------------------------------------ UI

    const float CardWidth = 520f, Pad = 28f, RowH = 64f, ActionH = 60f;

    void BuildUI()
    {
        var safe = IgUI.OverlayCanvas("SettingsCanvas", transform, 510, raycaster: true);
        var canvasRoot = (RectTransform)safe.parent;

        // HUD pill, top-left: ☰ Settings (same height and margin as the other HUD pills).
        var open = IgUI.Place(IgUI.Rect("SettingsButton", safe), new Vector2(0, 1),
                              new Vector2(IgUI.HudMargin, -IgUI.HudMargin), new Vector2(186, IgUI.HudHeight));
        var openImg = IgUI.Panel(open, IgUI.Glass, 28, raycast: true);
        var openBtn = open.gameObject.AddComponent<Button>();
        openBtn.targetGraphic = openImg;
        openBtn.navigation = new Navigation { mode = Navigation.Mode.None };   // HUD: mouse / Esc only
        openBtn.onClick.AddListener(Toggle);
        Hamburger(open, new Vector2(30, 0));
        var openLabel = IgUI.Label(open, "Settings", 22, IgUI.Text, true, TextAnchor.MiddleLeft);
        ((RectTransform)openLabel.transform).offsetMin = new Vector2(64, 0);

        // Dim layer over the whole screen (outside the safe area); a click on it closes.
        var dim = IgUI.Stretch(IgUI.Rect("Dim", canvasRoot));
        var dimImg = dim.gameObject.AddComponent<Image>();
        dimImg.color = new Color(0, 0, 0, 0.6f);
        var dimBtn = dim.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        dimBtn.onClick.AddListener(Close);
        panel = dim.gameObject;

        // The card.
        card = IgUI.Place(IgUI.Rect("SettingsCard", dim), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CardWidth, 0));
        IgUI.Panel(card, IgUI.Surface, 24, raycast: true);
        card.gameObject.AddComponent<CanvasGroup>();
        var cardBtn = card.gameObject.AddComponent<Button>();                 // clicks on the card stay there
        cardBtn.transition = Selectable.Transition.None;
        cardBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        var col = card.gameObject.AddComponent<VerticalLayoutGroup>();
        col.childControlWidth = col.childControlHeight = true;
        col.childForceExpandWidth = true; col.childForceExpandHeight = false;
        col.padding = new RectOffset(0, 0, 0, 8);
        var fit = card.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Header: title centred, close on the right.
        var header = Row(card, "Header", 64);
        IgUI.Label(header, "Settings", IgUI.SizeTitle - 4, IgUI.Text, true);
        var close = IgUI.Place(IgUI.Rect("Close", header), new Vector2(1, 0.5f), new Vector2(-12, 0), new Vector2(48, 48));
        var closeImg = IgUI.Panel(close, new Color(1, 1, 1, 0.001f), 24, raycast: true);
        var closeBtn = close.gameObject.AddComponent<Button>();
        closeBtn.targetGraphic = closeImg;
        var cc = closeBtn.colors; cc.highlightedColor = new Color(1, 1, 1, 0.1f); cc.selectedColor = new Color(1, 1, 1, 0.1f); closeBtn.colors = cc;
        closeBtn.onClick.AddListener(Close);
        CloseGlyph(close);
        Separator(card);

        // Sound volume: label + value on one line, the slider under it.
        var vol = Row(card, "Volume", 104);
        var vl = IgUI.Label(vol, "Sound volume", IgUI.SizeBody, IgUI.Text, false, TextAnchor.UpperLeft);
        Inset((RectTransform)vl.transform, Pad, 20);
        valueText = IgUI.Label(vol, "", IgUI.SizeBody, IgUI.TextMuted, false, TextAnchor.UpperRight);
        Inset((RectTransform)valueText.transform, Pad, 20);
        var sliderRt = IgUI.Rect("Slider", vol);
        sliderRt.anchorMin = new Vector2(0, 0); sliderRt.anchorMax = new Vector2(1, 0); sliderRt.pivot = new Vector2(0.5f, 0);
        sliderRt.offsetMin = new Vector2(Pad, 18); sliderRt.offsetMax = new Vector2(-Pad, 50);
        volume = MakeSlider(sliderRt);
        volume.value = AudioListener.volume;
        SetVolume(volume.value);
        volume.onValueChanged.AddListener(SetVolume);

        // Music volume: the background song only (GameMusic), same layout.
        var mus = Row(card, "Music", 104);
        var ml = IgUI.Label(mus, "Music volume", IgUI.SizeBody, IgUI.Text, false, TextAnchor.UpperLeft);
        Inset((RectTransform)ml.transform, Pad, 20);
        musicText = IgUI.Label(mus, "", IgUI.SizeBody, IgUI.TextMuted, false, TextAnchor.UpperRight);
        Inset((RectTransform)musicText.transform, Pad, 20);
        var musicRt = IgUI.Rect("Slider", mus);
        musicRt.anchorMin = new Vector2(0, 0); musicRt.anchorMax = new Vector2(1, 0); musicRt.pivot = new Vector2(0.5f, 0);
        musicRt.offsetMin = new Vector2(Pad, 18); musicRt.offsetMax = new Vector2(-Pad, 50);
        var music = MakeSlider(musicRt);
        music.value = GameMusic.Volume;
        SetMusic(music.value);
        music.onValueChanged.AddListener(SetMusic);

        // Phone light: label left, Instagram switch right.
        var light = Row(card, "PhoneLight", RowH);
        var ll = IgUI.Label(light, "Phone light", IgUI.SizeBody, IgUI.Text, false, TextAnchor.MiddleLeft);
        Inset((RectTransform)ll.transform, Pad, 0);
        var sw = MakeSwitch(light, ScreenGlow.LightOn, on => ScreenGlow.LightOn = on);
        Separator(card);

        // Actions, Instagram action-list style: centred text rows, destructive one in red.
        var actions = new System.Collections.Generic.List<Selectable> { volume, music, sw };
        if (inLevel)
        {
            actions.Add(IgUI.Button(Row(card, "Retry", ActionH), "Retry", IgUI.Style.Plain, Retry, IgUI.SizeBody));
            Separator(card);
            actions.Add(IgUI.Button(Row(card, "MainMenu", ActionH), "Main Menu", IgUI.Style.Plain, ToMainMenu, IgUI.SizeBody));
            Separator(card);
        }
        actions.Add(IgUI.Button(Row(card, "ExitGame", ActionH), "Exit Game", IgUI.Style.Destructive, ExitGame, IgUI.SizeBody));
        actions.Add(closeBtn);

        // Up/down walks the list and wraps (the close button sits between the last row and the slider).
        for (int i = 0; i < actions.Count; i++)
        {
            var nav = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = actions[(i - 1 + actions.Count) % actions.Count],
                selectOnDown = actions[(i + 1) % actions.Count],
            };
            actions[i].navigation = nav;
        }
        first = volume;
        panel.SetActive(false);
    }

    // Fixed-height full-width row in the card.
    static RectTransform Row(RectTransform parent, string name, float height)
    {
        var rt = IgUI.Rect(name, parent);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = height;
        return rt;
    }

    static void Separator(RectTransform parent)
    {
        var rt = Row(parent, "Separator", 1.5f);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = IgUI.Separator; img.raycastTarget = false;
    }

    static void Inset(RectTransform rt, float x, float top)
    {
        rt.offsetMin = new Vector2(x, 0);
        rt.offsetMax = new Vector2(-x, -top);
    }

    // ☰ : three rounded bars (Instagram's menu icon).
    static void Hamburger(RectTransform parent, Vector2 centre)
    {
        for (int i = -1; i <= 1; i++)
        {
            var bar = IgUI.Place(IgUI.Rect("Bar", parent), new Vector2(0, 0.5f), centre + new Vector2(-11, i * 7.5f), new Vector2(22, 3.5f));
            bar.pivot = new Vector2(0, 0.5f);
            IgUI.Panel(bar, IgUI.Text, 2);
        }
    }

    // ✕ : two crossed rounded bars.
    static void CloseGlyph(RectTransform parent)
    {
        foreach (float a in new[] { 45f, -45f })
        {
            var bar = IgUI.Place(IgUI.Rect("Cross", parent), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 3));
            bar.localRotation = Quaternion.Euler(0, 0, a);
            IgUI.Panel(bar, IgUI.Text, 2);
        }
    }

    // Instagram-ish slider: thin dark track, white fill, white round knob.
    static Slider MakeSlider(RectTransform r)
    {
        var bg = IgUI.Rect("Track", r);
        bg.anchorMin = new Vector2(0, 0.5f); bg.anchorMax = new Vector2(1, 0.5f);
        bg.sizeDelta = new Vector2(0, 6);
        IgUI.Panel(bg, IgUI.SurfaceHi, 3);

        var fillArea = IgUI.Rect("Fill Area", r);
        fillArea.anchorMin = new Vector2(0, 0.5f); fillArea.anchorMax = new Vector2(1, 0.5f);
        fillArea.sizeDelta = new Vector2(0, 6);
        var fill = IgUI.Rect("Fill", fillArea);
        fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        IgUI.Panel(fill, IgUI.Text, 3);

        // The Slider stretches the handle over the slide area's full height, so the area itself is
        // knob-sized (20 tall), centred on the track, inset half a knob at each end.
        const float knob = 20f;
        var handleArea = IgUI.Rect("Handle Slide Area", r);
        handleArea.anchorMin = new Vector2(0, 0.5f); handleArea.anchorMax = new Vector2(1, 0.5f);
        handleArea.sizeDelta = new Vector2(-knob, knob);
        var handle = IgUI.Rect("Handle", handleArea);
        handle.sizeDelta = new Vector2(knob, 0);
        var hi = IgUI.Panel(handle, Color.white, (int)(knob / 2), raycast: true);
        var ring = handle.gameObject.AddComponent<Outline>();            // focus ring on the knob
        ring.effectColor = IgUI.Blue; ring.effectDistance = new Vector2(2, -2);
        ring.enabled = false;

        // Invisible hit area over the whole row height: click or drag anywhere on the track.
        var hit = r.gameObject.AddComponent<Image>();
        hit.color = new Color(1, 1, 1, 0.001f);

        var s = r.gameObject.AddComponent<Slider>();
        s.fillRect = fill;
        s.handleRect = handle;
        s.targetGraphic = hi;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = 0f; s.maxValue = 1f;
        r.gameObject.AddComponent<FocusRing>().ring = ring;
        return s;
    }

    // Instagram switch: blue track when on, dark when off; white knob slides. Submit/click toggles.
    static Button MakeSwitch(RectTransform row, bool startOn, System.Action<bool> onChange)
    {
        var r = IgUI.Place(IgUI.Rect("Switch", row), new Vector2(1, 0.5f), new Vector2(-Pad, 0), new Vector2(56, 32));
        var track = IgUI.Panel(r, IgUI.SurfaceHi, 16, raycast: true);
        var knob = IgUI.Place(IgUI.Rect("Knob", r), new Vector2(0, 0.5f), Vector2.zero, new Vector2(26, 26));
        knob.pivot = new Vector2(0.5f, 0.5f);
        IgUI.Panel(knob, Color.white, 13);
        var ring = r.gameObject.AddComponent<Outline>();
        ring.effectColor = Color.white; ring.effectDistance = new Vector2(3, -3);
        r.gameObject.AddComponent<MenuFocusRing>();

        bool on = startOn;
        void Show()
        {
            track.color = on ? IgUI.Blue : IgUI.SurfaceHi;
            knob.anchoredPosition = new Vector2(on ? 56 - 16 : 16, 0);
        }
        Show();

        var b = r.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => { on = !on; Show(); onChange(on); Tween.PunchScale(knob, 0.2f, 0.15f, true); });
        return b;
    }

    /// <summary>Shows a ring while this Selectable has keyboard/gamepad focus.</summary>
    class FocusRing : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        public Outline ring;
        public void OnSelect(BaseEventData e) { if (ring) ring.enabled = true; }
        public void OnDeselect(BaseEventData e) { if (ring) ring.enabled = false; }
    }
}
