using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Background music, one looping track per kind of scene (Resources/Music/...):
///   main menu        : menu.ogg  (Holy HUSS HUSS FUNK); START fades it out as the intro video plays
///   gameplay levels  : bgm.ogg   (Temporex - Numbers); plays on, no restart, from level to level
///   anything else    : silence
/// One player for the whole game (kept across scene loads); changing track fades the old one out
/// and the new one in. Leaving a level for the menu or quitting silences everything first
/// (SceneFader + the exit cutscene), then the menu track starts.
///   Volume: Settings > Music (saved), under the overall Sound volume (AudioListener.volume).
///   Ducked while the Level 3 evidence clip plays, so its voices stay clear.
/// </summary>
public class GameMusic : MonoBehaviour
{
    public const string VolumeKey = "settings_music";
    const float Base = 0.8f;                 // the files are already mixed (menu ~-20, levels ~-24 LUFS)
    const float ClipDuck = 0.25f;
    const float FadeIn = 0.6f, FadeOutTime = 0.8f;

    static GameMusic instance;
    AudioSource src;
    AudioClip next;                          // the track to play (null = silence)
    float level;                             // 0..1 fade of the playing track

    /// <summary>Music volume 0..1 (Settings slider).</summary>
    public static float Volume
    {
        get { try { return Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 0.7f)); } catch { return 0.7f; } }
        set { try { PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value)); PlayerPrefs.Save(); } catch { } }
    }

    /// <summary>Fade the music out and stay quiet in this scene (menu: START, the video takes over).</summary>
    public static void FadeOut()
    {
        if (instance) instance.next = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        string track = FindAnyObjectByType<PhoneScreen>() != null ? "Music/bgm"
                     : s.name == SceneFader.MenuScene ? "Music/menu" : null;
        var clip = track != null ? Resources.Load<AudioClip>(track) : null;
        if (!instance)
        {
            if (!clip) return;
            var go = new GameObject("GameMusic");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GameMusic>();
            instance.src = go.AddComponent<AudioSource>();
            instance.src.loop = true;
            instance.src.playOnAwake = false;
            instance.src.spatialBlend = 0f;
            instance.src.priority = 0;
            instance.src.volume = 0f;
        }
        // A track to (re)start: a new one, or the same one silenced by the exit cutscene. The same
        // track still playing (level -> next level, Retry) just carries on.
        bool menu = s.name == SceneFader.MenuScene;
        instance.next = clip;
        instance.pending = clip && (instance.src.clip != clip || !instance.src.isPlaying);
        // The menu song waits until the menu has fully appeared.
        instance.startAt = Time.unscaledTime + (menu ? MenuDelay : 0f);
    }

    const float MenuDelay = 2f;
    bool pending;                            // next is to be started once startAt is reached
    float startAt;

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (src.clip != next)
        {
            // Fade the old track out, then swap (the new one starts below).
            level = src.isPlaying ? Mathf.MoveTowards(level, 0f, dt / FadeOutTime) : 0f;
            if (level <= 0f)
            {
                src.Stop();
                src.clip = next;
            }
        }
        else if (next && pending)
        {
            if (src.isPlaying) { level = Mathf.MoveTowards(level, 0f, dt / FadeOutTime); if (level <= 0f) src.Stop(); }
            else if (Time.unscaledTime >= startAt) { pending = false; level = 0f; src.Play(); }
        }
        else if (next) level = Mathf.MoveTowards(level, 1f, dt / FadeIn);
        float duck = ClipVideo.Audible ? ClipDuck : 1f;
        src.volume = Base * Volume * level * duck;
    }
}
