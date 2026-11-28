using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The light a phone screen gives off: a soft halo past the frame that lights the thumb, the fingers
/// and the room, plus a thin lit edge just inside the glass. Drawn ADDITIVELY (UI/Additive) as a
/// canvas sibling right after the phone's thumb rig, so it brightens what is there instead of
/// painting grey over the black line art. It follows the phone's Screen rect every frame, so it
/// rides PhoneShake punches and tilts.
///
/// Every PhoneScreen in a loaded scene gets one automatically (see Bootstrap), so scenes built
/// before this component existed glow too.
/// </summary>
[DefaultExecutionOrder(1000)]                       // after PhoneShake moves the body
[RequireComponent(typeof(RawImage))]
public class ScreenGlow : MonoBehaviour
{
    public PhoneScreen phone;

    [Header("Look")]
    public Color color = new Color(1f, 0.97f, 0.9f);
    [Tooltip("Overall strength of the light (alpha of the additive layer).")]
    [Range(0f, 1.5f)] public float intensity = 0.6f;
    [Tooltip("How far the halo reaches past the screen edge (canvas units, e-folding distance).")]
    public float outerFalloff = 55f;
    [Tooltip("Width of the lit band just inside the screen edge (canvas units).")]
    public float innerFalloff = 18f;
    [Tooltip("Brightness of that inner band relative to the halo at the edge.")]
    [Range(0f, 1f)] public float innerStrength = 0.45f;
    [Tooltip("Corner radius of the screen glass (canvas units).")]
    public float cornerRadius = 48f;

    [Header("Life")]
    [Tooltip("Slow brightness breathing, like a screen showing video (fraction of intensity).")]
    [Range(0f, 0.2f)] public float flicker = 0.04f;
    [Tooltip("Extra brightness right after a new post lands (fraction of intensity).")]
    [Range(0f, 1f)] public float landFlash = 0.35f;
    public float landDecay = 0.5f;

    const float UnitsPerPixel = 4f;                 // texture resolution: the glow is low-frequency

    RawImage raw;
    Texture2D tex;
    float flashStart = -10f;
    readonly Vector3[] corners = new Vector3[4];

    static bool NoFlash => Juice.Instance && Juice.Instance.reduceFlash;

    // ---- on/off setting (Settings menu "Phone light"), remembered between visits ----

    const string EnabledKey = "settings_phone_light";
    static bool? enabledCache;

