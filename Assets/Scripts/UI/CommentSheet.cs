using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Bottom sheet of comments, one per phone. Opens over the current post from the comment icon.
/// Close it by dragging the header down, flicking down, scrolling down past the top of the list,
/// or tapping the dimmed area above. While it is open the reel cannot be swiped.
/// </summary>
public class CommentSheet : MonoBehaviour
{
    public PhoneScreen phone;
    public RectTransform panel;
    public Image backdrop;
    public SheetScrollRect scroll;
    public RectTransform listContent;

    [Header("Row look")]
    public Font font;
    public Sprite avatarSprite;
    public Sprite roundedSprite;
    public Sprite heartOff;
    public Sprite heartOn;

    [Header("Motion")]
    public float openTime = 0.3f;
    public float closeTime = 0.22f;
    [Range(0.1f, 0.6f)] public float closeDragFraction = 0.25f;
    public float closeFlickSpeed = 900f;
    public float backdropAlpha = 0.45f;

    public bool IsOpen { get; private set; }

    FeedPost post;
    Coroutine anim;
    float dragStartY, dragStartPanelY, dragStartTime;

    // The rounded bottom corners, plus room for the opening bounce, hide below the screen.
    float OpenY => -(FeedLayout.SheetRadius + FeedLayout.SheetBounceRoom);
    float HiddenY => -panel.rect.height;

    // A 1-unit divider drops below a pixel and breaks into dashes when the phone tilts: keep it 2.
    void Awake()
    {
        var divider = panel ? panel.Find("Header/Divider") as RectTransform : null;
        if (divider && divider.sizeDelta.y < 2f) divider.sizeDelta = new Vector2(divider.sizeDelta.x, 2f);
    }

    public void Open(FeedPost p)
    {
        post = p;
        gameObject.SetActive(true);
        BuildRows();
        IsOpen = true;
        Juice.Sheet(phone, true);                                // phone pushes back, whoosh
        if (phone) phone.Locked = true;
        if (scroll) scroll.verticalNormalizedPosition = 1f;
        if (anim == null) panel.anchoredPosition = new Vector2(0, HiddenY);
        Animate(OpenY, backdropAlpha, openTime, null, true);         // opens with a small overshoot
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        Juice.Sheet(phone, false);
        Animate(HiddenY, 0f, closeTime, () =>
        {
            if (phone) phone.Locked = false;
            gameObject.SetActive(false);
        });
    }

    // ---- Header / backdrop drag (forwarded by SheetInput) ----

    public void BeginDrag(PointerEventData e)
    {
        if (!IsOpen) return;
        StopAnim();
        dragStartY = LocalY(e);
        dragStartPanelY = panel.anchoredPosition.y;
        dragStartTime = Time.unscaledTime;
    }

    public void Drag(PointerEventData e)
    {
        if (!IsOpen) return;
        float y = Mathf.Clamp(dragStartPanelY + LocalY(e) - dragStartY, HiddenY, OpenY);
        panel.anchoredPosition = new Vector2(0, y);
        SetBackdrop(backdropAlpha * Mathf.InverseLerp(HiddenY, OpenY, y));
    }

    public void EndDrag(PointerEventData e)
    {
        if (!IsOpen) return;
        float moved = OpenY - panel.anchoredPosition.y;                     // + = pulled down
        float speed = (LocalY(e) - dragStartY) / Mathf.Max(0.01f, Time.unscaledTime - dragStartTime);
        if (moved > panel.rect.height * closeDragFraction || speed < -closeFlickSpeed) Close();
        else Animate(OpenY, backdropAlpha, openTime * 0.6f, null);
    }

