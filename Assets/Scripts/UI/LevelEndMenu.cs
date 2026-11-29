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
/// The last level instead shows "ALL LEVELS COMPLETE!" with a countdown and, 5 s after the clear,
/// exits the game like Settings > Exit Game (exit cutscene, then quit; WebGL: back to the menu).
/// Created automatically in any scene with a LevelProgress; no scene setup needed.
/// </summary>
public class LevelEndMenu : MonoBehaviour
{
    public float showDelay = 3.2f;            // after the clear banner and its confetti

    static LevelEndMenu instance;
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
        var progress = LevelProgress.Instance ? LevelProgress.Instance : FindAnyObjectByType<LevelProgress>();
        if (progress) progress.onLevelClear.AddListener(Cleared);
    }

    public float autoExitDelay = 5f;          // last level: seconds from the clear to the exit

    void Cleared()
    {
        // The last level (nothing after it in the build order): no options, the game ends by
        // itself 5 s later, the same way as Settings > Exit Game (exit cutscene, then quit).
        if (NextLevel() == null) StartCoroutine(AutoExit());
        else StartCoroutine(Show());
    }

    IEnumerator AutoExit()
    {
        if (bar) yield break;
#if UNITY_EDITOR || DEBUG
        shown = true;
#endif
        BuildFinal();
        Vector2 to = bar.anchoredPosition, from = to - new Vector2(0, 80);
        float start = Time.unscaledTime;
        for (float left = autoExitDelay; left > 0f; left = autoExitDelay - (Time.unscaledTime - start))
        {
            float t = Time.unscaledTime - start - 1.2f;        // slides up after the clear banner
            if (t >= 0f)
            {
                float k = Tween.Evaluate(Ease.OutBack, Mathf.Clamp01(t / 0.35f));
                bar.anchoredPosition = Vector2.LerpUnclamped(from, to, k);
                group.alpha = Mathf.Clamp01(t / 0.2f);
            }
            else bar.anchoredPosition = from;
            countdown.text = $"Closing the game in {Mathf.CeilToInt(left)}...";
            yield return null;
        }
        if (!SceneFader.Busy) SceneFader.Quit(cutscene: true);
    }

    Text countdown;

    void BuildFinal()
    {
        Build(final: true);
    }

#if UNITY_EDITOR || DEBUG
    // Dev shortcut: F9 shows the level-complete options right away (no need to solve every feed).
    bool shown;
    void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (!shown && kb != null && kb.f9Key.wasPressedThisFrame) { showDelay = 0f; Cleared(); }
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
        if (firstButton && UnityEngine.EventSystems.EventSystem.current)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(firstButton.gameObject);
    }

    // Instagram look, like the main menu and Settings: a dark rounded card with
    //   Next Level = the gradient pill (same as START), Retry = white text row,
    //   Main Menu = red text row (same as Exit Game).
    void Build(bool final = false)
    {
        var safe = IgUI.OverlayCanvas("LevelEndCanvas", transform, 505, raycaster: true);   // over the game, under Settings

        bar = IgUI.Place(IgUI.Rect("Options", safe), new Vector2(0.5f, 0), new Vector2(0, 48), new Vector2(1000, 180));
        IgUI.Panel(bar, IgUI.Surface, 24, raycast: true);
        group = bar.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = group.blocksRaycasts = false;

        var titleRt = IgUI.Place(IgUI.Rect("Title", bar), new Vector2(0.5f, 1), new Vector2(0, -22), new Vector2(940, 48));
        IgUI.Label(titleRt, final ? "All levels complete!" : "Level complete!", IgUI.SizeTitle - 2, IgUI.Text, true);

        if (final)
        {
            // Last level: just the countdown to the automatic exit.
            var cd = IgUI.Place(IgUI.Rect("Countdown", bar), new Vector2(0.5f, 0), new Vector2(0, 44), new Vector2(940, 50));
            countdown = IgUI.Label(cd, "", IgUI.SizeBody, IgUI.TextMuted, false);
            return;
        }

        string next = NextLevel();
        var nextRt = Slot(bar, "NextLevel", 0);
        Button nextBtn;
        if (next != null)
        {
            nextBtn = IgUI.Button(nextRt, "Next Level", IgUI.Style.Gradient, () => { if (!SceneFader.Busy) SceneFader.FadeToScene(next); }, IgUI.SizeButton - 2);
            nextBtn.gameObject.AddComponent<MenuButtonMotion>().breathe = true;
        }
        else
        {
            nextBtn = IgUI.Button(nextRt, "Next Level (soon)", IgUI.Style.Secondary, null, IgUI.SizeBody);
            nextBtn.interactable = false;
        }
        var retry = IgUI.Button(Slot(bar, "Retry", 1), "Retry", IgUI.Style.Plain,
                                () => { if (!SceneFader.Busy) SceneFader.FadeToScene(SceneManager.GetActiveScene().name); }, IgUI.SizeButton - 2);
        var menu = IgUI.Button(Slot(bar, "MainMenu", 2), "Main Menu", IgUI.Style.Destructive,
                               () => { if (!SceneFader.Busy) SceneFader.CutsceneToScene(SceneFader.MenuScene); }, IgUI.SizeButton - 2);
        foreach (var b in new Selectable[] { retry, menu }) b.gameObject.AddComponent<MenuButtonMotion>();

        // Keyboard / gamepad: left/right walks the row (wrapping), Next Level selected first.
        var row = new System.Collections.Generic.List<Selectable>();
        if (nextBtn.interactable) row.Add(nextBtn);
        row.Add(retry); row.Add(menu);
        for (int i = 0; i < row.Count; i++)
            row[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = row[(i - 1 + row.Count) % row.Count],
                selectOnRight = row[(i + 1) % row.Count],
            };
        firstButton = row[0];
    }

    Selectable firstButton;

    // One of three button slots along the bottom of the card.
    static RectTransform Slot(RectTransform card, string name, int i)
    {
        var rt = IgUI.Place(IgUI.Rect(name, card), new Vector2(0.5f, 0), new Vector2(-310 + i * 310, 30), new Vector2(280, 68));
        return rt;
    }
}
