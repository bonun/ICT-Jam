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
/// The last level ends the leaderboard run (RunTracker.Finish) and instead shows the results:
/// the run's scrolls counting up, the rank on the online board, and
///   Leaderboard / Play again (a new run from Level 1) / Main Menu.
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

    void Cleared()
    {
        // The last level (nothing after it in the build order): the run is over. Its scrolls go
        // to the leaderboard and the results card shows the count, the rank and the board.
        if (NextLevel() == null) StartCoroutine(Results());
        else StartCoroutine(Show());
    }

    Text scoreText, rankText;

    // Results: the count rolls up Balatro-style (ticks climbing in pitch), then the rank stamps in
    // once the server has answered. Leaderboard / Play again / Main Menu; no auto-exit.
    IEnumerator Results()
    {
        if (bar) yield break;
#if UNITY_EDITOR || DEBUG
        shown = true;
#endif
        bool hadRun = RunTracker.Active;
        int final = hadRun ? RunTracker.Scrolls : (ScrollCounter.Instance ? ScrollCounter.Instance.Session : 0);
        LeaderboardClient.Board after = null;
        bool answered = !hadRun || !LeaderboardClient.Configured;
        RunTracker.Finish(b => { after = b; answered = true; });

        yield return new WaitForSecondsRealtime(showDelay);
        if (bar) yield break;
        Build(final: true);
        scoreText.text = "0";
        yield return SlideIn();

        // Count up.
        float dur = Mathf.Clamp(final / 120f, 0.6f, 1.6f);
        int lastShown = -1;
        float lastTick = -1f;
        for (float t = 0; t < dur; t += Time.unscaledDeltaTime)
        {
            float k = Tween.Evaluate(Ease.OutCubic, t / dur);
            int v = Mathf.RoundToInt(final * k);
            if (v != lastShown)
            {
                lastShown = v;
                scoreText.text = v.ToString("N0");
                if (Time.unscaledTime - lastTick > 0.045f)
                {
                    lastTick = Time.unscaledTime;
                    Sfx.Play("tick", 0.8f + 0.7f * k, 0.5f);
                    Tween.PunchScale(scoreText.transform, 0.06f, 0.08f, true);
                }
            }
            yield return null;
        }
        scoreText.text = final.ToString("N0");
        Tween.PunchScale(scoreText.transform, 0.3f, 0.35f, true);
        Sfx.Play("chime", 1.2f, 0.8f);
        var space = (RectTransform)bar.parent;
        for (int c = 0; c < 10; c++)
            LineFx.Throw(space, scoreText.transform.position, c % 2 == 0 ? LineFx.Kind.Star : LineFx.Kind.Spark,
                         Random.insideUnitCircle.normalized * Random.Range(260f, 520f) + Vector2.up * 260f,
                         Random.Range(32f, 50f), 0.6f, null, true);

        // Rank.
        if (!LeaderboardClient.Configured) { rankText.text = "Offline: this score was not sent"; yield break; }
        if (!hadRun) { rankText.text = "Start from the main menu to get on the board"; yield break; }
        rankText.text = "Sending...";
        for (float w = 0; !answered && w < 10f; w += Time.unscaledDeltaTime) yield return null;
        if (after == null || after.me == null || after.me.rank <= 0) { rankText.text = "Couldn't reach the leaderboard"; yield break; }
        rankText.text = after.me.scrolls <= final
            ? $"Rank #{after.me.rank} of {after.finished}  ·  @{LeaderboardClient.PlayerName}"
            : $"Your best is still {after.me.scrolls:N0} (#{after.me.rank} of {after.finished})";
        rankText.color = after.me.scrolls <= final ? IgUI.Text : IgUI.TextMuted;
        Tween.PunchScale(rankText.transform, 0.25f, 0.3f, true);
        Sfx.Play("pop", 1.1f, 0.7f);
    }

    IEnumerator SlideIn()
    {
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
        Focus();
    }

    void Focus()
    {
        if (firstButton && UnityEngine.EventSystems.EventSystem.current)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(firstButton.gameObject);
    }

    /// <summary>Scene at build index 1: the first level (a new run starts there).</summary>
    static string FirstLevel() =>
        System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(1));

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
        yield return SlideIn();                            // slide up + fade in
    }

    // Instagram look, like the main menu and Settings: a dark rounded card with
    //   Next Level = the gradient pill (same as START), Retry = white text row,
    //   Main Menu = red text row (same as Exit Game).
    void Build(bool final = false)
    {
        var safe = IgUI.OverlayCanvas("LevelEndCanvas", transform, 505, raycaster: true);   // over the game, under Settings

        bar = IgUI.Place(IgUI.Rect("Options", safe), new Vector2(0.5f, 0), new Vector2(0, 48), new Vector2(1000, final ? 360 : 180));
        IgUI.Panel(bar, IgUI.Surface, 24, raycast: true);
        group = bar.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = group.blocksRaycasts = false;

        var titleRt = IgUI.Place(IgUI.Rect("Title", bar), new Vector2(0.5f, 1), new Vector2(0, -22), new Vector2(940, 48));
        IgUI.Label(titleRt, final ? "All levels complete!" : "Level complete!", IgUI.SizeTitle - 2, IgUI.Text, true);

        if (final) { BuildResults(); return; }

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

    // Last level: the run's scrolls (big, the score), the rank line, then
    //   Leaderboard = gradient pill, Play again = white row (a new run from Level 1), Main Menu = red row.
    void BuildResults()
    {
        var sub = IgUI.Place(IgUI.Rect("Unit", bar), new Vector2(0.5f, 1), new Vector2(0, -74), new Vector2(940, 30));
        IgUI.Label(sub, "scrolls this run", IgUI.SizeCaption, IgUI.TextMuted, false);
        var score = IgUI.Place(IgUI.Rect("Score", bar), new Vector2(0.5f, 1), new Vector2(0, -108), new Vector2(940, 90));
        score.pivot = new Vector2(0.5f, 0.5f);
        score.anchoredPosition = new Vector2(0, -153);
        scoreText = IgUI.Label(score, "0", 76, IgUI.Text, true);
        var rank = IgUI.Place(IgUI.Rect("Rank", bar), new Vector2(0.5f, 1), new Vector2(0, -206), new Vector2(940, 36));
        rank.pivot = new Vector2(0.5f, 0.5f);
        rank.anchoredPosition = new Vector2(0, -224);
        rankText = IgUI.Label(rank, "", IgUI.SizeBody, IgUI.TextMuted, true);

        var board = IgUI.Button(Slot(bar, "Leaderboard", 0), "Leaderboard", IgUI.Style.Gradient,
                                () => { if (!SceneFader.Busy) LeaderboardPanel.Open(Focus); }, IgUI.SizeButton - 2);
        board.gameObject.AddComponent<MenuButtonMotion>().breathe = true;
        var again = IgUI.Button(Slot(bar, "PlayAgain", 1), "Play again", IgUI.Style.Plain,
                                () => { if (!SceneFader.Busy) SceneFader.FadeToScene(FirstLevel()); }, IgUI.SizeButton - 2);
        var menu = IgUI.Button(Slot(bar, "MainMenu", 2), "Main Menu", IgUI.Style.Destructive,
                               () => { if (!SceneFader.Busy) SceneFader.CutsceneToScene(SceneFader.MenuScene); }, IgUI.SizeButton - 2);
        foreach (var b in new Selectable[] { again, menu }) b.gameObject.AddComponent<MenuButtonMotion>();

        var row = new Selectable[] { board, again, menu };
        for (int i = 0; i < row.Length; i++)
            row[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = row[(i - 1 + row.Length) % row.Length],
                selectOnRight = row[(i + 1) % row.Length],
            };
        firstButton = board;
    }

    // One of three button slots along the bottom of the card.
    static RectTransform Slot(RectTransform card, string name, int i)
    {
        var rt = IgUI.Place(IgUI.Rect(name, card), new Vector2(0.5f, 0), new Vector2(-310 + i * 310, 30), new Vector2(280, 68));
        return rt;
    }
}
