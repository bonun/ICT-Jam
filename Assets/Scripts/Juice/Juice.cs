using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public enum JuiceTier { Small, Medium, Large, Finale }

/// <summary>
/// Turns game events into feedback bundles so the whole game stays proportional.
/// Art direction: hand-drawn line VFX (LineFx: white + black outline, 3-frame boil), meme stamps,
/// glitch/CA only on the Reels screens. Intensity hierarchy (climbs to the top once, at the end):
///   Small  : tap, like, land, magnet, rubber band  sparks 0.12-0.18 s, squash, tick/thud, light trauma
///   Medium : correct drop into a spot             focus lines + line fireworks + stamp ("FIXED!"),
///                                                 0.05 s hitstop, phone punch + roll 2.5 deg,
///                                                 camera punch 2.5 % / 0.18 s, screen CA, pop
///   Large  : feeds 1-4 solved                     + short screen glitch hiding the picture swap,
///                                                 bigger fireworks, pitch climbs with each solve
///   Finale : last feed solved                     + 2-frame inverted two-tone impact frame, "SOLVED!"
///                                                 splash, 0.35 s slow-mo, desaturate, muffled audio
///   Wrong  : wrong item                           anger / ?! / X + meme word, no-shake, soft buzz.
///                                                 No darkening, no glitch.
/// Sound plays in the same frame as the flash, hitstop and CA.
/// </summary>
public class Juice : MonoBehaviour
{
    public static Juice Instance { get; private set; }

    [Header("Accessibility")]
    [Range(0, 1)] public float shakeStrength = 1f;
    [Tooltip("Impact frames, glitch and white flashes become a faint tint (photosensitivity).")]
    public bool reduceFlash;
    [Tooltip("No lens distortion, scroll CA, parallax, punch zoom, shake roll or reel slow zoom.")]
    public bool reduceMotion;

    [Header("Look")]
    public Sprite particleSprite;
    public Color[] sparkleColors = { Color.white, new Color(1f, 0.85f, 0.25f), new Color(0.35f, 0.85f, 1f) };
    public Color hotColor = new Color(1f, 0.85f, 0.25f);
    public Color wrongColor = new Color(1f, 0.25f, 0.3f);

    [Header("Timing")]
    public float hitstop = 0.05f;
    [Tooltip("Camera punch-in on a correct drop (fraction of the view), back over cameraPunchTime.")]
    public float cameraPunch = 0.025f;
    public float cameraPunchTime = 0.18f;
    [Tooltip("Phone roll kick on a correct drop, degrees.")]
    public float punchRoll = 2.5f;

    [Header("Words")]
    public string[] correctWords = { "FIXED!", "เนียน!", "ใช่เลย!", "NICE!" };
    public string[] wrongWords = { "ผิดอัน!", "เอ๊ะ?", "ไม่ใช่!", "NOPE" };
    public string finaleWord = "SOLVED!";
    public float slowMoScale = 0.25f;
    public float slowMoHold = 0.35f;
    [Tooltip("Finale impact frame: 2 frames of inverted two-tone (FeelGlitch _Invert).")]
    public float impactFrameTime = 0.034f;
    [Tooltip("Correct drop: the screen-only black impact panel with white focus lines (2 steps on twos).")]
    public float impactPanelTime = 0.07f;
    [Tooltip("Glitch on the finale solve (the impact frame already sells it).")]
    public float finaleGlitch = 0.2f;

    float lastLike = -10f;
    int likeCombo;

    void Awake() => Instance = this;

    // ---------------------------------------------------------------- events

    /// <summary>Legacy entry point: maps a tier to the matching bundle.</summary>
    public static void Feedback(JuiceTier tier, RectTransform at, params Color[] colors)
    {
        switch (tier)
        {
            case JuiceTier.Small: Small(at, colors); break;
            case JuiceTier.Medium: Correct(at, Vector2.zero, null); break;
            default: Solved(at, 0, tier == JuiceTier.Finale); break;
        }
    }

    /// <summary>Small generic pop: a few debris squares and a light buzz.</summary>
    public static void Small(RectTransform at, params Color[] colors)
    {
        if (!Instance || !at) return;
        var phone = at.GetComponentInParent<PhoneScreen>();
        LineFx.Spark(Space(at, phone), at.position, 80f, false);
        Shake(phone, 0.12f);
    }

