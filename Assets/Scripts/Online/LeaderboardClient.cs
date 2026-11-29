using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Talks to the Supabase leaderboard (Tools/Leaderboard/supabase.sql) with plain HTTPS POSTs to
/// /rest/v1/rpc/..., so it works the same in WebGL (itch.io) and Windows builds, no plugin.
/// Never blocks or breaks the game: no config, no network or a server error just means
/// "offline" (<see cref="Online"/> false) and an empty board.
/// </summary>
public class LeaderboardClient : MonoBehaviour
{
    [Serializable] public class Entry { public int rank; public string name; public int scrolls; public bool me; }
    [Serializable] public class Board { public Entry[] top; public Entry[] live; public Entry me; public int finished; }

    [Serializable] class SubmitBody { public string p_run, p_player, p_name; public int p_scrolls; public bool p_finished; }
    [Serializable] class BoardBody { public string p_player; }

    const string PlayerKey = "lb_player", NameKey = "lb_name";

    static LeaderboardClient host;
    static bool warned;

    /// <summary>The last request reached the server (false before the first one, or offline).</summary>
    public static bool Online { get; private set; }
    /// <summary>The newest board fetched by anyone (panel, HUD); null until the first one.</summary>
    public static Board Latest { get; private set; }
    public static event Action<Board> BoardUpdated;

    public static bool Configured => LeaderboardConfig.Get().Enabled;

    // ---------------------------------------------------------------- identity

    /// <summary>This device's id (one per install; keeps "your best" together across runs).</summary>
    public static string PlayerId
    {
        get
        {
            string id = "";
            try { id = PlayerPrefs.GetString(PlayerKey, ""); } catch { }
            if (string.IsNullOrEmpty(id) || !Guid.TryParse(id, out _))
            {
                id = Guid.NewGuid().ToString();
                try { PlayerPrefs.SetString(PlayerKey, id); PlayerPrefs.Save(); } catch { }
            }
            return id;
        }
    }

    /// <summary>Username on the board: 3-16 of A-Z a-z 0-9 _ . (first time: scroller + 4 digits).</summary>
    public static string PlayerName
    {
        get
        {
            string n = "";
            try { n = PlayerPrefs.GetString(NameKey, ""); } catch { }
            n = CleanName(n);
            if (n.Length < 3)
            {
                n = "scroller" + UnityEngine.Random.Range(1000, 10000);
                try { PlayerPrefs.SetString(NameKey, n); PlayerPrefs.Save(); } catch { }
            }
            return n;
        }
        set
        {
            string n = CleanName(value);
            if (n.Length < 3) return;                                // too short: keep the old one
            try { PlayerPrefs.SetString(NameKey, n); PlayerPrefs.Save(); } catch { }
        }
    }

    public static string CleanName(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new StringBuilder();
        foreach (char c in s.Trim().TrimStart('@'))
        {
            if (sb.Length >= 16) break;
            if (IsNameChar(c)) sb.Append(c);
        }
        return sb.ToString();
    }

    public static bool IsNameChar(char c) =>
        (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '.';

    // ---------------------------------------------------------------- calls

    public static void Submit(string runId, int scrolls, bool finished, Action<bool> done = null)
    {
        if (!Configured) { done?.Invoke(false); return; }
        var body = JsonUtility.ToJson(new SubmitBody
        {
            p_run = runId, p_player = PlayerId, p_name = PlayerName, p_scrolls = scrolls, p_finished = finished,
        });
        Host.StartCoroutine(Post("submit_run", body, (ok, _) => done?.Invoke(ok)));
    }

    public static void FetchBoard(Action<Board> done = null)
    {
        if (!Configured) { done?.Invoke(null); return; }
        var body = JsonUtility.ToJson(new BoardBody { p_player = PlayerId });
        Host.StartCoroutine(Post("get_board", body, (ok, text) =>
        {
            Board b = null;
            if (ok)
            {
                try { b = JsonUtility.FromJson<Board>(text); } catch (Exception e) { Warn("bad board: " + e.Message); }
                if (b != null)
                {
                    if (b.top == null) b.top = new Entry[0];
                    if (b.live == null) b.live = new Entry[0];
                    Latest = b;
                    BoardUpdated?.Invoke(b);
                }
            }
            done?.Invoke(b);
        }));
    }

    static IEnumerator Post(string function, string json, Action<bool, string> done)
    {
        var cfg = LeaderboardConfig.Get();
        using (var req = new UnityWebRequest(cfg.url + "/rest/v1/rpc/" + function, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("apikey", cfg.anonKey);
            // Legacy anon keys are JWTs and also go in Authorization; the new sb_publishable_ keys must not.
            if (cfg.anonKey.StartsWith("eyJ")) req.SetRequestHeader("Authorization", "Bearer " + cfg.anonKey);
            req.timeout = 10;
            yield return req.SendWebRequest();

            bool ok = req.result == UnityWebRequest.Result.Success;
            Online = ok;
            if (!ok) Warn(function + ": " + req.responseCode + " " + req.error + " " + (req.downloadHandler != null ? req.downloadHandler.text : ""));
            done(ok, ok ? req.downloadHandler.text : null);
        }
    }

    static void Warn(string msg)
    {
        if (warned) return;                              // once per session, not on every poll
        warned = true;
        Debug.LogWarning("Leaderboard offline: " + msg);
    }

    static LeaderboardClient Host
    {
        get
        {
            if (host) return host;
            var go = new GameObject("LeaderboardClient") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            host = go.AddComponent<LeaderboardClient>();
            return host;
        }
    }
}
