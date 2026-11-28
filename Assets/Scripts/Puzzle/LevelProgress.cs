using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Counts solved feeds; when every FeedPuzzle in the scene is solved the level is clear.
/// The counter pill punches and ticks a little higher with each solve; the clear banner pops in
/// and types its title letter by letter, each letter a tick higher, with confetti in sequence.
/// </summary>
public class LevelProgress : MonoBehaviour
{
    public static LevelProgress Instance { get; private set; }

    [Tooltip("Shown when every feed is solved (kept inactive until then).")]
    public RectTransform clearBanner;
    public Text counter;
    public UnityEvent onLevelClear = new UnityEvent();

    FeedPuzzle[] puzzles;
    readonly HashSet<FeedPuzzle> reported = new HashSet<FeedPuzzle>();

    public int SolvedCount => reported.Count;
    public int Total => puzzles != null ? puzzles.Length : 0;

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
        if (p == null || !reported.Add(p)) return;               // duplicates ignored
        UpdateCounter();
        if (counter)
        {
            var pill = (RectTransform)counter.transform.parent;
            Tween.PunchScale(pill, 0.25f, 0.3f, true);
            Sfx.Play("tick", 1f + 0.12f * reported.Count, 0.9f);
        }
        Debug.Log($"Feed solved: {p.feedId} ({SolvedCount}/{Total})");
        if (SolvedCount == Total)
        {
            onLevelClear.Invoke();
            if (clearBanner) StartCoroutine(ShowBanner());
        }
    }

    void UpdateCounter()
    {
        if (counter && puzzles != null) counter.text = $"{SolvedCount}/{Total} feeds fixed";
    }

    IEnumerator ShowBanner()
    {
        yield return new WaitForSecondsRealtime(1.0f);            // after the Finale slow-mo
        var title = clearBanner.GetComponentInChildren<Text>();
        string full = title ? title.text : "";
        if (title) title.text = "";
        clearBanner.gameObject.SetActive(true);
        Tween.To(this, "banner", 0.4f, 1f, 0.45f, v => clearBanner.localScale = Vector3.one * v, Ease.OutBack, true);

        // Confetti bursts in sequence across the screen.
        var space = (RectTransform)transform;
        FeelQueue.Run(6, 0.11f, i =>
        {
            var pos = clearBanner.position + (Vector3)(Random.insideUnitCircle * 420f) * space.lossyScale.x;
            for (int c = 0; c < 10; c++) LineFx.Throw(space, pos, c % 2 == 0 ? LineFx.Kind.Star : LineFx.Kind.Spark, Random.insideUnitCircle.normalized * Random.Range(300f, 640f) + Vector2.up * 300f, Random.Range(36f, 56f), 0.7f, null, true);
            LineFx.Fireworks(space, pos, 220f, 0.4f, null, true);
            Sfx.Play("pop", 1f + 0.08f * i, 0.6f);
        });

        // Title types in, letter by letter, each tick a step higher (Balatro-style counting).
        if (title)
        {
            yield return new WaitForSecondsRealtime(0.25f);
            for (int i = 1; i <= full.Length; i++)
            {
                title.text = full.Substring(0, i);
                if (full[i - 1] != ' ')
                {
                    Tween.PunchScale(title.transform, 0.08f, 0.12f, true);
                    Sfx.Play("tick", 1f + 0.05f * i, 0.5f);
                }
                yield return new WaitForSecondsRealtime(0.045f);
            }
        }
    }
}
