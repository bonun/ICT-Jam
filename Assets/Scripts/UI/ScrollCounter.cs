using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// "Scrolls N" counter in the top-right corner of a level: counts every page change on every
/// phone (both directions). The total is kept in PlayerPrefs, so it carries over between plays.
/// Created automatically in any scene with phones; no scene setup needed.
/// </summary>
public class ScrollCounter : MonoBehaviour
{
    const string TotalKey = "reel_scrolls_total";

    public static ScrollCounter Instance { get; private set; }

    public int Total { get; private set; }
    public int Session { get; private set; }

    Text counterText;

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
            s.onPageChanged.AddListener(_ => OnScrolled());
        BuildUI();
        UpdateText();
    }

    void OnScrolled()
    {
        Total++;
        Session++;
        try { PlayerPrefs.SetInt(TotalKey, Total); PlayerPrefs.Save(); } catch { }
        UpdateText();
    }

    void UpdateText()
    {
        if (!counterText) return;
        counterText.text = FeedLayout.FormatCount(Total);
        // A little pop on each scroll, like a like count ticking up.
        if (Session > 0) Tween.PunchScale(counterText.transform, 0.18f, 0.2f, true);
    }

    // Top-right HUD pill, Instagram profile-stat style: the number is the content (bold, white),
    // "scrolls" is its muted label. Display only: never blocks the phones.
    void BuildUI()
    {
        var safe = IgUI.OverlayCanvas("ScrollCounterCanvas", transform, 500, raycaster: false);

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

        counterText = Piece(pill, "Count", "0", IgUI.SizeStat, IgUI.Text, true);
        Piece(pill, "Label", "scrolls", IgUI.SizeCaption + 2, IgUI.TextMuted, false);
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
