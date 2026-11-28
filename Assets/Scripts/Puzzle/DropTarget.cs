using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A spot on a post that wants one item (the silhouette, a hand, the anchor's face, the empty
/// like button). Drop the right item here to accept it (Medium juice: flash, hitstop, punch,
/// ring); a wrong item shakes the spot "no" and the item returns to where it came from.
/// Once accepted the spot is closed for good.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class DropTarget : MonoBehaviour
{
    [Tooltip("ItemDef id this spot accepts.")]
    public string accepts;
    [Tooltip("Remove the item when accepted (e.g. the heart becomes the like button). Otherwise it snaps in and stays.")]
    public bool consume;
    [Tooltip("Placeholder look of the empty spot (silhouette, '???'). Hidden once the item is in.")]
    public GameObject hint;
    [Tooltip("Distance (screen units) around the spot where the right item is pulled in.")]
    public float magnetRadius = 70f;
    public UnityEvent onAccepted = new UnityEvent();

    public bool Done { get; private set; }
    public RectTransform Rect => (RectTransform)transform;

    HintPulse pulse;

    void Awake() => pulse = GetComponentInChildren<HintPulse>(true);

    public bool Wants(DraggableItem item) => !Done && item != null && item.itemId == accepts;

    /// <summary>Hover feedback while the right item is near: the hint pulses faster.</summary>
    public void SetMagnet(bool on)
    {
        if (pulse) pulse.speed = on ? 9f : 2.4f;
    }

    public bool TryAccept(DraggableItem item)
    {
        if (!Wants(item))
        {
            if (!Done)
            {
                StartCoroutine(Shake());
                Juice.Wrong(Rect, item ? item.Art : null);
            }
            return false;
        }
        Done = true;
        SetMagnet(false);
        Juice.Correct(Rect, item.DragDirection, item.Art);
        if (hint) hint.SetActive(false);
        if (consume) StartCoroutine(Absorb(item));
        else item.SnapInto(Rect);
        onAccepted.Invoke();
        return true;
    }

    // Item is sucked into the spot (world time: it holds during the hitstop, then goes).
    IEnumerator Absorb(DraggableItem item)
    {
        item.draggable = false;
        var t = (RectTransform)item.transform;
        t.SetParent(Rect, true);
        Vector2 from = t.anchoredPosition;
        Vector3 s0 = t.localScale;
        for (float e = 0; e < 0.22f; e += Time.deltaTime)
        {
            float k = Tween.Evaluate(Ease.InBack, e / 0.22f);
            t.anchoredPosition = Vector2.LerpUnclamped(from, Vector2.zero, k);
            t.localScale = Vector3.LerpUnclamped(s0, Vector3.zero, k);
            yield return null;
        }
        Destroy(item.gameObject);
    }

    IEnumerator Shake()
    {
        var t = Rect;
        var p = t.anchoredPosition;
        for (float e = 0; e < 0.24f; e += Time.unscaledDeltaTime)
        {
            t.anchoredPosition = p + new Vector2(Mathf.Sin(e * 70f) * 9f * (1f - e / 0.24f), 0);
            yield return null;
        }
        t.anchoredPosition = p;
    }
}
