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
    [Tooltip("Closed while this item is still where it started (MR. บิด: take the banana out of his hand first).")]
    public DraggableItem blockedBy;
    [Tooltip("Swap spot: the accepted item comes back as this item id (empty bucket in the sea -> water bucket).")]
    public string gives;
    [Tooltip("Where the given item appears (default: beside this spot, in its parent).")]
    public RectTransform giveParent;
    [Tooltip("How many of the item it takes before it is done (Sakamoto: 5 snacks). Each one is eaten.")]
    public int needed = 1;
    [Tooltip("Shows 'n/needed' while collecting (optional).")]
    public UnityEngine.UI.Text counter;
    public UnityEvent onAccepted = new UnityEvent();
    /// <summary>Fires on each accepted item while collecting (count so far).</summary>
    public UnityEvent<int> onProgress = new UnityEvent<int>();
    /// <summary>Fires with the item a swap spot gave back.</summary>
    public event System.Action<DraggableItem> onGiven;

    public bool Done { get; private set; }
    public RectTransform Rect => (RectTransform)transform;
    /// <summary>True while <see cref="blockedBy"/> hasn't been taken away yet.</summary>
    public bool Blocked => blockedBy != null && blocked;

    public int Count { get; private set; }

    HintPulse pulse;
    bool blocked = true;

    void Awake()
    {
        pulse = GetComponentInChildren<HintPulse>(true);
        if (blockedBy)
        {
            // The hint shows once the blocker is gone (it would peek out around the banana).
            if (hint) hint.SetActive(false);
            blockedBy.onLeftOrigin += _ =>
            {
                blocked = false;
                if (hint && !Done) hint.SetActive(true);
            };
        }
        ShowCount();
    }

    void ShowCount()
    {
        if (counter && needed > 1) counter.text = $"{Count}/{needed}";
    }

    public bool Wants(DraggableItem item) => !Done && !Blocked && item != null && item.itemId == accepts;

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
                // Right item, but something is still in the way: the blocker wiggles "move me".
                if (Blocked && item && item.itemId == accepts) Tween.PunchScale(blockedBy.transform, 0.25f, 0.35f, true);
            }
            return false;
        }
        Count++;
        ShowCount();
        if (Count < needed)
        {
            // Collecting: eat this one, the spot stays open for the next.
            SetMagnet(false);
            Juice.Correct(Rect, item.DragDirection, item.Art);
            if (counter) Tween.PunchScale(counter.transform, 0.35f, 0.3f, true);
            StartCoroutine(Absorb(item));
            onProgress.Invoke(Count);
            return true;
        }
        Done = true;
        SetMagnet(false);
        Juice.Correct(Rect, item.DragDirection, item.Art);
        if (hint) hint.SetActive(false);
        if (consume || !string.IsNullOrEmpty(gives)) StartCoroutine(Absorb(item));
        else item.SnapInto(Rect);
        if (!string.IsNullOrEmpty(gives)) StartCoroutine(Give());
        onAccepted.Invoke();
        return true;
    }

    // Swap spot: the new item pops out where the old one went in, ready to be carried on.
    IEnumerator Give()
    {
        yield return new WaitForSecondsRealtime(0.3f);
        var catalog = ItemCatalog.Instance;
        if (!catalog) yield break;
        var parent = giveParent ? giveParent : (RectTransform)Rect.parent;
        var item = catalog.Create(gives, parent);
        if (!item) yield break;
        var t = (RectTransform)item.transform;
        t.anchoredPosition = giveParent ? Vector2.zero : Rect.anchoredPosition;
        onGiven?.Invoke(item);
        t.localScale = Vector3.zero;
        Juice.Reward(t);
        for (float e = 0; e < 0.45f; e += Time.unscaledDeltaTime)
        {
            t.localScale = Vector3.one * Mathf.LerpUnclamped(0f, 1f, Tween.Evaluate(Ease.OutBack, e / 0.45f));
            yield return null;
        }
        t.localScale = Vector3.one;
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