    public static void Like(RectTransform icon, Color color)
    {
        if (!Instance || !icon) return;
        var s = Instance;
        s.likeCombo = Time.unscaledTime - s.lastLike < 1.5f ? s.likeCombo + 1 : 0;     // consecutive likes climb
        s.lastLike = Time.unscaledTime;
        var phone = icon.GetComponentInParent<PhoneScreen>();
        LineFx.Spark(Space(icon, phone), icon.position, 110f);
        if (s.likeCombo >= 2) LineFx.Icon(Space(icon, phone), icon.position, LineFx.Kind.Star, 40f, 0.3f, color);
        Sfx.Play("chime", 1f + 0.07f * Mathf.Min(s.likeCombo, 8), 0.6f);
    }

    public static void Pickup(RectTransform item)
    {
        if (!Instance || !item) return;
        var phone = item.GetComponentInParent<PhoneScreen>();
        Shake(phone, 0.08f);
        var space = DragLayer.Instance ? DragLayer.Instance.Rect : Space(item, phone);   // never clipped
        float size = Mathf.Max(item.rect.width, item.rect.height) * item.lossyScale.x / Mathf.Max(0.0001f, space.lossyScale.x);
        LineFx.Circle(space, item.position, size * 1.5f, 0.16f);
        LineFx.Spark(space, item.position, size * 1.9f);
        Sfx.Play("tick", 0.8f, 0.7f);
    }

    public static void Land(RectTransform item)
    {
        if (!Instance || !item) return;
        var phone = item.GetComponentInParent<PhoneScreen>();
        LineFx.Spark(Space(item, phone), item.position, 120f, false);
        Shake(phone, 0.1f);
        Sfx.Play("thud", 1.1f, 0.8f);
    }

    /// <summary>The dragged item crossed into the other phone.</summary>
    public static void BorderCross(PhoneScreen to)
    {
        if (!Instance || !to) return;
        Instance.StartCoroutine(Instance.Flash(to.Rect, Instance.reduceFlash ? 0.04f : 0.08f, 0.12f));
        Sfx.Play("whoosh", 1.15f, 0.5f);
    }

    /// <summary>The item came close to the spot that wants it.</summary>
    public static void Magnet(RectTransform spot)
    {
        if (!Instance || !spot) return;
        Tween.PunchScale(spot, 0.12f, 0.18f, true);
        Sfx.Play("tick", 1.5f, 0.8f);
    }

    /// <summary>Medium: the right item went into a puzzle spot. dir = the drag direction.</summary>
    public static void Correct(RectTransform spot, Vector2 dir, Image itemArt)
    {
        if (!Instance || !spot) return;
        var s = Instance;
        var phone = spot.GetComponentInParent<PhoneScreen>();
        var space = Space(spot, phone);
        float w = Mathf.Max(spot.rect.width, spot.rect.height);
        FeelTime.Hitstop(s.hitstop);                                                             // hitstop
        if (phone)
        {
            var body = phone.GetComponentInParent<PhoneShake>();
            if (body)
            {
                body.Punch(dir.sqrMagnitude > 0.01f ? dir : Vector2.down, 14f * s.shakeStrength);
                if (!s.reduceMotion) body.PunchRotation((Random.value < 0.5f ? -1f : 1f) * s.punchRoll * s.shakeStrength);
            }
        }
        Shake(phone, 0.3f);
        CameraPunch(s.cameraPunch);
        // Anime hit timeline (all unscaled, same frame as the hitstop and the sound):
        //   0     : impact panel on this screen only (black + white concentration lines, 2 steps)
        //   +0.07 : flash star on the spot, zigzag spikes, focus lines closing in, the word bubble
        Vector3 at = spot.position;
        if (phone) LineFx.ScreenImpact(phone.Rect, at, s.impactPanelTime);
        Tween.Delay(s, s.reduceFlash || !phone ? 0f : s.impactPanelTime, () =>
        {
            if (!space) return;
            LineFx.FocusLines(space, at, space.rect.size.magnitude * 1.1f, 0.33f);
            LineFx.Zap(space, at, Mathf.Max(240f, w * 2f), 0.33f);
            LineFx.Flash(space, at, Mathf.Max(110f, w * 0.9f), 0.17f);
            LineFx.Stamp(space, at + Vector3.up * w * 0.8f * spot.lossyScale.y, Pick(s.correctWords), 220f, 0.6f,
                         LineFx.StampStyle.Bubble, s.hotColor);
        }, true);
        FeelPost.Spike(FeelPost.Ch.CA, 0.5f, 0.15f);                                             // screens only
        Sfx.Play("pop", 1f);
    }

