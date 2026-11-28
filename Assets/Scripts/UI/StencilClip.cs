using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// RectMask2D does not support rotation: it clips to a rect built from only the bottom-left and
/// top-right corners in canvas space, so when a phone leans in (PhoneShake's active tilt) the clip
/// slides inside the glass and cuts a slanted strip off the feed. A stencil <see cref="Mask"/> clips
/// by the real, rotated shape. This swaps the one for the other under a phone.
/// </summary>
public static class StencilClip
{
    /// <summary>Replaces every RectMask2D under <paramref name="root"/> (inactive ones too) with a Mask.</summary>
    public static void Convert(Transform root)
    {
        if (!root) return;
        foreach (var rm in root.GetComponentsInChildren<RectMask2D>(true))
        {
            var go = rm.gameObject;
            Object.DestroyImmediate(rm);
            Use(go);
        }
    }

    /// <summary>Adds a stencil Mask to <paramref name="go"/>. A visible graphic is kept as the mask's
    /// own picture; otherwise an opaque, hidden Image does the masking (an alpha-0 one can be culled).</summary>
    public static Mask Use(GameObject go)
    {
        var mask = go.GetComponent<Mask>();
        if (mask) return mask;
        var g = go.GetComponent<Graphic>();
        bool visible = g && g.color.a > 0.001f;
        if (!g)
        {
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            g = img;
        }
        if (!visible) g.color = Color.white;
        mask = go.AddComponent<Mask>();
        mask.showMaskGraphic = visible;
        return mask;
    }
}
