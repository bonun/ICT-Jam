using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// UI item inside a phone screen (or in a comment). Drag it around and across to the other phone.
///   - dropped on a DropTarget: the target accepts it (puzzle step) or rejects it (it bounces back)
///   - dropped anywhere else on a phone: it stays on the post showing there
///   - dropped outside every phone: it goes back where it came from
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class DraggableItem : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Tooltip("ItemDef id: what DropTargets check.")]
    public string itemId;
    public bool draggable = true;
    public float pressedScale = 1.1f;
    public UnityEvent onClicked;
    /// <summary>Fires when the item lands in a different phone than it started in.</summary>
    public UnityEvent<PhoneScreen> onMovedToPhone;
    /// <summary>Fires once the item has left its starting parent for good (e.g. taken out of a comment).</summary>
    public event System.Action<DraggableItem> onLeftOrigin;

    RectTransform rect;
    Canvas canvas;
    Transform startParent;
    int startSibling;
    Vector2 startPos;
    Vector3 grabOffset;
    Vector3 baseScale;
    bool dragging;
    Shadow shadow;
    Coroutine squash;
    float lastX, tilt;

    void Awake()
    {
        rect = (RectTransform)transform;
        canvas = GetComponentInParent<Canvas>().rootCanvas;
        baseScale = rect.localScale;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (!draggable) return;
        rect.SetAsLastSibling();
        rect.localScale = baseScale * pressedScale;
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (!dragging) rect.localScale = baseScale;
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (dragging) return;
        onClicked?.Invoke();
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (!draggable) return;
        dragging = true;
        startParent = rect.parent;
        startSibling = rect.GetSiblingIndex();
        startPos = rect.anchoredPosition;

        // Lift out of the masked screen so it can travel over both phones.
        rect.SetParent(canvas.transform, true);
        rect.SetAsLastSibling();
        if (WorldPoint(e, out var p)) grabOffset = rect.position - p;

        // Juice: squash-stretch pop and a drop shadow, as if picked up off the screen.
        if (!shadow) shadow = gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.35f);
        shadow.effectDistance = new Vector2(8, -12);
        shadow.enabled = true;
        Squash(new Vector2(1.25f, 0.8f), pressedScale, 0.2f);
        lastX = rect.position.x;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!dragging) return;
        if (WorldPoint(e, out var p)) rect.position = p + grabOffset;
        // Tilt into the motion, like something held by its top.
        float vx = (rect.position.x - lastX) / Mathf.Max(Time.unscaledDeltaTime, 0.001f) / canvas.scaleFactor;
        lastX = rect.position.x;
        tilt = Mathf.Lerp(tilt, Mathf.Clamp(-vx * 0.02f, -14f, 14f), 0.25f);
        rect.localRotation = Quaternion.Euler(0, 0, tilt);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!dragging) return;
        rect.localScale = baseScale;
        dragging = false;
        if (shadow) shadow.enabled = false;
        tilt = 0f;
        rect.localRotation = Quaternion.identity;

        PhoneScreen target = null;
        foreach (var s in FindObjectsByType<PhoneScreen>(FindObjectsSortMode.None))
            if (RectTransformUtility.RectangleContainsScreenPoint(s.Rect, e.position, e.pressEventCamera))
            { target = s; break; }

        if (target == null) { ReturnToStart(); return; }

        // A puzzle spot under the pointer decides first.
        var page = target.CurrentPage;
        foreach (var t in page.GetComponentsInChildren<DropTarget>())
        {
            if (!t.isActiveAndEnabled || t.Done) continue;
            if (!RectTransformUtility.RectangleContainsScreenPoint(t.Rect, e.position, e.pressEventCamera)) continue;
            if (t.TryAccept(this)) LeftOrigin();
            else { ReturnToStart(); FlashWrong(); }
            return;
        }

        // Otherwise land on the post showing; it stays there when the phone scrolls.
        // Items live in the post's item layer: above the picture, below the like/comment buttons.
        var post = page.GetComponent<FeedPost>();
        var layer = post != null && post.itemLayer != null ? post.itemLayer : page;
        rect.SetParent(layer, true);
        ClampInside(layer);
        Squash(new Vector2(1.18f, 0.84f), 1f, 0.22f);                    // land
        Juice.Feedback(JuiceTier.Small, rect, Color.white);
        if (startParent == null || startParent.GetComponentInParent<PhoneScreen>() != target)
            onMovedToPhone?.Invoke(target);
        LeftOrigin();
    }

    void LeftOrigin()
    {
        if (rect.parent == startParent) return;
        onLeftOrigin?.Invoke(this);
        onLeftOrigin = null;                 // only once
    }

    /// <summary>Put into a puzzle spot: fills the spot, stops being draggable.</summary>
    public void SnapInto(RectTransform spot)
    {
        if (squash != null) { StopCoroutine(squash); squash = null; }
        draggable = false;
        rect.SetParent(spot, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = spot.rect.size;
        rect.localScale = baseScale;
        StartCoroutine(Pop());
    }

    /// <summary>Back to where the drag started, with a little shake ("not here").</summary>
    public void ReturnToStart()
    {
        if (startParent == null) return;     // origin is gone (e.g. comment list rebuilt): stay put
        rect.SetParent(startParent, false);
        rect.SetSiblingIndex(Mathf.Min(startSibling, startParent.childCount - 1));
        rect.anchoredPosition = startPos;
        StartCoroutine(Wiggle());
    }

    /// <summary>"Not here": flash the item red while it wiggles back.</summary>
    public void FlashWrong() => StartCoroutine(TintRoutine(new Color(1f, 0.25f, 0.3f)));

    IEnumerator TintRoutine(Color tint)
    {
        var img = GetComponent<Image>();
        if (!img) yield break;
        var original = img.color;
        for (float e = 0; e < 0.35f; e += Time.unscaledDeltaTime)
        {
            img.color = Color.Lerp(tint, original, e / 0.35f);
            yield return null;
        }
        img.color = original;
    }

    // Start at a squashed scale and spring back to rest with overshoot (area roughly kept).
    void Squash(Vector2 from, float to, float time)
    {
        if (squash != null) StopCoroutine(squash);
        squash = StartCoroutine(SquashRoutine(from, to, time));
    }

    IEnumerator SquashRoutine(Vector2 from, float to, float time)
    {
        for (float e = 0; e < time; e += Time.unscaledDeltaTime)
        {
            float k = FeedLayout.EaseOutBack(e / time);
            rect.localScale = new Vector3(baseScale.x * Mathf.LerpUnclamped(from.x, to, k),
                                          baseScale.y * Mathf.LerpUnclamped(from.y, to, k), 1f);
            yield return null;
        }
        rect.localScale = baseScale * to;
        squash = null;
    }

    IEnumerator Pop()
    {
        for (float e = 0; e < 0.35f; e += Time.unscaledDeltaTime)
        {
            rect.localScale = baseScale * Mathf.LerpUnclamped(0.6f, 1f, FeedLayout.EaseOutBack(e / 0.35f));
            yield return null;
        }
        rect.localScale = baseScale;
    }

    IEnumerator Wiggle()
    {
        for (float e = 0; e < 0.3f; e += Time.unscaledDeltaTime)
        {
            rect.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(e * 50f) * 10f * (1f - e / 0.3f));
            yield return null;
        }
        rect.localRotation = Quaternion.identity;
    }

    bool WorldPoint(PointerEventData e, out Vector3 p) =>
        RectTransformUtility.ScreenPointToWorldPointInRectangle(
            (RectTransform)canvas.transform, e.position, e.pressEventCamera, out p);

    void ClampInside(RectTransform parent)
    {
        Vector2 half = Vector2.Scale(rect.rect.size, rect.localScale) * 0.5f;
        Vector2 lim = parent.rect.size * 0.5f - half;
        Vector2 pos = rect.anchoredPosition;
        pos.x = Mathf.Clamp(pos.x, -lim.x, lim.x);
        pos.y = Mathf.Clamp(pos.y, -lim.y, lim.y);
        rect.anchoredPosition = pos;
    }
}
