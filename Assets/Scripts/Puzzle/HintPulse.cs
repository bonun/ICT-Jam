using UnityEngine;

/// <summary>Gentle breathing scale on an empty puzzle spot, so the eye finds it.</summary>
public class HintPulse : MonoBehaviour
{
    public float amount = 0.06f;
    public float speed = 2.4f;

    void Update()
    {
        if (Juice.Instance && Juice.Instance.reduceMotion) { transform.localScale = Vector3.one; return; }
        float s = 1f + amount * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed));
        transform.localScale = new Vector3(s, s, 1f);
    }
}
