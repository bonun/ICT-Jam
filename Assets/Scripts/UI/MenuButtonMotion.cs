using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Motion for a menu button (unscaled time, so it also runs while the game is slowed or paused):
///   focus / hover : eases up to <see cref="focusScale"/> (the mouse hovering also takes the
///                   keyboard/gamepad focus, so there is one highlighted button at a time)
///   press         : a quick squash to <see cref="pressScale"/>, then springs back
///   breathe       : optional slow pulse while idle (the primary button)
/// </summary>
public class MenuButtonMotion : MonoBehaviour, ISelectHandler, IDeselectHandler,
    IPointerEnterHandler, IPointerDownHandler, IPointerUpHandler, ISubmitHandler
{
    public float focusScale = 1.06f;
    public float pressScale = 0.92f;
    public bool breathe;
    public float breatheAmount = 0.025f;
    public float breatheSpeed = 2.2f;

    bool focused, pressed;
    float scale = 1f, kick;

    public void OnSelect(BaseEventData e) => focused = true;
    public void OnDeselect(BaseEventData e) { focused = false; pressed = false; }

    public void OnPointerEnter(PointerEventData e)
    {
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(gameObject);
    }

    public void OnPointerDown(PointerEventData e) => pressed = true;
    public void OnPointerUp(PointerEventData e) => pressed = false;
    public void OnSubmit(BaseEventData e) => kick = 1f;          // keyboard / gamepad press

    void OnDisable()
    {
        focused = pressed = false;
        scale = 1f; kick = 0f;
        transform.localScale = Vector3.one;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float target = pressed ? pressScale : focused ? focusScale : 1f;
        scale = Mathf.Lerp(scale, target, 1f - Mathf.Exp(-dt * (pressed ? 30f : 14f)));
        kick = Mathf.MoveTowards(kick, 0f, dt * 6f);
        float s = scale * (1f - 0.08f * Mathf.Sin(kick * Mathf.PI));
        if (breathe && !pressed) s *= 1f + breatheAmount * Mathf.Sin(Time.unscaledTime * breatheSpeed);
        transform.localScale = new Vector3(s, s, 1f);
    }
}
