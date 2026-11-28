using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The visible part of a DraggableItem (Balatro-style logic/visual split).
/// The item root is the logic: it jumps straight to the finger. This child keeps its OWN world
/// position and lerps it toward the root in LateUpdate, then writes it back, so it really lags
/// behind (a child left in local space would move 1:1 with the root and never lag or tilt).
/// From that lag it gets: velocity tilt, a speed stretch, a shadow pushed opposite the tilt,
/// an idle wobble while held, lift (bigger + hard shadow further away) and squash punches.
/// Art direction: tilt = clamp(-dx * 0.45, +-18 deg); pickup squash (1.35,0.72)->(0.88,1.22)->(1.15,1.15)
/// in 0.15 s; magnet 1.22x with a 1-unit jitter; RGB-split "rift" copies while crossing the gap.
/// When the item is just sitting on a post (not loose) it snaps to the root exactly.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class ItemVisual : MonoBehaviour
{
    public Image art;
    public RectTransform shadow;
    public float followSpeed = 18f;
    public float tiltPerUnit = 0.45f;      // degrees per unit of lag
    public float maxTilt = 18f;
    public float stretchPerSpeed = 0.00012f;
    public float maxStretch = 0.18f;
    public float wobble = 2.5f;            // degrees, while held
    public float liftAmount = 0.15f;       // held scale = 1 + liftAmount
    public float magnetAmount = 1.22f;
    [Tooltip("Hard drop shadow: black at this alpha, offset (+x, -y) when held.")]
    public float shadowAlpha = 0.45f;
    public Vector2 shadowOffset = new Vector2(18f, -18f);
    [Tooltip("No shadow while resting (e.g. glasses worn on a face in the picture). The held shadow still shows.")]
    public bool hideRestShadow;

    /// <summary>True while dragged or flying back: lag + tilt are on.</summary>
    public bool Loose { get; set; }

    RectTransform rt;
    Vector3 worldPos, lastWorld;
    bool hasPos;
    float tilt, lift, liftScale = 1f, magnetScale = 1f, phase, rift;
    bool magnetOn;
    Image riftR, riftC;
    Vector2 squash = Vector2.one, stretch = Vector2.one;
    Image shadowImg;

    void Awake()
    {
        rt = (RectTransform)transform;
        if (shadow) shadowImg = shadow.GetComponent<Image>();
    }

    void OnEnable() => hasPos = false;

    // ---- control (called by DraggableItem) ----

    public void SetLift(bool up)
    {
        float from = lift, toLift = up ? 1f : 0f;
        Tween.To(this, "lift", from, toLift, up ? 0.15f : 0.18f, v => { lift = v; liftScale = 1f + liftAmount * v; },
                 up ? Ease.OutCubic : Ease.OutCubic, true);
    }

    public void SetMagnet(bool on)
    {
        float from = magnetScale;
        magnetOn = on;
        Tween.To(this, "magnet", from, on ? magnetAmount : 1f, 0.15f, v => magnetScale = v, Ease.OutBack, true);
    }

    /// <summary>
    /// Pickup keys (relative to the held size 1.15): (1.35,0.72) -> (0.88,1.22) -> (1.15,1.15) in 0.15 s.
    /// </summary>
    public void PickupSquash()
    {
        float h = 1f + liftAmount;
        Vector2 a = new Vector2(1.35f, 0.72f) / h, b = new Vector2(0.88f, 1.22f) / h;
        Tween.Run(this, "squash", 0.15f, k =>
            squash = k < 0.45f ? Vector2.Lerp(a, b, k / 0.45f) : Vector2.Lerp(b, Vector2.one, Tween.Evaluate(Ease.OutCubic, (k - 0.45f) / 0.55f)),
            Ease.Linear, true, 0f, () => squash = Vector2.one);
    }

    /// <summary>"Dimensional rift": red and cyan copies of the art split apart while it crosses the gap.</summary>
    public void SetRift(bool on)
    {
        if (on && !riftR && art && art.sprite) { riftR = RiftCopy(new Color(1f, 0.15f, 0.3f, 0.75f)); riftC = RiftCopy(new Color(0.1f, 0.95f, 1f, 0.75f)); }
        float from = rift;
        if (Mathf.Approximately(from, on ? 1f : 0f)) return;
        Tween.To(this, "rift", from, on ? 1f : 0f, on ? 0.08f : 0.12f, v => rift = v, Ease.OutCubic, true);
    }

    Image RiftCopy(Color c)
    {
        var go = new GameObject("Rift", typeof(RectTransform));
        var r = (RectTransform)go.transform;
        r.SetParent(art.rectTransform.parent, false);
        r.SetSiblingIndex(art.rectTransform.GetSiblingIndex());          // behind the art
        var src = art.rectTransform;
        r.anchorMin = src.anchorMin; r.anchorMax = src.anchorMax; r.pivot = src.pivot;
        r.sizeDelta = src.sizeDelta; r.anchoredPosition = src.anchoredPosition;
        var img = go.AddComponent<Image>();
        img.sprite = art.sprite; img.preserveAspect = art.preserveAspect; img.color = c; img.raycastTarget = false;
        img.type = art.type; img.pixelsPerUnitMultiplier = art.pixelsPerUnitMultiplier;
        go.SetActive(false);
        return img;
    }

    /// <summary>Start squashed/stretched at <paramref name="from"/> and spring back to 1 (OutBack).</summary>
    public void Squash(Vector2 from, float time = 0.2f)
    {
        Tween.Run(this, "squash", time, k => squash = Vector2.LerpUnclamped(from, Vector2.one, k), Ease.OutBack, true, 0f,
                  () => squash = Vector2.one);
    }

    /// <summary>Jump the remembered position (e.g. after a reparent that teleports).</summary>
    public void SnapNow()
    {
        if (!rt) return;
        worldPos = lastWorld = rt.parent.position;
        hasPos = true;
    }

    // ---- motion ----

    void LateUpdate()
    {
        var parent = rt.parent;
        if (!parent) return;
        Vector3 target = parent.position;
        float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
        if (!hasPos) { worldPos = lastWorld = target; hasPos = true; }

        worldPos = Loose ? Vector3.Lerp(worldPos, target, 1f - Mathf.Exp(-followSpeed * dt)) : target;
        rt.position = worldPos;

        // Lag and speed in the root's units (independent of canvas scale).
        float unit = Mathf.Max(0.0001f, parent.lossyScale.x);
        Vector2 lag = (target - worldPos) / unit;
        Vector2 vel = (worldPos - lastWorld) / unit / dt;
        lastWorld = worldPos;

        bool calm = Juice.Instance && Juice.Instance.reduceMotion;
        phase += dt * 6f;
        float tiltTarget = Loose ? Mathf.Clamp(-lag.x * tiltPerUnit, -maxTilt, maxTilt) + (lift > 0.5f ? Mathf.Sin(phase) * wobble : 0f) : 0f;
        tilt = Mathf.Lerp(tilt, calm ? 0f : tiltTarget, 1f - Mathf.Exp(-14f * dt));
        rt.localRotation = Quaternion.Euler(0, 0, tilt);

        // Speed stretch along the motion (area roughly kept).
        Vector2 st = Vector2.one;
        if (Loose && !calm)
        {
            float sx = Mathf.Min(maxStretch, Mathf.Abs(vel.x) * stretchPerSpeed);
            float sy = Mathf.Min(maxStretch, Mathf.Abs(vel.y) * stretchPerSpeed);
            st = new Vector2(1f + sx - sy * 0.5f, 1f + sy - sx * 0.5f);
        }
        stretch = Vector2.Lerp(stretch, st, 1f - Mathf.Exp(-20f * dt));

        float s = liftScale * magnetScale;
        rt.localScale = new Vector3(squash.x * stretch.x * s, squash.y * stretch.y * s, 1f);

        // Magnet jitter: the item buzzes in place, 1 unit, stepped (not smooth) so it reads as excited.
        if (magnetOn && !calm && art)
            art.rectTransform.anchoredPosition = new Vector2(Mathf.Round(Random.Range(-1f, 1f)), Mathf.Round(Random.Range(-1f, 1f)));
        else if (art && art.rectTransform.anchoredPosition != Vector2.zero) art.rectTransform.anchoredPosition = Vector2.zero;

        if (riftR)
        {
            bool show = rift > 0.01f && !calm;
            riftR.gameObject.SetActive(show); riftC.gameObject.SetActive(show);
            if (show)
            {
                float d = 10f * rift + Mathf.Sin(phase * 4f) * 2f * rift;
                riftR.rectTransform.anchoredPosition = art.rectTransform.anchoredPosition + new Vector2(-d, d * 0.3f);
                riftC.rectTransform.anchoredPosition = art.rectTransform.anchoredPosition + new Vector2(d, -d * 0.3f);
            }
        }

        // Hard shadow (no blur): small at rest, (+18, -18) at 45% when held, pushed opposite the tilt.
        if (shadow)
        {
            shadow.anchoredPosition = new Vector2(tilt * 0.4f, 0f) + Vector2.Lerp(new Vector2(5f, -5f), shadowOffset, lift);
            if (shadowImg) shadowImg.color = new Color(0, 0, 0, Mathf.Lerp(hideRestShadow ? 0f : 0.2f, shadowAlpha, lift));
        }
    }
}
