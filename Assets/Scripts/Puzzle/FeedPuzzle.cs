using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// The puzzle of one feed post. Solved when the right item is dropped on its DropTarget
/// (and, for the Hero post, when the restored like button is then pressed).
/// On solve: the picture swaps to its solved version, a burst plays and the reward item pops in.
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
        if (picture && solvedPicture) picture.sprite = solvedPicture;
        if (pictureLabel && !string.IsNullOrEmpty(solvedLabel)) pictureLabel.text = solvedLabel;
        Set(showOnSolve, true);
        Set(hideOnSolve, false);
        var at = target ? target.Rect : (RectTransform)transform;
        StartCoroutine(Burst(at));
        StartCoroutine(SolvedJuice(at));
        if (reward) StartCoroutine(PopIn(reward));
        onSolved.Invoke();
        if (LevelProgress.Instance) LevelProgress.Instance.Report(this);
    }

    static void Set(GameObject[] list, bool on)
    {
        if (list == null) return;
        foreach (var g in list) if (g) g.SetActive(on);
    }

    // Collage "doodle burst" around the solved spot.
    IEnumerator Burst(RectTransform at)
    {
        if (!burstSprite) yield break;
        var go = new GameObject("SolvedBurst", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(transform, false);
        rt.position = at.position;
        rt.sizeDelta = Vector2.one * Mathf.Max(220f, Mathf.Max(at.rect.width, at.rect.height) * 1.8f);
        var img = go.AddComponent<Image>();
        img.sprite = burstSprite; img.raycastTarget = false;
        for (float e = 0; e < 0.7f; e += Time.unscaledDeltaTime)
        {
            float k = e / 0.7f;
            rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.5f, 1.1f, FeedLayout.EaseOutBack(Mathf.Min(1f, k * 2f)));
            rt.localRotation = Quaternion.Euler(0, 0, k * 12f);
            img.color = new Color(1, 1, 1, k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f);
            yield return null;
        }
        Destroy(go);
    }

    // Large tier, a beat after the medium "item in" so the two read as cause and effect.
    static IEnumerator SolvedJuice(RectTransform at)
    {
        yield return new WaitForSecondsRealtime(0.12f);
        Juice.Feedback(JuiceTier.Large, at, Color.white, new Color(1f, 0.85f, 0.25f), new Color(1f, 0.35f, 0.5f));
    }

    static IEnumerator PopIn(RectTransform t)
    {
        yield return new WaitForSecondsRealtime(0.25f);
        t.gameObject.SetActive(true);                     // activate first so the item's Awake sees scale 1
        Juice.Feedback(JuiceTier.Small, t, Color.white, new Color(1f, 0.9f, 0.4f));
        for (float e = 0; e < 0.45f; e += Time.unscaledDeltaTime)
        {
            t.localScale = Vector3.one * Mathf.LerpUnclamped(0f, 1f, FeedLayout.EaseOutBack(e / 0.45f));
            yield return null;
        }
        t.localScale = Vector3.one;
    }
}
