using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Phone "haptic" motion on the phone's visual body (never the logic):
///   AddTrauma(x)   trauma-based shake: shake = trauma², real-time decay, smooth summed sines
///   Punch(dir, k)  directional kick that springs back (the "knockback" of a drop)
///   Push(scale)    depth push (e.g. 0.97 while the comment sheet is open)
///   PunchRotation  a quick roll kick (+-2.5 deg) that springs back
///   Active pose    the phone last touched leans in: scale 1.03 + 1.5 deg toward the centre;
///                  the other one sits back at 0.98 (eased over 0.2 s)
/// Always returns exactly to the rest pose.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class PhoneShake : MonoBehaviour
{
    public float decay = 1.8f;                       // trauma lost per real second
    public Vector2 maxOffset = new Vector2(14, 10);
    public float maxRoll = 1.5f;                     // degrees
    [Tooltip("Spring for the directional punch.")]
    public float punchStiffness = 900f;
    [Range(0f, 1f)] public float punchDamping = 0.35f;

    [Header("Active pose")]
    public float activeScale = 1.03f;
    public float idleScale = 0.98f;
    public float activeTilt = 1.5f;

    /// <summary>The phone the player touched last (null before the first touch).</summary>
    public static PhoneShake Active { get; private set; }

    /// <summary>Make this the active phone without a touch (e.g. its feed was just fixed by an
    /// item from the other phone): it leans in and its post's sound plays.</summary>
    public void MakeActive() => Active = this;

    RectTransform rt;
    Vector2 rest;
    float trauma, t;
    bool noRoll;
    Vector2 punch, punchVel;
    float push = 1f;
    float roll, rollVel;                     // punch rotation spring
    float pose = 1f, poseTilt;               // eased active-pose scale / tilt
    Canvas canvas;

    public float Trauma => trauma;
    public bool AtRest => trauma <= 0f && punch.sqrMagnitude < 0.01f && punchVel.sqrMagnitude < 0.01f &&
                          Mathf.Abs(roll) < 0.01f && Mathf.Abs(rollVel) < 0.1f &&
                          (rt == null || (rt.anchoredPosition - rest).sqrMagnitude < 0.01f);

    void Awake()
    {
        rt = (RectTransform)transform;
        rest = rt.anchoredPosition;
        canvas = GetComponentInParent<Canvas>();
    }

    void OnDisable() { if (Active == this) Active = null; }

    public void AddTrauma(float amount, bool reduceMotion = false)
    {
        trauma = Mathf.Clamp01(trauma + amount);    // hits add; they don't reset
        noRoll = reduceMotion;
    }

    /// <summary>Kick the phone along <paramref name="dir"/> by <paramref name="distance"/> units; it springs back.</summary>
    public void Punch(Vector2 dir, float distance)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        punchVel += dir.normalized * distance * Mathf.Sqrt(punchStiffness) * 1.2f;
    }

    /// <summary>Roll kick in degrees (sign = direction); springs back on the punch spring.</summary>
    public void PunchRotation(float degrees)
    {
        rollVel += degrees * Mathf.Sqrt(punchStiffness) * 1.2f;
    }

    public void Push(float scale, float time = 0.25f)
    {
        float from = push;
        Tween.To(this, "push", from, scale, time, v => push = v, Ease.OutBack, true);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);

        // punch spring
        float c = 2f * Mathf.Sqrt(punchStiffness) * punchDamping;
        punchVel += (-punchStiffness * punch - c * punchVel) * dt;
        punch += punchVel * dt;
        if (punch.sqrMagnitude < 0.0004f && punchVel.sqrMagnitude < 0.04f) { punch = Vector2.zero; punchVel = Vector2.zero; }

        rollVel += (-punchStiffness * roll - c * rollVel) * dt;
        roll += rollVel * dt;
        if (Mathf.Abs(roll) < 0.01f && Mathf.Abs(rollVel) < 0.1f) { roll = 0f; rollVel = 0f; }

        // Active pose: the touched phone leans in.
        var pointer = Pointer.current;
        if (pointer != null && pointer.press.wasPressedThisFrame)
        {
            var cam = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (RectTransformUtility.RectangleContainsScreenPoint(rt, pointer.position.ReadValue(), cam)) Active = this;
        }
        bool calm = Juice.Instance && Juice.Instance.reduceMotion;
        float poseTarget = Active == null ? 1f : Active == this ? activeScale : idleScale;
        float tiltTarget = Active == this && !calm ? -Mathf.Sign(rest.x) * activeTilt : 0f;
        float ease = 1f - Mathf.Exp(-dt / 0.2f * 4.6f);        // ~0.2 s to settle
        pose = Mathf.Lerp(pose, poseTarget, ease);
        poseTilt = Mathf.Lerp(poseTilt, tiltTarget, ease);

        Vector2 shake = Vector2.zero; float shakeRoll = 0f;
        if (trauma > 0f)
        {
            trauma = Mathf.Max(trauma - decay * dt, 0f);
            float s = trauma * trauma;
            t += dt * 30f;
            shake = new Vector2(maxOffset.x * s * Mathf.Sin(t * 1.7f), maxOffset.y * s * Mathf.Sin(t * 2.3f));
            shakeRoll = noRoll ? 0f : maxRoll * s * Mathf.Sin(t * 1.1f);
        }

        rt.anchoredPosition = rest + shake + punch;
        rt.localRotation = Quaternion.Euler(0, 0, shakeRoll + roll + poseTilt);
        rt.localScale = new Vector3(push * pose, push * pose, 1f);
    }
}
