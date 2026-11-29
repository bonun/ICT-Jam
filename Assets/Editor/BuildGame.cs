using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the game and zips it, ready to upload to itch.io.
///   Tools > Build Game (itch.io: WebGL + Windows)   both zips in one go
///   Tools > Build Game (WebGL itch.io zip)          Builds/ICT-Jam-WebGL.zip   (play in the browser)
///   Tools > Build Game (Windows zip)                Builds/ICT-Jam-Windows.zip (download)
///   CLI:  Unity.exe -batchmode -projectPath . -executeMethod BuildGame.BuildItchBatch -logFile Builds/build.log
/// The scenes are the enabled ones in File > Build Profiles / Build Settings, in that order
/// (MainMenu, LevelGameScene, Level2Scene, Level3Scene). Scenes are built as they are saved:
/// nothing is regenerated, so hand edits in the scenes are kept. Unsaved open scenes are asked
/// about first (batch mode: they are not saved and the build stops).
/// WebGL needs "WebGL Build Support" added to this Unity version in Unity Hub.
/// itch.io steps: Tools/Leaderboard/README.md.
/// </summary>
public static class BuildGame
{
    const string FileName = "ICT-Jam";

    [MenuItem("Tools/Build Game (itch.io: WebGL + Windows)")]
    public static void BuildItchMenu()
    {
        if (!Prepare()) return;
        var web = BuildWebGL();
        var win = BuildWindows();
        if (web != null || win != null) EditorUtility.RevealInFinder(web ?? win);
        if (web == null || win == null)
            EditorUtility.DisplayDialog("Build", $"WebGL: {(web != null ? "OK" : "FAILED")}\nWindows: {(win != null ? "OK" : "FAILED")}\n\nSee the Console.", "OK");
    }

    public static void BuildItchBatch()
    {
        bool ok = Prepare();
        if (ok) ok &= BuildWebGL() != null;
        if (ok) ok &= BuildWindows() != null;
        EditorApplication.Exit(ok ? 0 : 1);
    }

    [MenuItem("Tools/Build Game (Windows zip)")]
    public static void BuildWindowsMenu()
    {
        if (!Prepare()) return;
        var zip = BuildWindows();
        if (zip != null) EditorUtility.RevealInFinder(zip);
    }

    public static void BuildWindowsBatch()
    {
        var zip = Prepare() ? BuildWindows() : null;
        EditorApplication.Exit(zip != null ? 0 : 1);
    }

    [MenuItem("Tools/Build Game (WebGL itch.io zip)")]
    public static void BuildWebGLMenu()
    {
        if (!Prepare()) return;
        var zip = BuildWebGL();
        if (zip != null) EditorUtility.RevealInFinder(zip);
    }

    public static void BuildWebGLBatch()
    {
        var zip = Prepare() ? BuildWebGL() : null;
        EditorApplication.Exit(zip != null ? 0 : 1);
    }

    // ------------------------------------------------------------------ shared

    static string[] Scenes() =>
        EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();

    static bool Prepare()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return false;                                                       // user cancelled
        var scenes = Scenes();
        if (scenes.Length < 2)
        {
            Debug.LogError("Build: add MainMenu and the level scenes to the Build Settings scene list first.");
            return false;
        }
        Debug.Log("Build scenes: " + string.Join(", ", scenes.Select(Path.GetFileNameWithoutExtension)));
        if (!LeaderboardConfigured())
            Debug.LogWarning("Build: Assets/Resources/Leaderboard.json has no url/anonKey: the leaderboard will be offline in this build.");
        return true;
    }

    static bool LeaderboardConfigured()
    {
        const string path = "Assets/Resources/Leaderboard.json";
        if (!File.Exists(path)) return false;
        var cfg = JsonUtility.FromJson<LeaderboardConfig>(File.ReadAllText(path));
        return cfg != null && !string.IsNullOrWhiteSpace(cfg.url) && !string.IsNullOrWhiteSpace(cfg.anonKey);
    }

    static string Zip(string dir, string name)
    {
        string zip = Path.Combine(Path.GetFullPath("Builds"), name);
        if (File.Exists(zip)) File.Delete(zip);
        ZipFile.CreateFromDirectory(dir, zip, System.IO.Compression.CompressionLevel.Optimal, false);
        return zip;
    }

    static string FreshDir(string name)
    {
        string dir = Path.Combine(Path.GetFullPath("Builds"), name);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        return dir;
    }

    // ------------------------------------------------------------------ WebGL (itch.io)
    // itch.io: Kind "HTML", upload the zip, tick "This file will be played in the browser",
    // viewport 1280 x 720, enable the Fullscreen button.

    public static string BuildWebGL()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
        {
            Debug.LogError("WebGL build: this Unity has no WebGL module. Unity Hub > Installs > 6000.6.5f1 > Add modules > WebGL Build Support.");
            return null;
        }
        // itch.io serves files without Content-Encoding headers, so the loader must decompress itself.
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.defaultWebScreenWidth = 1280;
        PlayerSettings.defaultWebScreenHeight = 720;
        PlayerSettings.runInBackground = true;

        string dir = FreshDir("WebGL");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = Scenes(),
            locationPathName = dir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        });
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError($"WebGL build failed: {report.summary.result}, {report.summary.totalErrors} error(s).");
            return null;
        }
        string zip = Zip(dir, FileName + "-WebGL.zip");                      // index.html at the zip root
        Debug.Log($"WebGL build OK: {zip} ({new FileInfo(zip).Length / (1024 * 1024f):0.0} MB, built in {report.summary.totalTime})");
        return zip;
    }

    // ------------------------------------------------------------------ Windows

    public static string BuildWindows()
    {
        // 16:9 window that fills the screen; the canvas scales to any resolution.
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;

        string dir = FreshDir("Windows");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = Scenes(),
            locationPathName = Path.Combine(dir, FileName + ".exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError($"Build failed: {report.summary.result}, {report.summary.totalErrors} error(s).");
            return null;
        }

        // Debug symbols Unity writes next to the player are not meant to ship.
        foreach (var d in Directory.GetDirectories(dir))
        {
            var n = Path.GetFileName(d);
            if (n.Contains("DoNotShip") || n.Contains("DontShip")) Directory.Delete(d, true);
        }

        string zip = Zip(dir, FileName + "-Windows.zip");
        Debug.Log($"Build OK: {zip} ({new FileInfo(zip).Length / (1024 * 1024f):0.0} MB, built in {report.summary.totalTime})");
        return zip;
    }
}
