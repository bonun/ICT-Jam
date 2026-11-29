using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The scroll leaderboard, an Instagram-style modal card (same look as Settings):
///   LIVE : runs being played right now (red pulsing dot, count going up while you watch)
///   TOP  : each player's best finished run, most scrolls first; gold / silver / bronze for 1-3.
///          Your row is highlighted; outside the top 8 it is pinned under the list.
/// Refreshes every pollSeconds while open; rows whose count changed punch. Offline: says so.
/// Open from anywhere with <see cref="Open"/> (main menu button, the final results card).
/// Esc, the ✕ or a click outside the card closes it.
/// </summary>
public class LeaderboardPanel : MonoBehaviour
{
    const float CardW = 600f, Pad = 24f, RowH = 52f;
    const int TopShown = 8, LiveShown = 3;   // the card fits a 1080 screen

    static LeaderboardPanel instance;
    public static bool IsOpen => instance && instance.dim && instance.dim.activeSelf;

    GameObject dim;
    RectTransform card, liveList, topList;
    Text status, liveTitle;
    Button closeBtn;
    float lastPoll = -100f;
    readonly Dictionary<string, int> lastScores = new Dictionary<string, int>();
    System.Action onClosed;

    public static void Open(System.Action closed = null)
    {
        if (!instance) instance = new GameObject("LeaderboardPanel").AddComponent<LeaderboardPanel>();
        instance.onClosed = closed;
        instance.Show();
    }

    public static void Close()
    {
        if (instance) instance.Hide();
    }

    void Awake()
    {
        instance = this;
        BuildUI();
        dim.SetActive(false);
    }

    void Show()
    {
        dim.SetActive(true);
        lastPoll = -100f;
        Fill(LeaderboardClient.Latest);                   // what we already have, then refresh
        if (EventSystem.current && closeBtn) EventSystem.current.SetSelectedGameObject(closeBtn.gameObject);
        StopAllCoroutines();
        StartCoroutine(Pop());
        Sfx.Play("whoosh", 1.1f, 0.4f);
    }

    void Hide()
    {
        if (!dim.activeSelf) return;
        dim.SetActive(false);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        var cb = onClosed; onClosed = null;
        cb?.Invoke();
    }

