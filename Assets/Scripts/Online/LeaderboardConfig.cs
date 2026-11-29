using UnityEngine;

/// <summary>
/// Where the online scroll leaderboard lives: Assets/Resources/Leaderboard.json
///   url         : Supabase Project URL, e.g. https://abcd1234.supabase.co
///   anonKey     : Supabase anon / publishable key (public by design: the database only accepts
///                 writes through submit_run, see Tools/Leaderboard/supabase.sql)
///   pushSeconds : how often a run in progress sends its count
///   pollSeconds : how often an open leaderboard refreshes
/// Empty url or key: the leaderboard is "offline" and the game plays exactly the same.
/// </summary>
[System.Serializable]
public class LeaderboardConfig
{
    public string url = "";
    public string anonKey = "";
    public float pushSeconds = 3f;
    public float pollSeconds = 4f;

    static LeaderboardConfig loaded;

    public bool Enabled => !string.IsNullOrEmpty(url) && !string.IsNullOrEmpty(anonKey);

    public static LeaderboardConfig Get()
    {
        if (loaded != null) return loaded;
        loaded = new LeaderboardConfig();
        var text = Resources.Load<TextAsset>("Leaderboard");
        if (text)
        {
            try { JsonUtility.FromJsonOverwrite(text.text, loaded); }
            catch (System.Exception e) { Debug.LogWarning("Leaderboard.json: " + e.Message); }
        }
        loaded.url = (loaded.url ?? "").Trim().TrimEnd('/');
        loaded.anonKey = (loaded.anonKey ?? "").Trim();
        loaded.pushSeconds = Mathf.Max(1f, loaded.pushSeconds);
        loaded.pollSeconds = Mathf.Max(2f, loaded.pollSeconds);
        return loaded;
    }
}
