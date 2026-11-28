using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Scene transitions. Lives across the load (DontDestroyOnLoad), blocks clicks while it runs and
/// removes itself when done.
///   FadeToScene(name)      fade to black, load, fade in (retry, next level, menu -> game)
///   CutsceneToScene(name)  the exit cutscene, then the same (leaving gameplay for the main menu)
///   Quit(cutscene)         optional exit cutscene, fade to black, quit the game
/// Going back to the main menu and quitting stop all sound first (no phone sounds in the cutscene).
/// Exit cutscene: Resources/ExitCutscene/frame_0..N.png (the team's Cutscene_2.gif, 8 fps).
/// Its first frame is the two phones with their screens off, so it crossfades in from gameplay.
/// WebGL can't close the browser tab, so there Quit goes back to the main menu instead.
/// </summary>
public class SceneFader : MonoBehaviour
{
    public const string MenuScene = "MainMenu";
    const float CutsceneFps = 8f;

    static SceneFader running;
    Image cover;
    RawImage movie;

    public static bool Busy => running != null;

    public static void FadeToScene(string scene, float fadeOut = 0.6f, float fadeIn = 0.7f)
    {
        var f = Create();
        if (f) f.StartCoroutine(f.ToScene(scene, false, fadeOut, fadeIn));
    }

    public static void CutsceneToScene(string scene)
    {
        var f = Create();
        if (f) f.StartCoroutine(f.ToScene(scene, true, 0.5f, 0.7f));
    }

    public static void Quit(bool cutscene)
    {
        var f = Create();
        if (f) f.StartCoroutine(f.QuitRoutine(cutscene));
    }

    static SceneFader Create()
    {
        if (running) return null;
        var go = new GameObject("SceneFader", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        DontDestroyOnLoad(go);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;                       // over every other UI

        running = go.AddComponent<SceneFader>();
        running.movie = Full<RawImage>("Cutscene", go.transform);
        running.movie.color = new Color(1, 1, 1, 0);
        running.cover = Full<Image>("Cover", go.transform);
        running.cover.color = new Color(0, 0, 0, 0);
        running.cover.raycastTarget = true;               // no clicks during the transition
        return running;
    }

    static T Full<T>(string name, Transform parent) where T : Graphic
    {
        var g = new GameObject(name, typeof(RectTransform)).AddComponent<T>();
        g.transform.SetParent(parent, false);
        var r = g.rectTransform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        return g;
    }

    // Leaving gameplay (main menu / exit): stop every sound right away (post sounds, effects) and
    // keep it quiet through the cutscene. Sound comes back once the next scene has loaded.
    static void Silence()
    {
        foreach (var src in FindObjectsByType<AudioSource>(FindObjectsInactive.Include)) src.Stop();
        AudioListener.pause = true;                        // nothing new can start meanwhile
    }

    IEnumerator ToScene(string scene, bool cutscene, float fadeOut, float fadeIn)
    {
        if (cutscene) Silence();
        if (cutscene) yield return PlayCutscene();
        yield return Fade(cover, 0f, 1f, fadeOut);
        movie.color = new Color(1, 1, 1, 0);
        var load = SceneManager.LoadSceneAsync(scene);
        while (load != null && !load.isDone) yield return null;
        AudioListener.pause = false;
        yield return null;                                 // let the new scene draw its first frame
        yield return Fade(cover, 1f, 0f, fadeIn);
        running = null;
        Destroy(gameObject);
    }

    IEnumerator QuitRoutine(bool cutscene)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // A web page can't close itself: leave to the main menu instead.
        yield return ToScene(MenuScene, cutscene, 0.5f, 0.7f);
#else
        Silence();
        if (cutscene) yield return PlayCutscene();
        yield return Fade(cover, 0f, 1f, 0.5f);
#if UNITY_EDITOR
        AudioListener.pause = false;                       // don't leave the Editor paused
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
        running = null;
        Destroy(gameObject);
#endif
    }

    // Crossfade into frame 0 (phones with dark screens), play the rest at 8 fps, hold the last frame.
    IEnumerator PlayCutscene()
    {
        var frames = Resources.LoadAll<Texture2D>("ExitCutscene");
        System.Array.Sort(frames, (a, b) => FrameIndex(a.name).CompareTo(FrameIndex(b.name)));
        if (frames.Length == 0) yield break;
        movie.texture = frames[0];
        yield return Fade(movie, 0f, 1f, 0.3f);
        for (int i = 1; i < frames.Length; i++)
        {
            yield return new WaitForSecondsRealtime(1f / CutsceneFps);
            movie.texture = frames[i];
        }
        yield return new WaitForSecondsRealtime(0.35f);
    }

    static int FrameIndex(string name)
    {
        int u = name.LastIndexOf('_');
        return u >= 0 && int.TryParse(name.Substring(u + 1), out int n) ? n : 0;
    }

    static IEnumerator Fade(Graphic g, float from, float to, float time)
    {
        var c = g.color;
        for (float t = 0; t < time; t += Time.unscaledDeltaTime)
        {
            c.a = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / time));
            g.color = c;
            yield return null;
        }
        c.a = to;
        g.color = c;
    }
}
