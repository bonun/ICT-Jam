using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

/// <summary>
/// A phone screen that scrolls like reels: swipe up/down on the picture to change page (level).
/// Each page is a child of <see cref="content"/> and keeps its own items, so items you left
/// on a page are still there when you scroll back. Items can be dropped into the current page.
///
/// Infinite loop (loop = true): the reel never ends. Scrolling up goes A -> B -> C -> A -> B...,
/// scrolling down C -> B -> A -> C -> B... The scroll position is an unbounded number of pages;
/// every frame each page is placed at its nearest wrapped distance from the view, so the page
/// after the last one is the first one again (one normal swipe, never a jump back).
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class PhoneScreen : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Tooltip("Holds the pages. The pages are positioned around the view every frame.")]
    public RectTransform content;
    [Tooltip("Part of the screen height you must swipe to change page.")]
    [Range(0.05f, 0.5f)] public float swipeThreshold = 0.2f;
    [Tooltip("A quick flick (pixels/second) also changes page.")]
    public float flickSpeed = 1200f;
    public float snapSpeed = 12f;
    [Tooltip("Infinite reel: after the last post comes the first again (both directions).")]
    public bool loop = true;
    public UnityEvent<int> onPageChanged;

    /// <summary>While true (for example when the comment sheet is open) swipes are ignored.</summary>
    [System.NonSerialized] public bool Locked;

    public RectTransform Rect => (RectTransform)transform;
    public int PageCount => content ? content.childCount : 0;
    /// <summary>Index of the post showing, 0..PageCount-1 (wraps when looping).</summary>
    public int CurrentIndex => PageCount > 0 ? Wrap(step, PageCount) : 0;
    public RectTransform CurrentPage => PageCount > 0 ? (RectTransform)content.GetChild(CurrentIndex) : Rect;
    /// <summary>True while a finger is dragging the reel.</summary>
    public bool IsSwiping => swiping;
    /// <summary>How far the current swipe has moved, in screen units (+ = up).</summary>
    public float DragOffset { get; private set; }
    /// <summary>Direction of the last page change: +1 = up (next post), -1 = down. Right with wrap-around too.</summary>
    public int LastStep { get; private set; }

    /// <summary>Bumps the reel by <paramref name="px"/>; it springs back on its own. Used for swipe hints.</summary>
    public void Nudge(float px)
    {
        if (!content || swiping) return;
        scroll += px;
    }

    float Height => Rect.rect.height;
    bool swiping;
    float dragStartY, startScroll, dragStartTime;

    // The reel: 'step' is an unbounded post counter (it keeps counting past the last post when
    // looping), 'scroll' the unbounded position in units (step * Height when settled).
    int step;
    float scroll;

    static int Wrap(int i, int n) => (i % n + n) % n;
    bool Loops => loop && PageCount > 1;

    // Rotation-safe clipping: the phone tilts when focused, which RectMask2D can't follow.
    void Awake() => StencilClip.Convert(transform.parent ? transform.parent : transform);

    void Start() => LayoutPages();

    /// <summary>Fits each page to the screen and places them around the current view.</summary>
    public void LayoutPages()
    {
        if (!content) return;
        content.anchoredPosition = Vector2.zero;                 // pages are placed directly
        for (int i = 0; i < content.childCount; i++)
        {
            var p = (RectTransform)content.GetChild(i);
            p.anchorMin = p.anchorMax = p.pivot = new Vector2(0.5f, 0.5f);
            p.sizeDelta = Rect.rect.size;
        }
        scroll = step * Height;
        PlacePages();
    }

    /// <summary>Show post <paramref name="index"/> (0..PageCount-1). Looping: the shortest way round.</summary>
    public void GoTo(int index)
    {
        if (PageCount == 0) return;
        if (Loops)
        {
            int n = PageCount, cur = CurrentIndex;
            int delta = Wrap(index - cur, n);
            if (delta > n / 2) delta -= n;                      // shortest way round
            if (delta != 0) StepBy(delta);
        }
        else
        {
            index = Mathf.Clamp(index, 0, PageCount - 1);
            if (index != step) StepBy(index - step);
        }
    }

    public void Next() => Move(+1);
    public void Previous() => Move(-1);

    void Move(int dir)
    {
        if (PageCount == 0) return;
        if (!Loops && (step + dir < 0 || step + dir > PageCount - 1)) return;  // no loop: stop at the ends
        StepBy(dir);
    }

    void StepBy(int delta)
    {
        step += delta;
        LastStep = delta > 0 ? 1 : -1;
        landing = true;                                          // tick when the reel settles there
        // "Huss" on every scroll to another post (Assets/Resources/Sfx/scroll.ogg). One-shots from
        // the Sfx voice pool: a fast flick through several posts plays one each, overlapping, and
        // never cuts the one before short.
        Sfx.Play("scroll", Random.Range(0.96f, 1.04f), 1f);
        onPageChanged?.Invoke(CurrentIndex);
    }

    [Header("Feel")]
    [Tooltip("Spring stiffness of the snap. Higher = snappier.")]
    public float springStiffness = 300f;
    [Tooltip("1 = no overshoot; lower = a little bounce past the post.")]
    [Range(0.3f, 1f)] public float springDamping = 0.7f;
    [Tooltip("How much a drag past the first/last post still moves (rubber band, no-loop only).")]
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
    float releaseSpeed;                                          // the flick that started this landing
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
            float target = step * Height;
            float y = scroll;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            float c = 2f * Mathf.Sqrt(springStiffness) * springDamping;
            for (int i = 0; i < 4; i++)                               // substeps: stable at low fps
            {
                float h = dt / 4f;
                velocity += (springStiffness * (target - y) - c * velocity) * h;
                y += velocity * h;
            }
            if (Mathf.Abs(y - target) < 0.3f && Mathf.Abs(velocity) < 5f) { y = target; velocity = 0f; }
            scroll = y;
            if (landing && Mathf.Abs(y - target) < 3f && Mathf.Abs(velocity) < 40f)
            {
                landing = false;
                Juice.PageLanded(this, releaseSpeed);
                releaseSpeed = 0f;
            }
        }

        // Speed feel: a touch of chromatic aberration, only on a hard fling and capped low
        // so captions stay readable.
        float speed = Mathf.Abs(velocity);
        if (speed > caDeadzone) FeelPost.ScrollCA(Mathf.Min(caMax, (speed - caDeadzone) / 3000f * caMax));

        PlacePages();
    }

    /// <summary>
    /// Offset of page i from the view, in pages (0 = centred, +1 = one below). Looping: the nearest
    /// wrapped copy, so with A B C the page below C is A and the page above A is C.
    /// </summary>
    float PageOffset(int i)
    {
        float h = Height;
        if (h <= 0f) return 0f;
        float rel = i - scroll / h;
        if (Loops)
        {
            int n = PageCount;
            rel = Mathf.Repeat(rel + n * 0.5f, n) - n * 0.5f;          // into [-n/2, n/2)
        }
        return rel;
    }

    // Each post is placed at its (wrapped) offset, shrinks and dims as it leaves the centre, and
    // its overlay slides a bit faster than the picture (parallax): depth without gaps at the edges.
    void PlacePages()
    {
        float h = Height;
        if (h <= 0f || !content) return;
        for (int i = 0; i < content.childCount; i++)
        {
            var page = (RectTransform)content.GetChild(i);
            float offset = PageOffset(i);
            page.anchoredPosition = new Vector2(0, -offset * h);
            float d = Mathf.Clamp01(Mathf.Abs(offset));
            float s = Calm ? 1f : Mathf.Lerp(1f, depthScale, d);
            page.localScale = new Vector3(s, s, 1f);
            var group = page.GetComponent<CanvasGroup>();
            if (!group) group = page.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 1f - depthDim * d;
            var overlay = page.Find("Overlay") as RectTransform;
            if (overlay) overlay.anchoredPosition = new Vector2(0, Calm ? 0f : -offset * h * overlayParallax);
        }
    }

    // Drags that start on the picture (not on an item) scroll the reel.
    public void OnBeginDrag(PointerEventData e)
    {
        if (!content || Locked) return;
        swiping = true;
        DragOffset = 0;
        dragStartY = e.position.y;
        startScroll = scroll;
        dragStartTime = Time.unscaledTime;
        lastDragY = startScroll;
        lastDragTime = Time.unscaledTime;
        velocity = 0f;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!swiping) return;
        float dy = (e.position.y - dragStartY) / PixelsPerUnit;
        DragOffset = dy;
        float y = startScroll + dy, max = (PageCount - 1) * Height;
        if (!Loops)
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
        scroll = y;
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!swiping) return;
        swiping = false;
        DragOffset = 0;
        float dy = (e.position.y - dragStartY) / PixelsPerUnit;
        float speed = dy / Mathf.Max(0.01f, Time.unscaledTime - dragStartTime);

        // No loop: released past the first/last post -> a small boing. (Looping has no ends.)
        float max = (PageCount - 1) * Height;
        if (!Loops && (scroll < -8f || scroll > max + 8f)) Juice.EdgeBoing(this, scroll < 0f ? -1f : 1f);

        releaseSpeed = Mathf.Abs(velocity);                                     // landing tick weight
        if (dy > Height * swipeThreshold || speed > flickSpeed) Next();          // swipe up -> next
        else if (dy < -Height * swipeThreshold || speed < -flickSpeed) Previous(); // swipe down -> back
        velocity = Mathf.Clamp(velocity, -4000f, 4000f);                        // the spring takes it from here
    }
}
