using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Motion shapes drawn with the UI/Feel/PixelVFX shader: rings, star bursts, swipe streaks,
/// square debris and after-image ghosts. They break into chunky pixels and erode away pixel by
/// pixel instead of fading. Two-layer rule from the guide: a white hot core for ~2 frames, then
/// the coloured layer erodes 3-4x slower.
/// World effects run on scaled time (hitstop freezes them); pass unscaled for UI-only effects.
/// </summary>
public class PixelFx : MonoBehaviour
{
    public static PixelFx Instance { get; private set; }

    [Tooltip("Base material using UI/Feel/PixelVFX (each effect gets its own copy).")]
    public Material material;
    [Tooltip("HDR boost for effect colour, above the Bloom threshold so only effects glow.")]
    public float hdrBoost = 1.8f;

    static readonly int Shape = Shader.PropertyToID("_Shape"), Progress = Shader.PropertyToID("_Progress"),
        Thickness = Shader.PropertyToID("_Thickness"), Pixel = Shader.PropertyToID("_Pixel"),
        Erode = Shader.PropertyToID("_Erode"), Core = Shader.PropertyToID("_Core"), Boost = Shader.PropertyToID("_HDRBoost");

    class Fx
    {
        public RectTransform rt; public Image img; public Material mat;
        public float age, life; public bool unscaled;
        public Vector2 vel; public float gravity, spin;
        public System.Action<Fx, float> update;
    }

    readonly List<Fx> live = new List<Fx>();

    void Awake() => Instance = this;

    static bool Calm => Juice.Instance && Juice.Instance.reduceMotion;

    // ---- shapes ----

    /// <summary>Expanding pixel shockwave ring.</summary>
    public static void Ring(RectTransform parent, Vector3 world, Color color, float size, float life = 0.35f, bool unscaled = false)
    {
        var fx = Spawn(parent, world, new Vector2(size, size), color, 0, 40, life, unscaled);
        if (fx == null) return;
        fx.update = (f, k) =>
        {
            float e = Tween.Evaluate(Ease.OutCubic, k);
            f.mat.SetFloat(Progress, Mathf.Lerp(0.12f, 0.95f, e));
            f.mat.SetFloat(Thickness, Mathf.Lerp(0.28f, 0.06f, e));
            f.mat.SetFloat(Erode, Mathf.Clamp01((k - 0.45f) / 0.55f));
            f.mat.SetFloat(Core, f.age < 0.035f ? 1f : 0f);
        };
    }

    /// <summary>Pixel star burst behind a solved spot.</summary>
    public static void Burst(RectTransform parent, Vector3 world, Color color, float size, float life = 0.5f, bool unscaled = false)
    {
        var fx = Spawn(parent, world, new Vector2(size, size), color, 2, 36, life, unscaled);
        if (fx == null) return;
        fx.spin = Calm ? 0f : 40f;
        fx.update = (f, k) =>
        {
            f.mat.SetFloat(Progress, Mathf.Lerp(0.3f, 1f, Tween.Evaluate(Ease.OutBack, Mathf.Min(1f, k * 2.5f))));
            f.mat.SetFloat(Erode, Mathf.Clamp01((k - 0.35f) / 0.65f));
            f.mat.SetFloat(Core, f.age < 0.035f ? 1f : 0f);
        };
    }

    /// <summary>Slash-like streak between two points (the thumb's swipe): white core, slower coloured tail.</summary>
    public static void Streak(RectTransform parent, Vector3 fromWorld, Vector3 toWorld, Color color, float width, float life = 0.28f, bool unscaled = true)
    {
        if (!parent) return;
        Vector2 a = parent.InverseTransformPoint(fromWorld), b = parent.InverseTransformPoint(toWorld);
        float len = (b - a).magnitude;
        if (len < 1f) return;
        float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
        var mid = parent.TransformPoint((a + b) * 0.5f);
        var size = new Vector2(len + width, width * 2f);
        // outer coloured layer: erodes slowly
        var outer = Spawn(parent, mid, size, color, 1, Mathf.Max(8, (int)(size.x / 6f)), life, unscaled);
        if (outer != null)
        {
            outer.rt.localRotation = Quaternion.Euler(0, 0, ang);
            outer.update = (f, k) => { f.mat.SetFloat(Thickness, 0.9f); f.mat.SetFloat(Erode, Mathf.Clamp01(k * 1.1f)); };
        }
        // inner white core: gone after ~2 frames
        var core = Spawn(parent, mid, new Vector2(size.x, size.y * 0.45f), Color.white, 1, Mathf.Max(8, (int)(size.x / 6f)), 0.04f, unscaled);
        if (core != null)
        {
            core.rt.localRotation = Quaternion.Euler(0, 0, ang);
            core.mat.SetFloat(Boost, Instance.hdrBoost * 1.2f);
            core.update = (f, k) => f.mat.SetFloat(Thickness, 0.9f);
        }
    }

