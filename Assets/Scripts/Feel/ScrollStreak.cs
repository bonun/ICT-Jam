using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Juice for the scored action, scrolling (the leaderboard counts scrolls):
///   Streak    : scrolls less than <see cref="streakGap"/> s apart build a streak. The page-land
///               tick climbs in pitch with it (<see cref="TickPitch"/>), an "x5" chip pops beside
///               the counter, and every <see cref="stampEvery"/> a "DOOMSCROLL!" stamp slams onto
///               that phone. The streak breaks after <see cref="breakAfter"/> s without a scroll.
///   Milestones: 50 / 100 / 250 / 500 / 1000 (then every 1000) on the counter: confetti from
///               the pill, a chime, a big pop.
///   Overtake  : the live rank goes up (RunTracker.Overtook): a toast "แซง @name แล้ว!  #5 → #4"
///               slides in under the counter with a whoosh and a star. Also for a new personal best.
/// All on unscaled time; honours Juice.reduceMotion (no shake) and reduceFlash (no stamps).
/// Added by ScrollCounter.
/// </summary>
public class ScrollStreak : MonoBehaviour
{
    public float streakGap = 0.7f;
    public float breakAfter = 1.2f;
    public int chipFrom = 3;
    public int stampEvery = 10;
    public string[] stampWords = { "DOOMSCROLL!", "ไถไม่หยุด!", "SCROLL!!", "ติดจอ!" };
    public int[] milestones = { 50, 100, 250, 500, 1000 };

    static ScrollStreak instance;

    /// <summary>Pitch for the page-land tick: climbs with the streak (Juice.PageLanded).</summary>
    public static float TickPitch => instance ? 1f + 0.04f * Mathf.Min(instance.streak, 12) : 1f;
    public static int Streak => instance ? instance.streak : 0;

    int streak;
    float lastScroll = -10f;
    int lastShown;
    ScrollCounter counter;
    RectTransform chip, toast;
    Text chipText, toastText;
    CanvasGroup chipGroup, toastGroup;
    float toastUntil;

    static Color Hot => Juice.Instance ? Juice.Instance.hotColor : new Color(1f, 0.85f, 0.25f);
    static bool Calm => Juice.Instance && Juice.Instance.reduceMotion;
    static bool NoFlash => Juice.Instance && Juice.Instance.reduceFlash;

    void Awake() => instance = this;

    void Start()
    {
        counter = GetComponent<ScrollCounter>();
        lastShown = counter ? counter.Shown : 0;
        if (counter && counter.Hud) BuildUI(counter.Hud);
    }

    void OnEnable()
    {
        ScrollCounter.Scrolled += OnScrolled;
        RunTracker.Overtook += OnOvertook;
        RunTracker.NewPersonalBest += OnBest;
    }

    void OnDisable()
    {
        ScrollCounter.Scrolled -= OnScrolled;
        RunTracker.Overtook -= OnOvertook;
        RunTracker.NewPersonalBest -= OnBest;
    }

    // ------------------------------------------------------------------ streak

    void OnScrolled(PhoneScreen phone)
    {
        float now = Time.unscaledTime;
        streak = now - lastScroll <= streakGap ? streak + 1 : 1;
        lastScroll = now;

        if (streak >= chipFrom && chip)
        {
            chipText.text = "x" + streak;
            chipGroup.alpha = 1f;
            Tween.PunchScale(chip, streak % stampEvery == 0 ? 0.4f : 0.18f, 0.2f, true);
        }
        if (streak % stampEvery == 0) StreakStamp(phone);

        Milestone();
    }

    void StreakStamp(PhoneScreen phone)
    {
        Sfx.Play("chime", 1.1f + 0.05f * Mathf.Min(streak / stampEvery, 6), 0.7f);
        if (!phone) return;
        var body = phone.GetComponentInParent<PhoneShake>();
        if (body) body.AddTrauma(0.22f, Calm);
        if (NoFlash) return;
        var space = phone.Rect;
        var at = space.position + Vector3.up * space.rect.height * 0.18f * space.lossyScale.y;
        LineFx.Stamp(space, at, stampWords[Random.Range(0, stampWords.Length)], 300f, 0.55f,
                     LineFx.StampStyle.Bubble, Hot, null, Random.Range(-12f, 12f));
        LineFx.Zap(space, at, 360f, 0.3f, Hot, true);
    }

