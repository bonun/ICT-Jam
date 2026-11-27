using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

/// <summary>
/// UI item inside a phone screen. Click it, or drag it around and across to the other phone.
/// Dropped outside any phone, it goes back where it came from.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class DraggableItem : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public bool draggable = true;
    public float pressedScale = 1.1f;
    public UnityEvent onClicked;
    /// <summary>Fires when the item lands in a different phone than it started in.</summary>
    public UnityEvent<PhoneScreen> onMovedToPhone;

    RectTransform rect;
    Canvas canvas;
    Transform startParent;
    Vector2 startPos;
    Vector3 grabOffset;
    Vector3 baseScale;
    bool dragging;

    void Awake()
    {
        rect = (RectTransform)transform;
        canvas = GetComponentInParent<Canvas>().rootCanvas;
        baseScale = rect.localScale;
    }

    public void OnPointerDown(PointerEventData e)
    {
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
        Debug.Log($"Clicked {name}");
        onClicked?.Invoke();
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (!draggable) return;
        dragging = true;
        startParent = rect.parent;
        startPos = rect.anchoredPosition;

        // Lift out of the masked screen so it can travel over both phones.
        rect.SetParent(canvas.transform, true);
        rect.SetAsLastSibling();
        if (WorldPoint(e, out var p)) grabOffset = rect.position - p;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!dragging) return;
        if (WorldPoint(e, out var p)) rect.position = p + grabOffset;
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!dragging) return;
        rect.localScale = baseScale;
        dragging = false;

        PhoneScreen target = null;
        foreach (var s in FindObjectsByType<PhoneScreen>(FindObjectsSortMode.None))
            if (RectTransformUtility.RectangleContainsScreenPoint(s.Rect, e.position, e.pressEventCamera))
            { target = s; break; }

        if (target == null)
        {
            // Dropped outside every phone: snap back.
            rect.SetParent(startParent, false);
            rect.anchoredPosition = startPos;
            return;
        }

        // Land on the page currently showing; it stays on that page when the phone scrolls.
        var page = target.CurrentPage;
        rect.SetParent(page, true);
        ClampInside(page);
        if (startParent == null || startParent.GetComponentInParent<PhoneScreen>() != target)
            onMovedToPhone?.Invoke(target);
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
