using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Shows an Outline ring on a menu button only while it is selected (keyboard or gamepad focus).
/// Put it on the same GameObject as the Button and its Outline.
/// </summary>
[RequireComponent(typeof(Outline))]
public class MenuFocusRing : MonoBehaviour, ISelectHandler, IDeselectHandler
{
    Outline ring;

    void Awake()
    {
        ring = GetComponent<Outline>();
        ring.enabled = false;
    }

    public void OnSelect(BaseEventData eventData) => ring.enabled = true;

    public void OnDeselect(BaseEventData eventData) => ring.enabled = false;
}
