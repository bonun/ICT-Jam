using UnityEngine;

/// <summary>
/// Makes the AudioSource on this GameObject louder than 100% (ClipVideo: the evidence clip's
/// sound). Samples are multiplied by <see cref="gain"/>; anything near full scale is bent smoothly
/// (soft clip) instead of hard-clipping, so loud words don't crackle.
/// Runs on the audio thread; not available in WebGL.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class ClipGain : MonoBehaviour
{
    [Tooltip("1 = unchanged, 2 = about +6 dB, 2.5 = about +8 dB.")]
    public float gain = 2.5f;

    volatile float current = 2.5f;

    void Update() => current = gain;                    // hand the value to the audio thread

    void OnAudioFilterRead(float[] data, int channels)
    {
        float g = current;
        if (Mathf.Approximately(g, 1f)) return;
        const float knee = 0.8f, room = 1f - knee;
        for (int i = 0; i < data.Length; i++)
        {
            float x = data[i] * g;
            float a = x < 0f ? -x : x;
            if (a > knee)
            {
                // Above the knee: ease toward 1.0 instead of clipping.
                float over = (a - knee) / room;
                a = knee + room * (over / (1f + over));
                x = x < 0f ? -a : a;
            }
            data[i] = x;
        }
    }
}
