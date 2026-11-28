using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// The puzzle of one feed post. Solved when the right item is dropped on its DropTarget
/// (and, for the Hero post, when the restored like button is then pressed).
/// Solve timeline (real time):
///   0.00  Medium juice already fired by the DropTarget (flash, hitstop, punch)
///   0.12  Large juice (feeds 1-4) or Finale (last feed); a short glitch starts
///   0.16  picture swaps to its solved version, hidden inside the glitch
///   +     reward item pops in after the burst (later on the Finale, after the slow-mo)
/// While this runs, THIS post ignores input for 0.45 s; the other phone and swiping still work.
/// </summary>
public class FeedPuzzle : MonoBehaviour
{
    public string feedId;
    public DropTarget target;

    [Header("Hero-style: drop restores the like button, pressing it solves")]
    public bool needsLike;
    public LikeButton like;
    public GameObject[] showOnDrop;
    public GameObject[] hideOnDrop;

    [Header("Solved look")]
    public Image picture;
    public Sprite solvedPicture;
    [Tooltip("Placeholder label on the picture (used while there is no art).")]
    public Text pictureLabel;
    [TextArea] public string solvedLabel;
    public GameObject[] showOnSolve;
    public GameObject[] hideOnSolve;

    [Header("Reward")]
    [Tooltip("Item that pops in when solved (kept inactive until then).")]
    public RectTransform reward;
    public Sprite burstSprite;
    [Tooltip("How long this post ignores input while it solves.")]
    public float lockTime = 0.45f;

    public UnityEvent onSolved = new UnityEvent();
    public bool Solved { get; private set; }

    void Awake()
    {
        if (target) target.onAccepted.AddListener(OnItemPlaced);
        if (reward) reward.gameObject.SetActive(false);
    }

    void OnItemPlaced()
    {
        Set(showOnDrop, true);
        Set(hideOnDrop, false);
        if (needsLike && like)
        {
            like.onLikeChanged.AddListener(on => { if (on) Solve(); });
            if (like.liked) Solve();
        }
        else Solve();
    }

    public void Solve()
    {
        if (Solved) return;
        Solved = true;
        var progress = LevelProgress.Instance;
        int index = progress ? progress.SolvedCount : 0;
        bool finale = progress && index + 1 >= progress.Total;
        StartCoroutine(Lock());
        StartCoroutine(SolveRoutine(index, finale));
    }

    IEnumerator SolveRoutine(int index, bool finale)
    {
        var at = target ? target.Rect : (RectTransform)transform;
        yield return new WaitForSecondsRealtime(0.12f);
        Juice.Solved(at, index, finale);
        yield return new WaitForSecondsRealtime(0.04f);          // inside the glitch: swap unseen
        if (picture && solvedPicture) picture.sprite = solvedPicture;
        if (pictureLabel && !string.IsNullOrEmpty(solvedLabel)) pictureLabel.text = solvedLabel;
        Set(showOnSolve, true);
        Set(hideOnSolve, false);
        onSolved.Invoke();
        if (LevelProgress.Instance) LevelProgress.Instance.Report(this);
        if (reward)
        {
            yield return new WaitForSecondsRealtime(finale ? 0.7f : 0.3f);
            yield return PopIn(reward);
        }
    }

    // This post only: no clicks or drops while it solves.
    IEnumerator Lock()
    {
        var groups = new System.Collections.Generic.List<CanvasGroup>();
        foreach (var name in new[] { "ItemLayer", "Overlay" })
        {
            var child = transform.Find(name);
            if (!child) continue;
            var g = child.GetComponent<CanvasGroup>();
            if (!g) g = child.gameObject.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            groups.Add(g);
        }
        yield return new WaitForSecondsRealtime(lockTime);
        foreach (var g in groups) if (g) g.blocksRaycasts = true;
    }

    static void Set(GameObject[] list, bool on)
    {
        if (list == null) return;
        foreach (var g in list) if (g) g.SetActive(on);
    }

    static IEnumerator PopIn(RectTransform t)
    {
        t.gameObject.SetActive(true);                     // activate first so the item's Awake sees scale 1
        t.localScale = Vector3.zero;
        Juice.Reward(t);
        // World time: a pop that also respects slow-mo.
        for (float e = 0; e < 0.45f; e += Time.deltaTime)
        {
            t.localScale = Vector3.one * Mathf.LerpUnclamped(0f, 1f, Tween.Evaluate(Ease.OutBack, e / 0.45f));
            yield return null;
        }
        t.localScale = Vector3.one;
    }
}
