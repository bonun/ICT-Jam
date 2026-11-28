using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hand-drawn line-art VFX (white fill, black outline) with a 3-frame "line boil": every effect
/// swaps between 3 slightly different drawings at ~10 fps, like a redrawn animation line.
/// Effects scale in fast (OutBack) and pop off at the end — no alpha fades, no pixels.
/// Sprites come from Tools/ArtGen/linefx.mjs (Assets/Art/FX/Line/&lt;Kind&gt;_&lt;0..2&gt;.png);
/// hand-drawn sheets with the same names drop straight in.
/// World effects run on scaled time, so hitstop freezes the boil too.
/// </summary>
public class LineFx : MonoBehaviour
{
    public enum Kind { Spark, Circle, Star, Sweat, Anger, Scribble, Huh, Cross, Focus, Fireworks, Burst, Dash }
    public const int Frames = 3;

    public static LineFx Instance { get; private set; }

    [Tooltip("Kind-major: index = (int)kind * 3 + frame. Filled by the scene builder.")]
    public Sprite[] sprites = new Sprite[0];
    public Font font;
    [Range(4, 24)] public float fps = 10f;
    public Color stampInk = new Color(0.07f, 0.07f, 0.08f);

    class Fx
    {
        public RectTransform rt; public Image img; public Kind kind;
        public float age, life, scaleIn = 0.08f, size = 1f; public bool unscaled, boil = true;
        public Vector2 vel; public float gravity, spin;
        public int frameOffset;
        public System.Action<Fx, float> update;
    }

    readonly List<Fx> live = new List<Fx>();

    void Awake() => Instance = this;

    static bool Calm => Juice.Instance && Juice.Instance.reduceMotion;

    public static Sprite Get(Kind k, int frame)
    {
        if (!Instance) return null;
        int i = (int)k * Frames + ((frame % Frames) + Frames) % Frames;
        return i < Instance.sprites.Length ? Instance.sprites[i] : null;
    }

    // ---------------------------------------------------------------- effects

    /// <summary>One boiling shape that pops in, holds, and pops off.</summary>
    public static RectTransform Pop(RectTransform parent, Vector3 world, Kind kind, float size, float life,
        Color? tint = null, float angle = 0f, bool unscaled = false)
    {
        var fx = Spawn(parent, world, kind, size, life, tint ?? Color.white, unscaled);
        if (fx == null) return null;
        fx.rt.localRotation = Quaternion.Euler(0, 0, angle);
        return fx.rt;
    }

