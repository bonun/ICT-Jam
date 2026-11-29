using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[System.Serializable]
public class CommentData
{
    public string user = "user_name";
    public string timeAgo = "2d";
    [TextArea] public string text = "So cool!";
    [Tooltip("Show an image box under the text (uses Image if set, else a grey placeholder).")]
    public bool hasImage;
    public Sprite image;
    [Tooltip("ItemDef id: the comment's GIF is an item you can drag out (e.g. tripleT, heart).")]
    public string itemId;
    public int likes;
    public bool liked;
    /// <summary>The item has been dragged out of this comment.</summary>
    [System.NonSerialized] public bool taken;

    [Header("Drop on the image (Absolute Cinema: the pool fills the empty bucket)")]
    [Tooltip("ItemDef id the comment's image accepts.")]
    public string dropAccepts;
    [Tooltip("ItemDef id the image gives back for it.")]
    public string dropGives;
    [System.NonSerialized] public bool dropUsed;         // the swap happened
    [System.NonSerialized] public bool givenTaken;       // its result was dragged out
}

/// <summary>
/// One post (page) in a phone's feed: its data plus the overlay UI (like, comment, counts).
/// Double-tap the picture to like it. Tap the comment icon to open the comment sheet.
/// </summary>
public class FeedPost : MonoBehaviour, IPointerClickHandler
{
    [Header("Post")]
    public string username = "user_name";
    [TextArea] public string caption = "Lorem Ipsum";
    public int commentCount = 12;
    public List<CommentData> comments = new List<CommentData>();

    [Header("UI")]
    [Tooltip("Items dropped on this post go here: above the picture, below the overlay.")]
    public RectTransform itemLayer;
    public LikeButton like;
    public Button commentButton;
    public Text commentCountLabel;
    public CommentSheet sheet;
    [Tooltip("Big heart that flashes on double-tap.")]
    public Image bigHeart;
    public float doubleTapTime = 0.3f;

    [Header("Hint bar (top of the post)")]
    [Tooltip("Hint shown in a black bar under 'Reels' (e.g. 'Triple T หายไปไหน'). Empty = no bar.")]
    [TextArea] public string hintText;
    public int hintFontSize = HintFontSize;
    public Color hintTextColor = Color.white;
    public Color hintBarColor = Color.black;
    [Tooltip("Distance from the top of the post (below the Reels title).")]
    public float hintTop = 88f;
    public float hintHeight = HintHeight;
    [Tooltip("Space left and right of the bar. 0 = the full screen width.")]
    public float hintSideMargin = 0f;

    // Defaults (Tools > Fill Hint Texts (open level) also applies them to existing posts).
    public const int HintFontSize = 34;
    public const float HintHeight = 64f;
    [Tooltip("Made at runtime if empty.")]
    public Text hintLabel;

    float lastTap = -10f;
    Coroutine heartFlash;

    void Start()
    {
        if (commentButton) commentButton.onClick.AddListener(OpenComments);
        if (commentCountLabel) commentCountLabel.text = FeedLayout.FormatCount(commentCount);
        if (bigHeart) SetAlpha(bigHeart, 0);
        RefreshHint();
        SetupDoneBadge();
    }

    // ------------------------------------------------------------------ done badge

    [Header("Done badge (above the heart)")]
    [Tooltip("Show a blue ✓ badge above the like button once this post is done: its puzzle is " +
             "solved, or (no puzzle) nothing on it is left to interact with.")]
    public bool showDoneBadge = true;
    public float badgeSize = 44f;
    [Tooltip("Gap between the badge and the top of the action column.")]
    public float badgeGap = 14f;

    /// <summary>True once the badge condition is met (it stays done).</summary>
    public bool Done { get; private set; }

    RectTransform badge;

    void SetupDoneBadge()
    {
        if (!showDoneBadge) return;
        var puzzle = GetComponent<FeedPuzzle>();
        if (puzzle)
        {
            puzzle.onSolved.AddListener(MarkDone);
            if (puzzle.Solved) MarkDone();
        }
        else StartCoroutine(WatchInteractables());
    }

    // Posts without a puzzle (Dead Internet, the evidence clip): done when nothing is left to
    // take or use. Checked a few times a second until then; one-way once done.
    IEnumerator WatchInteractables()
    {
        var wait = new WaitForSecondsRealtime(0.4f);
        while (!NothingLeft()) yield return wait;
        MarkDone();
    }

    bool NothingLeft()
    {
        var clip = GetComponent<ForcedClip>();
        if (clip && !clip.Played) return false;
        if (itemLayer)
            foreach (var item in itemLayer.GetComponentsInChildren<DraggableItem>())
                if (item.draggable) return false;
        foreach (var c in comments)
        {
            if (!string.IsNullOrEmpty(c.itemId) && !c.taken) return false;
            if (!string.IsNullOrEmpty(c.dropAccepts) && (!c.dropUsed || !c.givenTaken)) return false;
        }
        return true;
    }

    public void MarkDone()
    {
        if (Done) return;
        Done = true;
        if (!showDoneBadge) return;
        if (!badge) badge = MakeBadge();
        if (!badge) return;
        badge.gameObject.SetActive(true);
        var phone = GetComponentInParent<PhoneScreen>();
        bool onScreen = phone && phone.CurrentPage == transform;
        if (onScreen) Sfx.Play("pop", 1.35f, 0.5f);
        StartCoroutine(PopBadge(onScreen ? 0.35f : 0f));
    }

