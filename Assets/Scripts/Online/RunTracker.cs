using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One leaderboard run: every scroll from the moment Level 1 loads (START) until Level 3 is cleared.
///   Starts   : when the first level (build index 1) loads and no run is going (START, Play again).
///   Counts   : ScrollCounter calls <see cref="CountScroll"/> on every page change, on either phone.
///              Retry keeps the run going, so its scrolls keep adding up.
///   Live     : every pushSeconds (if the count changed, or at least every 8 s so the run stays in
///              the board's LIVE list) the count is sent as "playing"; the board is fetched every
///              pollSeconds so <see cref="LiveRank"/> stays current.
///   Ends     : <see cref="Finish"/> (last level cleared) sends the final count. Going back to the
///              main menu abandons the run (it drops off the LIVE list after 20 s).
/// Offline (no Supabase config / no network): it still counts, nothing is sent.
/// </summary>
public class RunTracker : MonoBehaviour
{
    public static RunTracker Instance { get; private set; }

    public static bool Active => Instance && Instance.active;
    public static int Scrolls => Instance ? Instance.scrolls : 0;
    /// <summary>Where the current count would place among everyone else (0 = not known yet).</summary>
    public static int LiveRank => Instance ? Instance.liveRank : 0;
    /// <summary>The last finished run's count (for the results card).</summary>
    public static int FinalScrolls => Instance ? Instance.finalScrolls : 0;
    public static int PersonalBest => Instance ? Instance.best : 0;

    /// <summary>(old rank, new rank, name of the player just passed). Only when the rank improves.</summary>
    public static event Action<int, int, string> Overtook;
    /// <summary>The run's count went past the player's best finished run.</summary>
    public static event Action<int> NewPersonalBest;

    string runId;
    bool active, dirty, pbAnnounced;
    int scrolls, finalScrolls, liveRank, best;
    float lastPush = -100f, lastPoll = -100f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (s.name == SceneFader.MenuScene) { if (Instance) Instance.active = false; return; }   // abandoned
        if (s.buildIndex == 1 && !Active) Begin();
    }

    /// <summary>A fresh run from 0.</summary>
    public static void Begin()
    {
        if (!Instance)
        {
            var go = new GameObject("RunTracker");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<RunTracker>();
        }
        var t = Instance;
        t.runId = Guid.NewGuid().ToString();
        t.active = true;
        t.scrolls = 0;
        t.liveRank = 0;
        t.pbAnnounced = false;
        t.dirty = true;
        t.lastPush = -100f;
        t.lastPoll = -100f;
        var board = LeaderboardClient.Latest;
        t.best = board != null && board.me != null ? board.me.scrolls : 0;
    }

    public static void CountScroll()
    {
        if (!Active) return;
        var t = Instance;
        t.scrolls++;
        t.dirty = true;
        t.Recompute(LeaderboardClient.Latest);                 // overtakes show the moment they happen
        if (!t.pbAnnounced && t.best > 0 && t.scrolls == t.best + 1)
        {
            t.pbAnnounced = true;
            NewPersonalBest?.Invoke(t.scrolls);
        }
    }

    /// <summary>The run is over (last level cleared): send the final count.</summary>
    public static void Finish(Action<LeaderboardClient.Board> boardAfter = null)
    {
        if (!Active) { boardAfter?.Invoke(LeaderboardClient.Latest); return; }
        var t = Instance;
        t.active = false;
        t.finalScrolls = t.scrolls;
        LeaderboardClient.Submit(t.runId, t.scrolls, true, ok => LeaderboardClient.FetchBoard(boardAfter));
    }

    void OnEnable() => LeaderboardClient.BoardUpdated += OnBoard;
    void OnDisable() => LeaderboardClient.BoardUpdated -= OnBoard;

    void Update()
    {
        if (!active || !LeaderboardClient.Configured) return;
        var cfg = LeaderboardConfig.Get();
        float now = Time.unscaledTime;
        if ((dirty && now - lastPush >= cfg.pushSeconds) || now - lastPush >= 8f)
        {
            lastPush = now;
            dirty = false;
            LeaderboardClient.Submit(runId, scrolls, false);
        }
        if (now - lastPoll >= cfg.pollSeconds)
        {
            lastPoll = now;
            LeaderboardClient.FetchBoard();
        }
    }

    void OnBoard(LeaderboardClient.Board b)
    {
        // me = the best FINISHED run, so the run in progress never counts as its own best.
        if (b != null && b.me != null && b.me.scrolls > best && (!active || scrolls <= b.me.scrolls)) best = b.me.scrolls;
        if (active) Recompute(b);
    }

    // Rank = 1 + everyone else (finished bests and live runs) with more scrolls than this run.
    void Recompute(LeaderboardClient.Board b)
    {
        if (b == null) return;
        int above = 0;
        string passed = null;
        int passedScore = -1;
        foreach (var list in new[] { b.top, b.live })
        {
            if (list == null) continue;
            foreach (var e in list)
            {
                if (e == null || e.me) continue;
                if (e.scrolls >= scrolls) above++;
                else if (e.scrolls > passedScore) { passedScore = e.scrolls; passed = e.name; }   // closest one below
            }
        }
        int rank = above + 1;
        int old = liveRank;
        liveRank = rank;
        if (old > 0 && rank < old && passed != null) Overtook?.Invoke(old, rank, passed);
    }
}