    float LocalY(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            (RectTransform)transform, e.position, e.pressEventCamera, out var p);
        return p.y;
    }

    // ---- Animation ----

    void Animate(float targetY, float targetAlpha, float time, System.Action done, bool bounce = false)
    {
        StopAnim();
        anim = StartCoroutine(AnimRoutine(targetY, targetAlpha, time, done, bounce));
    }

    void StopAnim()
    {
        if (anim != null) StopCoroutine(anim);
        anim = null;
    }

    IEnumerator AnimRoutine(float targetY, float targetAlpha, float time, System.Action done, bool bounce)
    {
        float fromY = panel.anchoredPosition.y;
        float fromA = backdrop ? backdrop.color.a : 0f;
        for (float e = 0; e < time; e += Time.unscaledDeltaTime)
        {
            float k = bounce ? FeedLayout.EaseOutBack(e / time, 0.9f) : FeedLayout.EaseOutCubic(e / time);
            panel.anchoredPosition = new Vector2(0, Mathf.Lerp(fromY, targetY, k));
            SetBackdrop(Mathf.Lerp(fromA, targetAlpha, k));
            yield return null;
        }
        panel.anchoredPosition = new Vector2(0, targetY);
        SetBackdrop(targetAlpha);
        anim = null;
        done?.Invoke();
    }

    void SetBackdrop(float a)
    {
        if (!backdrop) return;
        var c = backdrop.color; c.a = a; backdrop.color = c;
    }

    // ---- Rows ----

    void BuildRows()
    {
        if (!listContent) return;
        for (int i = listContent.childCount - 1; i >= 0; i--) Destroy(listContent.GetChild(i).gameObject);
        if (post == null) return;
        foreach (var c in post.comments) BuildRow(c);
        LayoutRebuilder.ForceRebuildLayoutImmediate(listContent);
    }

    void BuildRow(CommentData c)
    {
        // Row: [avatar 32] 8 [body: header / text / image / Reply] 8 [heart 32]
        var row = New("Comment", listContent);
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = FeedLayout.Gutter;
        h.childAlignment = TextAnchor.UpperLeft;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;

        var avatar = New("Avatar", row);
        var ai = avatar.gameObject.AddComponent<Image>();
        ai.sprite = avatarSprite; ai.color = FeedLayout.Placeholder; ai.raycastTarget = false;
        Fixed(avatar, FeedLayout.CommentAvatar, FeedLayout.CommentAvatar);

        var body = New("Body", row);
        var v = body.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = FeedLayout.Half;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = v.childForceExpandHeight = false;
        body.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

        // Username (primary) + time (muted) on one line.
        Label(body, "Header",
            $"<b>{c.user}</b>  <size={FeedLayout.TypeMeta}><color=#FFFFFF80>{c.timeAgo}</color></size>",
            FeedLayout.TypeCaption, FeedLayout.TextPrimary, true);
        Label(body, "Text", c.text, FeedLayout.TypeBody, FeedLayout.TextPrimary, true);

        if (!string.IsNullOrEmpty(c.itemId))
        {
            // The comment's GIF is a real item: drag it out to use it on a post.
            if (!c.taken && ItemCatalog.Instance)
            {
                var def = ItemCatalog.Instance.Get(c.itemId);
                var slot = New("ItemSlot", body);
                Fixed(slot, def != null ? def.size.x : 112, def != null ? def.size.y : 112);
                var item = ItemCatalog.Instance.Create(c.itemId, slot);
                if (item) item.onLeftOrigin += _ => c.taken = true;
            }
        }
        else if (c.hasImage || c.image)
        {
            var img = New("Image", body);
            var ii = img.gameObject.AddComponent<Image>();
            ii.sprite = c.image ? c.image : roundedSprite;
            ii.type = c.image ? Image.Type.Simple : Image.Type.Sliced;
            ii.pixelsPerUnitMultiplier = 31f / 8f;              // 8 pt corner radius
            ii.color = c.image ? Color.white : FeedLayout.Placeholder;
            ii.preserveAspect = c.image;
            ii.raycastTarget = false;
            Fixed(img, FeedLayout.CommentImageWidth, FeedLayout.CommentImageHeight);

            // A picture you can drop an item on, which trades it for another (bucket -> water).
            if (!string.IsNullOrEmpty(c.dropAccepts))
            {
                if (!c.dropUsed)
                {
                    var spot = img.gameObject.AddComponent<DropTarget>();
                    spot.accepts = c.dropAccepts;
                    spot.gives = c.dropGives;
                    spot.giveParent = img;
                    spot.onAccepted.AddListener(() => c.dropUsed = true);
                    spot.onGiven += given => given.onLeftOrigin += _ => c.givenTaken = true;
                }
                else if (!c.givenTaken && ItemCatalog.Instance)
                {
                    // Sheet reopened before the result was taken: it is still waiting on the picture.
                    var given = ItemCatalog.Instance.Create(c.dropGives, img);
                    if (given) given.onLeftOrigin += _ => c.givenTaken = true;
                }
            }
        }

        Label(body, "Reply", "Reply", FeedLayout.TypeMeta, FeedLayout.TextMuted, false);

        // Small heart with its own like state.
        var heart = New("Like", row);
        Fixed(heart, 40, 40);
        var hitArea = heart.gameObject.AddComponent<Image>();
        hitArea.color = Color.clear;                           // bigger tap target than the icon
        var icon = New("Icon", heart);
        icon.sizeDelta = new Vector2(22, 22);
        var iconImg = icon.gameObject.AddComponent<Image>();
        iconImg.raycastTarget = false;
        var lb = heart.gameObject.AddComponent<LikeButton>();
        lb.icon = iconImg; lb.offSprite = heartOff; lb.onSprite = heartOn;
        lb.offColor = FeedLayout.TextSecondary; lb.onColor = FeedLayout.LikeRed;
        lb.count = c.likes; lb.liked = c.liked;
        lb.Refresh();
        lb.onLikeChanged.AddListener(on => { c.liked = on; c.likes = (int)lb.count; });
    }

    Text Label(RectTransform parent, string name, string text, int size, Color color, bool wrap)
    {
        var rt = New(name, parent);
        var t = rt.gameObject.AddComponent<Text>();
        ThaiTextFix.Apply(t);                                   // tone marks clear of upper vowels
        t.font = font; t.fontSize = size; t.color = color; t.text = text;
        t.supportRichText = true; t.raycastTarget = false;
        t.lineSpacing = FeedLayout.ThaiLineSpacing;           // room for Thai tone marks
        t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.alignment = TextAnchor.UpperLeft;
        return t;
    }

    static RectTransform New(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    static void Fixed(RectTransform rt, float w, float h)
    {
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = w;
        le.minHeight = le.preferredHeight = h;
        le.flexibleWidth = le.flexibleHeight = 0;
    }
}