    /// <summary>n sparks around a point (tap, like, pickup). 0.12-0.18 s.</summary>
    public static void Spark(RectTransform parent, Vector3 world, float size = 90f, bool unscaled = true)
    {
        var fx = Spawn(parent, world, Kind.Spark, size, Random.Range(0.12f, 0.18f), Color.white, unscaled);
        if (fx == null) return;
        fx.rt.localRotation = Quaternion.Euler(0, 0, Random.Range(-20f, 20f));
        fx.scaleIn = 0.05f;
        fx.update = (f, k) => f.rt.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.25f, Tween.Evaluate(Ease.OutCubic, k));
    }

    /// <summary>Boiled circle that grows a little (pickup / hit).</summary>
    public static void Circle(RectTransform parent, Vector3 world, float size = 120f, float life = 0.18f, bool unscaled = true)
    {
        var fx = Spawn(parent, world, Kind.Circle, size, life, Color.white, unscaled);
        if (fx == null) return;
        fx.scaleIn = 0f;
        fx.update = (f, k) => f.rt.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.15f, Tween.Evaluate(Ease.OutCubic, k));
    }

    /// <summary>Manga focus lines pointing at a spot (correct drop).</summary>
    public static void FocusLines(RectTransform parent, Vector3 world, float size, float life = 0.3f)
    {
        var fx = Spawn(parent, world, Kind.Focus, size, life, Color.white, false);
        if (fx == null) return;
        fx.rt.SetAsFirstSibling();
        fx.scaleIn = 0f;
        fx.update = (f, k) => f.rt.localScale = Vector3.one * Mathf.Lerp(1.15f, 0.95f, Tween.Evaluate(Ease.OutCubic, k));
    }

    /// <summary>Line fireworks: rays with dots, expanding.</summary>
    public static void Fireworks(RectTransform parent, Vector3 world, float size, float life = 0.4f, Color? tint = null, bool unscaled = false)
    {
        var fx = Spawn(parent, world, Kind.Fireworks, size, life, tint ?? Color.white, unscaled);
        if (fx == null) return;
        fx.scaleIn = 0f;
        fx.spin = Calm ? 0f : Random.Range(-30f, 30f);
        fx.update = (f, k) => f.rt.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.1f, Tween.Evaluate(Ease.OutBack, Mathf.Min(1f, k * 2f)));
    }

    /// <summary>Reaction icon (sweat, anger, ?!, X, star) that hops up a little.</summary>
    public static void Icon(RectTransform parent, Vector3 world, Kind kind, float size = 80f, float life = 0.3f, Color? tint = null, bool unscaled = true)
    {
        var fx = Spawn(parent, world, kind, size, life, tint ?? Color.white, unscaled);
        if (fx == null) return;
        fx.rt.localRotation = Quaternion.Euler(0, 0, Random.Range(-15f, 15f));
        fx.vel = new Vector2(Random.Range(-40f, 40f), 160f);
        fx.gravity = 500f;
    }

    /// <summary>A flying piece (spark/star) thrown along a velocity, with gravity (confetti, debris).</summary>
    public static void Throw(RectTransform parent, Vector3 world, Kind kind, Vector2 vel, float size, float life, Color? tint = null, bool unscaled = false)
    {
        var fx = Spawn(parent, world, kind, size, life, tint ?? Color.white, unscaled);
        if (fx == null) return;
        fx.vel = vel;
        fx.gravity = 900f;
        fx.spin = Calm ? 0f : Random.Range(-360f, 360f);
    }

    /// <summary>
    /// Comic stamp: spiky burst backing + tilted word ("FIXED!", "เนียน!"), Persona / Hi-Fi Rush style.
    /// It slams in (scale 1.6 -> 1, OutBack), holds and pops off.
    /// </summary>
    public static RectTransform Stamp(RectTransform parent, Vector3 world, string text, float width = 230f,
        float life = 0.6f, Color? back = null, Color? ink = null, float angle = float.NaN, bool unscaled = true)
    {
        if (!Instance) return null;
        if (float.IsNaN(angle)) angle = Random.Range(-9f, 9f);
        var fx = Spawn(parent, world, Kind.Burst, width, life, back ?? Color.white, unscaled);
        if (fx == null) return null;
        fx.rt.sizeDelta = new Vector2(width, width * 0.62f);
        fx.rt.localRotation = Quaternion.Euler(0, 0, angle);
        fx.scaleIn = 0.1f;
        fx.size = 1f;
        fx.update = (f, k) =>
        {
            float t = f.age / 0.1f;
            f.rt.localScale = Vector3.one * (t < 1f ? Mathf.LerpUnclamped(1.6f, 1f, Tween.Evaluate(Ease.OutBack, t)) : 1f);
        };

        var go = new GameObject("Word", typeof(RectTransform));
        var tr = (RectTransform)go.transform;
        tr.SetParent(fx.rt, false);
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(width * 0.12f, 0); tr.offsetMax = new Vector2(-width * 0.12f, 0);
        var t = go.AddComponent<Text>();
        t.font = Instance.font ? Instance.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = text;
        t.alignment = TextAnchor.MiddleCenter;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 10;
        t.resizeTextMaxSize = Mathf.RoundToInt(width * 0.24f);
        t.color = ink ?? Instance.stampInk;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        go.AddComponent<Outline>().effectColor = Color.white;
        return fx.rt;
    }

    /// <summary>One wavy speed-line dash between two points (drag trail, thumb streak).</summary>
    public static void Dash(RectTransform parent, Vector3 fromWorld, Vector3 toWorld, float width, float life = 0.25f,
        Color? tint = null, bool unscaled = true)
    {
        if (!parent) return;
        Vector2 a = parent.InverseTransformPoint(fromWorld), b = parent.InverseTransformPoint(toWorld);
        float len = (b - a).magnitude;
        if (len < 4f) return;
        var fx = Spawn(parent, parent.TransformPoint((a + b) * 0.5f), Kind.Dash, 1f, life, tint ?? Color.white, unscaled);
        if (fx == null) return;
        fx.rt.sizeDelta = new Vector2(len + width, width * 2.4f);
        fx.rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
        fx.scaleIn = 0f;
        // Thins out instead of fading.
        fx.update = (f, k) => f.rt.localScale = new Vector3(1f, Mathf.Lerp(1f, 0.25f, k), 1f);
    }

    // ---------------------------------------------------------------- runtime

    static Fx Spawn(RectTransform parent, Vector3 world, Kind kind, float size, float life, Color tint, bool unscaled)
    {
        if (!Instance || !parent || Get(kind, 0) == null) return null;
        var go = new GameObject("lfx_" + kind, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.position = world;
        rt.sizeDelta = new Vector2(size, size);
        var img = go.AddComponent<Image>();
        img.raycastTarget = false;
        img.color = tint;
        img.preserveAspect = kind != Kind.Dash && kind != Kind.Burst;
        int off = Random.Range(0, Frames);
        img.sprite = Get(kind, off);
        var fx = new Fx { rt = rt, img = img, kind = kind, life = Mathf.Max(0.01f, life), unscaled = unscaled, frameOffset = off };
        Instance.live.Add(fx);
        rt.localScale = Vector3.zero;
        return fx;
    }

    void Update()
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            var f = live[i];
            if (!f.rt) { live.RemoveAt(i); continue; }
            float dt = f.unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            f.age += dt;
            float k = f.age / f.life;
            if (k >= 1f) { Destroy(f.rt.gameObject); live.RemoveAt(i); continue; }

            // Line boil: step through the 3 drawings at fps (stepped, never interpolated).
            if (f.boil) f.img.sprite = Get(f.kind, f.frameOffset + Mathf.FloorToInt(f.age * fps));

            if (f.vel != Vector2.zero || f.gravity != 0f)
            {
                f.vel += Vector2.down * f.gravity * dt;
                f.rt.anchoredPosition += f.vel * dt;
            }
            if (f.spin != 0f) f.rt.Rotate(0, 0, f.spin * dt);

            // Default motion: fast OutBack scale-in, hold, then pop off in the last 15%.
            if (f.update != null) f.update(f, k);
            else f.rt.localScale = Vector3.one * (f.scaleIn > 0f && f.age < f.scaleIn
                ? Tween.Evaluate(Ease.OutBack, f.age / f.scaleIn) : 1f);
            if (k > 0.85f) f.rt.localScale *= Mathf.Lerp(1f, 0.2f, (k - 0.85f) / 0.15f);
            else if (f.update != null && f.scaleIn > 0f && f.age < f.scaleIn && f.kind != Kind.Burst)
                f.rt.localScale *= Tween.Evaluate(Ease.OutBack, f.age / f.scaleIn);
        }
    }
}