    /// <summary>Wrong item: a funny reaction (anger mark / ?! / X + meme word), "no" shake, soft buzz.
    /// No darkening and no glitch: it's a joke, not a punishment.</summary>
    public static void Wrong(RectTransform spot, Image itemArt)
    {
        if (!Instance || !spot) return;
        var s = Instance;
        var phone = spot.GetComponentInParent<PhoneScreen>();
        var space = Space(spot, phone);
        Vector3 at = itemArt ? itemArt.rectTransform.position : spot.position;
        if (phone)
        {
            var body = phone.GetComponentInParent<PhoneShake>();
            if (body) body.Punch(Vector2.right, 6f * s.shakeStrength);
        }
        // Reactions go on the top layer: the item may be over the gap or the other phone.
        var top = DragLayer.Instance ? DragLayer.Instance.Rect : space;
        float u = top.lossyScale.x;
        int pick = Random.Range(0, 3);
        var kind = pick == 0 ? LineFx.Kind.Anger : pick == 1 ? LineFx.Kind.Huh : LineFx.Kind.Cross;
        LineFx.Icon(top, at + new Vector3(55f, 55f, 0f) * u, kind, 70f, 0.32f,
                    kind == LineFx.Kind.Anger || kind == LineFx.Kind.Cross ? s.wrongColor : Color.white);
        LineFx.Pop(top, at + new Vector3(-10f, 20f, 0f) * u, LineFx.Kind.Scribble, 110f, 0.3f, null, Random.Range(-10f, 10f), true);
        LineFx.Stamp(top, at + new Vector3(0f, -85f, 0f) * u, Pick(s.wrongWords), 200f, 0.4f, LineFx.StampStyle.Slash,
                     null, s.wrongColor, Random.Range(-14f, -6f));
        Sfx.Play("buzz", 1f, 0.7f);
    }

    /// <summary>Large (index 0-3) or Finale (last): a feed's puzzle is solved.</summary>
    public static void Solved(RectTransform spot, int index, bool finale)
    {
        if (!Instance || !spot) return;
        var s = Instance;
        var phone = spot.GetComponentInParent<PhoneScreen>();
        var space = Space(spot, phone);
        // Converging ink brush strokes + a second, bigger ring of spikes over the Medium hit.
        LineFx.Brush(space, spot.position, space.rect.size.magnitude * 1.2f, 0.45f);
        LineFx.Zap(space, spot.position, Mathf.Max(360f, spot.rect.width * 2.8f), 0.5f, s.hotColor);
        for (int i = 0; i < 8; i++)
            LineFx.Throw(space, spot.position, i % 2 == 0 ? LineFx.Kind.Star : LineFx.Kind.Spark,
                         Random.insideUnitCircle.normalized * Random.Range(250f, 520f) + Vector2.up * 220f,
                         Random.Range(34f, 54f), Random.Range(0.45f, 0.7f), s.sparkleColors[i % s.sparkleColors.Length]);
        // Glitch hides the picture swap. On the finale the impact frame does that job, so the
        // glitch stays light there (stacked on the impact frame it was unreadable).
        FeelPost.Spike(FeelPost.Ch.Glitch, finale ? s.finaleGlitch : 0.5f, 0.12f);
        FeelPost.Spike(FeelPost.Ch.CA, finale ? 0.35f : 0.6f, 0.2f);
        Shake(phone, 0.45f);
        Sfx.Play("chime", 1f + 0.07f * index);                            // climbs with each solve

        if (!finale) return;

        // Finale: 2-frame inverted two-tone impact frame (Persona-style), the splash stamp,
        // then slow-mo with grading and muffled sound.
        if (!s.reduceFlash)
        {
            FeelPost.Hold(FeelPost.Ch.Invert, 1f, 0f);
            Tween.Delay(s, s.impactFrameTime, () => FeelPost.Hold(FeelPost.Ch.Invert, 0f, 0f), true);
        }
        var top = DragLayer.Instance ? DragLayer.Instance.Rect : space;
        Tween.Delay(s, s.impactFrameTime + 0.01f, () =>
        {
            LineFx.Brush(top, top.position, top.rect.size.magnitude, 0.6f, true);
            LineFx.Stamp(top, top.position, s.finaleWord, 640f, 1.1f, LineFx.StampStyle.Slash, null, null, -8f);
        }, true);
        FeelTime.Hitstop(0.1f);
        Tween.Delay(s, 0.1f, () =>
        {
            FeelTime.SlowMo(s.slowMoScale, s.slowMoHold);
            FeelPost.Hold(FeelPost.Ch.Saturation, -60f, 0.06f);
            FeelPost.Hold(FeelPost.Ch.Filter, 1f, 0.06f);
            FeelPost.Hold(FeelPost.Ch.Vignette, 0.27f, 0.06f);             // base 0.18 + 0.27 = 0.45
            Sfx.SlowMo(s.slowMoHold);
            Sfx.Play("riser", 1f, 0.8f);
            Tween.Delay(s, s.slowMoHold + 0.06f, () => FeelPost.Release(0.3f), true);
        }, true);
        foreach (var p in FindObjectsByType<PhoneScreen>(FindObjectsInactive.Exclude)) Shake(p, 0.6f);
    }

