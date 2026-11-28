using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>Counts solved feeds; when every FeedPuzzle in the scene is solved the level is clear.</summary>
public class LevelProgress : MonoBehaviour
{
    public static LevelProgress Instance { get; private set; }

    [Tooltip("Shown when every feed is solved (kept inactive until then).")]
    public RectTransform clearBanner;
    public Text counter;
    public UnityEvent onLevelClear = new UnityEvent();

    FeedPuzzle[] puzzles;
    int solved;

    void Awake()
    {
        Instance = this;
        if (clearBanner) clearBanner.gameObject.SetActive(false);
    }

    void Start()
    {
        puzzles = FindObjectsByType<FeedPuzzle>(FindObjectsInactive.Include);
        UpdateCounter();
    }

    public void Report(FeedPuzzle p)
    {
        solved = 0;
        foreach (var q in puzzles) if (q.Solved) solved++;
        UpdateCounter();
        Debug.Log($"Feed solved: {p.feedId} ({solved}/{puzzles.Length})");
        if (solved == puzzles.Length)
        {
            onLevelClear.Invoke();
            foreach (var phone in FindObjectsByType<PhoneScreen>(FindObjectsInactive.Exclude))
                Juice.Feedback(JuiceTier.Large, phone.Rect);
            if (Juice.Instance && clearBanner)
                Juice.Instance.Emit((RectTransform)transform, clearBanner.position, 40, Juice.Instance.sparkleColors, 700f, 16f);
            if (clearBanner) StartCoroutine(ShowBanner());
        }
    }

    void UpdateCounter()
    {
        if (counter && puzzles != null) counter.text = $"{solved}/{puzzles.Length} feeds fixed";
    }

    IEnumerator ShowBanner()
    {
        yield return new WaitForSecondsRealtime(0.8f);
        clearBanner.gameObject.SetActive(true);
        for (float e = 0; e < 0.5f; e += Time.unscaledDeltaTime)
        {
            clearBanner.localScale = Vector3.one * Mathf.LerpUnclamped(0.4f, 1f, FeedLayout.EaseOutBack(e / 0.5f));
            yield return null;
        }
        clearBanner.localScale = Vector3.one;
    }
}
