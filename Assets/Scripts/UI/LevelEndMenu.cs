using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// When every feed is fixed (LevelProgress.onLevelClear), after the clear banner has played,
/// three options slide up at the bottom of the screen:
///   Next Level : the next scene in the build order (greyed out "coming soon" if there is none)
///   Retry      : this level again (fade)
///   Main Menu  : back to the menu with the exit cutscene
/// Created automatically in any scene with a LevelProgress; no scene setup needed.
/// </summary>
public class LevelEndMenu : MonoBehaviour
{
    public float showDelay = 3.2f;            // after the clear banner and its confetti

    static LevelEndMenu instance;
    Font font;
    RectTransform bar;
    CanvasGroup group;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (instance || FindAnyObjectByType<LevelProgress>() == null) return;
        instance = new GameObject("LevelEndMenu").AddComponent<LevelEndMenu>();
    }

    void Start()
    {
        var anyText = FindAnyObjectByType<Text>();
        font = anyText ? anyText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var progress = LevelProgress.Instance ? LevelProgress.Instance : FindAnyObjectByType<LevelProgress>();
        if (progress) progress.onLevelClear.AddListener(() => StartCoroutine(Show()));
    }

#if UNITY_EDITOR || DEBUG
    // Dev shortcut: F9 shows the level-complete options right away (no need to solve every feed).
    bool shown;
    void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (!shown && kb != null && kb.f9Key.wasPressedThisFrame) { showDelay = 0f; StartCoroutine(Show()); }
    }
#endif

    /// <summary>Scene after this one in the build order, or null (the menu doesn't count).</summary>
    static string NextLevel()
    {
        int next = SceneManager.GetActiveScene().buildIndex + 1;
        if (next <= 0 || next >= SceneManager.sceneCountInBuildSettings) return null;
        string name = System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(next));
        return name == SceneFader.MenuScene ? null : name;
    }

    IEnumerator Show()
    {
        if (bar) yield break;                              // already showing
#if UNITY_EDITOR || DEBUG
        shown = true;
#endif
        yield return new WaitForSecondsRealtime(showDelay);
        if (bar) yield break;
        Build();
        // Slide up + fade in.
        Vector2 to = bar.anchoredPosition, from = to - new Vector2(0, 80);
        for (float t = 0; t < 0.35f; t += Time.unscaledDeltaTime)
        {
            float k = Tween.Evaluate(Ease.OutBack, t / 0.35f);
            bar.anchoredPosition = Vector2.LerpUnclamped(from, to, k);
            group.alpha = Mathf.Clamp01(t / 0.2f);
            yield return null;
        }
        bar.anchoredPosition = to;
        group.alpha = 1f;
        group.interactable = group.blocksRaycasts = true;
    }

    void Build()
    {
        var canvasGO = new GameObject("LevelEndCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 505;                         // over the game, under Settings
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var root = (RectTransform)canvasGO.transform;

        bar = (RectTransform)new GameObject("Options", typeof(RectTransform)).transform;
        bar.SetParent(root, false);
        bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0);
        bar.pivot = new Vector2(0.5f, 0);
        bar.anchoredPosition = new Vector2(0, 48);
        bar.sizeDelta = new Vector2(1060, 150);
        bar.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.07f, 0.1f, 0.92f);
        group = bar.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = group.blocksRaycasts = false;

        var title = Label(Child("Title", bar, new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(1000, 40)), "LEVEL COMPLETE!", 28);
        title.fontStyle = FontStyle.Bold;
        title.color = new Color(1f, 0.85f, 0.3f);

        string next = NextLevel();
        AddButton(0, next != null ? "Next Level" : "Next Level (soon)", new Color(1f, 0.33f, 0.4f),
                  next != null ? (UnityEngine.Events.UnityAction)(() => SceneFader.FadeToScene(next)) : null);
        AddButton(1, "Retry", new Color(1, 1, 1, 0.16f), () => SceneFader.FadeToScene(SceneManager.GetActiveScene().name));
        AddButton(2, "Main Menu", new Color(1, 1, 1, 0.16f), () => SceneFader.CutsceneToScene(SceneFader.MenuScene));
    }

    void AddButton(int i, string label, Color color, UnityEngine.Events.UnityAction action)
    {
        var r = Child(label, bar, new Vector2(0.5f, 0), new Vector2(-340 + i * 340, 22), new Vector2(310, 70));
        r.pivot = new Vector2(0.5f, 0);
        var img = r.gameObject.AddComponent<Image>();
        img.color = color;
        var b = r.gameObject.AddComponent<Button>();
        var t = Label(r, label, 28);
        t.fontStyle = FontStyle.Bold;
        if (action != null) b.onClick.AddListener(() => { if (!SceneFader.Busy) action(); });
        else { b.interactable = false; img.color = new Color(1, 1, 1, 0.06f); t.color = new Color(1, 1, 1, 0.4f); }
    }

    static RectTransform Child(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = new Vector2(0.5f, anchor.y);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        return r;
    }

    Text Label(RectTransform parent, string s, int size)
    {
        var r = (RectTransform)new GameObject("Label", typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        var t = r.gameObject.AddComponent<Text>();
        t.font = font; t.text = s; t.fontSize = size; t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
}
