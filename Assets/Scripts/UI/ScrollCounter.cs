using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// "N scrolls" counter in the top-right corner of a level: counts every page change on every
/// phone (both directions).
///   During a leaderboard run (RunTracker) it shows the run's count: that is the score.
///   Otherwise the lifetime total (kept in PlayerPrefs, carries over between plays).
/// The number rolls up like an odometer and pops on each scroll. Under it, once the online board
/// has answered, a "● LIVE #4" chip shows where this run currently places.
/// Scroll streaks, milestones and overtakes (the juice) are in ScrollStreak.
/// Created automatically in any scene with phones; no scene setup needed.
/// </summary>
public class ScrollCounter : MonoBehaviour
{
    const string TotalKey = "reel_scrolls_total";

    public static ScrollCounter Instance { get; private set; }
    /// <summary>Every scroll, with the phone it happened on (after the counts went up).</summary>
    public static event Action<PhoneScreen> Scrolled;

    public int Total { get; private set; }
    public int Session { get; private set; }
    /// <summary>The number the pill shows: the run's count during a run, else the lifetime total.</summary>
    public int Shown => RunTracker.Active ? RunTracker.Scrolls : Total;

    public RectTransform Pill { get; private set; }
    public RectTransform Hud { get; private set; }

    Text counterText, rankText;
    RectTransform rankChip;
    CanvasGroup rankGroup;
    float displayed;
    int shownRank;

    // On every scene load (the level is entered from the main menu, not only at start-up).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (Instance || FindAnyObjectByType<PhoneScreen>() == null) return;
        new GameObject("ScrollCounter").AddComponent<ScrollCounter>();
    }

    void Awake()
    {
        Instance = this;
        try { Total = PlayerPrefs.GetInt(TotalKey, 0); } catch { Total = 0; }
    }

    void Start()
    {
        foreach (var s in FindObjectsByType<PhoneScreen>(FindObjectsInactive.Include))
        {
            var phone = s;
            s.onPageChanged.AddListener(_ => OnScrolled(phone));
        }
        BuildUI();
        displayed = Shown;
        counterText.text = FeedLayout.FormatCount(Shown);
        gameObject.AddComponent<ScrollStreak>();
    }

    void OnScrolled(PhoneScreen phone)
    {
        Total++;
        Session++;
        try { PlayerPrefs.SetInt(TotalKey, Total); } catch { }       // saved to disk on scene change / quit
        RunTracker.CountScroll();
        Scrolled?.Invoke(phone);
        UpdateText();
    }

    void OnDestroy()
    {
        try { PlayerPrefs.Save(); } catch { }
        if (Instance == this) Instance = null;
    }

    // Odometer: the number rolls from what it shows to the new count (a flick through several posts
    // spins it), plus a little pop, like a like count ticking up.
    void UpdateText()
    {
        if (!counterText) return;
        float from = displayed;
        int to = Shown;
        Tween.To(this, "count", from, to, 0.22f, v =>
        {
            displayed = v;
            if (counterText) counterText.text = FeedLayout.FormatCount(Mathf.RoundToInt(v));
        }, Ease.OutCubic, true);
        if (Session > 0) Tween.PunchScale(counterText.transform, 0.18f, 0.2f, true);
    }

    void Update()
    {
        // Live rank chip: appears with the first board answer, punches when the rank changes.
        int rank = RunTracker.Active && LeaderboardClient.Configured ? RunTracker.LiveRank : 0;
        if (!rankChip) return;
        float want = rank > 0 ? 1f : 0f;
        rankGroup.alpha = Mathf.MoveTowards(rankGroup.alpha, want, Time.unscaledDeltaTime * 5f);
        if (rank > 0 && rank != shownRank)
        {
            if (shownRank > 0) Tween.PunchScale(rankChip, rank < shownRank ? 0.3f : 0.12f, 0.3f, true);
            shownRank = rank;
            rankText.text = rank > 50 ? "50+" : "#" + rank;
        }
    }

    // Top-right HUD pill, Instagram profile-stat style: the number is the content (bold, white),
    // "scrolls" is its muted label. Display only: never blocks the phones.
    void BuildUI()
    {
        var safe = IgUI.OverlayCanvas("ScrollCounterCanvas", transform, 500, raycaster: false);
        Hud = safe;

        var pill = IgUI.Place(IgUI.Rect("Counter", safe), new Vector2(1, 1),
                              new Vector2(-IgUI.HudMargin, -IgUI.HudMargin), new Vector2(0, IgUI.HudHeight));
        IgUI.Panel(pill, IgUI.Glass, 28);
        var row = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.padding = new RectOffset(24, 24, 0, 0);
        row.spacing = 10;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = row.childForceExpandHeight = false;
        var fit = pill.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;    // grows with the number
        Pill = pill;

        counterText = Piece(pill, "Count", "0", IgUI.SizeStat, IgUI.Text, true);
        Piece(pill, "Label", "scrolls", IgUI.SizeCaption + 2, IgUI.TextMuted, false);

        // "● LIVE  #4" under the pill, right-aligned with it.
        rankChip = IgUI.Place(IgUI.Rect("LiveRank", safe), new Vector2(1, 1),
                              new Vector2(-IgUI.HudMargin, -IgUI.HudMargin - IgUI.HudHeight - 10), new Vector2(150, 40));
        IgUI.Panel(rankChip, IgUI.Glass, 20);
        rankGroup = rankChip.gameObject.AddComponent<CanvasGroup>();
        rankGroup.alpha = 0f;
        var dot = IgUI.Place(IgUI.Rect("Dot", rankChip), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(12, 12));
        IgUI.Panel(dot, IgUI.Red, 6);
        var live = IgUI.Label(rankChip, "LIVE", IgUI.SizeCaption - 2, IgUI.Red, true, TextAnchor.MiddleLeft, "Live");
        ((RectTransform)live.transform).offsetMin = new Vector2(36, 0);
        rankText = IgUI.Label(rankChip, "", IgUI.SizeBody, IgUI.Text, true, TextAnchor.MiddleRight, "Rank");
        ((RectTransform)rankText.transform).offsetMax = new Vector2(-16, 0);
    }

    static Text Piece(RectTransform parent, string name, string text, int size, Color color, bool bold)
    {
        var rt = IgUI.Rect(name, parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = bold ? IgUI.Bold : IgUI.Regular;
        t.text = text; t.fontSize = size; t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
}
