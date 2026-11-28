using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Post-processing for game feel (the guide's VFXPostProcessManager): "spike and decay".
///   Spike(channel, peak, decay)  jump a value up now, ease it back to rest on real time
///   Hold(channel, value, time)   a sustained value (slow-mo grading), Release() eases it back
/// A channel's value = its hold + its spike (CA also takes the scroll-speed CA, whichever is larger).
/// Glitch, static and CA run in the FeelGlitch pass, MASKED to the Reels screens (screens[]), so the
/// hands and background never tear. Invert is the full-screen 1-2 frame impact frame.
/// The glitch pass is switched on only while one of those is above 0.001.
/// </summary>
public class FeelPost : MonoBehaviour
{
    public enum Ch { CA, Lens, Contrast, Exposure, Saturation, Vignette, Glitch, Static, Filter, Invert }
    const int Count = 10;

    public static FeelPost Instance { get; private set; }

    public Volume volume;
    [Tooltip("The FullScreenPassRendererFeature that runs the glitch material.")]
    public ScriptableRendererFeature glitchFeature;
    public Material glitchMaterial;
    [Tooltip("Colour the screen is tinted toward while the Filter channel is held (slow-mo).")]
    public Color slowMoFilter = new Color(0.62f, 0.62f, 1f);
    public float baseVignette = 0.18f;
    [Tooltip("The Reels screens: glitch, static and CA only show inside these rects.")]
    public RectTransform[] screens = new RectTransform[0];
    [Tooltip("Shrinks the mask inside each screen (canvas units), clear of the frame's edge.")]
    public float maskInset = 10f;

    ChromaticAberration ca;
    ColorAdjustments color;
    Vignette vignette;
    LensDistortion lens;

    readonly float[] hold = new float[Count];
    readonly float[] spikePeak = new float[Count];
    readonly float[] spikeStart = new float[Count];
    readonly float[] spikeLength = new float[Count];
    float scrollCA;
    static readonly int GlitchId = Shader.PropertyToID("_GlitchIntensity");
    static readonly int StaticId = Shader.PropertyToID("_StaticIntensity");
    static readonly int CAId = Shader.PropertyToID("_CA");
    static readonly int InvertId = Shader.PropertyToID("_Invert");
    static readonly int RectsId = Shader.PropertyToID("_ScreenRects");
    static readonly int RectCountId = Shader.PropertyToID("_ScreenCount");
    readonly Vector4[] rects = new Vector4[2];
    readonly Vector3[] corners = new Vector3[4];

    void Awake()
    {
        Instance = this;
        if (volume && volume.profile)
        {
            var p = volume.profile;                               // runtime copy, the asset stays untouched
            p.TryGet(out ca); p.TryGet(out color); p.TryGet(out vignette); p.TryGet(out lens);
            if (ca) ca.active = false;                            // CA lives in the masked glitch pass now
        }
        for (int i = 0; i < Count; i++) spikeStart[i] = -10f;
        SetGlitchPass(false);
    }

    void OnDisable()
    {
        if (glitchMaterial)
        {
            glitchMaterial.SetFloat(GlitchId, 0f); glitchMaterial.SetFloat(StaticId, 0f);
            glitchMaterial.SetFloat(CAId, 0f); glitchMaterial.SetFloat(InvertId, 0f);
        }
        SetGlitchPass(false);                                     // never leave the asset switched on
    }

    static bool Calm => Juice.Instance && Juice.Instance.reduceMotion;
    static bool NoFlash => Juice.Instance && Juice.Instance.reduceFlash;

    // ---- API ----

    public static void Spike(Ch ch, float peak, float decay)
    {
        if (!Instance) return;
        if (Calm && (ch == Ch.Lens)) return;
        if (NoFlash && (ch == Ch.Glitch || ch == Ch.Static || ch == Ch.Contrast || ch == Ch.Exposure)) peak *= 0.25f;
        if (NoFlash && ch == Ch.Invert) return;
        var s = Instance; int i = (int)ch;
        // A bigger spike replaces a smaller one in progress; a smaller one doesn't cut a bigger one short.
        if (Mathf.Abs(peak) < Mathf.Abs(s.Current(i)) - 0.001f && s.SpikeActive(i)) return;
        s.spikePeak[i] = peak; s.spikeStart[i] = Time.unscaledTime; s.spikeLength[i] = Mathf.Max(0.01f, decay);
    }

    public static void Hold(Ch ch, float value, float time)
    {
        if (!Instance) return;
        var s = Instance; int i = (int)ch;
        Tween.To(s, "hold" + i, s.hold[i], value, time, v => s.hold[i] = v, Ease.OutCubic, true);
    }

    public static void Release(float time)
    {
        if (!Instance) return;
        for (int i = 0; i < Count; i++) Hold((Ch)i, 0f, time);
    }

    /// <summary>Lens distortion bends toward this screen point (0..1).</summary>
    public static void LensCenter(Vector2 viewport)
    {
        if (Instance && Instance.lens) Instance.lens.center.value = viewport;
    }

    /// <summary>Scroll-speed CA (0..1 of the cap), max over phones per frame.</summary>
    public static void ScrollCA(float value)
    {
        if (Instance && !Calm) Instance.scrollCA = Mathf.Max(Instance.scrollCA, value);
    }

    // ---- runtime ----

    bool SpikeActive(int i) => Time.unscaledTime - spikeStart[i] < spikeLength[i];

    float Current(int i)
    {
        float t = (Time.unscaledTime - spikeStart[i]) / spikeLength[i];
        if (t >= 1f || t < 0f) return 0f;
        float u = 1f - t;
        return spikePeak[i] * u * u;                              // fast drop, soft tail
    }

    float Value(Ch ch) => hold[(int)ch] + Current((int)ch);

    void LateUpdate()
    {
        float caNow = Mathf.Clamp01(Mathf.Max(Value(Ch.CA), scrollCA));
        scrollCA = Mathf.MoveTowards(scrollCA, 0f, Time.unscaledDeltaTime * 2f);
        if (lens) lens.intensity.value = Mathf.Clamp(Value(Ch.Lens), -1f, 1f);
        if (color)
        {
            color.contrast.value = Mathf.Clamp(Value(Ch.Contrast), -100f, 100f);
            color.postExposure.value = Value(Ch.Exposure);
            color.saturation.value = Mathf.Clamp(Value(Ch.Saturation), -100f, 100f);
            color.colorFilter.value = Color.Lerp(Color.white, slowMoFilter, Mathf.Clamp01(Value(Ch.Filter)));
        }
        if (vignette) vignette.intensity.value = Mathf.Clamp01(baseVignette + Value(Ch.Vignette));

        float g = Mathf.Max(0f, Value(Ch.Glitch)), st = Mathf.Max(0f, Value(Ch.Static));
        float inv = Mathf.Clamp01(Value(Ch.Invert));
        bool on = g > 0.001f || st > 0.001f || caNow > 0.001f || inv > 0.001f;
        if (glitchMaterial)
        {
            glitchMaterial.SetFloat(GlitchId, g); glitchMaterial.SetFloat(StaticId, st);
            glitchMaterial.SetFloat(CAId, caNow); glitchMaterial.SetFloat(InvertId, inv);
            if (on) UpdateScreenRects();
        }
        SetGlitchPass(on);
    }

    /// <summary>Viewport rects (xmin, ymin, xmax, ymax) of the Reels screens, for the shader mask.</summary>
    void UpdateScreenRects()
    {
        var cam = Camera.main;
        int n = 0;
        if (cam)
            foreach (var s in screens)
            {
                if (!s || n >= rects.Length) continue;
                s.GetWorldCorners(corners);
                // Inset so the phone frame's inner edge (drawn over the glass) never fringes.
                Vector3 inset = new Vector3(maskInset, maskInset, 0f) * s.lossyScale.x;
                Vector2 a = cam.WorldToViewportPoint(corners[0] + inset), b = cam.WorldToViewportPoint(corners[2] - inset);
                rects[n++] = new Vector4(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            }
        glitchMaterial.SetVectorArray(RectsId, rects);
        glitchMaterial.SetFloat(RectCountId, n);
    }

    void SetGlitchPass(bool on)
    {
        if (glitchFeature && glitchFeature.isActive != on) glitchFeature.SetActive(on);
    }

    public bool GlitchPassActive => glitchFeature && glitchFeature.isActive;
}
