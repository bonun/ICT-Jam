using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Flashbang white-out over the WHOLE screen (both phones, hands, everything): full white at once,
/// held a moment, then a slow fade back (eased, so the last of the glare lingers). Clicks pass
/// through. Softer under Juice "Reduce flash". FlashOverlay.Play() from anywhere.
/// </summary>
public class FlashOverlay : MonoBehaviour
{
    static FlashOverlay current;
    Image white;

    public static void Play(float hold = 0.35f, float fade = 3.2f)
    {
        if (current) Destroy(current.gameObject);                 // a new bang restarts the glare
        var go = new GameObject("FlashOverlay", typeof(Canvas));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;                                // over the game and its menus, under SceneFader
        current = go.AddComponent<FlashOverlay>();
        var img = new GameObject("White", typeof(RectTransform)).AddComponent<Image>();
        img.transform.SetParent(go.transform, false);
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        img.raycastTarget = false;
        current.white = img;
        current.StartCoroutine(current.Run(hold, fade));
    }

    IEnumerator Run(float hold, float fade)
    {
        bool soft = Juice.Instance && Juice.Instance.reduceFlash;
        float peak = soft ? 0.45f : 1f;
        white.color = new Color(1f, 1f, 1f, peak);
        yield return new WaitForSecondsRealtime(hold);
        for (float t = 0; t < fade; t += Time.unscaledDeltaTime)
        {
            float k = t / fade;
            white.color = new Color(1f, 1f, 1f, peak * (1f - k) * (1f - k));   // slow tail
            yield return null;
        }
        if (current == this) current = null;
        Destroy(gameObject);
    }

    void OnDestroy() { if (current == this) current = null; }
}
