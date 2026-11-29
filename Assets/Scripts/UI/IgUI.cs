using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Instagram-style UI kit shared by the main menu, the level HUD and the Settings panel, so they
/// read as one app: dark surfaces, IG blue for the main action, the IG gradient for the hero
/// button, red for destructive actions, rounded pills, Prompt fonts.
/// Sprites (rounded rect, gradient pill) are generated once at runtime and 9-sliced.
/// </summary>
public static class IgUI
{
    // ---- palette (Instagram dark mode) ----
    public static readonly Color Black = new Color32(0, 0, 0, 255);
    public static readonly Color Surface = new Color32(38, 38, 38, 255);          // #262626 cards, sheets
    public static readonly Color SurfaceHi = new Color32(54, 54, 54, 255);        // #363636 tracks, pressed
    public static readonly Color Separator = new Color32(54, 54, 54, 255);
    public static readonly Color Glass = new Color(0f, 0f, 0f, 0.62f);            // HUD pills over the game
    public static readonly Color Text = Color.white;
    public static readonly Color TextMuted = new Color32(168, 168, 168, 255);     // #A8A8A8
    public static readonly Color Blue = new Color32(0, 149, 246, 255);            // #0095F6 primary
    public static readonly Color Red = new Color32(237, 73, 86, 255);             // #ED4956 destructive
    // Story-ring gradient, left to right.
    static readonly Color32[] GradientStops =
    {
        new Color32(79, 91, 213, 255), new Color32(150, 47, 191, 255), new Color32(214, 41, 118, 255),
        new Color32(250, 126, 30, 255), new Color32(254, 218, 117, 255),
    };

    // ---- type scale (1080p canvas units; PC minimum 18) ----
    public const int SizeTitle = 30, SizeBody = 24, SizeCaption = 18, SizeStat = 30, SizeButton = 30;

    // ---- fonts ----
    static Font regular, bold;
    public static Font Regular { get { FindFonts(); return regular; } }
    public static Font Bold { get { FindFonts(); return bold; } }

    /// <summary>Use these fonts (e.g. the main menu's serialized Prompt fonts).</summary>
    public static void SetFonts(Font r, Font b)
    {
        if (r) regular = r;
        if (b) bold = b;
    }

    // Prompt is loaded by the scene's texts; pick it up from memory.
    static void FindFonts()
    {
        if (regular && bold) return;
        foreach (var f in Resources.FindObjectsOfTypeAll<Font>())
        {
            string n = f.name.ToLowerInvariant();
            if (!n.Contains("prompt")) continue;
            if (n.Contains("bold")) { if (!bold) bold = f; }
            else if (!regular) regular = f;
        }
        var fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (!regular) regular = bold ? bold : fallback;
        if (!bold) bold = regular;
    }

    // ---- sprites ----
    static readonly Dictionary<int, Sprite> rounded = new Dictionary<int, Sprite>();
    static Sprite gradient;

