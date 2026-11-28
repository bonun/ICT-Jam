using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Debug view of the feed grid: press G in Play mode to show the 8 pt grid and the layout zones
/// (margins, action column, info block) on every phone, to check that the UI lines up.
/// </summary>
public class GridOverlay : MonoBehaviour
{
    public GameObject[] overlays;
    public Key toggleKey = Key.G;
    public bool visibleOnStart = false;

    void Start() => SetVisible(visibleOnStart);

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb[toggleKey].wasPressedThisFrame)
            SetVisible(overlays.Length > 0 && overlays[0] && !overlays[0].activeSelf);
    }

    public void SetVisible(bool on)
    {
        foreach (var o in overlays)
            if (o) o.SetActive(on);
    }
}
