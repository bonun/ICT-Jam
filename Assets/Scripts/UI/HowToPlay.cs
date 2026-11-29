using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// "วิธีเล่น" card in the bottom-left corner of every level: the controls in four short lines
/// (drag &amp; drop, swipe, comments, double-tap). Same glass style as the other HUD pills. Tap the
/// header to fold it down to a small pill (and back); the choice is remembered between plays.
/// Narrow on purpose: it fits between the screen edge and the left phone.
/// Created automatically in any scene with phones; no scene setup needed.
/// </summary>
public class HowToPlay : MonoBehaviour
{
    const string CollapsedKey = "howtoplay_collapsed";
    const float Width = 236f, Pad = 14f;

    // What each control does. Chip = the gesture (bold), text = what it's for (muted).
    static readonly (string chip, string text)[] Steps =
    {
        ("ลาก & วาง", "ย้ายของข้ามมือถือ ไปใส่จุดที่ต้องการ"),
        ("ปัดขึ้น / ลง", "เลื่อนดูฟีดถัดไป"),
        ("แตะคอมเม้นท์", "ของบางชิ้นซ่อนอยู่ในคอมเม้นท์"),
        ("แตะสองครั้ง", "กดใจให้โพสต์"),
    };

    public static HowToPlay Instance { get; private set; }

    RectTransform body;
    Text toggleGlyph;
    bool collapsed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (Instance || FindAnyObjectByType<PhoneScreen>() == null) return;      // levels only
        new GameObject("HowToPlay").AddComponent<HowToPlay>();
    }

    void Awake() => Instance = this;

    void Start()
    {
        try { collapsed = PlayerPrefs.GetInt(CollapsedKey, 0) == 1; } catch { collapsed = false; }
        BuildUI();
        Apply();
    }

    void Toggle()
    {
        collapsed = !collapsed;
        try { PlayerPrefs.SetInt(CollapsedKey, collapsed ? 1 : 0); PlayerPrefs.Save(); } catch { }
        Apply();
    }

    void Apply()
    {
        if (body) body.gameObject.SetActive(!collapsed);
        if (toggleGlyph) toggleGlyph.text = collapsed ? "+" : "–";
    }

    void BuildUI()
    {
        var safe = IgUI.OverlayCanvas("HowToPlayCanvas", transform, 505, raycaster: true);

        // The card grows upward from the bottom-left corner as its content needs.
        var card = IgUI.Place(IgUI.Rect("HowToPlay", safe), new Vector2(0, 0),
                              new Vector2(IgUI.HudMargin, IgUI.HudMargin), new Vector2(Width, 0));
        IgUI.Panel(card, IgUI.Glass, 20);
        var col = card.gameObject.AddComponent<VerticalLayoutGroup>();
        col.padding = new RectOffset((int)Pad, (int)Pad, 10, 12);
        col.spacing = 8;
        col.childControlWidth = col.childControlHeight = true;
        col.childForceExpandWidth = true; col.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Header: "วิธีเล่น" and a fold toggle; the whole header row is the button.
        var header = Fixed(IgUI.Rect("Header", card), 34);
        var hit = header.gameObject.AddComponent<Image>();
        hit.color = new Color(1, 1, 1, 0.001f);
        var btn = header.gameObject.AddComponent<Button>();
        btn.targetGraphic = hit;
        btn.transition = Selectable.Transition.None;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };          // HUD: pointer only
        btn.onClick.AddListener(Toggle);
        IgUI.Label(header, "วิธีเล่น", 22, IgUI.Text, true, TextAnchor.MiddleLeft);
        toggleGlyph = IgUI.Label(header, "–", 26, IgUI.TextMuted, true, TextAnchor.MiddleRight, "Toggle");

        // The steps.
        body = IgUI.Rect("Steps", card);
        var list = body.gameObject.AddComponent<VerticalLayoutGroup>();
        list.spacing = 10;
        list.childControlWidth = list.childControlHeight = true;
        list.childForceExpandWidth = true; list.childForceExpandHeight = false;
        for (int i = 0; i < Steps.Length; i++) Step(body, Steps[i].chip, Steps[i].text, i == 0);
    }

    // One step: the gesture as a small chip, what it does underneath (wraps).
    static void Step(RectTransform parent, string chip, string text, bool primary)
    {
        var row = IgUI.Rect("Step", parent);
        var v = row.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 3;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = false; v.childForceExpandHeight = false;

        // Chip sized to its text. The main mechanic (drag & drop) gets the IG gradient.
        var c = IgUI.Rect("Chip", row);
        var img = c.gameObject.AddComponent<Image>();
        img.sprite = primary ? IgUI.GradientPill() : IgUI.Rounded(14);
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = primary ? 68f / 28f : 1f;
        img.color = primary ? Color.white : IgUI.SurfaceHi;
        img.raycastTarget = false;
        var h = c.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(12, 12, 0, 0);
        h.childControlWidth = h.childControlHeight = true;
        h.childAlignment = TextAnchor.MiddleCenter;
        c.gameObject.AddComponent<LayoutElement>().minHeight = 28;
        var ct = Text(c, chip, 18, IgUI.Text, true);
        ct.horizontalOverflow = HorizontalWrapMode.Overflow;

        var t = Text(row, text, 18, IgUI.TextMuted, false);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.lineSpacing = 1.1f;                                   // room for Thai marks between lines
    }

    static Text Text(RectTransform parent, string s, int size, Color color, bool bold)
    {
        var rt = IgUI.Rect("Text", parent);
        var t = rt.gameObject.AddComponent<Text>();
        ThaiTextFix.Apply(t);
        t.font = bold ? IgUI.Bold : IgUI.Regular;
        t.text = s; t.fontSize = size; t.color = color;
        t.alignment = TextAnchor.MiddleLeft;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static RectTransform Fixed(RectTransform rt, float height)
    {
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = height;
        return rt;
    }
}
