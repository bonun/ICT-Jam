using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Input area of the comment sheet. Header: drag down to close. Backdrop: tap to close.
/// Both swallow drags so they never reach the reel behind the sheet.
/// </summary>
public class SheetInput : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public enum Kind { Header, Backdrop }

    public CommentSheet sheet;
    public Kind kind = Kind.Header;

    public void OnPointerClick(PointerEventData e)
    {
        if (kind == Kind.Backdrop && !e.dragging) sheet.Close();
    }

    public void OnBeginDrag(PointerEventData e) => sheet.BeginDrag(e);
    public void OnDrag(PointerEventData e) => sheet.Drag(e);
    public void OnEndDrag(PointerEventData e) => sheet.EndDrag(e);
}