    void Update()
    {
        if (!dim.activeSelf) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) { Hide(); return; }
        if (EventSystem.current)
        {
            var sel = EventSystem.current.currentSelectedGameObject;
            if (!sel || !sel.transform.IsChildOf(card)) EventSystem.current.SetSelectedGameObject(closeBtn.gameObject);
        }
        if (!LeaderboardClient.Configured) return;
        if (Time.unscaledTime - lastPoll >= LeaderboardConfig.Get().pollSeconds)
        {
            lastPoll = Time.unscaledTime;
            LeaderboardClient.FetchBoard(b => { if (this && dim.activeSelf) Fill(b); });
        }
        // The LIVE dots pulse.
        float a = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 5f);
        foreach (var d in liveDots) if (d) d.color = new Color(IgUI.Red.r, IgUI.Red.g, IgUI.Red.b, a);
    }

    IEnumerator Pop()
    {
        var g = card.GetComponent<CanvasGroup>();
        for (float e = 0; e < 0.2f; e += Time.unscaledDeltaTime)
        {
            float k = Tween.Evaluate(Ease.OutBack, e / 0.2f);
            card.localScale = Vector3.one * Mathf.LerpUnclamped(0.92f, 1f, k);
            g.alpha = Mathf.Clamp01(e / 0.12f);
            yield return null;
        }
        card.localScale = Vector3.one;
        g.alpha = 1f;
    }

    // ------------------------------------------------------------------ content

    readonly List<Image> liveDots = new List<Image>();

    void Fill(LeaderboardClient.Board b)
    {
        Clear(liveList);
        Clear(topList);
        liveDots.Clear();

        if (!LeaderboardClient.Configured) { status.text = "offline: scores are not sent"; return; }
        if (b == null)
        {
            status.text = LeaderboardClient.Online || LeaderboardClient.Latest == null ? "loading..." : "offline: can't reach the server";
            return;
        }
        status.text = b.finished > 0 ? $"{b.finished} players · @{LeaderboardClient.PlayerName}" : $"no finished runs yet · @{LeaderboardClient.PlayerName}";

        // LIVE
        int live = 0;
        foreach (var e in b.live)
        {
            if (e == null || live >= LiveShown) continue;
            LiveRow(liveList, e);
            live++;
        }
        liveTitle.text = live > 0 ? "LIVE NOW" : "LIVE NOW  ·  nobody right now";
        liveList.gameObject.SetActive(live > 0);

        // TOP
        bool meShown = false;
        int shown = 0;
        foreach (var e in b.top)
        {
            if (e == null || shown >= TopShown) continue;
            TopRow(topList, e);
            meShown |= e.me;
            shown++;
        }
        if (shown == 0) Note(topList, "Finish all 3 levels to get on the board.");
        if (!meShown && b.me != null && b.me.rank > 0)
        {
            Note(topList, "···");
            TopRow(topList, b.me);
        }
    }

    static void Clear(RectTransform list)
    {
        for (int i = list.childCount - 1; i >= 0; i--) Destroy(list.GetChild(i).gameObject);
    }

    void TopRow(RectTransform parent, LeaderboardClient.Entry e)
    {
        var row = Row(parent, e.me);
        Color medal = e.rank == 1 ? new Color32(255, 196, 0, 255) : e.rank == 2 ? new Color32(200, 205, 215, 255)
                    : e.rank == 3 ? new Color32(214, 136, 72, 255) : IgUI.TextMuted;
        var r = IgUI.Place(IgUI.Rect("Rank", row), new Vector2(0, 0.5f), new Vector2(Pad, 0), new Vector2(52, RowH));
        IgUI.Label(r, e.rank.ToString(), e.rank <= 3 ? 28 : 24, medal, true, TextAnchor.MiddleLeft);
        Avatar(row, e.name, new Vector2(Pad + 56, 0));
        NameAndCount(row, e, Pad + 56 + 54);
        Punch(row, e);
    }

    void LiveRow(RectTransform parent, LeaderboardClient.Entry e)
    {
        var row = Row(parent, e.me);
        var dot = IgUI.Place(IgUI.Rect("Dot", row), new Vector2(0, 0.5f), new Vector2(Pad + 14, 0), new Vector2(14, 14));
        dot.pivot = new Vector2(0.5f, 0.5f);
        liveDots.Add(IgUI.Panel(dot, IgUI.Red, 7));
        Avatar(row, e.name, new Vector2(Pad + 56, 0));
        NameAndCount(row, e, Pad + 56 + 54);
        Punch(row, e);
    }

    // A changed count punches (live counts going up, a new best).
    void Punch(RectTransform row, LeaderboardClient.Entry e)
    {
        string key = (e.me ? "*" : "") + e.name;
        if (lastScores.TryGetValue(key, out int old) && old != e.scrolls) Tween.PunchScale(row, 0.06f, 0.2f, true);
        lastScores[key] = e.scrolls;
    }

    RectTransform Row(RectTransform parent, bool me)
    {
        var row = IgUI.Rect("Row", parent);
        var le = row.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = RowH;
        if (me) IgUI.Panel(row, new Color(1, 1, 1, 0.08f), 14);           // you
        return row;
    }

    static void Avatar(RectTransform row, string name, Vector2 pos)
    {
        var av = IgUI.Place(IgUI.Rect("Avatar", row), new Vector2(0, 0.5f), pos, new Vector2(42, 42));
        // A stable colour per name, IG-ish warm-to-purple range.
        float h = Mathf.Repeat((name ?? "").GetHashCode() * 0.618034f, 1f);
        IgUI.Panel(av, Color.HSVToRGB(Mathf.Lerp(0.75f, 1.08f, h) % 1f, 0.65f, 0.9f), 21);
        string first = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
        IgUI.Label(av, first, 22, Color.white, true);
    }

    static void NameAndCount(RectTransform row, LeaderboardClient.Entry e, float left)
    {
        var n = IgUI.Rect("Name", row);
        n.anchorMin = new Vector2(0, 0); n.anchorMax = new Vector2(1, 1);
        n.offsetMin = new Vector2(left, 0); n.offsetMax = new Vector2(-170, 0);
        var nt = IgUI.Label(n, "@" + e.name + (e.me ? "  (you)" : ""), IgUI.SizeBody - 2, IgUI.Text, e.me, TextAnchor.MiddleLeft);
        nt.horizontalOverflow = HorizontalWrapMode.Wrap;

        var c = IgUI.Place(IgUI.Rect("Count", row), new Vector2(1, 0.5f), new Vector2(-Pad, 0), new Vector2(160, RowH));
        var ct = IgUI.Label(c, e.scrolls.ToString("N0"), IgUI.SizeBody, IgUI.Text, true, TextAnchor.MiddleRight);
        var u = IgUI.Label(c, "scrolls", IgUI.SizeCaption - 4, IgUI.TextMuted, false, TextAnchor.LowerRight, "Unit");
        ((RectTransform)ct.transform).offsetMin = new Vector2(0, 10);
        ((RectTransform)u.transform).offsetMax = new Vector2(0, -30);
    }

    static void Note(RectTransform parent, string text)
    {
        var row = IgUI.Rect("Note", parent);
        var le = row.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 44;
        IgUI.Label(row, text, IgUI.SizeCaption, IgUI.TextMuted, false);
    }

    // ------------------------------------------------------------------ UI

    void BuildUI()
    {
        var safe = IgUI.OverlayCanvas("LeaderboardCanvas", transform, 520, raycaster: true);
        var root = (RectTransform)safe.parent;

        var d = IgUI.Stretch(IgUI.Rect("Dim", root));
        var dimImg = d.gameObject.AddComponent<Image>();
        dimImg.color = new Color(0, 0, 0, 0.65f);
        var dimBtn = d.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        dimBtn.onClick.AddListener(Hide);
        dim = d.gameObject;

        card = IgUI.Place(IgUI.Rect("LeaderboardCard", d), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CardW, 0));
        IgUI.Panel(card, IgUI.Surface, 24, raycast: true);
        card.gameObject.AddComponent<CanvasGroup>();
        var cardBtn = card.gameObject.AddComponent<Button>();                 // clicks on the card stay there
        cardBtn.transition = Selectable.Transition.None;
        cardBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        var col = card.gameObject.AddComponent<VerticalLayoutGroup>();
        col.childControlWidth = col.childControlHeight = true;
        col.childForceExpandWidth = true; col.childForceExpandHeight = false;
        col.padding = new RectOffset(0, 0, 0, 16);
        col.spacing = 2;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Header: title, close ✕ on the right; the status line under it.
        var header = Fixed(IgUI.Rect("Header", card), 64);
        IgUI.Label(header, "Scroll Leaderboard", IgUI.SizeTitle - 4, IgUI.Text, true);
        var close = IgUI.Place(IgUI.Rect("Close", header), new Vector2(1, 0.5f), new Vector2(-12, 0), new Vector2(48, 48));
        var closeImg = IgUI.Panel(close, new Color(1, 1, 1, 0.001f), 24, raycast: true);
        closeBtn = close.gameObject.AddComponent<Button>();
        closeBtn.targetGraphic = closeImg;
        var cc = closeBtn.colors; cc.highlightedColor = new Color(1, 1, 1, 0.1f); cc.selectedColor = new Color(1, 1, 1, 0.1f); closeBtn.colors = cc;
        closeBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        closeBtn.onClick.AddListener(Hide);
        foreach (float a in new[] { 45f, -45f })
        {
            var bar = IgUI.Place(IgUI.Rect("Cross", close), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 3));
            bar.localRotation = Quaternion.Euler(0, 0, a);
            IgUI.Panel(bar, IgUI.Text, 2);
        }
        var st = Fixed(IgUI.Rect("Status", card), 28);
        status = IgUI.Label(st, "", IgUI.SizeCaption, IgUI.TextMuted, false);
        Fixed(IgUI.Rect("Gap", card), 8);
        Separator(card);

        liveTitle = SectionTitle(card, "LIVE NOW", IgUI.Red);
        liveList = List(card);
        Separator(card);
        SectionTitle(card, "MOST SCROLLS · full run", IgUI.TextMuted);
        topList = List(card);
    }

    static Text SectionTitle(RectTransform card, string text, Color color)
    {
        var r = Fixed(IgUI.Rect("Section", card), 44);
        var t = IgUI.Label(r, text, IgUI.SizeCaption, color, true, TextAnchor.LowerLeft);
        ((RectTransform)t.transform).offsetMin = new Vector2(Pad, 6);
        return t;
    }

    static RectTransform List(RectTransform card)
    {
        var l = IgUI.Rect("List", card);
        var v = l.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(8, 8, 4, 4);
        v.spacing = 2;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        return l;
    }

    static void Separator(RectTransform card)
    {
        var s = Fixed(IgUI.Rect("Separator", card), 1.5f);
        var img = s.gameObject.AddComponent<Image>();
        img.color = IgUI.Separator; img.raycastTarget = false;
    }

    static RectTransform Fixed(RectTransform rt, float h)
    {
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = h;
        return rt;
    }
}
