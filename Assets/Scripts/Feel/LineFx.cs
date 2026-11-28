using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Manga ink VFX: solid black tapered ink (zigzag impact spikes, concentration lines, brush
/// strokes, speed lines) and white "paper" shapes with a black outline (word bubbles, flash star).
/// Sprites: Tools/ArtGen/linefx.mjs -> Assets/Art/FX/Line/&lt;Kind&gt;_&lt;0..2&gt;.png (3 boil drawings each;
/// hand-drawn sheets with the same names drop straight in).
///
/// Anime timing, not tweening:
///   - everything is stepped "on twos" (12 fps): the drawing, scale and position only change on a
///     step, never smoothly in between
///   - entry is a 1-step smear (drawn bigger), then the hold; exit is a hard cut (no fade)
///   - effects run on scaled time, so hitstop freezes them mid-pose like a held frame
/// </summary>
public class LineFx : MonoBehaviour
{
    public enum Kind { Spark, Circle, Star, Sweat, Anger, Scribble, Huh, Cross, Focus, Zap, Burst, Dash, Speed, Flash, Brush }
    public const int Frames = 3;

    public static LineFx Instance { get; private set; }

    [Tooltip("Kind-major: index = (int)kind * 3 + frame. Filled by the scene builder.")]
    public Sprite[] sprites = new Sprite[0];
    public Font font;
    [Tooltip("Animation steps per second. 12 = anime 'on twos'.")]
    [Range(6, 24)] public float fps = 12f;
    public Color ink = new Color(0.05f, 0.05f, 0.06f);

    /// <summary>Per-step look: (scale, rotation offset) for a step index; null = default smear-then-hold.</summary>
    public delegate Vector2 StepFn(int step, int steps);

    class Fx
    {
        public RectTransform rt; public Image img; public Kind kind;
        public float age, life; public bool unscaled;
        public Vector2 pos, vel; public float gravity, spin, angle, baseAngle;
        public int frameOffset, lastStep = -1;
        public StepFn look;
        public bool boil = true, moves;
    }

    readonly List<Fx> live = new List<Fx>();

    void Awake() => Instance = this;

    static bool Calm => Juice.Instance && Juice.Instance.reduceMotion;
    static bool NoFlash => Juice.Instance && Juice.Instance.reduceFlash;

    public static Sprite Get(Kind k, int frame)
    {
        if (!Instance) return null;
        int i = (int)k * Frames + ((frame % Frames) + Frames) % Frames;
        return i < Instance.sprites.Length ? Instance.sprites[i] : null;
    }

    // ---------------------------------------------------------------- step looks

    /// <summary>Default: step 0 is a smear drawn 1.25x, then hold at 1.</summary>
    static Vector2 Smear(int s, int n) => new Vector2(s == 0 ? 1.25f : 1f, 0f);
    /// <summary>Grows a notch every step (bursts, spikes).</summary>
    static StepFn Grow(float from, float to) => (s, n) => new Vector2(Mathf.Lerp(from, to, n <= 1 ? 1f : s / (float)(n - 1)), 0f);

    // ---------------------------------------------------------------- effects

    /// <summary>One ink shape: smear in, hold, cut.</summary>
    public static RectTransform Pop(RectTransform parent, Vector3 world, Kind kind, float size, float life,
        Color? tint = null, float angle = 0f, bool unscaled = false)
    {
        var fx = Spawn(parent, world, kind, new Vector2(size, size), life, tint ?? Color.white, unscaled, angle);
        return fx?.rt;
    }

    /// <summary>Emphasis ticks above a point (tap, like): 2-3 steps.</summary>
    public static void Spark(RectTransform parent, Vector3 world, float size = 90f, bool unscaled = true)
    {
        Spawn(parent, world, Kind.Spark, new Vector2(size, size), Random.Range(0.16f, 0.22f), Color.white, unscaled,
              Random.Range(-25f, 25f));
    }

    /// <summary>Ring of ink ticks that opens up (pickup, landing).</summary>
    public static void Circle(RectTransform parent, Vector3 world, float size = 120f, float life = 0.2f, bool unscaled = true)
    {
        var fx = Spawn(parent, world, Kind.Circle, new Vector2(size, size), life, Color.white, unscaled, Random.Range(0f, 36f));
        if (fx != null) fx.look = Grow(0.75f, 1.2f);
    }

    /// <summary>Concentration lines centred on a spot. Size it bigger than the screen; the mask clips it.</summary>
    public static void FocusLines(RectTransform parent, Vector3 world, float size, float life = 0.3f, Color? tint = null, bool unscaled = false)
    {
        var fx = Spawn(parent, world, Kind.Focus, new Vector2(size, size), life, tint ?? Color.white, unscaled, Random.Range(0f, 360f));
        if (fx == null) return;
        // (drawn on top: SetAsFirstSibling put it behind the feed picture, where it vanished)
        fx.look = Grow(1.12f, 0.98f);                                   // closes in on the spot
    }

    /// <summary>Zigzag ink impact spikes (correct drop, solve).</summary>
    public static void Zap(RectTransform parent, Vector3 world, float size, float life = 0.3f, Color? tint = null, bool unscaled = false)
    {
        var fx = Spawn(parent, world, Kind.Zap, new Vector2(size, size), life, tint ?? Color.white, unscaled, Random.Range(0f, 360f));
        if (fx != null) fx.look = Grow(0.8f, 1.15f);
    }

    /// <summary>White 4-point flash star with cracks: the hit point.</summary>
    public static void Flash(RectTransform parent, Vector3 world, float size, float life = 0.16f, bool unscaled = true)
    {
        var fx = Spawn(parent, world, Kind.Flash, new Vector2(size, size), life, Color.white, unscaled, Random.Range(-20f, 20f));
        if (fx != null) fx.look = (s, n) => new Vector2(s == 0 ? 1.3f : 1f, 0f);
    }

    /// <summary>Thick converging ink brush strokes with arrow heads (solve / finale).</summary>
    public static void Brush(RectTransform parent, Vector3 world, float size, float life = 0.4f, bool unscaled = false)
    {
        var fx = Spawn(parent, world, Kind.Brush, new Vector2(size, size), life, Color.white, unscaled, Random.Range(0f, 360f));
        if (fx == null) return;
        // (drawn on top: SetAsFirstSibling put it behind the feed picture, where it vanished)
        fx.look = Grow(1.15f, 0.95f);
    }

    /// <summary>Reaction icon (sweat, anger, ?!, X, star) that hops up.</summary>
    public static void Icon(RectTransform parent, Vector3 world, Kind kind, float size = 80f, float life = 0.3f, Color? tint = null, bool unscaled = true)
    {
        var fx = Spawn(parent, world, kind, new Vector2(size, size), life, tint ?? Color.white, unscaled, Random.Range(-15f, 15f));
        if (fx == null) return;
        fx.vel = new Vector2(Random.Range(-40f, 40f), 180f);
        fx.gravity = 600f;
    }

    /// <summary>A flying piece thrown along a velocity, with gravity (confetti, debris).</summary>
    public static void Throw(RectTransform parent, Vector3 world, Kind kind, Vector2 vel, float size, float life, Color? tint = null, bool unscaled = false)
    {
        var fx = Spawn(parent, world, kind, new Vector2(size, size), life, tint ?? Color.white, unscaled, Random.Range(0f, 360f));
        if (fx == null) return;
        fx.vel = vel;
        fx.gravity = 900f;
        fx.spin = Calm ? 0f : Random.Range(-540f, 540f);
    }

    /// <summary>One tapered ink speed line between two points (drag trail, thumb streak).</summary>
    public static void Dash(RectTransform parent, Vector3 fromWorld, Vector3 toWorld, float width, float life = 0.2f,
        Color? tint = null, bool unscaled = true)
    {
        if (!parent) return;
        Vector2 a = parent.InverseTransformPoint(fromWorld), b = parent.InverseTransformPoint(toWorld);
        float len = (b - a).magnitude;
        if (len < 4f) return;
        var fx = Spawn(parent, parent.TransformPoint((a + b) * 0.5f), Kind.Dash, new Vector2(len + width, width * 2.4f), life,
                       tint ?? Color.white, unscaled, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
        if (fx != null) fx.look = (s, n) => new Vector2(1f, 0f);
    }

    /// <summary>
    /// Speed streaks behind a point, pointing along an angle (fast drag, onomatopoeia backing).
    /// </summary>
    public static RectTransform Speed(RectTransform parent, Vector3 world, Vector2 size, float angle, float life = 0.25f, bool unscaled = true)
    {
        var fx = Spawn(parent, world, Kind.Speed, size, life, Color.white, unscaled, angle);
        if (fx == null) return null;
        fx.look = (s, n) => new Vector2(s == 0 ? 1.2f : 1f, 0f);
        return fx.rt;
    }

    public enum StampStyle { Bubble, Slash }

    /// <summary>
    /// Manga onomatopoeia. Bubble: the word in a spiky white explosion bubble (ref: comic SFX).
    /// Slash: a big slanted word, black ink with a thick white edge, speed streaks behind it.
    /// Slams in as a 1-step smear (1.5x), holds, cuts.
    /// </summary>
    public static RectTransform Stamp(RectTransform parent, Vector3 world, string text, float width = 230f,
        float life = 0.6f, StampStyle style = StampStyle.Bubble, Color? back = null, Color? textColor = null,
        float angle = float.NaN, bool unscaled = true)
    {
        if (!Instance) return null;
        if (float.IsNaN(angle)) angle = Random.Range(-10f, 10f);
        bool bubble = style == StampStyle.Bubble;
        var size = bubble ? new Vector2(width, width * 0.62f) : new Vector2(width, width * 0.42f);
        var fx = Spawn(parent, world, bubble ? Kind.Burst : Kind.Speed, size, life, back ?? Color.white, unscaled, angle);
        if (fx == null) return null;
        fx.look = (s, n) => new Vector2(s == 0 ? 1.5f : 1f, 0f);

        var go = new GameObject("Word", typeof(RectTransform));
        var tr = (RectTransform)go.transform;
        tr.SetParent(fx.rt, false);
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
        float pad = width * (bubble ? 0.14f : 0.02f);
        tr.offsetMin = new Vector2(pad, 0); tr.offsetMax = new Vector2(-pad, 0);
        if (!bubble) tr.localRotation = Quaternion.Euler(0, 0, 4f);      // the word leans harder than its streaks
        var t = go.AddComponent<Text>();
        t.font = Instance.font ? Instance.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = text;
        t.alignment = TextAnchor.MiddleCenter;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 10;
        t.resizeTextMaxSize = Mathf.RoundToInt(width * (bubble ? 0.24f : 0.3f));
        t.color = textColor ?? Instance.ink;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        // Thick white edge: two offset outlines (manga lettering on busy art).
        float e = bubble ? 2f : 4f;
        go.AddComponent<Outline>().effectDistance = new Vector2(e, -e);
        go.AddComponent<Outline>().effectDistance = new Vector2(-e, e);
        foreach (var o in go.GetComponents<Outline>()) o.effectColor = Color.white;
        return fx.rt;
    }

    /// <summary>
    /// Screen-local impact frame (Medium hit): the Reels screen goes black for 2 steps with white
    /// concentration lines on the spot, like an anime impact panel. Unscaled: it plays during hitstop.
    /// </summary>
    public static void ScreenImpact(RectTransform screen, Vector3 world, float time = 0.07f)
    {
        if (!Instance || !screen || NoFlash) return;
        var go = new GameObject("ImpactPanel", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(screen, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.SetAsLastSibling();
        var bg = go.AddComponent<Image>();
        bg.color = Instance.ink;
        bg.raycastTarget = false;
        float d = screen.rect.size.magnitude * 0.85f;           // lines start just inside the screen edge
        var lines = Spawn(rt, world, Kind.Focus, new Vector2(d, d), time, Color.white, true, Random.Range(0f, 360f));
        if (lines != null) lines.look = (s, n) => new Vector2(1f, 0f);
        Instance.StartCoroutine(Instance.KillAfter(go, time));
    }

    System.Collections.IEnumerator KillAfter(GameObject go, float time)
    {
        yield return new WaitForSecondsRealtime(time);
        if (go) Destroy(go);
    }

    // ---------------------------------------------------------------- runtime

    static Fx Spawn(RectTransform parent, Vector3 world, Kind kind, Vector2 size, float life, Color tint, bool unscaled, float angle)
    {
        if (!Instance || !parent || Get(kind, 0) == null) return null;
        var go = new GameObject("lfx_" + kind, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.position = world;
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.raycastTarget = false;
        img.color = tint;
        img.preserveAspect = kind != Kind.Dash && kind != Kind.Burst && kind != Kind.Speed;
        int off = Random.Range(0, Frames);
        img.sprite = Get(kind, off);
        var fx = new Fx
        {
            rt = rt, img = img, kind = kind, life = Mathf.Max(0.01f, life), unscaled = unscaled, frameOffset = off,
            pos = rt.anchoredPosition, angle = angle, baseAngle = angle,
        };
        Instance.live.Add(fx);
        Instance.Apply(fx, 0);                                          // first step shows this frame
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
            if (f.age >= f.life) { Destroy(f.rt.gameObject); live.RemoveAt(i); continue; }   // hard cut

            // Simulate continuously, but only SHOW the result on a new step (on twos).
            if (f.vel != Vector2.zero || f.gravity != 0f)
            {
                f.vel += Vector2.down * f.gravity * dt;
                f.pos += f.vel * dt;
                f.moves = true;
            }
            if (f.spin != 0f) f.angle += f.spin * dt;

            int step = Mathf.FloorToInt(f.age * fps);
            if (step != f.lastStep) Apply(f, step);
        }
    }

    void Apply(Fx f, int step)
    {
        f.lastStep = step;
        int steps = Mathf.Max(1, Mathf.CeilToInt(f.life * fps));
        if (f.boil) f.img.sprite = Get(f.kind, f.frameOffset + step);
        var look = f.look != null ? f.look(step, steps) : Smear(step, steps);
        f.rt.localScale = Vector3.one * look.x;
        f.rt.localRotation = Quaternion.Euler(0, 0, f.angle + look.y);
        if (f.moves) f.rt.anchoredPosition = f.pos;
    }
}
