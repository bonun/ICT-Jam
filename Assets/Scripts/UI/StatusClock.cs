using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phone status-bar clock showing the real time ("14:05").
/// Device mode: the player's own clock. WebGL reads the browser's time zone (Unity's own
/// DateTime.Now is UTC there), other platforms use the OS time zone.
/// Thai mode: always Thailand time (UTC+7).
/// </summary>
[RequireComponent(typeof(Text))]
public class StatusClock : MonoBehaviour
{
    public enum Zone { Device, Thailand }
    public Zone zone = Zone.Device;
    public bool use24Hour = true;

    Text label;
    string last;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int BrowserUtcOffsetMinutes();
#endif

    void Awake() => label = GetComponent<Text>();
    void OnEnable() => Refresh();
    void Update() => Refresh();

    void Refresh()
    {
        var t = Now();
        string s = use24Hour ? t.ToString("H:mm") : t.ToString("h:mm");
        if (s != last) { last = s; label.text = s; }
    }

    DateTime Now()
    {
        var utc = DateTime.UtcNow;
        if (zone == Zone.Thailand) return utc.AddHours(7);
#if UNITY_WEBGL && !UNITY_EDITOR
        try { return utc.AddMinutes(BrowserUtcOffsetMinutes()); } catch { return utc.AddHours(7); }
#else
        return DateTime.Now;
#endif
    }
}
