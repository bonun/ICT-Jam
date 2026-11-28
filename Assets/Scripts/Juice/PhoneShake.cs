using UnityEngine;

/// <summary>
/// Phone "haptic buzz": trauma-based shake on the phone's visual body.
/// Shake = trauma², decays in real time, smooth summed sines (no per-frame random buzz),
/// and always returns exactly to the rest pose.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class PhoneShake : MonoBehaviour
{
    public float decay = 1.8f;                       // trauma lost per real second
    public Vector2 maxOffset = new Vector2(14, 10);
    public float maxRoll = 1.5f;                     // degrees

    RectTransform rt;
    Vector2 rest;
    float trauma, t;
    bool noRoll;

    void Awake()
    {
        rt = (RectTransform)transform;
        rest = rt.anchoredPosition;
    }

    public void AddTrauma(float amount, bool reduceMotion = false)
    {
        trauma = Mathf.Clamp01(trauma + amount);    // hits add; they don't reset
        noRoll = reduceMotion;
    }

    void Update()
    {
        if (trauma <= 0f) return;
        float dt = Time.unscaledDeltaTime;
        trauma = Mathf.Max(trauma - decay * dt, 0f);
        float s = trauma * trauma;
        t += dt * 30f;
        rt.anchoredPosition = rest + new Vector2(maxOffset.x * s * Mathf.Sin(t * 1.7f), maxOffset.y * s * Mathf.Sin(t * 2.3f));
        rt.localRotation = Quaternion.Euler(0, 0, noRoll ? 0f : maxRoll * s * Mathf.Sin(t * 1.1f));
        if (trauma == 0f)
        {
            rt.anchoredPosition = rest;
            rt.localRotation = Quaternion.identity;
        }
    }
}
