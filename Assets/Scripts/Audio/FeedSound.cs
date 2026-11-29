using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Reel audio: plays the sound of the post showing on the phone the mouse is pointing at right
/// now, one phone at a time, looping. Moving the mouse to the other phone switches to its sound.
/// Off both phones (the gap, the edges) the last phone pointed at keeps playing, so crossing the
/// gap doesn't cut the sound. Nothing plays until the mouse has been over a phone. On touch
/// screens the "pointer" is the last touch.
///   - unsolved post: its "before" sound; solved: its "after" sound (PostSound)
///   - switching post, phone or before/after: a quick fade out, then the new sound fades in
/// Overall loudness is the Settings volume (AudioListener.volume).
/// </summary>
public class FeedSound : MonoBehaviour
{
    [Range(0f, 1f)] public float volume = 0.8f;
    public float fadeTime = 0.15f;

    AudioSource src;
    float fade;
    PhoneScreen[] phones;
    PhoneScreen pointed;                       // the phone under the mouse (or the last one)
    bool wantLoop = true;                      // the current post's PostSound.loop
    Camera uiCamera;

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
        phones = FindObjectsByType<PhoneScreen>(FindObjectsInactive.Include);
        var canvas = phones.Length > 0 ? phones[0].GetComponentInParent<Canvas>() : null;
        if (canvas) canvas = canvas.rootCanvas;
        uiCamera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
    }

    void Update()
    {
        UpdatePointedPhone();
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
                src.loop = wantLoop;
                if (want) src.Play();
                if (want && !wantLoop) fade = 1f;          // a one-shot starts at full volume (the bang)
            }
        }
        else if (want) fade = Mathf.MoveTowards(fade, 1f, step);

        src.volume = volume * fade;
    }

    // Which phone is the mouse over? The whole phone counts (frame included), not just the screen.
    void UpdatePointedPhone()
    {
        var pointer = Pointer.current;
        if (pointer == null || phones == null) return;
        Vector2 pos = pointer.position.ReadValue();
        foreach (var phone in phones)
        {
            if (!phone || !phone.isActiveAndEnabled) continue;
            var body = phone.GetComponentInParent<PhoneShake>();
            var rect = body ? (RectTransform)body.transform : phone.Rect;
            if (RectTransformUtility.RectangleContainsScreenPoint(rect, pos, uiCamera)) { pointed = phone; return; }
        }
    }

    AudioClip Current()
    {
        if (!pointed || pointed.PageCount == 0) return null;
        if (ClipVideo.Audible) return null;                // Level 3: the evidence clip's own sound plays
        var page = pointed.CurrentPage;
        var sound = page ? page.GetComponent<PostSound>() : null;
        if (!sound) return null;
        wantLoop = sound.loop;
        var puzzle = page.GetComponent<FeedPuzzle>();
        var clip = puzzle && puzzle.Solved ? sound.after : sound.before;
        // A one-shot belongs to its moment (the flashbang): once it would have finished, don't
        // start it again just because the mouse came back to this phone.
        if (!sound.loop && clip && puzzle && puzzle.Solved && Time.unscaledTime - puzzle.SolvedAt > clip.length) return null;
        return clip;
    }
}
