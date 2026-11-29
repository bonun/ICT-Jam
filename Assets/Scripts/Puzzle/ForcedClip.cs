using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// คลิปหลักฐาน (Level 3): a post that plays the evidence clip, one per phone. Each shows its own
/// half of the shared video (ClipVideo): the left phone one person, the right phone the other,
/// in sync, with the sound once. Entering the level, both phones are locked until the clip has
/// played to the end ("watch it to the end" label with a countdown); after that it plays again
/// from the start every time a phone scrolls to it, and you can scroll away at any time.
/// Not a puzzle: it doesn't count toward "feeds fixed".
/// </summary>
public class ForcedClip : MonoBehaviour
{
    public string videoFile = "level3_clip.mp4";
    [Tooltip("This post's half of the clip, laid over the picture (the picture is its poster).")]
    public RawImage screen;
    public Font font;
    [Tooltip("Extra countdown pill under the header while the clip must be watched. Off: the post's " +
             "hint bar (FeedPost > Hint Text) already says it, and the two would overlap.")]
    public bool showWatchLabel = false;
    [TextArea] public string watchText = "ดูคลิปหลักฐานให้จบก่อน";

    /// <summary>The forced first watch is over (FeedPost: the post can count as done).</summary>
    public bool Played { get; private set; }
    public bool Showing => phone && phone.CurrentPage == transform;

    PhoneScreen phone;
    ClipVideo clip;
    GameObject pill;
    Text label;

    void Start()
    {
        phone = GetComponentInParent<PhoneScreen>();
        clip = ClipVideo.Get(videoFile);
        if (screen) { screen.texture = clip.Texture; screen.enabled = false; }
        if (showWatchLabel) MakeLabel();
        if (!phone) return;
        phone.onPageChanged.AddListener(_ => clip.PageChanged(this));
        clip.Register(this);
    }

    void Update()
    {
        if (screen && !screen.enabled && clip && clip.HasFrame) screen.enabled = true;
        if (!pill) return;
        bool on = clip && !clip.IntroDone && clip.IntroLeft > 0f;
        if (pill.activeSelf != on) pill.SetActive(on);
        if (on) label.text = $"{watchText}  {Mathf.CeilToInt(clip.IntroLeft)}";
    }

    public void OnIntroDone()
    {
        Played = true;
        if (pill) Destroy(pill);
    }

    // Small dark pill under the Reels header: why the feed won't scroll yet.
    void MakeLabel()
    {
        var go = new GameObject("WatchToTheEnd", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(transform, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0, -118);
        rt.sizeDelta = new Vector2(400, 52);
        var bg = go.AddComponent<Image>();
        bg.color = new Color(0, 0, 0, 0.65f);
        bg.raycastTarget = false;
        var tgo = new GameObject("Text", typeof(RectTransform));
        var trt = (RectTransform)tgo.transform;
        trt.SetParent(rt, false);
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        label = tgo.AddComponent<Text>();
        ThaiTextFix.Apply(label);
        label.font = font ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 24;
        label.alignment = TextAnchor.MiddleCenter; label.color = Color.white; label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Overflow; label.verticalOverflow = VerticalWrapMode.Overflow;
        pill = go;
        pill.SetActive(false);
    }
}
