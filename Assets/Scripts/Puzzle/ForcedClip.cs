using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// คลิปหลักฐาน (Level 3): a clip you are made to watch. The first time its post is on screen, both
/// phones stop scrolling for <see cref="duration"/> seconds and the OTHER phone turns to TV static
/// ("จอซ่า") with a NO SIGNAL label; then everything is released. Items can still be dragged.
/// Not a puzzle: it doesn't count toward "feeds fixed".
/// </summary>
public class ForcedClip : MonoBehaviour
{
    public float duration = 7f;
    [Tooltip("Wait before it starts (lets the scene fade in / the post land).")]
    public float startDelay = 0.8f;
    public Font font;
    [TextArea] public string staticText = "NO SIGNAL\nดูคลิปหลักฐานให้จบก่อน";

    public bool Played { get; private set; }

    PhoneScreen phone, other;
    RawImage noise;
    Texture2D tex;
    Text label;

    bool Showing => phone && phone.CurrentPage == transform;
    static bool NoFlash => Juice.Instance && Juice.Instance.reduceFlash;

    void Start()
    {
        phone = GetComponentInParent<PhoneScreen>();
        if (!phone) return;
        foreach (var p in FindObjectsByType<PhoneScreen>(FindObjectsInactive.Exclude))
            if (p != phone) other = p;
        phone.onPageChanged.AddListener(_ => TryPlay());
        TryPlay();
    }

    void TryPlay()
    {
        if (!Played && Showing) StartCoroutine(Play());
    }

    IEnumerator Play()
    {
        Played = true;
        yield return new WaitForSecondsRealtime(startDelay);
        if (other) MakeStatic(other.Rect);

        float t = 0f, nextNoise = 0f, nextBuzz = 0f;
        while (t < duration)
        {
            phone.Locked = true;                                  // re-asserted: the comment sheet also sets it
            if (other) other.Locked = true;
            t += Time.unscaledDeltaTime;
            if (noise && Time.unscaledTime >= nextNoise)
            {
                Shuffle();
                nextNoise = Time.unscaledTime + (NoFlash ? 0.25f : 0.04f);
            }
            if (Time.unscaledTime >= nextBuzz)
            {
                Sfx.Play("buzz", Random.Range(0.7f, 0.9f), 0.12f);
                nextBuzz = Time.unscaledTime + 0.5f;
            }
            if (label) label.text = staticText + $"\n{Mathf.CeilToInt(duration - t)}";
            yield return null;
        }

        Release(phone);
        if (other) Release(other);
        if (noise)
        {
            var g = noise.gameObject.AddComponent<CanvasGroup>();
            for (float e = 0; e < 0.35f; e += Time.unscaledDeltaTime)
            {
                g.alpha = 1f - e / 0.35f;
                yield return null;
            }
            Destroy(noise.gameObject);
        }
        if (tex) Destroy(tex);
        if (other) Juice.PageLanded(other);                       // a little "back on" tick
    }

    // Unlock, unless that phone's comment sheet is open (it keeps its own lock).
    static void Release(PhoneScreen p)
    {
        var sheet = p.GetComponentInChildren<CommentSheet>();
        p.Locked = sheet && sheet.IsOpen;
    }

    void MakeStatic(RectTransform screen)
    {
        var go = new GameObject("Static", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(screen, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.SetAsLastSibling();
        noise = go.AddComponent<RawImage>();
        noise.raycastTarget = true;                               // the static screen takes no taps
        tex = new Texture2D(96, 192, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        noise.texture = tex;
        noise.color = NoFlash ? new Color(0.6f, 0.6f, 0.6f) : Color.white;
        Shuffle();

        var lgo = new GameObject("NoSignal", typeof(RectTransform));
        var lrt = (RectTransform)lgo.transform;
        lrt.SetParent(rt, false);
        lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f);
        lrt.sizeDelta = new Vector2(440, 200);
        var bg = lgo.AddComponent<Image>();
        bg.color = new Color(0, 0, 0, 0.75f);
        bg.raycastTarget = false;
        var tgo = new GameObject("Text", typeof(RectTransform));
        var trt = (RectTransform)tgo.transform;
        trt.SetParent(lrt, false);
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        label = tgo.AddComponent<Text>();
        label.font = font ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 28; label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter; label.color = Color.white; label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Overflow; label.verticalOverflow = VerticalWrapMode.Overflow;
    }

    // New grey snow, plus a random scroll so it never looks still.
    void Shuffle()
    {
        if (!tex) return;
        var px = new Color32[tex.width * tex.height];
        for (int i = 0; i < px.Length; i++)
        {
            byte v = (byte)Random.Range(0, 256);
            px[i] = new Color32(v, v, v, 255);
        }
        tex.SetPixels32(px);
        tex.Apply(false);
        noise.uvRect = new Rect(Random.value, Random.value, 1f, 1f);
    }
}
