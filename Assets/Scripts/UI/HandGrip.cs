using UnityEngine;

/// <summary>
/// Animates the four fingers that wrap around the back of a phone, in step with the thumb:
///   - idle: a slow, slightly out-of-phase "breathing" so the hand feels alive
///   - swipe held: the fingers squeeze in (grip) and lean with the drag
///   - scroll up / down: a staggered wave runs through the fingers in the scroll direction
///     (up = little finger first, down = index finger first), and the whole hand bobs
/// Fingers are ordered top (index) to bottom (little). Each finger's pivot is its base joint
/// behind the phone; local +x points out past the phone's edge (the right hand's rig is mirrored).
/// </summary>
public class HandGrip : MonoBehaviour
{
    public PhoneScreen phone;
    public ThumbSwipe thumb;
    [Tooltip("Index, middle, ring, little: top to bottom.")]
    public RectTransform[] fingers;
    [Tooltip("Rigs moved together for the hand bob (the hand-back rig and the thumb rig).")]
    public RectTransform[] rigs;

    [Header("Grip while swiping")]
    public float gripIn = 10f;           // fingers pull toward the phone
    public float dragLean = 0.012f;      // degrees per unit of drag
    public float maxLean = 5f;

    [Header("Scroll wave")]
    public float waveOut = 14f;          // fingertips flick out past the edge
    public float waveTilt = 7f;          // degrees, in the scroll direction
    public float waveTime = 0.38f;
    public float waveStagger = 0.05f;
    public float handBob = 6f;

    [Header("Idle")]
    public float breathe = 1.5f;
    public float breatheSpeed = 1.4f;

    Vector2[] fingerRest;
    Vector2[] rigRest;
    float[] waveStart;
    int waveDir;
    float bobStart = -10f, grip, lean;

    void Awake()
    {
        fingerRest = new Vector2[fingers.Length];
        for (int i = 0; i < fingers.Length; i++) fingerRest[i] = fingers[i].anchoredPosition;
        rigRest = new Vector2[rigs.Length];
        for (int i = 0; i < rigs.Length; i++) rigRest[i] = rigs[i].anchoredPosition;
        waveStart = new float[fingers.Length];
        for (int i = 0; i < waveStart.Length; i++) waveStart[i] = -10f;
    }

    void OnEnable()
    {
        if (thumb) thumb.onSwipe += PlayWave;
    }

    void OnDisable()
    {
        if (thumb) thumb.onSwipe -= PlayWave;
    }

    /// <summary>Runs the finger wave for a scroll. dir: +1 = up (next post), -1 = down.</summary>
    public void PlayWave(int dir)
    {
        waveDir = dir;
        float now = Time.unscaledTime;
        int n = fingers.Length;
        for (int k = 0; k < n; k++)
        {
            // Up: the motion travels bottom -> top, like the feed moving up. Down: top -> bottom.
            int i = dir > 0 ? n - 1 - k : k;
            waveStart[i] = now + k * waveStagger;
        }
        bobStart = now;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
        bool swiping = phone && phone.IsSwiping;

        float k = 1f - Mathf.Exp(-(swiping ? 18f : 8f) * dt);
        grip = Mathf.Lerp(grip, swiping ? 1f : 0f, k);
        float targetLean = swiping ? Mathf.Clamp(phone.DragOffset * dragLean, -maxLean, maxLean) : 0f;
        lean = Mathf.Lerp(lean, targetLean, k);

        for (int i = 0; i < fingers.Length; i++)
        {
            float x = -gripIn * grip + Mathf.Sin(now * breatheSpeed + i * 0.8f) * breathe * (1f - grip);
            float rot = lean;

            float t = (now - waveStart[i]) / waveTime;
            if (t >= 0f && t <= 1f)
            {
                // Out and back with a little overshoot; tilt kicks in the scroll direction.
                float pulse = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.35f);
                x += waveOut * pulse;
                rot += waveDir * waveTilt * Mathf.Sin(t * Mathf.PI * 1.5f) * (1f - t);
            }

            fingers[i].anchoredPosition = fingerRest[i] + new Vector2(x, 0);
            fingers[i].localRotation = Quaternion.Euler(0, 0, rot);
        }

        // Whole hand: squeezes down a touch while gripping, bobs with the scroll.
        float bt = (now - bobStart) / waveTime;
        float bob = bt >= 0f && bt <= 1f ? waveDir * handBob * Mathf.Sin(bt * Mathf.PI) * (1f - bt) : 0f;
        var offset = new Vector2(0, bob - 3f * grip);
        for (int i = 0; i < rigs.Length; i++) rigs[i].anchoredPosition = rigRest[i] + offset;
    }
}
