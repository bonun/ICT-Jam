using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[System.Serializable]
public class CommentData
{
    public string user = "user_name";
    public string timeAgo = "2d";
    [TextArea] public string text = "So cool!";
    [Tooltip("Show an image box under the text (uses Image if set, else a grey placeholder).")]
    public bool hasImage;
    public Sprite image;
    [Tooltip("ItemDef id: the comment's GIF is an item you can drag out (e.g. tripleT, heart).")]
    public string itemId;
    public int likes;
    public bool liked;
    /// <summary>The item has been dragged out of this comment.</summary>
    [System.NonSerialized] public bool taken;
}

/// <summary>
/// One post (page) in a phone's feed: its data plus the overlay UI (like, comment, counts).
/// Double-tap the picture to like it. Tap the comment icon to open the comment sheet.
/// </summary>
public class FeedPost : MonoBehaviour, IPointerClickHandler
{
    [Header("Post")]
    public string username = "user_name";
    [TextArea] public string caption = "Lorem Ipsum";
    public int commentCount = 12;
    public List<CommentData> comments = new List<CommentData>();

    [Header("UI")]
    [Tooltip("Items dropped on this post go here: above the picture, below the overlay.")]
    public RectTransform itemLayer;
    public LikeButton like;
    public Button commentButton;
    public Text commentCountLabel;
    public CommentSheet sheet;
    [Tooltip("Big heart that flashes on double-tap.")]
    public Image bigHeart;
    public float doubleTapTime = 0.3f;

    float lastTap = -10f;
    Coroutine heartFlash;

    void Start()
    {
        if (commentButton) commentButton.onClick.AddListener(OpenComments);
        if (commentCountLabel) commentCountLabel.text = FeedLayout.FormatCount(commentCount);
        if (bigHeart) SetAlpha(bigHeart, 0);
    }

    public void OpenComments()
    {
        if (sheet) sheet.Open(this);
    }

    // Clicks on the picture bubble up here (items and buttons handle their own clicks).
    public void OnPointerClick(PointerEventData e)
    {
        if (Time.unscaledTime - lastTap <= doubleTapTime)
        {
            lastTap = -10f;
            if (!like || !like.gameObject.activeInHierarchy) return;   // Hero post: no like button yet
            like.Like();
            FlashHeart();
        }
        else lastTap = Time.unscaledTime;
    }

    void FlashHeart()
    {
        if (!bigHeart) return;
        if (heartFlash != null) StopCoroutine(heartFlash);
        heartFlash = StartCoroutine(FlashRoutine());
    }

    IEnumerator FlashRoutine()
    {
        var t = bigHeart.rectTransform;
        const float grow = 0.25f, hold = 0.35f, fade = 0.25f;
        for (float e = 0; e < grow; e += Time.unscaledDeltaTime)
        {
            float k = e / grow;
            t.localScale = Vector3.one * Mathf.LerpUnclamped(0.4f, 1f, FeedLayout.EaseOutBack(k));
            SetAlpha(bigHeart, Mathf.Clamp01(k * 2f) * 0.95f);
            yield return null;
        }
        t.localScale = Vector3.one;
        yield return new WaitForSecondsRealtime(hold);
        for (float e = 0; e < fade; e += Time.unscaledDeltaTime)
        {
            float k = e / fade;
            t.localScale = Vector3.one * Mathf.Lerp(1f, 1.15f, k);
            SetAlpha(bigHeart, (1f - k) * 0.95f);
            yield return null;
        }
        SetAlpha(bigHeart, 0);
        heartFlash = null;
    }

    static void SetAlpha(Graphic g, float a)
    {
        var c = g.color; c.a = a; g.color = c;
    }
}
