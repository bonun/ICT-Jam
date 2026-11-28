using UnityEngine;

/// <summary>
/// Top-level layer (last child of the Canvas, outside every phone's screen mask) that holds the
/// item being dragged and its after-images, so nothing is clipped while crossing between phones.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class DragLayer : MonoBehaviour
{
    public static DragLayer Instance { get; private set; }
    public RectTransform Rect => (RectTransform)transform;

    void Awake() => Instance = this;
}
