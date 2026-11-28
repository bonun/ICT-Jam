using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Sequential triggers (Balatro-style): fire N steps one after another instead of all at once,
/// each a little stronger / higher-pitched than the last.
///   FeelQueue.Run(5, 0.1f, i => { ...; Sfx.Play("tick", 1f + 0.07f * i); });
/// </summary>
public static class FeelQueue
{
    public static void Run(int count, float gap, Action<int> step, bool unscaled = true)
    {
        if (count <= 0 || step == null) return;
        if (!Juice.Instance) { for (int i = 0; i < count; i++) step(i); return; }
        Juice.Instance.StartCoroutine(Routine(count, gap, step, unscaled));
    }

    static IEnumerator Routine(int count, float gap, Action<int> step, bool unscaled)
    {
        for (int i = 0; i < count; i++)
        {
            try { step(i); } catch (Exception e) { Debug.LogException(e); }
            if (i < count - 1)
            {
                if (unscaled) yield return new WaitForSecondsRealtime(gap);
                else yield return new WaitForSeconds(gap);
            }
        }
    }
}
