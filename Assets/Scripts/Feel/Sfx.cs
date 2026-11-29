using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sound for game feel, synthesized at start (no audio files yet). Swap any clip for a real one
/// by assigning it in <see cref="overrides"/>.
///   Sfx.Play("pop", pitch)       one-shot from a small voice pool
///   Sfx.SlowMo(on)               pitch down + low-pass on the listener, then back
/// Every synthesized clip has an attack/release envelope that starts and ends at exactly 0
/// (no clicks); the buzz is low-passed and soft-clipped so it never gets harsh.
/// The low-pass sits on the AudioListener's GameObject (the camera), so it filters everything.
/// </summary>
[RequireComponent(typeof(AudioListener))]
public class Sfx : MonoBehaviour
{
    [System.Serializable] public class Override { public string name; public AudioClip clip; }

    public static Sfx Instance { get; private set; }

    [Range(0f, 1f)] public float volume = 0.7f;
    public List<Override> overrides = new List<Override>();
    public int voices = 10;

    const int Rate = 44100;
    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    readonly List<AudioSource> pool = new List<AudioSource>();
    readonly List<float> basePitch = new List<float>();
    AudioLowPassFilter lowPass;
    float pitchScale = 1f;
    int next;

    void Awake()
    {
        Instance = this;
        lowPass = GetComponent<AudioLowPassFilter>();
        if (!lowPass) lowPass = gameObject.AddComponent<AudioLowPassFilter>();
        lowPass.cutoffFrequency = 22000f;
        lowPass.lowpassResonanceQ = 1f;
        for (int i = 0; i < voices; i++)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 0f;
            pool.Add(src); basePitch.Add(1f);
        }
        Build();
        // Real recordings in Resources/Sfx/<name> replace or add clips ("scroll" = the Holy Huss).
        foreach (var c in Resources.LoadAll<AudioClip>("Sfx")) clips[c.name] = c;
        foreach (var o in overrides) if (o.clip && !string.IsNullOrEmpty(o.name)) clips[o.name] = o.clip;
    }

    public static void Play(string name, float pitch = 1f, float vol = 1f)
    {
        if (!Instance || !Instance.clips.TryGetValue(name, out var clip)) return;
        var s = Instance;
        // A free voice if there is one, so a new sound doesn't cut one still playing; else the oldest.
        for (int k = 0; k < s.pool.Count; k++)
        {
            int i = (s.next + k) % s.pool.Count;
            if (!s.pool[i].isPlaying) { s.next = i; break; }
        }
        var src = s.pool[s.next];
        s.basePitch[s.next] = pitch;
        s.next = (s.next + 1) % s.pool.Count;
        src.Stop();
        src.clip = clip;
        src.pitch = pitch * s.pitchScale;
        src.volume = s.volume * vol;
        src.Play();
    }

    /// <summary>Slow-mo sound: pitch to 0.6 and a muffling low-pass, eased in and back out.</summary>
    public static void SlowMo(float hold, float easeIn = 0.06f, float easeOut = 0.25f)
    {
        if (!Instance) return;
        var s = Instance;
        Tween.Run(s, "slowmoAudio", easeIn, k => s.SetMuffle(k), Ease.OutCubic, true, 0f, () =>
            Tween.Run(s, "slowmoAudio", easeOut, k => s.SetMuffle(1f - k), Ease.InOutCubic, true, hold, () => s.SetMuffle(0f)));
    }

    void SetMuffle(float k)
    {
        pitchScale = Mathf.Lerp(1f, 0.6f, k);
        if (lowPass) lowPass.cutoffFrequency = Mathf.Lerp(22000f, 1200f, k);
        for (int i = 0; i < pool.Count; i++) if (pool[i].isPlaying) pool[i].pitch = basePitch[i] * pitchScale;
    }

    // ---- synthesis ----

    void Build()
    {
        clips["pop"] = Make("pop", 0.14f, (t, i) => Sine(ref ph, Mathf.Lerp(900f, 300f, Mathf.Sqrt(t / 0.14f))) * Decay(t, 0.14f, 3f));
        clips["tick"] = Make("tick", 0.035f, (t, i) => (Sine(ref ph, 2400f) * 0.6f + Noise() * 0.4f) * Decay(t, 0.035f, 6f));
        clips["thud"] = Make("thud", 0.18f, (t, i) => Sine(ref ph, Mathf.Lerp(120f, 55f, t / 0.18f)) * Decay(t, 0.18f, 3f));
        clips["chime"] = Make("chime", 0.5f, (t, i) => (Sine(ref ph, 1320f) * 0.6f + Sine(ref ph2, 1980f) * 0.4f) * Decay(t, 0.5f, 4f));
        lp = 0f;
        clips["whoosh"] = Make("whoosh", 0.3f, (t, i) =>
        {
            float k = t / 0.3f;
            float cutoff = Mathf.Lerp(400f, 3200f, Mathf.Sin(k * Mathf.PI));       // sweep up and back
            return OnePole(Noise(), cutoff) * Mathf.Sin(k * Mathf.PI) * 1.6f;
        });
        lp = 0f;
        clips["buzz"] = Make("buzz", 0.2f, (t, i) =>
        {
            float sq = Sine(ref ph, 140f) >= 0f ? 1f : -1f;                        // square...
            float smooth = OnePole(sq, 1400f);                                     // ...low-passed...
            return (float)System.Math.Tanh(smooth * 1.5f) * 0.55f * Decay(t, 0.2f, 1.5f);  // ...soft-clipped
        });
        clips["riser"] = Make("riser", 0.4f, (t, i) =>
        {
            float k = t / 0.4f;
            return (Sine(ref ph, Mathf.Lerp(300f, 900f, k * k)) * 0.7f + Noise() * 0.15f) * k;
        });
    }

    // State for oscillators/filters while one clip is generated.
    float ph, ph2, lp;
    readonly System.Random rng = new System.Random(7);

    float Sine(ref float phase, float freq)
    {
        phase += freq / Rate;
        if (phase > 1f) phase -= 1f;
        return Mathf.Sin(phase * Mathf.PI * 2f);
    }

    float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);

    float OnePole(float x, float cutoff)
    {
        float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
        lp += a * (x - lp);
        return lp;
    }

    static float Decay(float t, float len, float k) => Mathf.Exp(-k * t / len);

    AudioClip Make(string name, float seconds, System.Func<float, int, float> wave)
    {
        ph = ph2 = 0f;
        int n = Mathf.CeilToInt(seconds * Rate);
        var data = new float[n];
        int attack = Mathf.Max(1, (int)(0.003f * Rate)), release = Mathf.Max(1, (int)(0.02f * Rate));
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float env = 1f;
            if (i < attack) env = i / (float)attack;                                  // 3 ms fade in
            if (i > n - 1 - release) env *= Mathf.Max(0f, (n - 1 - i) / (float)release); // 20 ms fade out to 0
            data[i] = Mathf.Clamp(wave(t, i) * env, -1f, 1f) * 0.8f;
        }
        data[0] = 0f; data[n - 1] = 0f;                                                  // exact zero at both ends
        var clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
