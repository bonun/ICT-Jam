using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

/// <summary>
/// Menu: Tools > Build Main Menu Scene. Makes Assets/Scenes/MainMenu.unity (camera, EventSystem and
/// the MainMenu component, which builds its UI and the looping video at runtime) and puts it first
/// in the build, so the game starts there. Video: Assets/StreamingAssets/menu.mp4.
/// </summary>
public static class MainMenuBuilder
{
    public const string ScenePath = "Assets/Scenes/MainMenu.unity";

    [MenuItem("Tools/Build Main Menu Scene")]
    public static void BuildMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var cam = Camera.main;
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;

        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        var menu = new GameObject("MainMenu").AddComponent<MainMenu>();
        menu.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Prompt/Prompt-Medium.ttf");
        menu.fontBold = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Prompt/Prompt-Bold.ttf");

        EditorSceneManager.SaveScene(scene, ScenePath);

        // First in the build: the game starts at the menu.
        var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
        scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log("Main menu built at " + ScenePath + " (first scene in the build)");
    }
}