    /// <summary>White rounded rectangle, 9-sliced: corner radius <paramref name="r"/> canvas units at
    /// pixelsPerUnitMultiplier 1. A radius of half the height makes a pill.</summary>
    public static Sprite Rounded(int r)
    {
        r = Mathf.Clamp(r, 2, 64);
        if (rounded.TryGetValue(r, out var s) && s) return s;
        int size = r * 2 + 4;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "IgRounded" + r };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = new Color32(255, 255, 255, Coverage(x, y, size, size, r));
        tex.SetPixels32(px);
        tex.Apply(false, true);
        s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                          SpriteMeshType.FullRect, new Vector4(r + 1, r + 1, r + 1, r + 1));
        rounded[r] = s;
        return s;
    }

    /// <summary>IG gradient pill (radius 32), 9-sliced so it stretches to any width.</summary>
    public static Sprite GradientPill()
    {
        if (gradient) return gradient;
        const int w = 256, h = 68, r = 32;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "IgGradient" };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Diagonal sweep through the stops, like the story ring.
                float t = Mathf.Clamp01((x / (float)(w - 1)) * 0.85f + (1f - y / (float)(h - 1)) * 0.15f);
                float f = t * (GradientStops.Length - 1);
                int i = Mathf.Min((int)f, GradientStops.Length - 2);
                var c = Color32.Lerp(GradientStops[i], GradientStops[i + 1], f - i);
                c.a = Coverage(x, y, w, h, r);
                px[y * w + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        gradient = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                                 SpriteMeshType.FullRect, new Vector4(r + 1, 0, r + 1, 0));
        return gradient;
    }

    static Sprite fadeRight;

    /// <summary>Horizontal fade, opaque on the left to clear on the right (shade behind a menu column).</summary>
    public static Sprite FadeRight()
    {
        if (fadeRight) return fadeRight;
        const int w = 128;
        var tex = new Texture2D(w, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "IgFade" };
        for (int x = 0; x < w; x++)
        {
            float t = x / (float)(w - 1);
            tex.SetPixel(x, 0, new Color(1, 1, 1, 1f - t * t * (3f - 2f * t)));     // smoothstep
        }
        tex.Apply(false, true);
        fadeRight = Sprite.Create(tex, new Rect(0, 0, w, 1), new Vector2(0.5f, 0.5f), 100f);
        return fadeRight;
    }

    static Sprite verified;

    /// <summary>Instagram "verified"-style badge: blue scalloped disc with a white check mark.</summary>
    public static Sprite VerifiedBadge()
    {
        if (verified) return verified;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "IgVerified" };
        var px = new Color32[n * n];
        Vector2 c = new Vector2(n / 2f, n / 2f);
        float R = n * 0.43f, stroke = n * 0.055f;
        // Check mark (y up): short stroke down to the right, long stroke up to the right.
        Vector2 a = new Vector2(0.30f, 0.52f) * n, b = new Vector2(0.44f, 0.37f) * n, d = new Vector2(0.71f, 0.66f) * n;
        Color32 blue = Blue;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                var v = p - c;
                float r = R * (1f + 0.065f * Mathf.Cos(8f * Mathf.Atan2(v.y, v.x)));   // 8 scallops
                float disc = Mathf.Clamp01(r - v.magnitude + 0.5f);
                float dist = Mathf.Min(Segment(p, a, b), Segment(p, b, d));
                float tick = Mathf.Clamp01(stroke - dist + 0.5f);
                var col = Color32.Lerp(blue, new Color32(255, 255, 255, 255), tick);
                col.a = (byte)(disc * 255f);
                px[y * n + x] = col;
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        verified = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        return verified;
    }

    static float Segment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    static Sprite fadeUp;

    /// <summary>Vertical fade, opaque at the bottom to clear at the top (shade under a bottom menu).</summary>
    public static Sprite FadeUp()
    {
        if (fadeUp) return fadeUp;
        const int h = 128;
        var tex = new Texture2D(1, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "IgFadeUp" };
        for (int y = 0; y < h; y++)
        {
            float t = y / (float)(h - 1);
            tex.SetPixel(0, y, new Color(1, 1, 1, 1f - t * t * (3f - 2f * t)));
        }
        tex.Apply(false, true);
        fadeUp = Sprite.Create(tex, new Rect(0, 0, 1, h), new Vector2(0.5f, 0.5f), 100f);
        return fadeUp;
    }

    // Anti-aliased coverage of pixel (x, y) inside a w x h rounded rect of radius r.
    static byte Coverage(int x, int y, int w, int h, int r)
    {
        float cx = Mathf.Clamp(x + 0.5f, r, w - r), cy = Mathf.Clamp(y + 0.5f, r, h - r);
        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) - r;
        return (byte)(Mathf.Clamp01(0.5f - d) * 255f);
    }

    // ---- builders ----

    public static RectTransform Rect(string name, Transform parent)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static RectTransform Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        return rt;
    }

    public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    /// <summary>Rounded panel/pill image (radius in canvas units).</summary>
    public static Image Panel(RectTransform rt, Color color, int radius, bool raycast = false)
    {
        var img = rt.gameObject.GetComponent<Image>();
        if (!img) img = rt.gameObject.AddComponent<Image>();
        img.sprite = Rounded(radius);
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f;
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    public static Text Label(Transform parent, string text, int size, Color color, bool isBold,
                             TextAnchor align = TextAnchor.MiddleCenter, string name = "Label")
    {
        var rt = Stretch(Rect(name, parent));
        var t = rt.gameObject.AddComponent<Text>();
        ThaiTextFix.Apply(t);
        t.font = isBold ? Bold : Regular;
        t.text = text; t.fontSize = size; t.color = color; t.alignment = align;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    public enum Style { Gradient, Primary, Secondary, Plain, Destructive }

    /// <summary>A button in one of the IG styles. Gradient/Primary: filled pill; Secondary: dark
    /// pill; Plain/Destructive: text-only list row (white / red). Focus shows a white ring.</summary>
    public static Button Button(RectTransform rt, string label, Style style, UnityEngine.Events.UnityAction onClick,
                                int fontSize = SizeButton)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f;
        bool row = style == Style.Plain || style == Style.Destructive;
        float h = rt.rect.height > 0 ? rt.rect.height : rt.sizeDelta.y;
        switch (style)
        {
            case Style.Gradient: img.sprite = GradientPill(); img.pixelsPerUnitMultiplier = 68f / Mathf.Max(1f, h); img.color = Color.white; break;
            case Style.Primary: img.sprite = Rounded(Mathf.RoundToInt(h / 2)); img.color = Blue; break;
            case Style.Secondary: img.sprite = Rounded(Mathf.RoundToInt(h / 2)); img.color = SurfaceHi; break;
            default: img.sprite = Rounded(4); img.color = new Color(1, 1, 1, 0.001f); break;   // hit area only
        }
        var b = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.targetGraphic = img;
        var colors = b.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = row ? new Color(1, 1, 1, 1) : new Color(0.92f, 0.92f, 0.92f);
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.08f;
        b.colors = colors;
        if (row)
        {
            // Rows tint their hit area on hover/press instead (it is invisible otherwise).
            b.transition = Selectable.Transition.ColorTint;
            colors.normalColor = new Color(1, 1, 1, 0.001f);
            colors.highlightedColor = new Color(1, 1, 1, 0.06f);
            colors.pressedColor = new Color(1, 1, 1, 0.12f);
            colors.selectedColor = new Color(1, 1, 1, 0.06f);
            b.colors = colors;
            img.color = Color.white;
        }
        if (onClick != null) b.onClick.AddListener(onClick);

        var color = style == Style.Destructive ? Red : Text;
        Label(rt, label, fontSize, color, true);

        // Keyboard / gamepad focus: a white ring (distinct from the mouse hover tint).
        var ring = rt.gameObject.AddComponent<Outline>();
        ring.effectColor = Color.white;
        ring.effectDistance = new Vector2(3, -3);
        rt.gameObject.AddComponent<MenuFocusRing>();
        return b;
    }

    /// <summary>1 px separator line across the parent at <paramref name="y"/> from the top.</summary>
    public static RectTransform Line(Transform parent, float y)
    {
        var rt = Rect("Separator", parent);
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
        rt.anchoredPosition = new Vector2(0, -y);
        rt.sizeDelta = new Vector2(0, 1.5f);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = Separator; img.raycastTarget = false;
        return rt;
    }

    /// <summary>Screen-space overlay canvas at 1920x1080 (match 0.5), with a safe-area root.</summary>
    public static RectTransform OverlayCanvas(string name, Transform parent, int sortingOrder, bool raycaster)
    {
        var go = raycaster
            ? new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))
            : new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(parent, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var safe = Stretch(Rect("SafeArea", go.transform));
        safe.gameObject.AddComponent<SafeArea>();
        return safe;
    }

    // ---- HUD pieces (shared spacing: 24 from the safe edges, 56 tall) ----
    public const float HudMargin = 24f, HudHeight = 56f;
}

/// <summary>Shrinks its RectTransform to the device safe area (notch, rounded corners). Recomputes
/// only when the safe area or screen size changes.</summary>
public class SafeArea : MonoBehaviour
{
    Rect applied;
    Vector2Int screen;

    void Update()
    {
        var s = Screen.safeArea;
        var size = new Vector2Int(Screen.width, Screen.height);
        if (s == applied && size == screen || size.x <= 0 || size.y <= 0) return;
        applied = s; screen = size;
        var rt = (RectTransform)transform;
        rt.anchorMin = new Vector2(s.xMin / size.x, s.yMin / size.y);
        rt.anchorMax = new Vector2(s.xMax / size.x, s.yMax / size.y);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
