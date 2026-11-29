using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Item on a post (or in a comment). Drag it around and across to the other phone.
/// This object is the LOGIC: it jumps straight to the finger. Its ItemVisual child is the look
/// and lags behind with tilt, stretch, shadow and lift (Balatro-style).
///   press          anticipation squash (2 frames)
///   pick up        lift + OutBack pop, moved to the DragLayer (never clipped between phones)
///   drag           noodle speed lines + sweat/star icons when fast; a pulse + whoosh when crossing
///                  into the other phone; RGB-split "rift" while between the phones
///   near its spot  magnet: pulled 30% toward the spot, grows to 1.1, spot pulses faster, tick
///   drop on spot   the spot accepts (Medium juice) or rejects it
///   wrong / outside  "no" shake 0.1 s, then flies back in 0.22 s (OutBack) inside the DragLayer
///   drop on a post stays there (land squash + debris)
/// Worn items (carrySize set): an item can rest bigger and tilted on its post, e.g. glasses worn on
/// a face in the picture. Picking it up eases it to carrySize and upright; flying back puts it
/// back on exactly as it was.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class DraggableItem : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Tooltip("ItemDef id: what DropTargets check.")]
    public string itemId;
    public bool draggable = true;
    public ItemVisual visual;
    public float returnTime = 0.22f;
    public float noShakeTime = 0.1f;
    public float trailSpeed = 900f;
    [Tooltip("Size while carried (zero = keep its size). Set it for an item that rests bigger or tilted on its post.")]
    public Vector2 carrySize;
    public float reshapeTime = 0.18f;
    public UnityEvent onClicked;
    /// <summary>Fires when the item lands in a different phone than it started in.</summary>
    public UnityEvent<PhoneScreen> onMovedToPhone;
    /// <summary>Fires once the item has left its starting parent for good (e.g. taken out of a comment).</summary>
    public event System.Action<DraggableItem> onLeftOrigin;
    /// <summary>Fires when a drag lifts the item; onReturned when a fly-back has put it back in place.</summary>
    public event System.Action<DraggableItem> onPickedUp, onReturned;

    /// <summary>The image that shows the item (for flashes and after-images).</summary>
    public Image Art => visual && visual.art ? visual.art : GetComponent<Image>();
    /// <summary>Direction the item was moving when dropped (screen units).</summary>
    public Vector2 DragDirection { get; private set; }

    RectTransform rect;
    Canvas canvas;
    Transform startParent;
    int startSibling;
    Vector2 startPos, startSize;
    Quaternion startRot;
    Vector3 startScale = Vector3.one;
    bool startHideShadow;
    Coroutine reshape;
    Vector3 startWorld, grabOffset, lastPos;
    Vector2 velocity;
    bool dragging;
    float lastGhost, lastIcon, lastSpeed;
    Vector3 lastTrail;
    PhoneScreen overPhone;
    DropTarget magnet;
    Coroutine flight;

    void Awake()
    {
        rect = (RectTransform)transform;
        canvas = GetComponentInParent<Canvas>().rootCanvas;
        if (!visual) visual = GetComponentInChildren<ItemVisual>(true);
    }

    RectTransform Layer => DragLayer.Instance ? DragLayer.Instance.Rect : (RectTransform)canvas.transform;

    public void OnPointerDown(PointerEventData e)
    {
        if (!draggable) return;
        rect.SetAsLastSibling();
        if (visual) visual.Squash(new Vector2(0.9f, 0.9f), 0.08f);         // anticipation
    }

    public void OnPointerUp(PointerEventData e) { }

    public void OnPointerClick(PointerEventData e)
    {
        if (dragging) return;
        onClicked?.Invoke();
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (!draggable) return;
        if (flight != null) { StopCoroutine(flight); flight = null; }
        dragging = true;
        RememberStart();
        overPhone = PhoneAt(e);
        Juice.Pickup(rect);

        // Out of the masked screen, onto the top layer, so it can travel over both phones.
        rect.SetParent(Layer, true);
        rect.SetAsLastSibling();
        if (WorldPoint(e, out var p)) grabOffset = rect.position - p;
        lastPos = rect.position;
        velocity = Vector2.zero;
        if (visual)
        {
            visual.Loose = true;
            visual.SetLift(true);
            visual.PickupSquash();
            visual.hideRestShadow = false;               // once taken off, it is an ordinary item
        }
        lastTrail = rect.position;
        onPickedUp?.Invoke(this);

        // Worn item (bigger / tilted on its post): ease to the carry size, upright, under the finger.
        if (carrySize != Vector2.zero && (rect.sizeDelta != carrySize || rect.localRotation != Quaternion.identity))
        {
            if (reshape != null) StopCoroutine(reshape);
            reshape = StartCoroutine(Reshape(carrySize, Quaternion.identity));
        }
    }

    void RememberStart()
    {
        startParent = rect.parent;
        startSibling = rect.GetSiblingIndex();
        startPos = rect.anchoredPosition;
        startWorld = rect.position;
        startSize = rect.sizeDelta;
        startRot = rect.localRotation;
        startScale = rect.localScale;
        startHideShadow = visual && visual.hideRestShadow;
    }

    // Size and rotation ease to the carry pose; the grab point shrinks with the item so it stays
    // under the finger instead of hanging off to one side.
    IEnumerator Reshape(Vector2 size, Quaternion rot)
    {
        Vector2 s0 = rect.sizeDelta;
        Quaternion r0 = rect.localRotation;
        float ratio = s0.x > 0.01f ? size.x / s0.x : 1f;
        Vector3 g0 = grabOffset, g1 = grabOffset * ratio;
        for (float e = 0; e < reshapeTime; e += Time.unscaledDeltaTime)
        {
            float k = Tween.Evaluate(Ease.OutBack, e / reshapeTime);
            rect.sizeDelta = Vector2.LerpUnclamped(s0, size, k);
            rect.localRotation = Quaternion.SlerpUnclamped(r0, rot, k);
            if (dragging) grabOffset = Vector3.LerpUnclamped(g0, g1, k);
            yield return null;
        }
        rect.sizeDelta = size;
        rect.localRotation = rot;
        if (dragging) grabOffset = g1;
        reshape = null;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!dragging) return;
        if (!WorldPoint(e, out var p)) return;
        Vector3 target = p + grabOffset;

        // Which phone is the finger over? Crossing into the other one gets a pulse + whoosh.
        var phone = PhoneAt(e);
        if (phone && phone != overPhone) Juice.BorderCross(phone);
        overPhone = phone ? phone : overPhone;
        if (visual) visual.SetRift(phone == null);              // in the gap between the phones

        // Magnet: the spot that wants this item pulls it in when close.
        var spot = phone ? SpotNear(phone, target) : null;
        if (spot != magnet)
        {
            if (magnet) { magnet.SetMagnet(false); if (visual) visual.SetMagnet(false); }
            magnet = spot;
            if (magnet) { magnet.SetMagnet(true); if (visual) visual.SetMagnet(true); Juice.Magnet(magnet.Rect); }
        }
        if (magnet) target = Vector3.Lerp(target, magnet.Rect.position, 0.3f);
        rect.position = target;

        // Speed (screen units) for the drop direction and the trail.
        float unit = Mathf.Max(0.0001f, rect.lossyScale.x);
        float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
        velocity = Vector2.Lerp(velocity, (Vector2)(rect.position - lastPos) / unit / dt, 0.4f);
        lastPos = rect.position;
        Trail(velocity.magnitude > trailSpeed);
    }

    // Noodle speed lines behind a fast item, and now and then a sweat drop or star.
    void Trail(bool fast)
    {
        if (!fast) { lastTrail = rect.position; return; }
        if (Time.unscaledTime - lastGhost > 0.04f)
        {
            lastGhost = Time.unscaledTime;
            float unit = Mathf.Max(0.0001f, Layer.lossyScale.x);
            Vector3 move = rect.position - lastTrail;
            if (move.magnitude / unit > 30f)
            {
                LineFx.Dash(Layer, lastTrail, rect.position, 16f, 0.2f);
                // Manga speed streaks trailing behind the item, along its motion.
                if (Time.unscaledTime - lastSpeed > 0.12f)
                {
                    lastSpeed = Time.unscaledTime;
                    float ang = Mathf.Atan2(move.y, move.x) * Mathf.Rad2Deg;
                    LineFx.Speed(Layer, rect.position - move.normalized * 90f * rect.lossyScale.x, new Vector2(200f, 110f), ang, 0.17f);
                }
            }
            lastTrail = rect.position;
        }
        if (Time.unscaledTime - lastIcon > 0.4f)
        {
            lastIcon = Time.unscaledTime;
            var off = (Vector3)(Random.insideUnitCircle.normalized * 70f) * rect.lossyScale.x;
            LineFx.Icon(Layer, rect.position + off, Random.value < 0.6f ? LineFx.Kind.Sweat : LineFx.Kind.Star, 46f, 0.3f,
                        Random.value < 0.6f ? new Color(0.75f, 0.92f, 1f) : new Color(1f, 0.9f, 0.35f));
        }
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!dragging) return;
        dragging = false;
        if (visual) visual.SetRift(false);
        DragDirection = velocity.sqrMagnitude > 100f ? velocity.normalized : Vector2.down;
        if (visual) visual.SetLift(false);
        var held = magnet;
        if (magnet) { magnet.SetMagnet(false); if (visual) visual.SetMagnet(false); magnet = null; }

        var target = PhoneAt(e);
        if (target == null) { ReturnToStart(); return; }

        // A puzzle spot decides first: the magnet's spot, or any spot under the finger.
        var page = target.CurrentPage;
        DropTarget hit = held;
        if (!hit)
            foreach (var t in Spots(target))
            {
                if (!t.isActiveAndEnabled || t.Done) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(t.Rect, e.position, e.pressEventCamera)) { hit = t; break; }
            }
        if (hit)
        {
            if (hit.TryAccept(this)) LeftOrigin();
            else ReturnToStart();
            return;
        }

        // Otherwise land on the post showing; it stays there when the phone scrolls.
        var post = page.GetComponent<FeedPost>();
        var layer = post != null && post.itemLayer != null ? post.itemLayer : page;
        rect.SetParent(layer, true);
        ClampInside(layer);
        if (visual) { visual.Loose = true; visual.Squash(new Vector2(1.18f, 0.84f), 0.22f); StartCoroutine(SettleVisual()); }
        Juice.Land(rect);
        if (startParent == null || startParent.GetComponentInParent<PhoneScreen>() != target)
            onMovedToPhone?.Invoke(target);
        LeftOrigin();
    }

    // Let the visual catch up after a drop, then pin it to the root again.
    IEnumerator SettleVisual()
    {
        yield return new WaitForSecondsRealtime(0.25f);
        if (visual && !dragging) visual.Loose = false;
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
        draggable = false;
        rect.SetParent(spot, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = spot.rect.size;
        rect.localScale = Vector3.one;
        if (visual) { visual.Loose = false; visual.SnapNow(); visual.Squash(new Vector2(0.6f, 0.6f), 0.35f); }
    }

    /// <summary>Fly back to where the drag started (fast, inside the DragLayer), then re-parent.</summary>
    public void ReturnToStart()
    {
        if (startParent == null) return;     // origin is gone (e.g. comment list rebuilt): stay put
        if (flight != null) StopCoroutine(flight);
        if (reshape != null) { StopCoroutine(reshape); reshape = null; }
        flight = StartCoroutine(Fly());
    }

    IEnumerator Fly()
    {
        rect.SetParent(Layer, true);
        if (visual) visual.Loose = true;      // the visual trails behind with its own soft bounce
        // "No" head-shake first, then the fly back.
        Vector3 from = rect.position;
        float amp = 14f * rect.lossyScale.x;
        for (float e = 0; e < noShakeTime; e += Time.unscaledDeltaTime)
        {
            rect.position = from + Vector3.right * amp * Mathf.Sin(e / noShakeTime * Mathf.PI * 4f) * (1f - e / noShakeTime);
            yield return null;
        }
        rect.position = from;
        // A worn item grows and tilts back into its resting pose on the way.
        Vector2 size0 = rect.sizeDelta;
        Quaternion rot0 = rect.localRotation;
        for (float e = 0; e < returnTime; e += Time.unscaledDeltaTime)
        {
            float k = Tween.Evaluate(Ease.OutBack, e / returnTime);
            rect.position = Vector3.LerpUnclamped(from, startWorld, k);
            rect.sizeDelta = Vector2.LerpUnclamped(size0, startSize, k);
            rect.localRotation = Quaternion.SlerpUnclamped(rot0, startRot, k);
            yield return null;
        }
        if (startParent)
        {
            rect.SetParent(startParent, false);
            rect.SetSiblingIndex(Mathf.Min(startSibling, startParent.childCount - 1));
            rect.anchoredPosition = startPos;
            rect.sizeDelta = startSize;
            rect.localRotation = startRot;
            rect.localScale = startScale;
            if (visual) visual.hideRestShadow = startHideShadow;
            onReturned?.Invoke(this);
        }
        yield return new WaitForSecondsRealtime(0.12f);
        if (visual) visual.Loose = false;
        flight = null;
    }

    /// <summary>Dev only (FeelLab screenshots): fly to a point as if dragged fast, then come back.</summary>
    public void DebugFly(Vector3 to, float time)
    {
        if (!draggable || dragging) return;
        StartCoroutine(DebugFlyRoutine(to, time));
    }

    IEnumerator DebugFlyRoutine(Vector3 to, float time)
    {
        RememberStart();
        rect.SetParent(Layer, true);
        if (visual) { visual.Loose = true; visual.SetLift(true); visual.PickupSquash(); }
        Juice.Pickup(rect);
        Vector3 from = rect.position;
        lastTrail = from;
        for (float e = 0; e < time; e += Time.unscaledDeltaTime)
        {
            rect.position = Vector3.Lerp(from, to, Tween.Evaluate(Ease.InOutCubic, e / time));
            if (visual) visual.SetRift(PhoneAtWorld(rect.position) == null);
            Trail(true);
            yield return null;
        }
        if (visual) { visual.SetLift(false); visual.SetRift(false); }
        Juice.Wrong(rect, Art);
        ReturnToStart();
    }

    // ---- helpers ----

    PhoneScreen PhoneAt(PointerEventData e)
    {
        foreach (var s in FindObjectsByType<PhoneScreen>(FindObjectsInactive.Exclude))
            if (RectTransformUtility.RectangleContainsScreenPoint(s.Rect, e.position, e.pressEventCamera)) return s;
        return null;
    }

    PhoneScreen PhoneAtWorld(Vector3 world)
    {
        var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, world);
        foreach (var s in FindObjectsByType<PhoneScreen>(FindObjectsInactive.Exclude))
            if (RectTransformUtility.RectangleContainsScreenPoint(s.Rect, sp, cam)) return s;
        return null;
    }

    /// <summary>The spots a drop on this phone can reach: the open comment sheet's (a comment
    /// picture), else the post showing.</summary>
    static DropTarget[] Spots(PhoneScreen phone)
    {
        var sheet = phone.GetComponentInChildren<CommentSheet>();
        if (sheet && sheet.IsOpen) return sheet.GetComponentsInChildren<DropTarget>();
        var page = phone.CurrentPage;
        return page ? page.GetComponentsInChildren<DropTarget>() : new DropTarget[0];
    }

    DropTarget SpotNear(PhoneScreen phone, Vector3 world)
    {
        DropTarget best = null; float bestD = float.MaxValue;
        foreach (var t in Spots(phone))
        {
            if (!t.isActiveAndEnabled || !t.Wants(this)) continue;
            float unit = Mathf.Max(0.0001f, t.Rect.lossyScale.x);
            float reach = (Mathf.Max(t.Rect.rect.width, t.Rect.rect.height) * 0.5f + t.magnetRadius) * unit;
            float d = Vector2.Distance(t.Rect.position, world);
            if (d < reach && d < bestD) { best = t; bestD = d; }
        }
        return best;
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
