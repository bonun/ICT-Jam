using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum JuiceTier { Small, Medium, Large }

/// <summary>
/// One place that turns game events into feedback, so every event stays proportional
/// (game-feel tiers):
///   Small  : trauma 0.15, 4 particles, no flash         (like, item landing, reward sparkle)
///   Medium : trauma 0.40, 10 particles, light flash       (correct item in a puzzle spot)
///   Large  : trauma 0.85, 26 particles, flash, punch zoom (feed solved, level clear)
/// Shake is a phone "haptic buzz": it moves the phone's visual body only, never the logic.
/// Everything runs on unscaled time. There is no hit-stop: the game has no simulation running
/// on Time.timeScale, so freezing time would freeze nothing; the punch zoom does that job.
/// </summary>
public class Juice : MonoBehaviour
{
    public static Juice Instance { get; private set; }

    [Header("Accessibility")]
    [Range(0, 1)] public float shakeStrength = 1f;
    [Tooltip("Replaces white flashes with a faint tint (photosensitivity).")]
    public bool reduceFlash;
    [Tooltip("Turns off punch zoom, shake roll and the reels' slow zoom.")]
    public bool reduceMotion;

    [Header("Look")]
    public Sprite particleSprite;
    public Color[] sparkleColors = { Color.white, new Color(1f, 0.85f, 0.25f), new Color(0.35f, 0.85f, 1f) };

    static readonly (float trauma, int particles, float flash, float punch)[] Tiers =
    {
        (0.15f, 4, 0f, 0f),
        (0.40f, 10, 0.22f, 0f),
        (0.85f, 26, 0.45f, 0.04f),
    };

    readonly List<Particle> live = new List<Particle>();
    class Particle { public RectTransform rt; public Image img; public Vector2 v; public float life, age, spin; public Color c; }

    void Awake() => Instance = this;

    /// <summary>Fire the bundle for an event at a UI element (finds its phone for shake/flash).</summary>
    public static void Feedback(JuiceTier tier, RectTransform at, params Color[] colors)
    {
        if (Instance) Instance.Fire(tier, at, colors);
    }

    void Fire(JuiceTier tier, RectTransform at, Color[] colors)
    {
        if (!at) return;
        var t = Tiers[(int)tier];
        var phone = at.GetComponentInParent<PhoneScreen>();
        if (phone)
        {
            var shake = phone.GetComponentInParent<PhoneShake>();
            if (shake) shake.AddTrauma(t.trauma * shakeStrength, reduceMotion);
            if (t.flash > 0) StartCoroutine(Flash(phone.Rect, reduceFlash ? 0.08f : t.flash));
        }
        var space = phone ? phone.Rect : (RectTransform)at.root;
        Emit(space, at.position, t.particles, colors.Length > 0 ? colors : sparkleColors,
             tier == JuiceTier.Large ? 520f : 300f, tier == JuiceTier.Small ? 10f : 14f);
        if (t.punch > 0 && !reduceMotion && phone) StartCoroutine(Punch(phone.CurrentPage, t.punch));
    }

    /// <summary>Burst of little shapes from a world position, clipped to <paramref name="space"/>.</summary>
    public void Emit(RectTransform space, Vector3 worldPos, int count, Color[] colors, float speed, float size)
    {
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("fx", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(space, false);
            rt.position = worldPos;
            float s = size * Random.Range(0.6f, 1.3f);
            rt.sizeDelta = new Vector2(s, s);
            var img = go.AddComponent<Image>();
            img.sprite = particleSprite; img.raycastTarget = false;
            var c = colors[Random.Range(0, colors.Length)];
            img.color = c;
            float a = Random.Range(0f, Mathf.PI * 2f);
            var v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed * Random.Range(0.45f, 1f) + Vector2.up * speed * 0.35f;
            live.Add(new Particle { rt = rt, img = img, v = v, life = Random.Range(0.45f, 0.75f), spin = Random.Range(-360f, 360f), c = c });
        }
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            var p = live[i];
            p.age += dt;
            if (p.age >= p.life || !p.rt) { if (p.rt) Destroy(p.rt.gameObject); live.RemoveAt(i); continue; }
            p.v += Vector2.down * 900f * dt;                 // gravity
            p.v *= 1f - 2.2f * dt;                           // drag
            p.rt.anchoredPosition += p.v * dt;
            p.rt.Rotate(0, 0, p.spin * dt);
            float k = p.age / p.life;
            p.rt.localScale = Vector3.one * (1f - k * k);
            p.img.color = new Color(p.c.r, p.c.g, p.c.b, 1f - k);
        }
    }

    IEnumerator Flash(RectTransform screen, float peak)
    {
        var go = new GameObject("Flash", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(screen, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.raycastTarget = false;
        const float time = 0.18f;
        for (float e = 0; e < time; e += Time.unscaledDeltaTime)
        {
            img.color = new Color(1, 1, 1, peak * (1f - e / time));
            yield return null;
        }
        Destroy(go);
    }

    // Punch zoom on the post's picture: sells the big moment without touching item positions.
    IEnumerator Punch(RectTransform page, float amount)
    {
        // Reels own the picture's scale (slow zoom); let them add the punch on top.
        var reel = page ? page.GetComponent<ReelPlayback>() : null;
        if (reel) { reel.Punch(amount); yield break; }
        var pic = page ? page.Find("Picture") : null;
        if (!pic) yield break;
        var start = pic.localScale;
        for (float e = 0; e < 0.35f; e += Time.unscaledDeltaTime)
        {
            float k = e / 0.35f;
            pic.localScale = start * (1f + amount * Mathf.Sin(Mathf.Min(1f, k * 3f) * Mathf.PI * 0.5f) * (1f - k));
            yield return null;
        }
        pic.localScale = start;
    }
}
