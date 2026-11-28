using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Makes a post feel like a playing reel while it is on screen:
///   - the picture slowly zooms in and out around the puzzle spot (so drop spots stay aligned)
///   - a thin progress bar fills along the bottom and loops (flashes when it restarts)
///   - the "original audio" line scrolls and the audio disc spins
///   - when the post scrolls into view its overlay pops in one piece after another
///     (avatar, name, caption, buttons: 0.04 s apart, OutBack)
/// Runs on world (scaled) time, so hitstop freezes it and slow-mo slows it like real video.
/// Pauses while off screen.
/// </summary>
public class ReelPlayback : MonoBehaviour
{
    public PhoneScreen phone;
    public RectTransform picture;
    public RectTransform progressFill;
    public RectTransform marquee;
    public RectTransform disc;
    [Tooltip("Overlay pieces that pop in, in this order, when the post comes into view.")]
    public RectTransform[] stagger;
    public float loopTime = 9f;
    public float zoom = 0.035f;
    public float marqueeSpeed = 32f;
    public float discSpeed = 70f;
    public float staggerGap = 0.04f;

    float t, punchAge = -1f, punchAmount;
    bool wasCurrent;
    Image progressImage;

    public void Punch(float amount) { punchAge = 0f; punchAmount = amount; }

    void Awake()
    {
        if (progressFill) progressImage = progressFill.GetComponent<Image>();
    }

    void Update()
    {
        bool current = phone && phone.CurrentPage == transform;
        if (current && !wasCurrent) { t = 0f; Stagger(); }
        wasCurrent = current;
        if (!current) return;

        float dt = Time.deltaTime;                                       // world time: freezes in hitstop
        float before = t % loopTime;
        t += dt;
        float k = (t % loopTime) / loopTime;
        if (t % loopTime < before) FlashProgress();                     // looped
        bool calm = Juice.Instance && Juice.Instance.reduceMotion;

        if (progressFill) progressFill.anchorMax = new Vector2(k, 1f);

        float scale = calm ? 1f : 1f + zoom * Mathf.Sin(k * Mathf.PI);     // in and out: seamless loop
        if (punchAge >= 0f)
        {
            punchAge += Time.unscaledDeltaTime;
            float p = punchAge / 0.35f;
            if (p >= 1f) punchAge = -1f;
            else scale *= 1f + punchAmount * Mathf.Sin(Mathf.Min(1f, p * 3f) * Mathf.PI * 0.5f) * (1f - p);
        }
        if (picture) picture.localScale = new Vector3(scale, scale, 1f);

        if (marquee)
        {
            // The text is written twice; scrolling by half its width loops seamlessly.
            var text = marquee.GetComponent<Text>();
            float half = text ? text.preferredWidth * 0.5f : 200f;
            marquee.anchoredPosition = new Vector2(-((t * marqueeSpeed) % Mathf.Max(1f, half)), marquee.anchoredPosition.y);
        }
        if (disc && !calm) disc.Rotate(0, 0, -discSpeed * dt);
    }

    // Overlay pieces pop in one after another (Balatro-style sequential trigger).
    void Stagger()
    {
        if (stagger == null) return;
        for (int i = 0; i < stagger.Length; i++)
        {
            var s = stagger[i];
            if (!s) continue;
            s.localScale = Vector3.one * 0.6f;
            Tween.To(s, "stagger", 0.6f, 1f, 0.28f, v => { if (s) s.localScale = Vector3.one * v; },
                     Ease.OutBack, false, 0.05f + i * staggerGap);
        }
        FlashProgress();
    }

    void FlashProgress()
    {
        if (!progressImage) return;
        var img = progressImage;
        var hot = Juice.Instance ? Juice.Instance.hotColor : new Color(1f, 0.85f, 0.25f);
        Tween.To(img, "flash", 1f, 0f, 0.3f, v => { if (img) img.color = Color.Lerp(Color.white, hot, v); },
                 Ease.OutCubic, true);
        Tween.PunchScale(progressFill.parent, 0.25f, 0.2f, true, 1);
    }
}
