using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tiles a RawImage's texture across its rect (one tile = <see cref="tile"/> canvas units) and
/// scrolls it slowly: the halftone background behind the phones. Scaled time, so hitstop and
/// slow-mo hold it too.
/// </summary>
[RequireComponent(typeof(RawImage))]
public class ScrollingPattern : MonoBehaviour
{
    public float tile = 48f;
    [Tooltip("Tiles per second.")]
    public Vector2 speed = new Vector2(0.15f, -0.08f);

    RawImage raw;
    RectTransform rt;
    Vector2 offset;

    void Awake()
    {
        raw = GetComponent<RawImage>();
        rt = (RectTransform)transform;
    }

    void Update()
    {
        if (!(Juice.Instance && Juice.Instance.reduceMotion)) offset += speed * Time.deltaTime;
        offset.x %= 1f; offset.y %= 1f;
        Vector2 size = rt.rect.size / Mathf.Max(1f, tile);
        raw.uvRect = new Rect(offset, size);
    }
}
