using System;
using System.Collections.Generic;
using UnityEngine;

public enum Ease { Linear, OutCubic, InOutCubic, OutBack, InBack, OutElastic, OutQuad }

/// <summary>
/// Small DOTween-style tween runner (no package needed).
///   Tween.To(owner, "scale", 0f, 1f, 0.3f, v => ..., Ease.OutBack, unscaled: true)
///   Tween.PunchScale(transform, 0.2f, 0.2f)
///   Tween.Delay(owner, 0.1f, () => ...)
/// One tween per (owner, channel): starting a new one kills the old one, so tweens never fight.
/// unscaled = the equivalent of DOTween's SetUpdate(true): keeps running during hitstop/slow-mo.
/// </summary>
public class Tween : MonoBehaviour
{
    class Job
    {
        public object owner; public string channel;
        public float t, duration, delay;
        public Action<float> step; public Action done;
        public bool unscaled;
    }

    static Tween runner;
    readonly List<Job> jobs = new List<Job>();
    readonly List<Job> adding = new List<Job>();

    static Tween Runner
    {
        get
        {
            if (runner) return runner;
            var go = new GameObject("[Tween]");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideInHierarchy;
            return runner = go.AddComponent<Tween>();
        }
    }

    // ---- API ----

    /// <summary>Calls step(eased 0..1) over duration. Replaces any tween on (owner, channel).</summary>
    public static void Run(object owner, string channel, float duration, Action<float> step, Ease ease = Ease.OutCubic,
                           bool unscaled = false, float delay = 0f, Action done = null)
    {
        if (!Application.isPlaying) { step?.Invoke(1f); done?.Invoke(); return; }
        Kill(owner, channel);
        Runner.adding.Add(new Job
        {
            owner = owner, channel = channel, duration = Mathf.Max(0.0001f, duration), delay = delay,
            step = k => step(Evaluate(ease, k)), done = done, unscaled = unscaled,
        });
    }

    public static void To(object owner, string channel, float from, float to, float duration, Action<float> set,
                          Ease ease = Ease.OutCubic, bool unscaled = false, float delay = 0f, Action done = null) =>
        Run(owner, channel, duration, k => set(Mathf.LerpUnclamped(from, to, k)), ease, unscaled, delay, done);

    public static void Delay(object owner, float seconds, Action done, bool unscaled = false) =>
        Run(owner, "delay" + done.GetHashCode(), seconds, _ => { }, Ease.Linear, unscaled, 0f, done);

    /// <summary>Scale kick that springs back to the start scale (DOPunchScale).</summary>
    public static void PunchScale(Transform t, float amount, float duration, bool unscaled = false, int vibrato = 2)
    {
        if (!t) return;
        var rest = Vector3.one;
        Run(t, "punchScale", duration, k =>
        {
            if (!t) return;
            float wave = Mathf.Sin(k * Mathf.PI * (vibrato + 0.5f)) * (1f - k);
            t.localScale = rest * (1f + amount * wave);
        }, Ease.Linear, unscaled, 0f, () => { if (t) t.localScale = rest; });
    }

    /// <summary>Position kick along a direction that springs back (DOPunchPosition), for RectTransforms.</summary>
    public static void PunchAnchored(RectTransform t, Vector2 punch, float duration, bool unscaled = true, int vibrato = 3)
    {
        if (!t) return;
        var rest = t.anchoredPosition;
        Run(t, "punchPos", duration, k =>
        {
            if (!t) return;
            float wave = Mathf.Sin(k * Mathf.PI * (vibrato + 0.5f)) * (1f - k);
            t.anchoredPosition = rest + punch * wave;
        }, Ease.Linear, unscaled, 0f, () => { if (t) t.anchoredPosition = rest; });
    }

    public static void Kill(object owner, string channel = null)
    {
        if (!runner) return;
        runner.jobs.RemoveAll(j => j.owner == owner && (channel == null || j.channel == channel));
        runner.adding.RemoveAll(j => j.owner == owner && (channel == null || j.channel == channel));
    }

    public static bool IsRunning(object owner, string channel) =>
        runner && (runner.jobs.Exists(j => j.owner == owner && j.channel == channel) ||
                   runner.adding.Exists(j => j.owner == owner && j.channel == channel));

    // ---- easing ----

    public static float Evaluate(Ease e, float t)
    {
        t = Mathf.Clamp01(t);
        switch (e)
        {
            case Ease.Linear: return t;
            case Ease.OutQuad: return 1f - (1f - t) * (1f - t);
            case Ease.OutCubic: { float u = 1f - t; return 1f - u * u * u; }
            case Ease.InOutCubic: return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
            case Ease.OutBack: { const float c1 = 1.70158f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f); }
            case Ease.InBack: { const float c1 = 1.70158f, c3 = c1 + 1f; return c3 * t * t * t - c1 * t * t; }
            case Ease.OutElastic:
                if (t == 0f || t == 1f) return t;
                return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;
        }
        return t;
    }

    // ---- runner ----

    void Update()
    {
        if (adding.Count > 0) { jobs.AddRange(adding); adding.Clear(); }
        for (int i = jobs.Count - 1; i >= 0; i--)
        {
            if (i >= jobs.Count) continue;
            var j = jobs[i];
            if (j.owner is UnityEngine.Object o && !o) { jobs.RemoveAt(i); continue; }
            float dt = j.unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            if (j.delay > 0f) { j.delay -= dt; continue; }
            j.t += dt;
            float k = Mathf.Clamp01(j.t / j.duration);
            try { j.step?.Invoke(k); }
            catch (Exception ex) { Debug.LogException(ex); jobs.Remove(j); continue; }
            if (k >= 1f)
            {
                jobs.Remove(j);
                try { j.done?.Invoke(); } catch (Exception ex) { Debug.LogException(ex); }
            }
        }
    }
}
