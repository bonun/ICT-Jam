using UnityEngine;

/// <summary>
/// Owns Time.timeScale. Two layers:
///   - Hitstop: freezes world motion until a real-time deadline. Overlapping calls extend the
///     deadline instead of each restoring time, so two hits 30 ms apart can never leave the game
///     frozen or unfreeze it early.
///   - Slow-mo: a scale that eases in, holds and eases back to exactly 1.
/// timeScale = hitstop active ? 0 : slowMoScale.
/// Time domains in this game:
///   finger-driven motion (drag, swipe)          -> unscaled, never lags
///   world/feedback motion (pops, particles, reel playback, rewards) -> scaled, freezes in hitstop
///   post spikes, shake, flashes, UI tweens       -> unscaled
/// </summary>
public class FeelTime : MonoBehaviour
{
    public static FeelTime Instance { get; private set; }

    float hitstopUntil = -1f;
    float slowScale = 1f;

    public static bool InHitstop => Instance && Time.unscaledTime < Instance.hitstopUntil;

    void Awake() => Instance = this;

    void OnDisable()
    {
        Time.timeScale = 1f;
    }

    /// <summary>Freeze world motion for a moment (real time).</summary>
    public static void Hitstop(float seconds)
    {
        if (!Instance || seconds <= 0f) return;
        Instance.hitstopUntil = Mathf.Max(Instance.hitstopUntil, Time.unscaledTime + seconds);
        Instance.Apply();
    }

    /// <summary>Slow world motion to <paramref name="scale"/>: ease in, hold, ease out (all real time).</summary>
    public static void SlowMo(float scale, float hold, float easeIn = 0.06f, float easeOut = 0.25f)
    {
        if (!Instance) return;
        var self = Instance;
        float from = self.slowScale;
        Tween.To(self, "slowmo", from, scale, easeIn, v => self.slowScale = v, Ease.OutCubic, true, 0f, () =>
            Tween.To(self, "slowmo", scale, 1f, easeOut, v => self.slowScale = v, Ease.InOutCubic, true, hold,
                () => self.slowScale = 1f));
    }

    public static float SlowScale => Instance ? Instance.slowScale : 1f;

    void Update() => Apply();

    void Apply()
    {
        float s = Time.unscaledTime < hitstopUntil ? 0f : slowScale;
        if (Mathf.Abs(s - 1f) < 0.001f) s = 1f;               // land exactly on 1
        Time.timeScale = s;
    }
}
