using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Dev tool for checking game feel without solving puzzles. Effects fire on the LEFT phone:
///   1 Small   2 Medium (correct drop)   3 Large (feed solved)   4 Finale (last feed)
///   5 Wrong   6 Slow-mo only            F1 toggle reduce flash + reduce motion
///   F12  screenshot EVERY effect at its key moment into FeelShots/ (next to Assets/ in the
///        editor, next to the .exe in a build), plus report.txt with the safety checks and
///        any error or exception logged while it ran.
/// Started with -feelcheck (e.g. the built player) it does the F12 run and quits.
/// Safety checks: two hitstops 30 ms apart -> timeScale back to exactly 1; every phone's
/// shake/punch back at rest; glitch pass off at rest.
/// </summary>
public class FeelLab : MonoBehaviour
{
    public bool hotkeys = true;

    readonly List<string> results = new List<string>();
    readonly List<string> errors = new List<string>();
    bool capturing;
    string folder;

    void Start()
    {
        if (System.Environment.GetCommandLineArgs().Contains("-feelcheck")) StartCoroutine(CaptureAll(true));
    }

    void Update()
    {
        if (!hotkeys) return;
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.digit1Key.wasPressedThisFrame) Fire(1);
        if (kb.digit2Key.wasPressedThisFrame) Fire(2);
        if (kb.digit3Key.wasPressedThisFrame) Fire(3);
        if (kb.digit4Key.wasPressedThisFrame) Fire(4);
        if (kb.digit5Key.wasPressedThisFrame) Fire(5);
        if (kb.digit6Key.wasPressedThisFrame) Fire(6);
        if (kb.f12Key.wasPressedThisFrame && !capturing) StartCoroutine(CaptureAll(false));
        if (kb.f1Key.wasPressedThisFrame && Juice.Instance)
        {
            Juice.Instance.reduceFlash = !Juice.Instance.reduceFlash;
            Juice.Instance.reduceMotion = Juice.Instance.reduceFlash;
            Debug.Log("FeelLab: reduce flash/motion " + (Juice.Instance.reduceFlash ? "ON" : "OFF"));
        }
    }

    static PhoneScreen[] Phones() =>
        FindObjectsByType<PhoneScreen>(FindObjectsInactive.Exclude).OrderBy(p => p.Rect.position.x).ToArray();

    static PhoneScreen LeftPhone() => Phones().FirstOrDefault();

    static RectTransform SpotOn(PhoneScreen p)
    {
        if (!p) return null;
        var t = p.CurrentPage.GetComponentInChildren<DropTarget>();
        return t ? t.Rect : p.CurrentPage;
    }

    public static void Fire(int k)
    {
        var spot = SpotOn(LeftPhone());
        if (!spot) return;
        switch (k)
        {
            case 1: Juice.Small(spot); Sfx.Play("thud"); break;
            case 2: Juice.Correct(spot, Vector2.down, null); break;
            case 3: Juice.Solved(spot, 1, false); break;
            case 4: Juice.Solved(spot, 4, true); break;
            case 5: Juice.Wrong(spot, null); break;
            case 6: FeelTime.SlowMo(0.25f, 0.6f); Sfx.SlowMo(0.6f); break;
        }
    }

    // ---------------------------------------------------------------- screenshot run

    IEnumerator CaptureAll(bool quitAfter)
    {
        capturing = true;
        results.Clear(); errors.Clear();
        folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "FeelShots"));
        Directory.CreateDirectory(folder);
        foreach (var f in Directory.GetFiles(folder, "*.png")) File.Delete(f);
        Application.logMessageReceived += OnLog;
        yield return new WaitForSecondsRealtime(quitAfter ? 1.5f : 0.3f);

        var phones = Phones();
        var left = phones.FirstOrDefault();

        // Safety: overlapping hitstops must not leave time frozen.
        FeelTime.Hitstop(0.05f);
        yield return new WaitForSecondsRealtime(0.03f);
        FeelTime.Hitstop(0.05f);
        yield return new WaitForSecondsRealtime(0.25f);
        Result("hitstop overlap -> timeScale == 1", Mathf.Approximately(Time.timeScale, 1f));

        yield return Shot("00_idle");

        Fire(1); yield return new WaitForSecondsRealtime(0.06f); yield return Shot("01_small_debris");
        yield return Calm(0.8f);

        Fire(2); yield return new WaitForSecondsRealtime(0.02f); yield return Shot("02_medium_hit_frame");
        yield return new WaitForSecondsRealtime(0.12f); yield return Shot("03_medium_ring_CA_lens");
        yield return Calm(1.0f);

        Fire(3); yield return new WaitForSecondsRealtime(0.03f); yield return Shot("04_large_glitch");
        yield return new WaitForSecondsRealtime(0.18f); yield return Shot("05_large_burst");
        yield return Calm(1.2f);

        Fire(5); yield return new WaitForSecondsRealtime(0.04f); yield return Shot("06_wrong_drop");
        yield return Calm(1.0f);

        Fire(4); yield return null; yield return Shot("07_finale_impact_frame");
        yield return new WaitForSecondsRealtime(0.3f); yield return Shot("08_finale_slowmo_grading");
        yield return Calm(2.0f);

        // Reel scroll: mid-scroll depth/parallax, then the overlay popping in.
        if (left)
        {
            left.Next();
            yield return new WaitForSecondsRealtime(0.1f); yield return Shot("09_scroll_mid_depth");
            yield return new WaitForSecondsRealtime(0.18f); yield return Shot("10_scroll_landed_stagger");
            yield return Calm(0.8f);
        }

        // Thumb swipe streak (the game's "slash").
        var thumb = FindObjectsByType<ThumbSwipe>(FindObjectsInactive.Exclude)
                    .OrderBy(t => t.transform.position.x).FirstOrDefault();
        if (thumb)
        {
            thumb.PlayGesture(+1, false);
            yield return new WaitForSecondsRealtime(0.8f); yield return Shot("11_thumb_streak");
            yield return Calm(1.2f);
        }

        // Item drag across phones: lift, lag/tilt, after-image trail.
        // A temporary item on the post showing on the left phone (always on screen), flown to
        // the right phone and back, then removed.
        DraggableItem item = null;
        if (left && ItemCatalog.Instance && ItemCatalog.Instance.items.Count > 0)
        {
            var post = left.CurrentPage.GetComponent<FeedPost>();
            var layer = post && post.itemLayer ? post.itemLayer : left.CurrentPage;
            item = ItemCatalog.Instance.Create(ItemCatalog.Instance.items.Last().id, layer);
            if (item) ((RectTransform)item.transform).anchoredPosition = new Vector2(-60f, -120f);
            yield return new WaitForSecondsRealtime(0.3f);
        }
        if (item && phones.Length > 1)
        {
            item.DebugFly(phones.Last().Rect.position, 0.5f);
            yield return new WaitForSecondsRealtime(0.25f); yield return Shot("12_drag_trail_tilt");
            yield return new WaitForSecondsRealtime(0.33f); yield return Shot("13_drag_wrong_return");
            yield return Calm(0.8f);
            if (item) Destroy(item.gameObject);
        }

        if (left) left.GoTo(0);
        yield return Calm(1.5f);

        Result("timeScale back to 1 at the end", Mathf.Approximately(Time.timeScale, 1f));
        Result("phone shake/punch back at rest", FindObjectsByType<PhoneShake>(FindObjectsInactive.Exclude).All(s => s.AtRest));
        Result("glitch pass off at rest", !(FeelPost.Instance && FeelPost.Instance.GlitchPassActive));
        Result("no errors or exceptions while capturing", errors.Count == 0);

        Application.logMessageReceived -= OnLog;
        var report = string.Join("\n", results) + (errors.Count > 0 ? "\n\nErrors:\n" + string.Join("\n", errors.Distinct().Take(30)) : "");
        File.WriteAllText(Path.Combine(folder, "report.txt"), report);
        Debug.Log("FeelLab: shots + report in " + folder + "\n" + report);
        capturing = false;
        if (quitAfter) { yield return null; Application.Quit(); }
    }

    IEnumerator Shot(string name)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
        yield return null; yield return null;                 // written at the end of the frame
    }

    static IEnumerator Calm(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

    void OnLog(string msg, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            errors.Add(type + ": " + msg.Split('\n')[0]);
    }

    void Result(string what, bool ok) => results.Add((ok ? "PASS  " : "FAIL  ") + what);
}
