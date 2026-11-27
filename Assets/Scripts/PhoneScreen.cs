using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

/// <summary>
/// A phone screen that scrolls like reels: swipe up/down on the picture to change page (level).
/// Each page is a child of <see cref="content"/> and keeps its own items, so items you left
/// on a page are still there when you scroll back. Items can be dropped into the current page.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class PhoneScreen : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Tooltip("Holds the pages, one under another. Page i sits at y = -i * screen height.")]
    public RectTransform content;
    [Tooltip("Part of the screen height you must swipe to change page.")]
    [Range(0.05f, 0.5f)] public float swipeThreshold = 0.2f;
    [Tooltip("A quick flick (pixels/second) also changes page.")]
    public float flickSpeed = 1200f;
    public float snapSpeed = 12f;
    public bool loop = false;
    public UnityEvent<int> onPageChanged;

    public RectTransform Rect => (RectTransform)transform;
    public int PageCount => content ? content.childCount : 0;
    public int CurrentIndex { get; private set; }
    public RectTransform CurrentPage => PageCount > 0 ? (RectTransform)content.GetChild(CurrentIndex) : Rect;

    float Height => Rect.rect.height;
    bool swiping;
    float dragStartY, startContentY, dragStartTime;

    void Start() => LayoutPages();

    /// <summary>Stacks pages vertically and fits each to the screen.</summary>
    public void LayoutPages()
    {
        if (!content) return;
        for (int i = 0; i < content.childCount; i++)
        {
            var p = (RectTransform)content.GetChild(i);
            p.anchorMin = p.anchorMax = p.pivot = new Vector2(0.5f, 0.5f);
            p.sizeDelta = Rect.rect.size;
            p.anchoredPosition = new Vector2(0, -i * Height);
        }
        content.anchoredPosition = new Vector2(0, CurrentIndex * Height);
    }

    public void GoTo(int index)
    {
        if (PageCount == 0) return;
        index = loop ? (index % PageCount + PageCount) % PageCount : Mathf.Clamp(index, 0, PageCount - 1);
        if (index != CurrentIndex)
        {
            CurrentIndex = index;
            onPageChanged?.Invoke(index);
        }
    }

    public void Next() => GoTo(CurrentIndex + 1);
    public void Previous() => GoTo(CurrentIndex - 1);

    void Update()
    {
        if (!content || swiping) return;
        float target = CurrentIndex * Height;
        var pos = content.anchoredPosition;
        pos.y = Mathf.Lerp(pos.y, target, 1f - Mathf.Exp(-snapSpeed * Time.unscaledDeltaTime));
        if (Mathf.Abs(pos.y - target) < 0.5f) pos.y = target;
        content.anchoredPosition = pos;
    }

    // Drags that start on the picture (not on an item) scroll the reel.
    public void OnBeginDrag(PointerEventData e)
    {
        if (!content) return;
        swiping = true;
        dragStartY = e.position.y;
        startContentY = content.anchoredPosition.y;
        dragStartTime = Time.unscaledTime;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!swiping) return;
        float scale = Rect.lossyScale.y == 0 ? 1 : Rect.lossyScale.y;
        float dy = (e.position.y - dragStartY) / scale;
        content.anchoredPosition = new Vector2(0, startContentY + dy);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!swiping) return;
        swiping = false;
        float scale = Rect.lossyScale.y == 0 ? 1 : Rect.lossyScale.y;
        float dy = (e.position.y - dragStartY) / scale;
        float speed = dy / Mathf.Max(0.01f, Time.unscaledTime - dragStartTime);

        if (dy > Height * swipeThreshold || speed > flickSpeed) Next();          // swipe up -> next
        else if (dy < -Height * swipeThreshold || speed < -flickSpeed) Previous(); // swipe down -> back
    }
}