    void Milestone()
    {
        if (!counter) return;
        int now = counter.Shown;
        int hit = 0;
        foreach (int m in milestones) if (lastShown < m && now >= m) hit = m;
        int top = milestones.Length > 0 ? milestones[milestones.Length - 1] : 1000;
        if (now > top && now / 1000 > lastShown / 1000) hit = now / 1000 * 1000;
        lastShown = now;
        if (hit == 0 || !counter.Pill) return;

        var pill = counter.Pill;
        var space = counter.Hud;
        Tween.PunchScale(pill, 0.35f, 0.35f, true);
        Sfx.Play("chime", 1.25f, 0.8f);
        Sfx.Play("pop", 1.1f, 0.6f);
        Vector3 at = pill.TransformPoint(pill.rect.center);
        FeelQueue.Run(3, 0.08f, i =>
        {
            if (!space) return;
            for (int c = 0; c < 8; c++)
                LineFx.Throw(space, at, c % 2 == 0 ? LineFx.Kind.Star : LineFx.Kind.Spark,
                             new Vector2(Random.Range(-520f, 120f), Random.Range(-420f, 260f)),
                             Random.Range(30f, 46f), 0.6f, c % 3 == 0 ? Hot : Color.white, true);
        });
        ShowToast(hit.ToString("N0") + " scrolls!", Hot);
    }

    void Update()
    {
        if (streak > 0 && Time.unscaledTime - lastScroll > breakAfter) streak = 0;
        if (chip)
        {
            // Sits to the left of the counter pill (its width follows the number).
            if (counter && counter.Pill)
                chip.anchoredPosition = new Vector2(counter.Pill.anchoredPosition.x - counter.Pill.rect.width - 10f,
                                                    counter.Pill.anchoredPosition.y);
            if (streak < chipFrom) chipGroup.alpha = Mathf.MoveTowards(chipGroup.alpha, 0f, Time.unscaledDeltaTime * 4f);
        }
        if (toast)
        {
            bool on = Time.unscaledTime < toastUntil;
            toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, on ? 1f : 0f, Time.unscaledDeltaTime * (on ? 8f : 3f));
            float x = Mathf.Lerp(-IgUI.HudMargin + 60f, -IgUI.HudMargin, Tween.Evaluate(Ease.OutBack, toastGroup.alpha));
            toast.anchoredPosition = new Vector2(Calm ? -IgUI.HudMargin : x, toast.anchoredPosition.y);
        }
    }

    // ------------------------------------------------------------------ overtakes

    void OnOvertook(int from, int to, string name)
    {
        ShowToast($"แซง @{name} แล้ว!  #{from} → #{to}", Color.white);
        Sfx.Play("whoosh", 1.2f, 0.6f);
        Sfx.Play("chime", 1f + 0.05f * Mathf.Clamp(10 - to, 0, 9), 0.6f);
        if (toast) LineFx.Pop(counter.Hud, toast.TransformPoint(new Vector3(toast.rect.xMin, 0f, 0f)), LineFx.Kind.Star, 48f, 0.35f, Hot, 0f, true);
    }

    void OnBest(int scrolls)
    {
        ShowToast("New personal best!", Hot);
        Sfx.Play("chime", 1.3f, 0.7f);
    }

    void ShowToast(string text, Color color)
    {
        if (!toast) return;
        toastText.text = text;
        toastText.color = color;
        toastUntil = Time.unscaledTime + 2.2f;
        Tween.PunchScale(toast, 0.12f, 0.25f, true);
    }

    // ------------------------------------------------------------------ UI

    void BuildUI(RectTransform hud)
    {
        // Streak chip: IG gradient pill, left of the counter.
        chip = IgUI.Place(IgUI.Rect("Streak", hud), new Vector2(1, 1), Vector2.zero, new Vector2(96, IgUI.HudHeight));
        var img = chip.gameObject.AddComponent<Image>();
        img.sprite = IgUI.GradientPill(); img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 68f / IgUI.HudHeight;
        img.raycastTarget = false;
        chipGroup = chip.gameObject.AddComponent<CanvasGroup>();
        chipGroup.alpha = 0f;
        chipText = IgUI.Label(chip, "x3", IgUI.SizeStat - 4, Color.white, true);

        // Toast under the live-rank chip, right-aligned with the HUD.
        toast = IgUI.Place(IgUI.Rect("Toast", hud), new Vector2(1, 1),
                           new Vector2(-IgUI.HudMargin, -IgUI.HudMargin - IgUI.HudHeight - 60f), new Vector2(0, 46));
        IgUI.Panel(toast, IgUI.Surface, 23);
        var row = toast.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.padding = new RectOffset(20, 20, 0, 0);
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = true;
        toast.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        var t = IgUI.Rect("Text", toast).gameObject.AddComponent<Text>();
        ThaiTextFix.Apply(t);
        t.font = IgUI.Bold; t.fontSize = IgUI.SizeBody - 2; t.color = Color.white;
        t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        toastText = t;
        toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
    }
}
