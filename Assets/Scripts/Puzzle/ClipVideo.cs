using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// The Level 3 evidence clip, shared by both phones: StreamingAssets/level3_clip.mp4 holds the two
/// people side by side (left half = left phone, right half = right phone). One player, so the two
/// phones are always in sync and the sound plays once.
///   Entering the level: it plays once from the start and NO phone can scroll until it ends.
///   After that: scrolling to a clip post plays it again from the start (no lock); when neither
///   phone shows a clip post it pauses, so its sound stops.
/// Created by the first ForcedClip; lives and dies with the scene.
/// </summary>
public class ClipVideo : MonoBehaviour
{
    public static ClipVideo Instance { get; private set; }
    /// <summary>The clip's sound is playing (FeedSound keeps the post sounds quiet meanwhile).</summary>
    public static bool Audible => Instance && Instance.player && Instance.player.isPlaying;

    public float startDelay = 0.8f;                 // let the scene fade in first
    public float volume = 1f;
    [Tooltip("Extra loudness on top of volume (2.5 = about +8 dB), soft-clipped so peaks don't crackle. " +
             "Not in WebGL (video sound there can't go past 100%).")]
    public float gain = 2.5f;

    public RenderTexture Texture { get; private set; }
    /// <summary>A frame of the clip has been drawn (until then the posts show their poster picture).</summary>
    public bool HasFrame { get; private set; }
    /// <summary>The forced first watch is over.</summary>
    public bool IntroDone { get; private set; }
    /// <summary>Seconds left of the forced first watch (for the "watch it to the end" label).</summary>
    public float IntroLeft { get; private set; }

    VideoPlayer player;
    readonly List<ForcedClip> clips = new List<ForcedClip>();
    bool failed, finished, wantPlay, introStarted;

    bool Ready => player && player.isPrepared;
    float Length => player && player.length > 0 ? (float)player.length : 21f;

    public static ClipVideo Get(string file)
    {
        if (Instance) return Instance;
        Instance = new GameObject("ClipVideo").AddComponent<ClipVideo>();
        Instance.Init(file);
        return Instance;
    }

    void Init(string file)
    {
        Texture = new RenderTexture(544, 544, 0) { name = "ClipVideo" };
        Texture.Create();
        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.source = VideoSource.Url;
        player.url = Path.Combine(Application.streamingAssetsPath, file);   // WebGL-safe
        player.isLooping = false;
        player.skipOnDrop = true;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = Texture;
        player.controlledAudioTrackCount = 1;
        player.EnableAudioTrack(0, true);
#if UNITY_WEBGL && !UNITY_EDITOR
        player.audioOutputMode = VideoAudioOutputMode.Direct;            // the only mode WebGL plays
#else
        // Through an AudioSource so the sound can be boosted past 100% (ClipGain). AudioSource
        // volume already follows AudioListener.volume (the Settings slider).
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        boost = gameObject.AddComponent<ClipGain>();
        player.audioOutputMode = VideoAudioOutputMode.AudioSource;
        player.SetTargetAudioSource(0, source);
#endif
        player.loopPointReached += _ => finished = true;
        player.errorReceived += (_, msg) => { failed = true; Debug.LogWarning("Clip video: " + msg); };
        player.Prepare();
    }

    public void Register(ForcedClip c)
    {
        if (!clips.Contains(c)) clips.Add(c);
        if (!introStarted) { introStarted = true; StartCoroutine(Intro()); }
    }

    bool AnyShowing()
    {
        foreach (var c in clips) if (c && c.Showing) return true;
        return false;
    }

    // First time in the level: watch it all, nothing scrolls meanwhile.
    IEnumerator Intro()
    {
        yield return null;                                             // every clip post registered
        while (!AnyShowing()) yield return null;
        yield return new WaitForSecondsRealtime(startDelay);
        var phones = FindObjectsByType<PhoneScreen>(FindObjectsInactive.Exclude);
        for (float wait = 0; !Ready && !failed && wait < 8f; wait += Time.unscaledDeltaTime)
        {
            Lock(phones);
            yield return null;
        }
        if (Ready && !failed)
        {
            Restart();
            // Until it ends (with a safety margin in case the end is never reported).
            for (float t = 0; !finished && !failed && t < Length + 3f; t += Time.unscaledDeltaTime)
            {
                Lock(phones);
                IntroLeft = Mathf.Max(0f, Length - (float)player.time);
                yield return null;
            }
        }
        IntroLeft = 0f;
        IntroDone = true;
        foreach (var p in phones) if (p) Release(p);
        foreach (var c in clips) if (c) c.OnIntroDone();
    }

    static void Lock(PhoneScreen[] phones)
    {
        foreach (var p in phones) if (p) p.Locked = true;           // re-asserted: the comment sheet also sets it
    }

    // Unlock, unless that phone's comment sheet is open (it keeps its own lock).
    static void Release(PhoneScreen p)
    {
        var sheet = p.GetComponentInChildren<CommentSheet>();
        p.Locked = sheet && sheet.IsOpen;
    }

    /// <summary>A phone settled on a post. On a clip post: play again from the start. Neither
    /// phone on a clip post: pause (and so go quiet).</summary>
    public void PageChanged(ForcedClip from)
    {
        if (!IntroDone) return;
        if (from && from.Showing) Restart();
        else if (!AnyShowing()) { wantPlay = false; if (player && player.isPlaying) player.Pause(); }
    }

    void Restart()
    {
        if (!Ready) { wantPlay = true; return; }
        wantPlay = false;
        finished = false;
        player.time = 0;
        player.Play();
    }

    void Update()
    {
        if (!player) return;
        if (wantPlay && Ready) Restart();
        if (player.isPlaying && player.time > 0.05f) HasFrame = true;
        // Leaving the level (SceneFader silences everything): stop the clip too.
        if (AudioListener.pause && player.isPlaying) player.Pause();
        if (source)
        {
            source.volume = Mathf.Clamp01(volume);
            if (boost) boost.gain = Mathf.Max(0f, gain);
        }
        else player.SetDirectAudioVolume(0, volume * AudioListener.volume);
    }

    AudioSource source;
    ClipGain boost;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (Texture) { Texture.Release(); Destroy(Texture); }
    }
}