    // Above the action column (like / comment / share), outside its layout so nothing moves.
    RectTransform MakeBadge()
    {
        Transform column = like ? like.transform.parent : transform.Find("Overlay/ActionColumn");
        if (!column) return null;
        var rt = (RectTransform)new GameObject("DoneBadge", typeof(RectTransform), typeof(Image), typeof(LayoutElement)).transform;
        rt.SetParent(column, false);
        rt.GetComponent<LayoutElement>().ignoreLayout = true;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0, badgeGap);
        rt.sizeDelta = new Vector2(badgeSize, badgeSize);
        var img = rt.GetComponent<Image>();
        img.sprite = IgUI.VerifiedBadge();
        img.preserveAspect = true;
        img.raycastTarget = false;
        var shadow = rt.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.4f);
        shadow.effectDistance = new Vector2(0, -2);
        return rt;
    }

    // Pops in with a little overshoot (after the solve burst when the post is on screen).
    IEnumerator PopBadge(float delay)
    {
        badge.localScale = Vector3.zero;
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
        const float time = 0.35f;
        for (float e = 0; e < time; e += Time.unscaledDeltaTime)
        {
            float k = Tween.Evaluate(Ease.OutBack, e / time);
            badge.localScale = Vector3.one * Mathf.LerpUnclamped(0f, 1f, k);
            yield return null;
        }
        badge.localScale = Vector3.one;
    }

    // Live edits in the Inspector while playing.
    void OnValidate()
    {
        if (Application.isPlaying && isActiveAndEnabled) RefreshHint();
    }

    /// <summary>Shows <see cref="hintText"/> in the bar (made on first use), or hides the bar.</summary>
    public void RefreshHint()
    {
        bool show = !string.IsNullOrWhiteSpace(hintText);
        if (!hintLabel && !show) return;
        if (!hintLabel) hintLabel = MakeHintBar();
        var bar = (RectTransform)hintLabel.transform.parent;
        bar.gameObject.SetActive(show);
        bar.anchoredPosition = new Vector2(0, -hintTop);
        bar.sizeDelta = new Vector2(-2 * hintSideMargin, hintHeight);
        var bg = bar.GetComponent<Image>();
        if (bg) bg.color = hintBarColor;
        hintLabel.text = hintText;
        hintLabel.fontSize = hintFontSize;
        hintLabel.resizeTextMaxSize = hintFontSize;
        hintLabel.color = hintTextColor;
    }

    // Black bar across the top of the post, in its Overlay (it scrolls with the post).
    Text MakeHintBar()
    {
        var parent = transform.Find("Overlay") as RectTransform ?? (RectTransform)transform;
        var bar = new GameObject("HintBar", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)bar.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
        var img = bar.GetComponent<Image>();
        img.raycastTarget = false;                                  // never blocks swipes or drops

        var label = new GameObject("Text", typeof(RectTransform));
        var lrt = (RectTransform)label.transform;
        lrt.SetParent(rt, false);
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(12, 0); lrt.offsetMax = new Vector2(-12, 0);
        var t = label.AddComponent<Text>();
        ThaiTextFix.Apply(t);                                       // ที่ เกี่ยว ปู่: marks placed right
        // The post's bold font (Prompt-Bold) if it uses one, else its regular font in fake bold.
        Font regular = null, bold = null;
        foreach (var other in GetComponentsInChildren<Text>(true))
        {
            if (other == t || !other.font) continue;
            if (!regular) regular = other.font;
            if (!bold && other.font.name.ToLowerInvariant().Contains("bold")) bold = other.font;
        }
        t.font = bold ? bold : regular ? regular : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontStyle = bold ? FontStyle.Normal : FontStyle.Bold;
        t.resizeTextForBestFit = true;                              // long hints shrink instead of spilling
        t.resizeTextMinSize = 18;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    public void OpenComments()
    {
        if (sheet) sheet.Open(this);
    }

    // Clicks on the picture bubble up here (items and buttons handle their own clicks).
    public void OnPointerClick(PointerEventData e)
    {
        if (Time.unscaledTime - lastTap <= doubleTapTime)
        {
            lastTap = -10f;
            if (!like || !like.gameObject.activeInHierarchy) return;   // Hero post: no like button yet
            like.Like();
            FlashHeart();
        }
        else lastTap = Time.unscaledTime;
    }

    void FlashHeart()
    {
        if (!bigHeart) return;
        if (heartFlash != null) StopCoroutine(heartFlash);
        heartFlash = StartCoroutine(FlashRoutine());
    }

    IEnumerator FlashRoutine()
    {
        var t = bigHeart.rectTransform;
        const float grow = 0.25f, hold = 0.35f, fade = 0.25f;
        for (float e = 0; e < grow; e += Time.unscaledDeltaTime)
        {
            float k = e / grow;
            t.localScale = Vector3.one * Mathf.LerpUnclamped(0.4f, 1f, FeedLayout.EaseOutBack(k));
            SetAlpha(bigHeart, Mathf.Clamp01(k * 2f) * 0.95f);
            yield return null;
        }
        t.localScale = Vector3.one;
        yield return new WaitForSecondsRealtime(hold);
        for (float e = 0; e < fade; e += Time.unscaledDeltaTime)
        {
            float k = e / fade;
            t.localScale = Vector3.one * Mathf.Lerp(1f, 1.15f, k);
            SetAlpha(bigHeart, (1f - k) * 0.95f);
            yield return null;
        }
        SetAlpha(bigHeart, 0);
        heartFlash = null;
    }

    static void SetAlpha(Graphic g, float a)
    {
        var c = g.color; c.a = a; g.color = c;
    }
}
