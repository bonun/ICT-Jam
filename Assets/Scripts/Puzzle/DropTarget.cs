using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A spot on a post that wants one item (the silhouette, a hand, the anchor's face, the empty
/// like button). Drop the right item here to accept it; a wrong item shakes the spot and
/// bounces back to where it came from.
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
    public UnityEvent onAccepted = new UnityEvent();

    public bool Done { get; private set; }
    public RectTransform Rect => (RectTransform)transform;

    public bool TryAccept(DraggableItem item)
    {
        if (Done || item == null || item.itemId != accepts)
        {
            StartCoroutine(Shake());
            Juice.Feedback(JuiceTier.Small, Rect, new Color(1f, 0.3f, 0.35f));      // "no"
            return false;
        }
        Done = true;
        Juice.Feedback(JuiceTier.Medium, Rect, Color.white, new Color(1f, 0.85f, 0.25f));
        if (hint) hint.SetActive(false);
        if (consume) StartCoroutine(Absorb(item));
        else item.SnapInto(Rect);
        onAccepted.Invoke();
        return true;
    }

    IEnumerator Absorb(DraggableItem item)
    {
        item.draggable = false;
        var t = (RectTransform)item.transform;
        t.SetParent(Rect, true);
        Vector2 from = t.anchoredPosition;
        Vector3 s0 = t.localScale;
        for (float e = 0; e < 0.25f; e += Time.unscaledDeltaTime)
        {
            float k = FeedLayout.EaseOutCubic(e / 0.25f);
            t.anchoredPosition = Vector2.Lerp(from, Vector2.zero, k);
            t.localScale = Vector3.Lerp(s0, Vector3.zero, k);
            yield return null;
        }
        Destroy(item.gameObject);
    }

    IEnumerator Shake()
    {
        var t = Rect;
        var p = t.anchoredPosition;
        for (float e = 0; e < 0.3f; e += Time.unscaledDeltaTime)
        {
            t.anchoredPosition = p + new Vector2(Mathf.Sin(e * 60f) * 8f * (1f - e / 0.3f), 0);
            yield return null;
        }
        t.anchoredPosition = p;
    }
}