    /// <summary>Whether phone screens give off light. Saved in PlayerPrefs.</summary>
    public static bool LightOn
    {
        get
        {
            if (enabledCache == null)
            {
                try { enabledCache = PlayerPrefs.GetInt(EnabledKey, 1) != 0; } catch { enabledCache = true; }
            }
            return enabledCache.Value;
        }
        set
        {
            enabledCache = value;
            try { PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0); PlayerPrefs.Save(); } catch { }
        }
    }

    // ---- automatic setup -------------------------------------------------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap() => SceneManager.sceneLoaded += (_, __) => AddMissing();

    /// <summary>Gives every PhoneScreen without a glow one.</summary>
    public static void AddMissing()
    {
        var existing = FindObjectsByType<ScreenGlow>(FindObjectsInactive.Include);
        foreach (var p in FindObjectsByType<PhoneScreen>(FindObjectsInactive.Exclude))
        {
            bool has = false;
            foreach (var g in existing) if (g.phone == p) { has = true; break; }
            if (!has) Create(p);
        }
    }

    /// <summary>Creates the glow for a phone: canvas sibling right after "&lt;Body&gt;Thumb" (else after the body).</summary>
    public static ScreenGlow Create(PhoneScreen phone)
    {
        var body = phone.transform.parent;
        if (!body || !body.parent) return null;
        var parent = body.parent;
        var go = new GameObject(body.name + "Glow", typeof(RectTransform));
        go.SetActive(false);                              // Awake/OnEnable wait until 'phone' is set
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        var thumb = parent.Find(body.name + "Thumb");
        var after = thumb ? thumb : body;
        rt.SetSiblingIndex(after.GetSiblingIndex() + 1);
        go.AddComponent<RawImage>();
        var glow = go.AddComponent<ScreenGlow>();
        glow.phone = phone;
        go.SetActive(true);
        return glow;
    }

    // ---- runtime -------------------------------------------------------------

    void Awake() => Setup();

    void Setup()
    {
        if (!raw) raw = GetComponent<RawImage>();
        raw.raycastTarget = false;
        if (!raw.material || raw.material == raw.defaultMaterial)
        {
            var shader = Resources.Load<Shader>("UIAdditive");
            if (shader) raw.material = new Material(shader) { name = "UIAdditive (ScreenGlow)" };
            else Debug.LogWarning("ScreenGlow: Resources/UIAdditive shader missing, glow uses normal blending.");
        }
        if (phone && !tex) Rebuild();
    }

    void OnEnable()
    {
        if (phone) phone.onPageChanged.AddListener(OnPage);
    }

    void OnDisable()
    {
        if (phone) phone.onPageChanged.RemoveListener(OnPage);
    }

    void OnDestroy()
    {
        if (tex) Destroy(tex);
        if (raw && raw.material && raw.material != raw.defaultMaterial) Destroy(raw.material);
    }

    void OnValidate()
    {
        if (Application.isPlaying && phone && raw) Rebuild();
    }

    void OnPage(int _) => flashStart = Time.unscaledTime;

    float Margin => outerFalloff * 4f;

    /// <summary>Bakes the glow: rounded-rect distance field around the screen rect.</summary>
    public void Rebuild()
    {
        if (!phone) return;
        Vector2 size = phone.Rect.rect.size;
        Vector2 full = size + Vector2.one * Margin * 2f;
        int w = Mathf.Max(8, Mathf.CeilToInt(full.x / UnitsPerPixel));
        int h = Mathf.Max(8, Mathf.CeilToInt(full.y / UnitsPerPixel));
        if (tex) Destroy(tex);
        tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = "ScreenGlow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };

        Vector2 half = size * 0.5f;
        float r = Mathf.Min(cornerRadius, Mathf.Min(half.x, half.y));
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Point in canvas units, relative to the screen centre.
                Vector2 p = new Vector2((x + 0.5f) / w * full.x, (y + 0.5f) / h * full.y) - full * 0.5f;
                // Signed distance to the rounded rect (+ outside, - inside).
                Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + Vector2.one * r;
                float d = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude
                          + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
                float a = d >= 0f
                    ? Mathf.Exp(-d / outerFalloff)
                    : innerStrength * Mathf.Exp(d / Mathf.Max(1f, innerFalloff));
                // Fade the very border of the texture to 0 so the quad's edge never shows.
                float edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y)) / 6f;
                a *= Mathf.Clamp01(edge);
                byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
                px[y * w + x] = new Color32(255, 255, 255, b);
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        raw.texture = tex;
    }

    void LateUpdate()
    {
        if (!phone) { gameObject.SetActive(false); return; }
        raw.enabled = LightOn;
        if (!LightOn) return;
        var rt = (RectTransform)transform;
        var screen = phone.Rect;

        // Follow the Screen rect: centre, rotation and scale (relative to our parent).
        screen.GetWorldCorners(corners);
        rt.position = (corners[0] + corners[2]) * 0.5f;
        rt.rotation = screen.rotation;
        Vector3 ps = rt.parent ? rt.parent.lossyScale : Vector3.one;
        Vector3 ss = screen.lossyScale;
        rt.localScale = new Vector3(ps.x != 0 ? ss.x / ps.x : 1f, ps.y != 0 ? ss.y / ps.y : 1f, 1f);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = screen.rect.size + Vector2.one * Margin * 2f;

        // Brightness: base, slow breathing, and a short lift when a post lands.
        float k = intensity;
        if (!NoFlash)
        {
            float t = Time.unscaledTime;
            k *= 1f + flicker * (Mathf.Sin(t * 1.7f) * 0.6f + Mathf.Sin(t * 4.3f + 1.3f) * 0.4f);
            float f = (t - flashStart) / Mathf.Max(0.01f, landDecay);
            if (f >= 0f && f < 1f) k *= 1f + landFlash * (1f - f) * (1f - f);
        }
        var c = color;
        c.a = k;
        raw.color = c;
    }
}
