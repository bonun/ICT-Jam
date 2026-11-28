using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Makes a post feel like a playing reel while it is on screen:
///   - the picture slowly zooms in and out around the puzzle spot (so drop spots stay aligned)
///   - a thin progress bar fills along the bottom and loops
///   - the "original audio" line scrolls and the audio disc spins
/// Restarts each time the post scrolls into view; pauses while off screen.
/// </summary>
public class ReelPlayback : MonoBehaviour
{
    public PhoneScreen phone;
    public RectTransform picture;
    public RectTransform progressFill;
    public RectTransform marquee;
    public RectTransform disc;
    public float loopTime = 9f;
    public float zoom = 0.035f;
    public float marqueeSpeed = 32f;
    public float discSpeed = 70f;

    float t, punchAge = -1f, punchAmount;
    bool wasCurrent;

    public void Punch(float amount) { punchAge = 0f; punchAmount = amount; }

    void Update()
    {
        bool current = phone && phone.CurrentPage == transform;
        if (current && !wasCurrent) t = 0f;
        wasCurrent = current;
        if (!current) return;

        float dt = Time.unscaledDeltaTime;
        t += dt;
        float k = (t % loopTime) / loopTime;
        bool calm = Juice.Instance && Juice.Instance.reduceMotion;

        if (progressFill) progressFill.anchorMax = new Vector2(k, 1f);

        float scale = calm ? 1f : 1f + zoom * Mathf.Sin(k * Mathf.PI);     // in and out: seamless loop
        if (punchAge >= 0f)
        {
            punchAge += dt;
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
}
