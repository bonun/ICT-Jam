using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Comment list. Scrolls normally; pulling down past the top of the list closes the sheet.
/// </summary>
public class SheetScrollRect : ScrollRect
{
    public CommentSheet sheet;
    [Tooltip("How far (screen units) the list must be pulled down past its top to close the sheet.")]
    public float closePull = 56f;

    bool pulledPastTop;

    public override void OnBeginDrag(PointerEventData e)
    {
        pulledPastTop = false;
        base.OnBeginDrag(e);
    }

    public override void OnDrag(PointerEventData e)
    {
        base.OnDrag(e);
        // Content top sits at y = 0 when scrolled to the top; below 0 means pulled down past it.
        if (content && content.anchoredPosition.y < -closePull) pulledPastTop = true;
    }

    public override void OnEndDrag(PointerEventData e)
    {
        base.OnEndDrag(e);
        if (pulledPastTop && sheet) sheet.Close();
        pulledPastTop = false;
    }
}
