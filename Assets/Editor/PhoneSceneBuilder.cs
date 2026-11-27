using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Menu: Tools > Build Phone Scene. Builds two reel-style phones into GameScene.
/// Each phone has several pages (levels); each page has a picture and items.
/// </summary>
public static class PhoneSceneBuilder
{
    const string ScenePath = "Assets/Scenes/GameScene.unity";
    static readonly Vector2 ScreenSize = new Vector2(440, 820);

    [MenuItem("Tools/Build Phone Scene")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        var cam = Camera.main;
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.13f, 0.17f);

        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        var canvasGO = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        MakePhone(canvasGO.transform, "PhoneLeft", -380, new[]
        {
            new Level("Level1", new Color(0.55f, 0.8f, 0.95f), ("Ball", new Color(1f, 0.4f, 0.3f)), ("Key", new Color(1f, 0.85f, 0.2f))),
            new Level("Level2", new Color(0.6f, 0.9f, 0.6f),   ("Leaf", new Color(0.2f, 0.6f, 0.2f)), ("Rock", new Color(0.5f, 0.5f, 0.5f))),
            new Level("Level3", new Color(0.3f, 0.3f, 0.5f),   ("Moon", new Color(1f, 1f, 0.8f))),
        });
        MakePhone(canvasGO.transform, "PhoneRight", 380, new[]
        {
            new Level("Level1", new Color(0.95f, 0.75f, 0.6f), ("Cup", new Color(0.6f, 0.4f, 0.9f)), ("Book", new Color(0.3f, 0.5f, 0.9f))),
            new Level("Level2", new Color(0.95f, 0.9f, 0.6f),  ("Star", new Color(1f, 0.6f, 0.9f))),
            new Level("Level3", new Color(0.9f, 0.6f, 0.7f),   ("Box", new Color(0.6f, 0.4f, 0.2f)), ("Gem", new Color(0.2f, 0.9f, 0.9f))),
        });

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("Phone scene built at " + ScenePath);
    }

    struct Level
    {
        public string name; public Color picture; public (string, Color)[] items;
        public Level(string n, Color p, params (string, Color)[] i) { name = n; picture = p; items = i; }
    }

    static void MakePhone(Transform canvas, string name, float x, Level[] levels)
    {
        var body = NewUI(name, canvas, new Vector2(x, 0), new Vector2(480, 900));
        body.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.05f, 0.06f);

        // Screen: masks the pages and handles reel swiping
        var screen = NewUI("Screen", body, Vector2.zero, ScreenSize);
        screen.gameObject.AddComponent<Image>().color = Color.black;
        screen.gameObject.AddComponent<RectMask2D>();
        var phone = screen.gameObject.AddComponent<PhoneScreen>();

        var content = NewUI("Content", screen, Vector2.zero, ScreenSize);
        phone.content = content;

        for (int l = 0; l < levels.Length; l++)
        {
            var lv = levels[l];
            var page = NewUI(lv.name, content, new Vector2(0, -l * ScreenSize.y), ScreenSize);
            page.gameObject.AddComponent<Image>().color = lv.picture; // assign this level's picture here

            for (int i = 0; i < lv.items.Length; i++)
            {
                var (itemName, c) = lv.items[i];
                var item = NewUI(itemName, page, new Vector2(-100 + i * 200, -150 + i * 200), new Vector2(100, 100));
                item.gameObject.AddComponent<Image>().color = c; // assign item sprite here
                item.gameObject.AddComponent<DraggableItem>();
            }
        }

        var notch = NewUI("Notch", body, new Vector2(0, 430), new Vector2(120, 16));
        notch.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.2f, 0.22f);
    }

    static RectTransform NewUI(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }
}
