using UnityEngine;

/// <summary>
/// The feed UI's grid and type scale. Every position and size in the phone UI is built from
/// these numbers: an 8 pt grid (4 pt for fine type), 16 pt outer margins and an 8 pt gutter.
///
/// Visual hierarchy, strongest first:
///   1. the post picture (full bleed)
///   2. action icons (32 pt, white, soft shadow)
///   3. username (15 bold)
///   4. caption (13)
///   5. counts (11, 80% white)
///   6. timestamps and "Reply" (11, 50% white)
/// The red of a liked heart is the only saturated UI colour, so the state change stands out.
/// </summary>
public static class FeedLayout
{
    // Grid
    public const float Unit = 8f;
    public const float Half = 4f;
    public const float Margin = 16f;
    public const float Gutter = 8f;
    public static readonly Vector2 ScreenSize = new Vector2(508, 1032);   // design spec: 508 x 1032 px

    // Zones (in screen units)
    public const float ActionColumnWidth = 56f;
    public const float ActionColumnBottom = 104f;
    public const float ActionGroupHeight = 64f;   // icon 36 + gap 4 + count 20 + 4
    public const float ActionSpacing = 16f;
    public const float ActionIcon = 36f;
    public const float CountHeight = 20f;
    public const float InfoHeight = 168f;          // avatar row 40 + 8 + caption 84 (3 lines) + 8 + audio row 20 + 8
    public const float AvatarSize = 40f;
    public const float AudioRowHeight = 20f;
    public const float ScrimHeight = 440f;

    // Comment sheet
    public const float SheetHeight = 616f;        // ~60% of 1032, snapped to the grid
    public const float SheetRadius = 16f;
    public const float SheetBounceRoom = 48f;      // hidden panel below the screen so the open bounce never shows a gap
    public const float SheetHeaderHeight = 56f;
    public const float CommentAvatar = 40f;
    public const float CommentImageWidth = 160f;
    public const float CommentImageHeight = 96f;

    // Type scale. Sized for reading on a phone shown at ~90% on a 1080p screen; Thai needs
    // roughly 2 pt more than Latin text to stay readable, so nothing body-level goes under 16.
    public const int TypeUsername = 20;
    public const int TypeTitle = 22;
    public const int TypeBody = 19;
    public const int TypeCaption = 18;
    public const int TypeCount = 16;
    public const int TypeMeta = 15;
    /// <summary>Extra line spacing so Thai tone marks and vowels above/below never collide.</summary>
    public const float ThaiLineSpacing = 1.0f;     // Prompt already leaves room for Thai marks; raise for other fonts

    // Colours
    public static readonly Color TextPrimary = Color.white;
    public static readonly Color TextSecondary = new Color(1f, 1f, 1f, 0.8f);
    public static readonly Color TextMuted = new Color(1f, 1f, 1f, 0.5f);
    public static readonly Color LikeRed = new Color32(0xFF, 0x30, 0x40, 0xFF);
    public static readonly Color SheetColor = new Color32(0x2C, 0x2C, 0x30, 0xFF);
    public static readonly Color Divider = new Color(1f, 1f, 1f, 0.1f);
    /// <summary>Translucent black behind caption text (readability on any picture).</summary>
    public static readonly Color TextPanel = new Color(0f, 0f, 0f, 0.55f);
    public static readonly Color Placeholder = new Color32(0xD9, 0xD9, 0xD9, 0xFF);
    public static readonly Color HandColor = new Color32(0x5E, 0x5E, 0x5E, 0xFF);
    /// <summary>Scene background: flat collage blue behind the halftone cut-outs.</summary>
    public static readonly Color Background = new Color32(0x16, 0xA1, 0xE7, 0xFF);

    public static float Snap(float v) => Mathf.Round(v / Unit) * Unit;

    /// <summary>500 -> "500", 1234 -> "1.2k", 500000 -> "500k", 1250000 -> "1.2M".</summary>
    public static string FormatCount(long n)
    {
        if (n < 1000) return n.ToString();
        if (n < 1_000_000) return Short(n / 1000f) + "k";
        return Short(n / 1_000_000f) + "M";
    }

    static string Short(float v) => v >= 100 ? Mathf.FloorToInt(v).ToString()
        : (Mathf.Floor(v * 10f) / 10f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

    // Easing
    public static float EaseOutCubic(float t) { t = 1f - Mathf.Clamp01(t); return 1f - t * t * t; }
    public static float EaseInOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
    }
    public static float EaseOutBack(float t, float overshoot)
    {
        t = Mathf.Clamp01(t);
        float c3 = overshoot + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + overshoot * Mathf.Pow(t - 1f, 2f);
    }

    public static float EaseOutBack(float t)
    {
        t = Mathf.Clamp01(t);
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }
}
