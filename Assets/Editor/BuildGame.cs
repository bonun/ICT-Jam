using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds the game for Windows and zips it, ready to upload (itch.io, jam page, Drive).
///   Menu:  Tools > Build Game (Windows zip)
///   CLI:   Unity.exe -batchmode -projectPath . -executeMethod BuildGame.BuildWindowsBatch -logFile Builds/build.log
/// Output: Builds/Windows/ (the player) and Builds/ICT-Jam-Windows.zip.
/// The level scene is rebuilt first (Tools > Build Level Game Scene) so the build has the latest art.
/// </summary>
public static class BuildGame
{
    const string Scene = "Assets/Scenes/LevelGameScene.unity";
    const string FileName = "ICT-Jam";

    [MenuItem("Tools/Build Game (Windows zip)")]
    public static void BuildWindowsMenu()
    {
        var zip = BuildWindows();
        if (zip != null) EditorUtility.RevealInFinder(zip);
    }

    public static void BuildWindowsBatch()
    {
        var zip = BuildWindows();
        EditorApplication.Exit(zip != null ? 0 : 1);
    }

    // ------------------------------------------------------------------ WebGL (itch.io)
    //   Menu:  Tools > Build Game (WebGL itch.io zip)
    //   CLI:   Unity.exe -batchmode -projectPath . -executeMethod BuildGame.BuildWebGLBatch -logFile Builds/webgl.log
    // Output: Builds/WebGL/ and Builds/ICT-Jam-WebGL.zip (index.html at the zip root, as itch.io wants).
    // itch.io: new project > Kind "HTML", upload the zip, tick "This file will be played in the browser",
    // viewport 1920 x 1080 (or 1280 x 720) and enable the Fullscreen button.

    [MenuItem("Tools/Build Game (WebGL itch.io zip)")]
    public static void BuildWebGLMenu()
    {
        var zip = BuildWebGL();
        if (zip != null) EditorUtility.RevealInFinder(zip);
    }

    public static void BuildWebGLBatch()
    {
        var zip = BuildWebGL();
        EditorApplication.Exit(zip != null ? 0 : 1);
    }

    public static string BuildWebGL()
    {
        PhoneSceneBuilder.BuildLevelGameScene();
        if (!File.Exists(Scene)) { Debug.LogError("Build: " + Scene + " was not created."); return null; }
        MainMenuBuilder.Build();

        // itch.io serves files without Content-Encoding headers, so the loader must decompress itself.
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.defaultWebScreenWidth = 1920;
        PlayerSettings.defaultWebScreenHeight = 1080;
        PlayerSettings.runInBackground = true;

        string root = Path.GetFullPath("Builds");
        string dir = Path.Combine(root, "WebGL");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { MainMenuBuilder.ScenePath, Scene },          // starts at the main menu
            locationPathName = dir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        });
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError($"WebGL build failed: {report.summary.result}, {report.summary.totalErrors} error(s).");
            return null;
        }

        string zip = Path.Combine(root, FileName + "-WebGL.zip");
        if (File.Exists(zip)) File.Delete(zip);
        ZipFile.CreateFromDirectory(dir, zip, System.IO.Compression.CompressionLevel.Optimal, false);
        Debug.Log($"WebGL build OK: {zip} ({new FileInfo(zip).Length / (1024 * 1024f):0.0} MB, built in {report.summary.totalTime})");
        return zip;
    }

    // ------------------------------------------------------------------ Windows

    public static string BuildWindows()
    {
        PhoneSceneBuilder.BuildLevelGameScene();
        if (!File.Exists(Scene)) { Debug.LogError("Build: " + Scene + " was not created."); return null; }
        MainMenuBuilder.Build();

        // 16:9 window that fills the screen; the canvas scales to any resolution.
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;

        string root = Path.GetFullPath("Builds");
        string dir = Path.Combine(root, "Windows");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { MainMenuBuilder.ScenePath, Scene },          // starts at the main menu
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

        string zip = Path.Combine(root, FileName + "-Windows.zip");
        if (File.Exists(zip)) File.Delete(zip);
        ZipFile.CreateFromDirectory(dir, zip, System.IO.Compression.CompressionLevel.Optimal, false);
        Debug.Log($"Build OK: {zip} ({new FileInfo(zip).Length / (1024 * 1024f):0.0} MB, built in {report.summary.totalTime})");
        return zip;
    }
}