    /// <summary>Square pixel debris flying out along <paramref name="dir"/> (or all around if zero).</summary>
    public static void Debris(RectTransform parent, Vector3 world, Vector2 dir, int count, Color[] colors, float speed = 420f, float size = 9f, bool unscaled = false)
    {
        for (int i = 0; i < count; i++)
        {
            float s = size * Random.Range(0.6f, 1.4f);
            var fx = Spawn(parent, world, new Vector2(s, s), colors[Random.Range(0, colors.Length)], 3, 4, Random.Range(0.4f, 0.7f), unscaled);
            if (fx == null) return;
            Vector2 d = dir.sqrMagnitude > 0.01f
                ? (Vector2)(Quaternion.Euler(0, 0, Random.Range(-55f, 55f)) * dir.normalized)
                : Random.insideUnitCircle.normalized;
            fx.vel = d * speed * Random.Range(0.45f, 1.1f) + Vector2.up * speed * 0.25f;
            fx.gravity = 1100f;
            fx.spin = Random.Range(-540f, 540f);
            fx.update = (f, k) => f.mat.SetFloat(Erode, Mathf.Clamp01((k - 0.5f) / 0.5f));
        }
    }

    /// <summary>After-image of a dragged item: same sprite, pale, eroding away.</summary>
    public static void Ghost(RectTransform parent, Image source, float life = 0.22f)
    {
        if (!source || !source.sprite || !parent) return;
        var src = source.rectTransform;
        var fx = Spawn(parent, src.position, src.rect.size, new Color(1f, 1f, 1f, 0.45f), 4, 24, life, true);
        if (fx == null) return;
        fx.img.sprite = source.sprite;
        fx.rt.rotation = src.rotation;
        fx.rt.localScale = src.lossyScale.x / Mathf.Max(0.0001f, parent.lossyScale.x) * Vector3.one;
        fx.rt.SetAsFirstSibling();                                  // behind the item
        fx.mat.SetFloat(Boost, 1f);
        fx.update = (f, k) => f.mat.SetFloat(Erode, Mathf.Lerp(0.25f, 1f, k));
    }

    /// <summary>Hit flash on a sprite: a silhouette on top of it (white = core, or tinted), gone in a blink.</summary>
    public static void FlashSprite(RectTransform parent, Image source, Color tint, bool white, float life = 0.05f)
    {
        if (!source || !source.sprite || !parent) return;
        var src = source.rectTransform;
        var fx = Spawn(parent, src.position, src.rect.size, tint, 4, 64, life, true);
        if (fx == null) return;
        fx.img.sprite = source.sprite;
        fx.rt.rotation = src.rotation;
        fx.rt.localScale = src.lossyScale.x / Mathf.Max(0.0001f, parent.lossyScale.x) * Vector3.one;
        fx.mat.SetFloat(Core, white ? 1f : 0f);
        fx.mat.SetFloat(Boost, white ? Instance.hdrBoost : 1f);
        fx.update = (f, k) => f.mat.SetFloat(Erode, white ? 0f : Mathf.Clamp01((k - 0.5f) * 2f));
    }

    // ---- runtime ----

    static Fx Spawn(RectTransform parent, Vector3 world, Vector2 size, Color color, int shape, int pixels, float life, bool unscaled)
    {
        if (!Instance || !Instance.material || !parent) return null;
        var go = new GameObject("fx", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.position = world;
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.raycastTarget = false;
        img.color = color;
        var mat = new Material(Instance.material);
        mat.SetFloat(Shape, shape);
        mat.SetFloat(Pixel, pixels);
        mat.SetFloat(Erode, 0f);
        mat.SetFloat(Core, 0f);
        mat.SetFloat(Boost, Instance.hdrBoost);
        img.material = mat;
        var fx = new Fx { rt = rt, img = img, mat = mat, life = Mathf.Max(0.01f, life), unscaled = unscaled };
        Instance.live.Add(fx);
        return fx;
    }

    void Update()
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            var f = live[i];
            if (!f.rt) { if (f.mat) Destroy(f.mat); live.RemoveAt(i); continue; }
            float dt = f.unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            f.age += dt;
            float k = f.age / f.life;
            if (k >= 1f) { Destroy(f.rt.gameObject); Destroy(f.mat); live.RemoveAt(i); continue; }
            if (f.vel != Vector2.zero || f.gravity != 0f)
            {
                f.vel += Vector2.down * f.gravity * dt;
                f.vel *= 1f - 1.5f * dt;
                f.rt.anchoredPosition += f.vel * dt;
            }
            if (f.spin != 0f) f.rt.Rotate(0, 0, f.spin * dt);
            f.update?.Invoke(f, k);
        }
    }

    void OnDestroy()
    {
        foreach (var f in live) if (f.mat) Destroy(f.mat);
        live.Clear();
    }
}
