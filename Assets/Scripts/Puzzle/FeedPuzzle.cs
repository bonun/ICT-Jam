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

    [Header("Take-to-solve: solved when this item is taken off the post (Flashbang: the flashlight)")]
    public DraggableItem solveWhenTaken;
    [Tooltip("A white-out flash and a bang when it solves (softened by Reduce flash).")]
    public bool flashbang;
    [Tooltip("Gag post: 'solves' by itself the first time it is scrolled into view (Flashbang).")]
    public bool solveOnView;
    public float viewDelay = 0.7f;
    [Tooltip("Gag post: back to its 'before' look whenever it leaves the screen, so it goes off again every time it is scrolled to (Flashbang).")]
    public bool replayOnView;
    [Tooltip("Counts toward 'x/y feeds fixed'. Off for gag posts.")]
    public bool countsForProgress = true;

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
    /// <summary>Time.unscaledTime when it was (last) solved.</summary>
    public float SolvedAt { get; private set; }

    Sprite beforePicture;

    void Awake()
    {
        if (target) target.onAccepted.AddListener(OnItemPlaced);
        beforePicture = picture ? picture.sprite : null;
        if (solveWhenTaken)
        {
            solveWhenTaken.onLeftOrigin += _ => Solve();
            // A cut-out lying over its own picture (the ABSOLUTE CINEMA man): lifting it shows the
            // picture without it right away (no double); flying back puts the old picture back.
            // It is only solved once it lands somewhere else.
            solveWhenTaken.onPickedUp += _ => { if (!Solved && picture && solvedPicture) picture.sprite = solvedPicture; };
            solveWhenTaken.onReturned += _ => { if (!Solved && picture && beforePicture) picture.sprite = beforePicture; };
        }
        if (reward) reward.gameObject.SetActive(false);
    }

    PhoneScreen phone;

    void Start()
    {
        if (!solveOnView) return;
        phone = GetComponentInParent<PhoneScreen>();
        if (!phone) return;
        phone.onPageChanged.AddListener(_ => OnPageChanged());
        if (Showing) viewing = StartCoroutine(SolveWhenSeen());
    }

    bool Showing => phone && phone.CurrentPage == transform;
    Coroutine viewing;

    void OnPageChanged()
    {
        if (viewing != null) { StopCoroutine(viewing); viewing = null; }
        if (Showing) viewing = StartCoroutine(SolveWhenSeen());
        else if (replayOnView && Solved) ResetToBefore();         // ready to go off again next time
    }

    IEnumerator SolveWhenSeen()
    {
        yield return new WaitForSecondsRealtime(viewDelay);        // let it land and be read first
        viewing = null;
        if (Showing) Solve();
    }

    // Gag replay: the 'before' picture again (only for posts that don't count toward progress).
    void ResetToBefore()
    {
        if (countsForProgress) return;
        Solved = false;
        if (picture && beforePicture) picture.sprite = beforePicture;
        Set(showOnSolve, false);
        Set(hideOnSolve, true);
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
        SolvedAt = Time.unscaledTime;
        var progress = LevelProgress.Instance;
        int index = progress ? progress.SolvedCount : 0;
        bool finale = countsForProgress && progress && index + 1 >= progress.Total;
        StartCoroutine(Lock());
        StartCoroutine(SolveRoutine(index, finale));
    }

    IEnumerator SolveRoutine(int index, bool finale)
    {
        var at = target ? target.Rect : (RectTransform)transform;
        if (flashbang)
        {
            // White-out right away, with the post's own sound (FeedSound starts it as Solved flips):
            // exposure blown up and the whole screen white, then a slow recovery.
            FeelPost.Spike(FeelPost.Ch.Exposure, 4f, 1.1f);
            FlashOverlay.Play();
            var own = GetComponent<PostSound>();
            if (!own || !own.after) { Sfx.Play("thud", 0.6f, 1f); Sfx.Play("chime", 2f, 0.8f); }   // no sound of its own
        }
        yield return new WaitForSecondsRealtime(0.12f);
        Juice.Solved(at, index, finale);
        yield return new WaitForSecondsRealtime(0.04f);          // inside the glitch: swap unseen
        if (picture && solvedPicture) picture.sprite = solvedPicture;
        if (pictureLabel && !string.IsNullOrEmpty(solvedLabel)) pictureLabel.text = solvedLabel;
        Set(showOnSolve, true);
        Set(hideOnSolve, false);
        onSolved.Invoke();
        if (LevelProgress.Instance && countsForProgress) LevelProgress.Instance.Report(this);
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
