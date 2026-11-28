using UnityEngine;

/// <summary>
/// Reel audio: plays the sound of the post showing on the phone the player touched last
/// (PhoneShake.Active), one phone at a time, looping. Nothing plays before the first touch.
///   - unsolved post: its "before" sound; solved: its "after" sound (PostSound)
///   - switching post, phone or before/after: a quick fade out, then the new sound fades in
/// Fixing a feed makes its phone the active one, so its "after" sound plays even when the item
/// was dragged in from the other phone (the player last touched that one).
/// Overall loudness is the Settings volume (AudioListener.volume).
/// </summary>
public class FeedSound : MonoBehaviour
{
    [Range(0f, 1f)] public float volume = 0.8f;
    public float fadeTime = 0.15f;

    AudioSource src;
    float fade;

    void Awake()
    {
        src = gameObject.AddComponent<AudioSource>();
        src.loop = true;                       // start again when the sound ends
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.volume = 0f;
    }

    void Start()
    {
        foreach (var puzzle in FindObjectsByType<FeedPuzzle>(FindObjectsInactive.Include))
        {
            var p = puzzle;
            p.onSolved.AddListener(() =>
            {
                var phone = p.GetComponentInParent<PhoneShake>(true);
                if (phone) phone.MakeActive();
            });
        }
    }

    void Update()
    {
        var want = Current();
        float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime);

        if (want != src.clip)
        {
            // Fade the old sound out, then swap.
            fade = src.isPlaying ? Mathf.MoveTowards(fade, 0f, step) : 0f;
            if (fade <= 0f)
            {
                src.Stop();
                src.clip = want;
                if (want) src.Play();
            }
        }
        else if (want) fade = Mathf.MoveTowards(fade, 1f, step);

        src.volume = volume * fade;
    }

    static AudioClip Current()
    {
        var active = PhoneShake.Active;
        if (!active) return null;
        var phone = active.GetComponentInChildren<PhoneScreen>();
        if (!phone || phone.PageCount == 0) return null;
        var page = phone.CurrentPage;
        var sound = page ? page.GetComponent<PostSound>() : null;
        if (!sound) return null;
        var puzzle = page.GetComponent<FeedPuzzle>();
        return puzzle && puzzle.Solved ? sound.after : sound.before;
    }
}
