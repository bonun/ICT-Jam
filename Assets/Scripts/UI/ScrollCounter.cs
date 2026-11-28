using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// "Scrolls N" counter in the top-right corner of a level: counts every page change on every
/// phone (both directions). The total is kept in PlayerPrefs, so it carries over between plays.
/// Created automatically in any scene with phones; no scene setup needed.
/// </summary>
public class ScrollCounter : MonoBehaviour
{
    const string TotalKey = "reel_scrolls_total";

    public static ScrollCounter Instance { get; private set; }

    public int Total { get; private set; }
    public int Session { get; private set; }

    Text counterText;

    // On every scene load (the level is entered from the main menu, not only at start-up).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (Instance || FindAnyObjectByType<PhoneScreen>() == null) return;
        new GameObject("ScrollCounter").AddComponent<ScrollCounter>();
    }

    void Awake()
    {
        Instance = this;
        try { Total = PlayerPrefs.GetInt(TotalKey, 0); } catch { Total = 0; }
    }

    void Start()
    {
        foreach (var s in FindObjectsByType<PhoneScreen>(FindObjectsInactive.Include))
            s.onPageChanged.AddListener(_ => OnScrolled());
        BuildUI();
        UpdateText();
    }

    void OnScrolled()
    {
        Total++;
        Session++;
        try { PlayerPrefs.SetInt(TotalKey, Total); PlayerPrefs.Save(); } catch { }
        UpdateText();
    }

    void UpdateText()
    {
        if (counterText) counterText.text = $"Scrolls {Total}";
    }

    void BuildUI()
    {
        var anyText = FindAnyObjectByType<Text>();
        var font = anyText ? anyText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvasGO = new GameObject("ScrollCounterCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var pill = (RectTransform)new GameObject("Counter", typeof(RectTransform)).transform;
        pill.SetParent(canvasGO.transform, false);
        pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(1, 1);
        pill.anchoredPosition = new Vector2(-24, -24);
        pill.sizeDelta = new Vector2(260, 64);
        var bg = pill.gameObject.AddComponent<Image>();
        bg.color = new Color(0, 0, 0, 0.6f);
        bg.raycastTarget = false;                       // display only: never blocks the phones

        var lr = (RectTransform)new GameObject("Label", typeof(RectTransform)).transform;
        lr.SetParent(pill, false);
        lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one;
        lr.offsetMin = lr.offsetMax = Vector2.zero;
        counterText = lr.gameObject.AddComponent<Text>();
        counterText.font = font; counterText.fontSize = 26; counterText.alignment = TextAnchor.MiddleCenter;
        counterText.color = Color.white; counterText.raycastTarget = false;
        counterText.horizontalOverflow = HorizontalWrapMode.Overflow;
        counterText.verticalOverflow = VerticalWrapMode.Overflow;
    }
}
