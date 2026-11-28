using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Draws the feed UI's placeholder sprites (hearts, comment bubble, share arrow, avatar ring,
/// rounded shape, scrim, grid cell) and saves them as PNGs in Assets/Art/UI/Generated.
/// A sprite is only drawn when its file is missing, so replacing a PNG with final art keeps it.
/// </summary>
public static class UISpriteFactory
{
    public const string Folder = "Assets/Art/UI/Generated";

    public static Sprite Circle => Get("Circle", 64, CircleShape, border: 31);
    public static Sprite HeartOutline => Get("HeartOutline", 128, (u, v) => HeartOutlineShape(u, v));
    public static Sprite HeartFilled => Get("HeartFilled", 128, (u, v) => Mask(Heart(u, v)));
    public static Sprite CommentIcon => Get("Comment", 128, CommentShape);
    public static Sprite ShareIcon => Get("Share", 128, ShareShape);
    public static Sprite AvatarRing => Get("AvatarRing", 128, AvatarShape);
    public static Sprite Scrim => Get("Scrim", 4, 128, ScrimShape, 1);
    public static Sprite GridCell => Get("GridCell", 8, 8, GridShape, 1, repeat: true);
    public static Sprite Burst => Get("Burst", 256, BurstShape);
    public static Sprite CameraIcon => Get("Camera", 128, CameraShape);

    // Outline camera (Reels top bar): rounded body, lens ring, small top bump.
    static Color CameraShape(float u, float v)
    {
        float x = u - 0.5f, y = v - 0.46f;
        float qx = Mathf.Abs(x) - 0.40f + 0.1f, qy = Mathf.Abs(y) - 0.28f + 0.1f;
        float body = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - 0.1f;
        bool bodyRing = Mathf.Abs(body) < 0.04f;
        float lens = Len(x, y);
        bool lensRing = Mathf.Abs(lens - 0.14f) < 0.04f;
        bool bump = Mathf.Abs(x + 0.12f) < 0.12f && y > 0.27f && y < 0.36f;
        return Mask(bodyRing || lensRing || bump);
    }

    // Collage doodle burst: white spikes around an empty centre (plays when a feed is solved).
    static Color BurstShape(float u, float v)
    {
        float x = u - 0.5f, y = v - 0.5f, r = Mathf.Sqrt(x * x + y * y);
        if (r < 0.30f || r > 0.49f) return Color.clear;
        const int spikes = 9;
        float a = Mathf.Atan2(y, x) / (Mathf.PI * 2f) * spikes;
        float d = Mathf.Abs(a - Mathf.Round(a));                 // 0 at a spike's centre line
        float width = 0.22f * (0.49f - r) / 0.19f;                // tapers to a point outward
        return Mask(d < width);
    }

    static Sprite Get(string name, int size, Func<float, float, Color> shape, int border = 0) =>
        Get(name, size, size, shape, 4, border);

    static Sprite Get(string name, int w, int h, Func<float, float, Color> shape, int supersample,
                      int border = 0, bool repeat = false)
    {
        string path = $"{Folder}/{name}.png";
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(path, Draw(w, h, shape, supersample).EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.spritePixelsPerUnit = 100;
            ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.filterMode = repeat ? FilterMode.Point : FilterMode.Bilinear;
            ti.spriteBorder = new Vector4(border, border, border, border);
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(s);
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Texture2D Draw(int w, int h, Func<float, float, Color> shape, int ss)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float r = 0, g = 0, b = 0, a = 0;
            for (int sy = 0; sy < ss; sy++)
            for (int sx = 0; sx < ss; sx++)
            {
                var c = shape((x + (sx + 0.5f) / ss) / w, (y + (sy + 0.5f) / ss) / h);
                r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
            }
            px[y * w + x] = a > 0 ? new Color(r / a, g / a, b / a, a / (ss * ss)) : Color.clear;
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // ---- Shapes (u, v in 0..1, origin bottom-left) ----

    static Color Mask(bool on) => on ? Color.white : Color.clear;

    static Color CircleShape(float u, float v) => Mask(Len(u - 0.5f, v - 0.5f) <= 0.5f);

    // Classic implicit heart: (x^2 + y^2 - 1)^3 - x^2 y^3 <= 0
    static bool Heart(float u, float v, float scale = 1f)
    {
        float x = (u - 0.5f) * 2.7f;
        float y = (v - 0.45f) * 2.7f;
        x /= scale;                                   // shrink around the heart's centre (0, 0.12)
        y = (y - 0.12f) / scale + 0.12f;
        float q = x * x + y * y - 1f;
        return q * q * q - x * x * y * y * y <= 0f;
    }

    // Even-width stroke: inside the heart, and within `r` of its edge.
    static Color HeartOutlineShape(float u, float v)
    {
        const float r = 0.075f;
        if (!Heart(u, v)) return Color.clear;
        for (int i = 0; i < 16; i++)
        {
            float a = i / 16f * Mathf.PI * 2f;
            if (!Heart(u + r * Mathf.Cos(a), v + r * Mathf.Sin(a))) return Color.white;
        }
        return Color.clear;
    }

    static Color CommentShape(float u, float v)
    {
        const float cx = 0.52f, cy = 0.53f, R = 0.40f, W = 0.075f;
        float d = Len(u - cx, v - cy);
        bool ring = d <= R && d >= R - W;
        bool tail = InTriangle(u, v, new Vector2(0.10f, 0.10f), new Vector2(0.18f, 0.36f), new Vector2(0.36f, 0.18f))
                    && d >= R - W;
        return Mask(ring || tail);
    }

    static Color ShareShape(float u, float v)
    {
        Vector2 a = new Vector2(0.08f, 0.60f), b = new Vector2(0.92f, 0.92f), c = new Vector2(0.50f, 0.08f);
        Vector2 m = (a + b + c) / 3f;
        const float k = 0.70f;
        bool outer = InTriangle(u, v, a, b, c);
        bool inner = InTriangle(u, v, m + (a - m) * k, m + (b - m) * k, m + (c - m) * k);
        bool fold = SegmentDistance(new Vector2(u, v), new Vector2(0.36f, 0.52f), b) <= 0.035f && outer;
        return Mask((outer && !inner) || fold);
    }

    static Color AvatarShape(float u, float v)
    {
        float d = Len(u - 0.5f, v - 0.5f);
        if (d <= 0.36f) return FeedLayout.Placeholder;
        if (d < 0.42f || d > 0.5f) return Color.clear;
        // Story ring: yellow -> pink -> purple, bottom-left to top-right.
        float t = Mathf.Clamp01((u + v) * 0.5f);
        var yellow = new Color32(0xFE, 0xDA, 0x75, 0xFF);
        var pink = new Color32(0xD6, 0x29, 0x76, 0xFF);
        var purple = new Color32(0x4F, 0x5B, 0xD5, 0xFF);
        return t < 0.5f ? Color.Lerp(yellow, pink, t * 2f) : Color.Lerp(pink, purple, (t - 0.5f) * 2f);
    }

    static Color ScrimShape(float u, float v) => new Color(0, 0, 0, 0.55f * Mathf.Pow(1f - v, 1.6f));

    // 1 px line on the left and bottom edge of each 8 px cell.
    static Color GridShape(float u, float v) => Mask(u < 1f / 8f || v < 1f / 8f);

    // ---- Helpers ----

    static float Len(float x, float y) => Mathf.Sqrt(x * x + y * y);

    static bool InTriangle(float u, float v, Vector2 a, Vector2 b, Vector2 c)
    {
        var p = new Vector2(u, v);
        float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }

    static float Cross(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);

    static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }
}
