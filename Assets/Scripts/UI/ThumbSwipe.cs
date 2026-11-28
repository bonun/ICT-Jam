using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The hand's thumb, animated like a real thumb: it pivots at its base joint, so the tip sweeps
/// an arc across the screen instead of sliding in a straight line.
///   - rest: the thumb lies along the side of the phone, off the screen
///   - touch: it swings in onto the screen and presses (squash + touch ripple)
///   - drag: the angle follows the swipe; pulling down curls the thumb (it gets shorter)
///   - page change: it flicks on through the arc, then springs back to rest with a bounce
/// Before the player's first swipe it plays a hint swipe every few seconds.
/// Angles are in the thumb parent's space; the right hand's rig is mirrored, so one set of
/// angles works for both hands.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class ThumbSwipe : MonoBehaviour
{
    public PhoneScreen phone;
    [Tooltip("Touch ripple sprite (a filled circle).")]
    public Sprite rippleSprite;

    [Header("Pose (degrees, + = counter-clockwise)")]
    [Tooltip("Thumb lying along the side of the phone, off the screen.")]
    public float restAngle = -4f;
    [Tooltip("Thumb touching the middle of the screen.")]
    public float touchAngle = -50f;
    [Tooltip("Swipe up limit (tip high on the screen).")]
    public float upAngle = -22f;
    [Tooltip("Swipe down limit (tip low on the screen).")]
    public float downAngle = -75f;
    [Tooltip("Degrees of swing per screen unit of drag.")]
    public float degPerUnit = 0.11f;
    [Tooltip("How much the thumb shortens when curled down to the down limit.")]
    [Range(0, 0.4f)] public float curl = 0.14f;

    [Header("Timing")]
    public float touchSpeed = 22f;
    public float releaseSpeed = 8f;
    public float flickAngle = 16f;
    public float flickTime = 0.1f;
    public float returnTime = 0.5f;

    [Header("Hint")]
    public bool showHint = true;
    public float firstHintDelay = 1.2f;
    public float hintInterval = 6f;
    public float hintNudge = 56f;

    [Tooltip("Thumb length (base joint to tip) in its own units, for the ripple position.")]
    public float tipDistance = 300f;

    /// <summary>Fires when the thumb performs a scroll: +1 = up (next post), -1 = down. HandGrip listens.</summary>
    public event Action<int> onSwipe;

    RectTransform rt;
    int hintDir = +1;
    float angle;
    float press;           // 0 = lifted, 1 = pressed on the glass
    Coroutine anim;
    bool wasSwiping, playerSwiped;
    int lastPage;
    float idle;

    void Awake()
    {
        rt = (RectTransform)transform;
        angle = restAngle;
        Apply();
    }

    void OnEnable()
    {
        if (phone) phone.onPageChanged.AddListener(OnPageChanged);
        idle = hintInterval - firstHintDelay;
    }

    void OnDisable()
    {
        if (phone) phone.onPageChanged.RemoveListener(OnPageChanged);
    }

    void Start()
    {
        if (phone) lastPage = phone.CurrentIndex;
    }

    void Update()
    {
        if (!phone) return;
        float dt = Time.unscaledDeltaTime;
        bool swiping = phone.IsSwiping;

        if (swiping)
        {
            if (!wasSwiping) { playerSwiped = true; StopAnim(); Ripple(); }
            float target = Mathf.Clamp(touchAngle + phone.DragOffset * degPerUnit, downAngle, upAngle);
            angle = Mathf.Lerp(angle, target, Ease(touchSpeed, dt));
            press = Mathf.Lerp(press, 1f, Ease(touchSpeed, dt));
        }
        else if (anim == null)
        {
            // Released without a page change: swing back to rest.
            angle = Mathf.Lerp(angle, restAngle, Ease(releaseSpeed, dt));
            press = Mathf.Lerp(press, 0f, Ease(releaseSpeed * 2f, dt));
        }

        wasSwiping = swiping;
        Apply();

        if (showHint && !playerSwiped && !phone.Locked && anim == null && !swiping)
        {
            idle += dt;
            if (idle >= hintInterval)
            {
                idle = 0;
                // Show "scroll up" on the first post, "scroll down" on the last, else alternate.
                int last = phone.PageCount - 1;
                hintDir = phone.CurrentIndex <= 0 ? +1 : phone.CurrentIndex >= last ? -1 : -hintDir;
                anim = StartCoroutine(GestureRoutine(hintDir, true));
            }
        }
    }

    void OnPageChanged(int page)
    {
        int dir = page > lastPage ? +1 : -1;                // + = swipe up (next post)
        lastPage = page;
        StopAnim();
        anim = StartCoroutine(FlickRoutine(dir));
        onSwipe?.Invoke(dir);
    }

    /// <summary>
    /// Plays a full scroll gesture on its own (touch, sweep, lift). dir: +1 = up, -1 = down.
    /// With nudge, the feed bumps along without changing post (used for hints and tutorials).
    /// </summary>
    public void PlayGesture(int dir, bool nudge = true)
    {
        StopAnim();
        anim = StartCoroutine(GestureRoutine(dir >= 0 ? 1 : -1, nudge));
    }

    // ---- Sequences ----

    IEnumerator FlickRoutine(int dir)
    {
        // Follow-through along the arc, lifting off the glass...
        float a0 = angle, p0 = press;
        float a1 = Mathf.Clamp(a0 + dir * flickAngle, downAngle - 8f, upAngle + 8f);
        yield return Tween(flickTime, k =>
        {
            angle = Mathf.Lerp(a0, a1, FeedLayout.EaseOutCubic(k));
            press = Mathf.Lerp(p0, 0f, k);
        });
        // ...then spring back to rest with a small overshoot.
        yield return Tween(returnTime, k => angle = Mathf.LerpUnclamped(a1, restAngle, FeedLayout.EaseOutBack(k)));
        angle = restAngle; press = 0;
        anim = null;
    }

    // Scroll up: touch low, sweep up the arc. Scroll down: touch high, pull down (the thumb curls).
    IEnumerator GestureRoutine(int dir, bool nudge)
    {
        float start = angle;
        float from = dir > 0 ? Mathf.Lerp(touchAngle, downAngle, 0.5f) : Mathf.Lerp(touchAngle, upAngle, 0.6f);
        float to = dir > 0 ? upAngle : downAngle;

        // Swing in and touch down.
        yield return Tween(0.35f, k => angle = Mathf.LerpUnclamped(start, from, FeedLayout.EaseOutBack(k)));
        yield return Tween(0.08f, k => press = k);
        Ripple();

        // Sweep along the arc; the feed bumps along and the fingers ripple.
        if (nudge && phone) phone.Nudge(hintNudge * dir);
        onSwipe?.Invoke(dir);
        yield return Tween(dir > 0 ? 0.4f : 0.45f, k => angle = Mathf.Lerp(from, to, FeedLayout.EaseInOutCubic(k)));

        // Lift and swing back beside the phone.
        yield return Tween(0.5f, k =>
        {
            press = 1f - Mathf.Clamp01(k * 3f);
            angle = Mathf.LerpUnclamped(to, restAngle, FeedLayout.EaseOutBack(k));
        });
        angle = restAngle; press = 0;
        anim = null;
    }

    // ---- Helpers ----

    void Apply()
    {
        // Curling: the further the thumb reaches down, the shorter it gets.
        float curled = Mathf.Clamp01((touchAngle - angle) / Mathf.Max(1f, touchAngle - downAngle));
        float length = 1f - curl * curled;
        // Pressing flattens the pad a little.
        rt.localScale = new Vector3(1f + 0.05f * press, length * (1f - 0.03f * press), 1f);
        rt.localRotation = Quaternion.Euler(0, 0, angle);
        Streak();
    }

    // ---- Swipe streak (the game's "slash") ----

    [Header("Streak")]
    [Tooltip("Pixel streak left on the glass by the thumb tip while it presses and moves.")]
    public bool streak = true;
    public Color streakColor = new Color(0.55f, 0.85f, 1f, 0.9f);
    public float streakWidth = 28f;
    Vector3 lastTip;
    bool hasTip;

    void Streak()
    {
        if (!streak || !phone) return;
        Vector3 tip = rt.TransformPoint(new Vector3(0f, tipDistance * 0.95f, 0f));
        // On the glass = pressing, and the tip inside the screen rect (tested in the screen's
        // own space: no camera/screen-pixel conversion that can disagree with the canvas mode).
        Vector2 local = phone.Rect.InverseTransformPoint(tip);
        bool onGlass = press > 0.3f && phone.Rect.rect.Contains(local);
        if (!onGlass) { hasTip = false; return; }
        float unit = Mathf.Max(0.0001f, phone.Rect.lossyScale.x);
        if (hasTip && (tip - lastTip).magnitude / unit > 6f)
            LineFx.Dash(phone.Rect, lastTip, tip, streakWidth * 0.6f, 0.25f);
        if (!hasTip || (tip - lastTip).magnitude / unit > 6f) { lastTip = tip; hasTip = true; }
    }

    /// Expanding, fading circle where the thumb tip touches the glass.
    void Ripple()
    {
        var parent = rt.parent as RectTransform;
        if (!parent) return;

        // Tip position in the parent's space for the pose the thumb is heading to.
        float a = Mathf.Clamp(touchAngle + (phone ? phone.DragOffset * degPerUnit : 0), downAngle, upAngle);
        if (anim != null) a = angle;
        Vector2 tip = rt.anchoredPosition + (Vector2)(Quaternion.Euler(0, 0, a) * new Vector3(0, tipDistance, 0));

        var go = new GameObject("TouchRipple", typeof(RectTransform));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.SetSiblingIndex(rt.GetSiblingIndex());           // just under the thumb
        r.anchorMin = r.anchorMax = rt.anchorMin;
        r.sizeDelta = new Vector2(72, 72);
        r.anchoredPosition = tip;

        var img = go.AddComponent<Image>();
        img.sprite = rippleSprite;
        img.raycastTarget = false;
        StartCoroutine(RippleRoutine(img));
    }

    IEnumerator RippleRoutine(Image img)
    {
        var t = img.rectTransform;
        for (float e = 0; e < 0.45f; e += Time.unscaledDeltaTime)
        {
            float k = e / 0.45f;
            t.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.6f, FeedLayout.EaseOutCubic(k));
            img.color = new Color(1f, 1f, 1f, 0.5f * (1f - k));
            yield return null;
        }
        Destroy(img.gameObject);
    }

    static IEnumerator Tween(float time, Action<float> step)
    {
        for (float e = 0; e < time; e += Time.unscaledDeltaTime)
        {
            step(e / time);
            yield return null;
        }
        step(1f);
    }

    void StopAnim()
    {
        if (anim != null) StopCoroutine(anim);
        anim = null;
    }

    static float Ease(float speed, float dt) => 1f - Mathf.Exp(-speed * dt);
}
