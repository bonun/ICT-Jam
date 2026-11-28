using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Heart button: tap to like (outline -> red filled heart, with a pop) and tap again to unlike.
/// Used for the post's big action heart and for the small hearts on comments.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class LikeButton : MonoBehaviour, IPointerClickHandler
{
    public Image icon;
    public Sprite offSprite;
    public Sprite onSprite;
    public Color offColor = Color.white;
    public Color onColor = new Color32(0xFF, 0x30, 0x40, 0xFF);
    [Tooltip("Optional label under the heart.")]
    public Text countLabel;
    public long count;
    public bool liked;

    [Header("Pop animation")]
    public float popScale = 1.3f;
    public float popTime = 0.28f;

    public UnityEvent<bool> onLikeChanged = new UnityEvent<bool>();

    Coroutine pop;

    void Start() => Refresh();

    void OnDisable()
    {
        if (icon) icon.rectTransform.localScale = Vector3.one;
        pop = null;
    }

    public void OnPointerClick(PointerEventData e) => Toggle();

    public void Toggle() => SetLiked(!liked);

    /// <summary>Likes without ever unliking (double-tap on the post).</summary>
    public void Like()
    {
        if (liked) Pop();
        else SetLiked(true);
    }

    public void SetLiked(bool value, bool animate = true)
    {
        if (value != liked)
        {
            liked = value;
            count = System.Math.Max(0, count + (value ? 1 : -1));
            onLikeChanged?.Invoke(liked);
        }
        Refresh();
        if (animate && liked)
        {
            Pop();
            if (icon) Juice.Feedback(JuiceTier.Small, icon.rectTransform, onColor, Color.white);
        }
    }

    public void Refresh()
    {
        if (icon)
        {
            var s = liked ? onSprite : offSprite;
            if (s != null) icon.sprite = s;
            icon.color = liked ? onColor : offColor;
        }
        if (countLabel) countLabel.text = FeedLayout.FormatCount(count);
    }

    void Pop()
    {
        if (!icon || !isActiveAndEnabled) return;
        if (pop != null) StopCoroutine(pop);
        pop = StartCoroutine(PopRoutine());
    }

    IEnumerator PopRoutine()
    {
        var t = icon.rectTransform;
        float up = popTime * 0.35f, down = popTime - up;
        for (float e = 0; e < up; e += Time.unscaledDeltaTime)
        {
            t.localScale = Vector3.one * Mathf.Lerp(1f, popScale, FeedLayout.EaseOutCubic(e / up));
            yield return null;
        }
        for (float e = 0; e < down; e += Time.unscaledDeltaTime)
        {
            t.localScale = Vector3.one * Mathf.LerpUnclamped(popScale, 1f, FeedLayout.EaseOutBack(e / down));
            yield return null;
        }
        t.localScale = Vector3.one;
        pop = null;
    }
}
