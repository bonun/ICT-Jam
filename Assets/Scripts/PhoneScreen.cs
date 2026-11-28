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

    /// <summary>While true (for example when the comment sheet is open) swipes are ignored.</summary>
    [System.NonSerialized] public bool Locked;

    public RectTransform Rect => (RectTransform)transform;
    public int PageCount => content ? content.childCount : 0;
    public int CurrentIndex { get; private set; }
    public RectTransform CurrentPage => PageCount > 0 ? (RectTransform)content.GetChild(CurrentIndex) : Rect;
    /// <summary>True while a finger is dragging the reel.</summary>
    public bool IsSwiping => swiping;
    /// <summary>How far the current swipe has moved, in screen units (+ = up).</summary>
    public float DragOffset { get; private set; }

    /// <summary>Bumps the reel by <paramref name="px"/>; it springs back on its own. Used for swipe hints.</summary>
    public void Nudge(float px)
    {
        if (!content || swiping) return;
        content.anchoredPosition += new Vector2(0, px);
    }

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
            landing = true;                                      // tick when the reel settles there
            onPageChanged?.Invoke(index);
        }
    }

    public void Next() => GoTo(CurrentIndex + 1);
    public void Previous() => GoTo(CurrentIndex - 1);

    [Header("Feel")]
    [Tooltip("Spring stiffness of the snap. Higher = snappier.")]
    public float springStiffness = 300f;
    [Tooltip("1 = no overshoot; lower = a little bounce past the post.")]
    [Range(0.3f, 1f)] public float springDamping = 0.7f;
    [Tooltip("How much a drag past the first/last post still moves (rubber band).")]
    [Range(0f, 1f)] public float rubberBand = 0.3f;
    [Tooltip("Posts leaving the centre shrink to this and dim (depth while scrolling).")]
    public float depthScale = 0.94f;
    [Range(0f, 1f)] public float depthDim = 0.45f;
    [Tooltip("The caption/buttons overlay moves this much faster than the picture (parallax).")]
    public float overlayParallax = 0.12f;
    [Tooltip("Scroll speed (units/s) below which there is no chromatic aberration.")]
    public float caDeadzone = 1200f;
    [Tooltip("Most chromatic aberration a scroll can add (drops/impacts go much higher).")]
    public float caMax = 0.1f;

    float velocity, lastDragY, lastDragTime;
    bool landing;
    Canvas rootCanvas;

    // Pixels per canvas unit (works for Overlay and Camera canvases alike).
    float PixelsPerUnit
    {
        get
        {
            if (!rootCanvas) { var c = GetComponentInParent<Canvas>(); rootCanvas = c ? c.rootCanvas : null; }
            return rootCanvas && rootCanvas.scaleFactor > 0f ? rootCanvas.scaleFactor : 1f;
        }
    }

    static bool Calm => Juice.Instance && Juice.Instance.reduceMotion;

    // Spring toward the current post. It starts with the flick's speed, so the reel carries on
    // the way your finger was moving and settles with a slight bounce.
    void Update()
    {
        if (!content) return;
        if (!swiping)
        {
            float target = CurrentIndex * Height;
            float y = content.anchoredPosition.y;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            float c = 2f * Mathf.Sqrt(springStiffness) * springDamping;
            for (int i = 0; i < 4; i++)                               // substeps: stable at low fps
            {
                float h = dt / 4f;
                velocity += (springStiffness * (target - y) - c * velocity) * h;
                y += velocity * h;
            }
            if (Mathf.Abs(y - target) < 0.3f && Mathf.Abs(velocity) < 5f) { y = target; velocity = 0f; }
            content.anchoredPosition = new Vector2(0, y);
            if (landing && Mathf.Abs(y - target) < 3f && Mathf.Abs(velocity) < 40f)
            {
                landing = false;
                Juice.PageLanded(this);
            }
        }

        // Speed feel: a touch of chromatic aberration, only on a hard fling and capped low
        // so captions stay readable.
        float speed = Mathf.Abs(velocity);
        if (speed > caDeadzone) FeelPost.ScrollCA(Mathf.Min(caMax, (speed - caDeadzone) / 3000f * caMax));

        ApplyDepth();
    }

    // Each post shrinks and dims as it leaves the centre; its overlay slides a bit faster than
    // the picture (parallax), which reads as depth without revealing gaps at the edges.
    void ApplyDepth()
    {
        float h = Height;
        if (h <= 0f) return;
        for (int i = 0; i < content.childCount; i++)
        {
            var page = (RectTransform)content.GetChild(i);
            float offset = (content.anchoredPosition.y - i * h) / h;        // 0 = centred
            float d = Mathf.Clamp01(Mathf.Abs(offset));
            float s = Calm ? 1f : Mathf.Lerp(1f, depthScale, d);
            page.localScale = new Vector3(s, s, 1f);
            var group = page.GetComponent<CanvasGroup>();
            if (!group) group = page.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 1f - depthDim * d;
            var overlay = page.Find("Overlay") as RectTransform;
            if (overlay) overlay.anchoredPosition = new Vector2(0, Calm ? 0f : offset * h * overlayParallax);
        }
    }

    // Drags that start on the picture (not on an item) scroll the reel.
    public void OnBeginDrag(PointerEventData e)
    {
        if (!content || Locked) return;
        swiping = true;
        DragOffset = 0;
        dragStartY = e.position.y;
        startContentY = content.anchoredPosition.y;
        dragStartTime = Time.unscaledTime;
        lastDragY = startContentY;
        lastDragTime = Time.unscaledTime;
        velocity = 0f;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!swiping) return;
        float dy = (e.position.y - dragStartY) / PixelsPerUnit;
        DragOffset = dy;
        float y = startContentY + dy, max = (PageCount - 1) * Height;
        if (!loop)
        {
            if (y < 0f) y *= rubberBand;                                    // past the first post
            else if (y > max) y = max + (y - max) * rubberBand;             // past the last post
        }
        // Track finger speed for the release, so the snap continues the flick.
        float now = Time.unscaledTime;
        if (now > lastDragTime)
        {
            velocity = Mathf.Lerp(velocity, (y - lastDragY) / (now - lastDragTime), 0.5f);
            lastDragY = y; lastDragTime = now;
        }
        content.anchoredPosition = new Vector2(0, y);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!swiping) return;
        swiping = false;
        DragOffset = 0;
        float dy = (e.position.y - dragStartY) / PixelsPerUnit;
        float speed = dy / Mathf.Max(0.01f, Time.unscaledTime - dragStartTime);

        // Released past the first/last post: a small boing.
        float y = content.anchoredPosition.y, max = (PageCount - 1) * Height;
        if (!loop && (y < -8f || y > max + 8f)) Juice.EdgeBoing(this, y < 0f ? -1f : 1f);

        if (dy > Height * swipeThreshold || speed > flickSpeed) Next();          // swipe up -> next
        else if (dy < -Height * swipeThreshold || speed < -flickSpeed) Previous(); // swipe down -> back
        velocity = Mathf.Clamp(velocity, -4000f, 4000f);                        // the spring takes it from here
    }
}