    /// <summary>A reward item popped in: three sparkles in sequence, climbing in pitch.</summary>
    public static void Reward(RectTransform item)
    {
        if (!Instance || !item) return;
        var s = Instance;
        var phone = item.GetComponentInParent<PhoneScreen>();
        var space = Space(item, phone);
        FeelQueue.Run(3, 0.09f, i =>
        {
            if (!item) return;
            var off = (Vector3)(Random.insideUnitCircle * 50f) * item.lossyScale.x;
            LineFx.Pop(space, item.position + off, LineFx.Kind.Star, 44f, 0.3f, s.hotColor, Random.Range(-20f, 20f));
            Sfx.Play("tick", 1.3f + 0.15f * i, 0.7f);
        });
    }

    /// <summary>The reel settled on a new post. flickSpeed = how hard it was flicked (units/s, 0 =
    /// keyboard / slow drag): a harder flick lands louder and, past HardFlick, with a little bump.
    /// The pitch climbs with the scroll streak (ScrollStreak).</summary>
    public static void PageLanded(PhoneScreen phone, float flickSpeed = 0f)
    {
        if (!Instance || !phone) return;
        float k = Mathf.Clamp01(flickSpeed / 6000f);
        Sfx.Play("tick", 1.05f * ScrollStreak.TickPitch, 0.45f + 0.35f * k);
        if (flickSpeed > HardFlick) Shake(phone, 0.08f);
    }

    const float HardFlick = 2500f;

    /// <summary>Released past the first/last post: small directional boing + thud.</summary>
    public static void EdgeBoing(PhoneScreen phone, float dir)
    {
        if (!Instance || !phone) return;
        var body = phone.GetComponentInParent<PhoneShake>();
        if (body) body.Punch(new Vector2(0, -dir), 6f * Instance.shakeStrength);
        Sfx.Play("thud", 0.9f, 0.6f);
    }

    public static void Sheet(PhoneScreen phone, bool open)
    {
        if (!Instance || !phone) return;
        var body = phone.GetComponentInParent<PhoneShake>();
        if (body) body.Push(open ? 0.97f : 1f);
        Sfx.Play("whoosh", open ? 1f : 1.2f, 0.45f);
    }

    // ---------------------------------------------------------------- helpers

    static RectTransform Space(RectTransform at, PhoneScreen phone) => phone ? phone.Rect : (RectTransform)at.root;

    static void Shake(PhoneScreen phone, float trauma)
    {
        if (!phone || !Instance) return;
        var body = phone.GetComponentInParent<PhoneShake>();
        if (body) body.AddTrauma(trauma * Instance.shakeStrength, Instance.reduceMotion);
    }

    static string Pick(string[] words) => words == null || words.Length == 0 ? "!" : words[Random.Range(0, words.Length)];

    /// <summary>Camera punch-in: the view shrinks by amount, then eases back (real time).</summary>
    public static void CameraPunch(float amount)
    {
        var cam = Camera.main;
        if (!cam || !Instance || Instance.reduceMotion || amount <= 0f) return;
        var s = Instance;
        if (!s.camBaseSet) { s.camBase = cam.orthographic ? cam.orthographicSize : cam.fieldOfView; s.camBaseSet = true; }
        float b = s.camBase;
        Tween.Run(s, "camPunch", s.cameraPunchTime, k =>
        {
            float v = b * (1f - amount * (1f - k));
            if (cam.orthographic) cam.orthographicSize = v; else cam.fieldOfView = v;
        }, Ease.OutCubic, true, 0f, () => { if (cam.orthographic) cam.orthographicSize = b; else cam.fieldOfView = b; });
    }
    float camBase; bool camBaseSet;

    static Vector2 Viewport(Vector3 world)
    {
        var cam = Camera.main;
        return cam ? (Vector2)cam.WorldToViewportPoint(world) : new Vector2(0.5f, 0.5f);
    }

    IEnumerator Flash(RectTransform screen, float peak, float time)
    {
        var go = new GameObject("Flash", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(screen, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.raycastTarget = false;
        for (float e = 0; e < time; e += Time.unscaledDeltaTime)
        {
            img.color = new Color(1, 1, 1, peak * (1f - e / time));
            yield return null;
        }
        Destroy(go);
    }
}
