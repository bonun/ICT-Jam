using UnityEngine;

/// <summary>Gentle breathing scale on an empty puzzle spot, so the eye finds it.
/// DropTarget raises <see cref="speed"/> while the right item hovers near (magnet).</summary>
public class HintPulse : MonoBehaviour
{
    public float amount = 0.06f;
    public float speed = 2.4f;
    float phase;

    void Update()
    {
        if (Juice.Instance && Juice.Instance.reduceMotion) { transform.localScale = Vector3.one; return; }
        phase += Time.unscaledDeltaTime * speed;                 // accumulate: changing speed never jumps
        float a = speed > 5f ? amount * 1.8f : amount;
        float s = 1f + a * (0.5f + 0.5f * Mathf.Sin(phase));
        transform.localScale = new Vector3(s, s, 1f);
    }
}
