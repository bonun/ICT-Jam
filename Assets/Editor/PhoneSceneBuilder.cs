using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using L = FeedLayout;

/// <summary>
/// Menu: Tools > Build Phone Scene builds the plain two-phone prototype into GameScene.
/// Menu: Tools > Build Level Game Scene builds LevelGameScene: the same phones dressed as a
/// social feed (avatar, username, caption, like / comment / share column, comment sheet),
/// hands with an animated thumb, and a G-key debug grid. Rebuilding overwrites the scene.
/// </summary>
public static class PhoneSceneBuilder
{
    const string ScenePath = "Assets/Scenes/GameScene.unity";
    const string LevelScenePath = "Assets/Scenes/LevelGameScene.unity";
    const string Level2ScenePath = "Assets/Scenes/Level2Scene.unity";
    const string Level3ScenePath = "Assets/Scenes/Level3Scene.unity";
    static readonly Vector2 ScreenSize = L.ScreenSize;

    // ------------------------------------------------------------------ menus

    [MenuItem("Tools/Build Phone Scene")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        phoneY = 0f;
        var scene = NewScene(out var canvas, new Vector2(1920, 1080));
        MakePhone(canvas, "PhoneLeft", -380, LeftLevels(), null);
        MakePhone(canvas, "PhoneRight", 380, RightLevels(), null);
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("Phone scene built at " + ScenePath);
    }

    [MenuItem("Tools/Build Level Game Scene")]
    public static void BuildLevelGameScene() => BuildFeedScene(LevelScenePath, LeftFeeds(), RightFeeds());

    /// <summary>Level 2 (the team's art, Tools/ArtGen/ImportArtL2.ps1): ten posts, five per phone (see
    /// Level2LeftFeeds / Level2RightFeeds). Comes after LevelGameScene in the build order, so the
    /// level-clear "Next" button leads here.</summary>
    [MenuItem("Tools/Build Level 2 Scene")]
    public static void BuildLevel2Scene() => BuildFeedScene(Level2ScenePath, Level2LeftFeeds(), Level2RightFeeds());

    /// <summary>Level 3 (Tools/ArtGen/MemeCutterL3.ps1 art): left = คลิปหลักฐาน, ฝุ่น;
    /// right = จารย์เอี่ยว ตรวจงาน, Sakamoto. Comes after Level2Scene in the build order.</summary>
    [MenuItem("Tools/Build Level 3 Scene")]
    public static void BuildLevel3Scene() => BuildFeedScene(Level3ScenePath, Level3LeftFeeds(), Level3RightFeeds());

    /// <summary>Writes the hint texts (Level.hint, every level) into the FeedPosts of the OPEN scene,
    /// matched by the post's object name (BrainRot, FireBeat, GuDon...), without rebuilding it (keeps
    /// hand edits). Works in LevelGameScene, Level2Scene and Level3Scene. Undoable; save the scene after.
    /// Change a text afterwards on each post's FeedPost > Hint Text.</summary>
    [MenuItem("Tools/Fill Hint Texts (open level)")]
    public static void FillHintTexts()
    {
        var all = LeftFeeds().Concat(RightFeeds()).Concat(Level2LeftFeeds()).Concat(Level2RightFeeds())
                             .Concat(Level3LeftFeeds()).Concat(Level3RightFeeds());
        var byName = new Dictionary<string, string>();
        foreach (var l in all)
            if (l.hint != null && !byName.ContainsKey(l.name)) byName[l.name] = l.hint;
        int n = 0;
        foreach (var post in Object.FindObjectsByType<FeedPost>(FindObjectsInactive.Include))
        {
            if (!byName.TryGetValue(post.gameObject.name, out var hint)) continue;
            Undo.RecordObject(post, "Fill hint text");
            post.hintText = hint;
            // The hint bar look: big bold text on a solid black bar across the whole screen.
            post.hintFontSize = FeedPost.HintFontSize;
            post.hintHeight = FeedPost.HintHeight;
            post.hintTextColor = Color.white;
            post.hintBarColor = Color.black;
            post.hintSideMargin = 0f;
            EditorUtility.SetDirty(post);
            n++;
        }
        if (n > 0) EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log($"Hint texts set on {n} posts" + (n == 0 ? " (open a level scene first)" : ": save the scene to keep them."));
    }

    static void BuildFeedScene(string scenePath, Level[] leftFeeds, Level[] rightFeeds)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        AssetDatabase.Refresh();                      // pick up PNGs written by Tools/ArtGen
        HandArt.Reset();                              // re-read layout.json in case the art was regenerated
        var art = new Art();
        // Canvas size and phone positions come from the art: the "Interface game" PNGs when present
        // (canvas = their 1920 x 1080 frame), else the drawn hands' layout.json.
        // Screen Space - Camera canvas, so URP post-processing (CA, lens, bloom, glitch) reaches the UI.
        bool photo = InterfaceArt.Present;
        var scene = NewScene(out var canvas, photo ? InterfaceArt.Canvas : HandArt.L.canvas.Rect.size, cameraCanvas: true);
        float px = photo ? InterfaceArt.PhoneX : HandArt.L.phoneX;
        phoneY = photo ? InterfaceArt.PhoneY : 0f;
        Camera.main.backgroundColor = L.Background;   // flat collage blue behind the halftone cut-outs

        // Game feel: volume profile, glitch pass and VFX material (created once, reused after).
        var feel = FeelSetup.Ensure();
        var volumeGO = new GameObject("FeelVolume", typeof(Volume));
        var volume = volumeGO.GetComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = feel.profile;

        // Items first: posts, comments and rewards all create their items from the catalog.
        catalog = canvas.gameObject.AddComponent<ItemCatalog>();
        catalog.font = art.font;
        catalog.tileSprite = art.circle;
        catalog.items = Items();
        var juice = canvas.gameObject.AddComponent<Juice>();
        juice.particleSprite = art.circle;
        canvas.gameObject.AddComponent<FeelTime>();
        var post = canvas.gameObject.AddComponent<FeelPost>();
        post.volume = volume;
        post.glitchFeature = feel.glitchFeature;
        post.glitchMaterial = feel.glitchMaterial;
        var lineFx = canvas.gameObject.AddComponent<LineFx>();
        lineFx.sprites = LineFxSprites();
        lineFx.font = art.fontBold;
        canvas.gameObject.AddComponent<FeelLab>();
        canvas.gameObject.AddComponent<FeedSound>();         // post sounds, on the phone touched last
        Camera.main.gameObject.AddComponent<Sfx>();      // on the AudioListener: its low-pass filters everything

        var overlays = new List<GameObject>();
        var screens = new List<RectTransform>();
        foreach (var (name, x, side, levels) in new[]
                 {
                     ("PhoneLeft", -px, -1, leftFeeds),       // level 1: left = Brain Rot, Meme
                     ("PhoneRight", px, +1, rightFeeds),      //          right = News, Gem, Hero
                 })
        {
            // Draw order: hand behind the phone, then the phone, then the thumb in front.
            var grip = MakeHandBack(canvas, name + "HandBack", x, side, null);
            var phone = MakePhone(canvas, name, x, levels, art);
            var thumb = MakeThumb(canvas, name + "Thumb", x, side, phone);
            if (art != null) ScreenGlow.Create(phone);      // additive screen light, over the thumb
            grip.phone = phone;
            grip.thumb = thumb;
            grip.rigs = new[] { (RectTransform)grip.transform, (RectTransform)thumb.transform.parent };
            overlays.Add(MakeGridOverlay(phone.Rect, art));
            screens.Add(phone.Rect);
            // Hard graphic shadows (no blur) on the drawn hand cut-outs; photo hands keep their
            // own shading. The right rig is mirrored (scale x -1), so its offset flips.
            if (!photo)
            {
                foreach (var img in grip.GetComponentsInChildren<Image>(true)) HardShadow(img, side);
                foreach (var img in thumb.transform.parent.GetComponentsInChildren<Image>(true)) HardShadow(img, side);
            }
        }

        post.screens = screens.ToArray();
        if (photo) MakeRoom(canvas);
        else MakeBackgroundPattern(canvas);

        var grid = canvas.gameObject.AddComponent<GridOverlay>();
        grid.overlays = overlays.ToArray();

        MakeLevelProgress(canvas, art);

        // Last child of the canvas, outside every phone's mask: the dragged item lives here.
        var dragLayer = NewUI("DragLayer", canvas, Vector2.zero, Vector2.zero);
        dragLayer.anchorMin = Vector2.zero; dragLayer.anchorMax = Vector2.one;
        dragLayer.offsetMin = dragLayer.offsetMax = Vector2.zero;
        dragLayer.gameObject.AddComponent<DragLayer>();
        dragLayer.SetAsLastSibling();

        // Real bold weight instead of Unity's fake bold: every bold label uses Prompt-Bold.
        foreach (var t in canvas.GetComponentsInChildren<Text>(true))
            if (t.fontStyle == FontStyle.Bold && t.font == art.font && art.fontBold != art.font)
            {
                t.font = art.fontBold;
                t.fontStyle = FontStyle.Normal;
            }

        EditorSceneManager.SaveScene(scene, scenePath);
        AddToBuildSettings(scenePath);
        Debug.Log("Level scene built at " + scenePath + "  (press G in Play mode for the grid)");
    }

    // ------------------------------------------------------------------ level data

    class Level
    {
        public string name; public Color picture; public (string, Color)[] items;
        public string user = "user_name", caption = "Lorem Ipsum";
        public long likes = 500_000; public int comments = 12; public long shares = 4563;
        public CommentData[] thread = new CommentData[0];

        // Feed puzzle (LevelGameScene). Art: Assets/Art/Feeds/<id>.png and <id>_solved.png.
        public string id;
        public string pictureLabel, solvedLabel;          // placeholder text until the art is in
        public (string id, Vector2 pos)[] startItems = new (string, Vector2)[0];
        // Start items that rest bigger than they are carried, at their place in the picture.
        public RestItem[] restItems = new RestItem[0];
        public Puzzle puzzle;
        public Decal[] decals = new Decal[0];             // text on the picture (Unity Text, stays sharp)
        public bool forcedClip;                           // Level 3 evidence clip: must be watched (ForcedClip)
        public int clipHalf;                              // which half of the side-by-side clip: 0 left person, 1 right person
        public string hint;                               // hint bar at the top of the post (FeedPost.hintText)
        public bool soundOnSolveOnce;                     // no sound before; <id>_after.ogg plays once when solved

        public Level(string n, Color p, params (string, Color)[] i) { name = n; picture = p; items = i; }
    }

    /// <summary>A start item resting at its size in the picture (MR. บิด's banana, from the team's
    /// example). Picked up, it eases to its catalog size. onPicture: it lies on the picture itself,
    /// so it rides the slow "video" zoom and casts no shadow: a cut-out laid exactly over its own
    /// picture (the ABSOLUTE CINEMA man).</summary>
    class RestItem
    {
        public string id; public Vector2 pos, size; public bool onPicture;
        public RestItem(string id, Vector2 pos, Vector2 size, bool onPicture = false) { this.id = id; this.pos = pos; this.size = size; this.onPicture = onPicture; }
    }

    class Puzzle
    {
        public string accepts;                // item id
        public Vector2 pos, size;             // the spot on the picture (screen units, centre origin)
        public string hint;                   // placeholder label of the spot
        public bool silhouette;               // draw the spot as a black silhouette (Brain Rot)
        public bool likeSlot;                 // Hero: the spot is the missing like button
        public bool consume;                  // the item disappears into the picture (solved picture shows it)
        public bool noHint;                   // the picture itself shows the spot (Brain Rot silhouette)
        public string reward; public Vector2 rewardPos;
        // Worn reward (e.g. glasses on a face): its size and tilt on the picture. It sits on the
        // picture itself so it rides the slow "video" zoom, and is carried at its catalog size.
        public Vector2 rewardSize; public float rewardRot;
        // The item-shaped hint: where and how big the item shows in the solved picture
        // (screen units, like pos). Zero = spot centre / the item's carried size.
        public Vector2 hintPos, hintSize;
        // Level 2. accepts == null: no drop spot (see takeToSolve).
        public string blockedBy;              // start item id that must be taken off the spot first (MR. บิด: banana)
        public string takeToSolve;            // start item id: solved as soon as it is taken off the post (Flashbang)
        public bool flashbang;                // white-out flash when solved
        public bool solveOnView;              // gag: goes off the first time the post is scrolled to
        public bool replayOnView;             // gag: back to 'before' when scrolled away, goes off again each visit
        public float viewDelay;               // seconds on screen before a solveOnView gag goes off (0 = default)
        public bool notCounted;               // not part of "x/y feeds fixed"
        public int needed = 1;                // how many of the item it takes (Sakamoto: 5 snacks)
    }

    static CommentData C(string user, string time, string text, bool image = false, int likes = 0, string item = null) =>
        new CommentData { user = user, timeAgo = time, text = text, hasImage = image, likes = likes, itemId = item };

    // ---- The 5 feeds (game design: "ตัวอย่าง 5 ฟีด") ----
    //   News     : mug beside the anchor; Triple T GIF in comments; needs glasses on the anchor
    //   Brain Rot: needs Triple T on the silhouette              -> gives magnifier
    //   Gem      : needs the magnifier in the man's hand
    //   Meme     : heart GIF in comments; needs the glass mug
    //   Hero     : like button missing; needs the heart, then a like -> gives glasses

    const string ItemArtDir = "Assets/Art/Items/";
    const string FeedArtDir = "Assets/Art/Feeds/";
    const string FeedAudioDir = "Assets/Audio/Feeds/";
    static ItemCatalog catalog;

    /// <summary>Loads an art PNG as a crisp Sprite (fixes its import settings once); null if missing.</summary>
    static Sprite ArtSprite(string path)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return null;
        if (ti.textureType != TextureImporterType.Sprite || ti.mipmapEnabled ||
            ti.textureCompression != TextureImporterCompression.Uncompressed)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static List<ItemDef> Items()
    {
        ItemDef D(string id, string label, Color c, float w = 112, float h = 112) => new ItemDef
        {
            id = id, label = label, color = c, size = new Vector2(w, h),
            sprite = ArtSprite(ItemArtDir + id + ".png"),                              // art if present
        };
        return new List<ItemDef>
        {
            // Sizes follow each PNG's aspect (Tools/ArtGen/ImportArt.ps1 trims the team's art).
            D("tripleT", "Triple T", new Color(0.80f, 0.55f, 0.25f), 96, 240),
            D("magnifier", "แว่นขยาย\nMagnifier", new Color(0.22f, 0.22f, 0.26f), 124, 120),
            D("heart", "หัวใจ\nHeart", new Color(0.90f, 0.20f, 0.30f), 100, 90),
            D("glasses", "แว่นตา\nGlasses", new Color(0.40f, 0.32f, 0.80f), 170, 66),
            D("mug", "ถ้วยแก้ว\nGlass mug", new Color(0.55f, 0.72f, 0.80f), 140, 110),
            // Level 2: the team's art (Tools/ArtGen/ImportArtL2.ps1); sizes follow each PNG's aspect.
            D("banana", "กล้วย\nBanana", new Color(0.95f, 0.82f, 0.25f), 180, 78),
            D("chocolate", "ช็อกโกแลต\nChocolate", new Color(0.40f, 0.25f, 0.15f), 200, 85),
            D("flashlight", "ไฟฉาย\nFlashlight", new Color(0.15f, 0.15f, 0.17f), 174, 94),
            D("bucket_empty", "ถังเปล่า\nEmpty bucket", new Color(0.60f, 0.60f, 0.62f), 112, 111),
            D("bucket_water", "ถังน้ำ\nWater bucket", new Color(0.30f, 0.45f, 0.90f), 112, 111),
            D("pianist", "นักเปียโน\nPianist", new Color(0.30f, 0.25f, 0.22f), 180, 168),
            D("fire", "ไฟ\nFire", new Color(1.00f, 0.60f, 0.15f), 116, 150),
            D("evilLarry", "แมว Evil Larry", new Color(0.15f, 0.12f, 0.18f), 150, 151),
            // Level 3 (Tools/ArtGen/MemeCutterL3.ps1).
            D("exam", "งานไอฝุ่น\nExam", new Color(0.95f, 0.95f, 0.95f), 100, 144),
            D("exam_f", "งานที่ได้ F\nExam (F)", new Color(0.95f, 0.30f, 0.30f), 118, 149),   // team art (ImportArtL3.ps1)
            D("snack", "ขนม\nSnack", new Color(0.40f, 0.25f, 0.15f), 120, 51),              // the blue chocolate bar
        };
    }

    static Level[] LeftFeeds() => new[]
    {
        new Level("BrainRot", new Color(0.22f, 0.17f, 0.12f))
        {
            id = "brainrot", user = "brainrot.daily", likes = 98_000, comments = 2, shares = 3_100,
            hint = "Triple T หายไปไหน",
            caption = "Missing Triple T ??? การหายตัวไปอย่างปริศนาของมีมดังในเน็ต บางทีเค้าแค่อาจจะซ่อนตัวอยู่ที่ไหนสักแห่ง #TripleT #fyp",
            pictureLabel = "BRAIN ROT\nMISSING poster", solvedLabel = "FOUND!\nTriple T is back",
            // Spot = Triple T's exact place in brainrot_solved.png (image box 59,146 334x866); the
            // black silhouette made from his cut-out shows where he goes on the empty stage.
            puzzle = new Puzzle { accepts = "tripleT", pos = new Vector2(-28, -63), size = new Vector2(334, 866),
                                  silhouette = true, consume = true, reward = "magnifier", rewardPos = new Vector2(188, 86) },
            thread = new[] { C("detective.k", "3h", "เคยเห็นตัวนี้ในคอมเม้นข่าวนะ..."), C("Skibidi.Dop", "2h", "So cool!", false, 4) },
        },
        new Level("Meme", new Color(0.86f, 0.86f, 0.88f))
        {
            id = "meme", user = "harold.coffee", likes = 1_200_000, comments = 2, shares = 45_000,
            hint = "แก้วกาแฟสุดพิเศษอยู่ไหน?",
            caption = "การดื่มกาแฟให้ดื่มด่ำแบบฟินใจ ต้องดื่มกับถ้วยที่สวยโดนใจเท่านั้น ฉันเลยตามหาแก้วสุดพิเศษสำหรับการดื่มนี้ #TripleT #fyp",
            pictureLabel = "MEME PERSON\ncoffee, no cup", solvedLabel = "Perfect mug.\nPerfect coffee.",
            // His fist (meme.png) and the mug in his hand (meme_solved.png) share this spot.
            // Hint = the mug as it shows in meme_solved.png (image box 157,592 206x170).
            puzzle = new Puzzle { accepts = "mug", pos = new Vector2(-64, -184), size = new Vector2(250, 220), hint = "hand", consume = true,
                                  hintPos = new Vector2(6, -161), hintSize = new Vector2(206, 170) },
            thread = new[] { C("Skibidi.Dop", "2d", "ส่งใจให้ลุง <3", false, 12, "heart"), C("coffee.lover", "1d", "แก้วสวยๆ หาได้ที่ไหน?") },
        },
    };

    static Level[] RightFeeds() => new[]
    {
        new Level("News", new Color(0.14f, 0.19f, 0.33f))
        {
            id = "news", user = "breaking.news.th", likes = 23_000, comments = 2, shares = 8_800,
            hint = "นักข่าวคุ้นๆ",
            caption = "ฉันเห็นข่าวนี้ก็กลัวการเข้าห้องน้ำบ้านไปแล้ว แต่ว่าทำไมหน้าตานักข่าวเหมือนคนในรูปเลย หรือคิดไปเอง?? #TripleT #fyp",
            pictureLabel = "BREAKING NEWS\nBATHROOM INTRUDER?", solvedLabel = "BREAKING NEWS\nthe anchor IS the sketch",
            startItems = new[] { ("mug", new Vector2(110, -110)) },
            // The anchor's eyes; news_solved.png shows him wearing the glasses, so they are consumed.
            // Hint = the glasses as wide as in news_solved.png (image box 40,493 74x12).
            puzzle = new Puzzle { accepts = "glasses", pos = new Vector2(-177, 16), size = new Vector2(130, 70), hint = "face", consume = true,
                                  hintPos = new Vector2(-177.5f, 17), hintSize = new Vector2(74, 28) },
            decals = new[]
            {
                new Decal { text = "MATCH!", pos = new Vector2(-60, 200), width = 220, size = 44, color = new Color(1f, 0.85f, 0.2f), outline = true, rot = -8, solvedOnly = true },
            },
            thread = new[] { C("Skibidi.Dop", "2d", "เจอเจ้านี่ซ่อนอยู่ในห้องน้ำ!", false, 7, "tripleT"), C("mint.cat", "1d", "นักข่าวหน้าเหมือนรูปเลย แค่ขาดแว่น 555") },
        },
        new Level("Gem", new Color(0.92f, 0.90f, 0.86f))
        {
            id = "gem", user = "archaeo.lab", likes = 56_000, comments = 2, shares = 900,
            hint = "เครื่องมือที่หายไป",
            caption = "นักโบราณคดีประกาศตามหาเครื่องมือที่สูญหาย นั่นสำคัญมากในการใช้ตรวจสอบวัตถุโบราณ #TripleT #fyp",
            pictureLabel = "GEM FOUND PEAK\nlost his tool", solvedLabel = "GEM ALERT!",
            // His open palm in gem.png (the hand is close to the camera, palm ~220 wide); the hint
            // magnifier is sized to that hand. No reward: Gem is the end of its chain.
            puzzle = new Puzzle { accepts = "magnifier", pos = new Vector2(-89, -94), size = new Vector2(240, 240), hint = "hand", consume = true,
                                  hintSize = new Vector2(230, 230) },
            thread = new[] { C("museum.th", "5h", "แว่นขยายหายไปไหน?"), C("Skibidi.Dop", "1h", "GEM ALERT soon?") },
        },
        new Level("Hero", new Color(0.74f, 0.71f, 0.90f))
        {
            id = "hero", user = "astra.hero", likes = 9_999, comments = 2, shares = 77_000,
            hint = "กดใจให้หน่อยครับ",
            caption = "ขวัญใจของชาวเมืองดาว Astra กำลังอ่อนแอจากปีศาจหนูยักษ์ ช่วยกันกดส่งแรงใจแก่ฮีโร่ของเรา #SaveTheWorld #ข่าวเด็ด #ชัวร์ก่อนแชร์",
            pictureLabel = "THE STRONGEST ONE\nvs\nBIG BAD RAT", solvedLabel = "Nah, I'd win.",
            // The glasses pop in worn on his face, placed from the team's mockup (lens centres at
            // image 82.8,512.1 and 262.1,460.5). Take them off his face and bring them to the News anchor.
            puzzle = new Puzzle { accepts = "heart", likeSlot = true, reward = "glasses",
                                  rewardPos = new Vector2(-80.8f, 29.7f), rewardSize = new Vector2(367.7f, 140.3f), rewardRot = 16.5f },
            thread = new[] { C("astra.fan", "3h", "ปุ่มหัวใจหายไปไหน??"), C("Skibidi.Dop", "1h", "Nah, I'd win.") },
        },
    };

    // ---- Level 2 (the team's art, imported by name with Tools/ArtGen/ImportArtL2.ps1; the design
    //      slides cut by MemeCutterL2.ps1 were the first pass) ----
    // Right phone: MR. บิด, Absolute Cinema, This is fine, Dead Internet Theory, Flashbang
    // Left phone : Neuron Activation, Fire Beat, Light Out, Youtuber Reaction, สวรรค์ชั้นลวง
    //   MR. บิด      : banana over her mouth; take it away, then give her the chocolate
    //   Neuron       : chocolate GIF in comments; needs the banana on the plate
    //   Cinema       : the ABSOLUTE CINEMA man (the "pianist") lies over his picture; taking him =
    //                  ABSOLUTE NOTHING (solved). The pool meme in its comments turns the empty
    //                  bucket into a water bucket.
    //   Fire Beat    : needs the pianist -> gives the fire
    //   This is fine : flashlight on the table; needs the fire
    //   Light Out    : needs the flashlight -> the ghost wears the empty bucket (reward)
    //   Heaven       : needs the water bucket
    //   Dead Internet: Evil Larry GIF in comments (no puzzle)
    //   Youtuber     : needs Evil Larry
    //   Flashbang    : gag, white-out the first time you scroll to it (not counted)
    // Every hand-over crosses phones: banana R->L, chocolate L->R, pianist R->L, fire L->R,
    // flashlight R->L, empty bucket L->R (pool comment), water bucket R->L, Evil Larry R->L.

    // Comment with a picture; dropAccepts/dropGives turn the picture into a swap spot.
    static CommentData CI(string user, string time, string text, string picture, int likes = 0,
                          string dropAccepts = null, string dropGives = null) =>
        new CommentData { user = user, timeAgo = time, text = text, hasImage = true, likes = likes,
                          image = ArtSprite(FeedArtDir + picture + ".png"), dropAccepts = dropAccepts, dropGives = dropGives };

    static Level[] Level2LeftFeeds() => new[]
    {
        new Level("Neuron", new Color(0.93f, 0.93f, 0.93f))
        {
            id = "neuron", user = "monke.zone", likes = 420_000, comments = 2, shares = 12_000,
            hint = "จานว่าง ซีซ่าอยากกินอะไร?",
            caption = "อุ๊ ๆๆ อ๊ะ ๆๆๆ (ซีซ่าหิว ซีซ่าอยากกินเจ้าก้อนสีเหลือง) #Banana #monke",
            pictureLabel = "NEURON ACTIVATION\nempty plate", solvedLabel = "NEURON\nACTIVATED",
            // The red banana outline on the plate (neuron.png, image box 187,28 137x311) is the hint.
            puzzle = new Puzzle { accepts = "banana", pos = new Vector2(1, 333), size = new Vector2(210, 340), hint = "plate", consume = true,
                                  noHint = true },
            thread = new[] { C("choco.holic", "3h", "ลองให้ช็อกโกแลตแทนดิ", false, 8, "chocolate"), C("Skibidi.Dop", "1h", "อุ๊ อุ๊ อ๊ะ อ๊ะ") },
        },
        new Level("FireBeat", new Color(0.30f, 0.32f, 0.36f))
        {
            id = "firebeat", user = "piano.legacy", likes = 230_000, comments = 2, shares = 18_000,
            hint = "ใครจะมานั่งเล่นเปียโนตัวนี้?",
            caption = "เปียโนเก่าที่เป็นมรดกของปู่ อยากให้เขาเล่นเหมือนกับวันวานจัง #BestOST #Thisfireslap",
            pictureLabel = "FIRE BEAT\nnobody plays", solvedLabel = "THIS FIRE SLAPS",
            // The white pianist silhouette on the stool (firebeat.png, image box 39,521 131x249) is the
            // hint. The fire shows up on the burning piano once he plays: take it to This is fine.
            puzzle = new Puzzle { accepts = "pianist", pos = new Vector2(-150, -129), size = new Vector2(170, 280), hint = "stool", consume = true,
                                  noHint = true, reward = "fire", rewardPos = new Vector2(140, 60) },
            thread = new[] { C("grandpa.keys", "6h", "ปู่หายไปไหนน้า... ไปเล่นหนังอยู่หรือเปล่า"), C("Skibidi.Dop", "2h", "#Thisfireslap") },
        },
        new Level("LightOut", new Color(0.02f, 0.02f, 0.03f))
        {
            id = "lightout", user = "dark.mode.th", likes = 66_600, comments = 2, shares = 1_300,
            hint = "มืดจัง ต้องหาไฟฉายมาส่อง",
            caption = "ไม่เห็นอะไรเลยโคตรจะมืดมาก มันเหมือนมีบางอย่างซ่อนหรอ?? #Darkmode #LightOut",
            pictureLabel = "LIGHT OUT\ntoo dark", solvedLabel = "AAAAAH",
            // The white flashlight silhouette at the bottom (lightout.png, image box 213,775 109x257) is
            // the hint. Lit, the ghost wears the empty bucket over the white scribble on its head
            // (lightout_solved.png, image box 155,39 205x201).
            puzzle = new Puzzle { accepts = "flashlight", pos = new Vector2(10, -330), size = new Vector2(240, 400), hint = "flashlight", consume = true,
                                  noHint = true, reward = "bucket_empty", rewardPos = new Vector2(3, 377), rewardSize = new Vector2(212, 210) },
            thread = new[] { C("this.is.fine", "5h", "ไฟฉายบนโต๊ะบ้านฉันยืมไปก่อนได้"), C("mint.cat", "2h", "เปิดไฟหน่อยได้มั้ย 555") },
        },
        new Level("Youtuber", new Color(0.05f, 0.05f, 0.05f))
        {
            id = "youtuber", user = "react.andy", likes = 310_000, comments = 2, shares = 21_000,
            hint = "ครึ่งล่างว่างเปล่า แมวหายไปไหน?",
            caption = "แมวตัวนี้ช่างน่ารักตะมุตะมิเหลือเกิน! แต่ว่ามันหายไปไหนนะ คงอาจเดินซนไปที่อื่นละมั้ง #cat #reaction #awwwww",
            pictureLabel = "REACTION\nthe cat is gone", solvedLabel = "awww!",
            // Evil Larry fills the black half of the short (youtuber.png, image y 463-1031); the hint
            // sits in the part above the caption.
            puzzle = new Puzzle { accepts = "evilLarry", pos = new Vector2(0, -150), size = new Vector2(460, 440), hint = "cat", consume = true,
                                  hintPos = new Vector2(0, -110), hintSize = new Vector2(250, 251) },
            thread = new[] { C("cat.lover", "4h", "เห็นแมวไปโผล่ในคอมเม้นคลิป Dead Internet"), C("Skibidi.Dop", "1h", "awwwwww") },
        },
        new Level("Heaven", new Color(0.84f, 0.89f, 0.94f))
        {
            id = "heaven", user = "made.in.heaven", likes = 140_000, comments = 2, shares = 6_600,
            hint = "ประตูมิติยังไม่เปิด ขาดถังน้ำ",
            caption = "ในเช้าก่อนรุ่งสาง ฉันจะต้องรีบหาถังน้ำเพื่อประกอบพิธีกรรมอันศักดิ์สิทธิ์ เพื่อเปิดประตูแก่ท่านผู้นั้น #Minecraft #AetherPortal #WaterBucket",
            pictureLabel = "สวรรค์ชั้นลวง\nwaiting for water", solvedLabel = "THE PORTAL OPENS",
            // The water goes in the glowstone frame (heaven.png: the sky in it, image x 133-250 beside her hair, y 400-733).
            puzzle = new Puzzle { accepts = "bucket_water", pos = new Vector2(-63, -50), size = new Vector2(220, 340), hint = "portal", consume = true,
                                  hintSize = new Vector2(140, 139) },
            thread = new[] { C("steve.mc", "4h", "ถังน้ำต้องเต็มนะ ถังเปล่าไม่ได้"), C("Skibidi.Dop", "1h", "Made in Heaven!!") },
        },
    };

    static Level[] Level2RightFeeds() => new[]
    {
        new Level("MrBid", new Color(0.35f, 0.55f, 0.30f))
        {
            id = "mrbid", user = "mr.bid", likes = 1_000_000, comments = 2, shares = 99_000,
            hint = "เธออยากกินของหวานอะไรนะ?",
            caption = "วันนี้ฉันกำลังจะเริ่มงดการกินของหวาน เลยคิดจะลองกินกล้วย แต่มันไม่เป็นตาแซ่บเลย หรือว่าไว้ค่อยเริ่มวันอื่นดี.. #Mrบิด #ผมแจกเงินล้านดอลล่า #Feastable",
            pictureLabel = "MR. บิด\nsad banana", solvedLabel = "FEASTABLES!",
            // The banana rests over her mouth as in the team's example (image box 40,508 382x148) and
            // sits on the spot: it has to go before the chocolate can.
            restItems = new[] { new RestItem("banana", new Vector2(-23.5f, -65.5f), new Vector2(382, 166)) },
            puzzle = new Puzzle { accepts = "chocolate", blockedBy = "banana", pos = new Vector2(-23.5f, -65.5f), size = new Vector2(360, 220), hint = "mouth", consume = true,
                                  hintSize = new Vector2(300, 128) },
            thread = new[] { C("sweet.tooth", "3h", "กล้วยไม่ใช่ของหวานนะลุง"), C("Skibidi.Dop", "1h", "Feastables when?") },
        },
        new Level("Cinema", new Color(0.10f, 0.10f, 0.10f))
        {
            id = "cinema", user = "abs.cinema", likes = 1_000_000, comments = 2, shares = 100_000,
            hint = "นักเปียโนในหนังเรื่องนี้คือใคร?",
            caption = "ABSOLUTE CINEMA เป็นหนังเกี่ยวกับนักเปียโนที่ดีที่สุดเลย 100% Rotten Tomato, 10/10 IMDB #AbsCinema #100RttnTomato #10IMDB",
            pictureLabel = "ABSOLUTE CINEMA", solvedLabel = "ABSOLUTE NOTHING",
            // The man is the team's cut-out of this very picture (image box 0,379 508x475), laid exactly
            // over it: taking him away leaves ABSOLUTE NOTHING. He is the pianist Fire Beat needs.
            restItems = new[] { new RestItem("pianist", new Vector2(0, -100.5f), new Vector2(508, 475), onPicture: true) },
            puzzle = new Puzzle { takeToSolve = "pianist" },
            thread = new[] { CI("movie.critic", "3h", "Action Movie ตอนดูหนังเรื่องนี้:", "cinema_pool", 54, "bucket_empty", "bucket_water"),
                             C("Skibidi.Dop", "1h", "Cinema.") },
        },
        new Level("ThisIsFine", new Color(0.95f, 0.75f, 0.30f))
        {
            id = "thisisfine", user = "its.okay", likes = 88_000, comments = 2, shares = 5_500,
            hint = "บ้านนี้หนาวไป ช่วยหาไฟมาเพิ่ม",
            caption = "รู้สึกว่าบ้านหลังนี้ขาดความอบอุ่น ช่วยหาไฟมาเติมหน่อยดิ #Itsokay #Fire",
            pictureLabel = "THIS IS FINE\ntoo cold", solvedLabel = "This is fine.",
            // The flashlight lies on the table (the cloth's top, image y 540+); the fire goes on the
            // chair and floor, where thisisfine_solved.png burns.
            startItems = new[] { ("flashlight", new Vector2(130, -54)) },
            puzzle = new Puzzle { accepts = "fire", pos = new Vector2(-104, -150), size = new Vector2(300, 420), hint = "room", consume = true,
                                  hintPos = new Vector2(-104, -184), hintSize = new Vector2(130, 168) },
            thread = new[] { C("cold.dog", "2h", "หนาวจนขนลุก"), C("Skibidi.Dop", "1h", "ไฟอยู่ที่เปียโนริมทะเลนะ") },
        },
        new Level("DeadInternet", new Color(0.10f, 0.10f, 0.11f))
        {
            id = "deadinternet", user = "the.dead.internet", likes = 2_300, comments = 2, shares = 404,
            hint = "ลองเปิดดูในคอมเม้นท์สิ",
            caption = "หากบอกว่าเน็ตเดี๋ยวนี้มีแต่เมื่อ 10 ปีก่อนคงขำกัน แต่ตอนนี้คงต้องคิดใหม่ มันจะมีคนจริงๆ หรอที่เม้นท์อะไรไม่รู้จับความไม่ได้แบบนี้มา! #deadinternettheory #ai",
            thread = new[] { C("the-dead-internet-theory", "9mo", "Some more videos now... Go and have a look at them!", false, 999, "evilLarry"),
                             C("Deadaccountt0", "1y", "They do not even know what sybau is yet") },
        },
        new Level("Flashbang", new Color(0.91f, 0.93f, 0.95f))
        {
            id = "flashbang", user = "scout.main", likes = 77_000, comments = 2, shares = 3_300,
            hint = "ระวังแสงวาบ!",
            caption = "คำเตือนระวังแสงวาบขณะเล่นหน้าจอโทรศัพท์ #fyp",
            pictureLabel = "FLASHBANG\nout!", solvedLabel = "MY EYES",
            // Gag: every time you scroll to it, 1 s later the whole screen flashes white, its sound
            // (Right_5) plays once from the start and the picture turns to the after one. Silent
            // before that. Not a feed to fix.
            soundOnSolveOnce = true,
            puzzle = new Puzzle { solveOnView = true, replayOnView = true, viewDelay = 1f, flashbang = true, notCounted = true },
            thread = new[] { C("cs.player", "2h", "FLASH OUT!!"), C("mint.cat", "1h", "ตาบอดไปแล้ว") },
        },
    };

    // ---- Level 3 (design slides: Tools/ArtGen/slides, cut by MemeCutterL3.ps1) ----
    // Art: the team's (Tools/ArtGen/ImportArtL3.ps1); MemeCutterL3.ps1's slide cuts were the first pass.
    // Left phone : คลิปหลักฐาน (forced clip, left person), จารย์เอี่ยว F (eiaof: grades the exam)
    // Right phone: คลิปหลักฐาน (forced clip, right person), กูโดนเกรียน (gudon: the student), SakamoAiew
    //   คลิปหลักฐาน: the team's call recording, 10-31 s (StreamingAssets/level3_clip.mp4, the two
    //   people side by side). Both phones start on it, in sync, sound once; nothing scrolls until
    //   it has played to the end. Afterwards it replays whenever a phone scrolls to it (ClipVideo).
    // The exam flow (team sketch 1-5):
    //   1 the exam lies on the student's post (right phone, กูโดนเกรียน)
    //   2 send it to จารย์เอี่ยว (left): drop it on his clipboard
    //   3 he grades it -> the F exam appears in his hand
    //   4 send the F exam back to the student (right)
    //   5 he gets his F (laughing picture)
    //   Sakamoto   : needs 5 snacks (the blue chocolate bar, hidden around Level 3) -> his anime self
    // Snacks (5, all on the left phone so they cross to Sakamoto): on the clip post, in the clip's
    // comments, two on จารย์เอี่ยว's post, in his comments.

    static Level[] Level3LeftFeeds() => new[]
    {
        new Level("Evidence", new Color(0.05f, 0.05f, 0.05f))
        {
            id = "evidence", user = "fun.discord", likes = 12_000, comments = 2, shares = 300,
            hint = "ดูคลิปหลักฐานให้จบก่อน",
            caption = "หลักฐานการขออนุญาตการใช้งานภาพของจารย์เอี่ยว #Discord #IRL",
            forcedClip = true,
            startItems = new[] { ("snack", new Vector2(-200, 40)) },
            thread = new[] { C("ajarn.eiao", "1h", "อนุญาตครับ 555", false, 99, "snack"), C("Skibidi.Dop", "30m", "หลักฐานชัดเจน") },
        },
        new Level("EiaoF", new Color(0.20f, 0.08f, 0.30f))
        {
            id = "eiaof", user = "ajarn.eiao", likes = 6_900, comments = 2, shares = 100,
            hint = "จารย์รอตรวจงานอยู่",
            caption = "วันนี้รอแจก F ให้นักศึกษา #ตรวจงาน #F",
            pictureLabel = "จารย์เอี่ยว\nรอการตรวจ", solvedLabel = "F",
            // Two hidden snacks: top-left in the purple flames, and low on his legs.
            startItems = new[] { ("snack", new Vector2(-196, 330)), ("snack", new Vector2(-40, -220)) },
            // Steps 2-3: the student's exam goes on his clipboard (eiaof.png, image box ~280,262 145x148);
            // he grades it -> the F exam, held up in eiaof_solved.png (paper ~55,230 260x230).
            puzzle = new Puzzle { accepts = "exam", pos = new Vector2(98, 180), size = new Vector2(190, 190), hint = "clipboard", consume = true,
                                  hintSize = new Vector2(100, 144),
                                  reward = "exam_f", rewardPos = new Vector2(-69, 171), rewardSize = new Vector2(200, 252) },
            thread = new[] { C("classmate.01", "2h", "ส่งไปแล้ว รอผลอยู่", false, 3, "snack"), C("i.fun", "1h", "ตรวจให้ผ่านด้วยนะครับ") },
        },
    };

    static Level[] Level3RightFeeds() => new[]
    {
        // The other side of the evidence call: the same clip, the right-hand person.
        new Level("Evidence2", new Color(0.05f, 0.05f, 0.05f))
        {
            id = "evidence2", user = "i.fun", likes = 9_800, comments = 2, shares = 250,
            hint = "ดูคลิปหลักฐานให้จบก่อน",
            caption = "คอลขออนุญาตจารย์เอี่ยวแล้วนะ ใช้ภาพได้ครับ #Discord #IRL",
            forcedClip = true, clipHalf = 1,
            thread = new[] { C("ajarn.eiao", "1h", "อนุญาตครับ 555"), C("Skibidi.Dop", "30m", "คลิปเดียวกันแต่อีกฝั่ง") },
        },
        new Level("GuDon", new Color(0.85f, 0.88f, 0.90f))
        {
            id = "gudon", user = "i.fun", likes = 45_000, comments = 2, shares = 1_200,
            hint = "งานผมได้เกรดอะไรครับ?",
            caption = "เสร็จAssignment อาจารย์เอี่ยว งานนี้ทำเสร็จเร็วมาก #Assignment #Coding101",
            pictureLabel = "กูโดนเกรียน", solvedLabel = "F!",
            // Step 1: his exam lies on the post, low on his right shoulder. Steps 4-5: the F exam comes
            // back and he holds it up, laughing (gudon_solved.png: ImportArtL3.ps1 pastes the F paper
            // low on the left, image box -20,700 261x330, where the hint shows it).
            startItems = new[] { ("exam", new Vector2(150, -250)) },
            puzzle = new Puzzle { accepts = "exam_f", pos = new Vector2(-120, -260), size = new Vector2(340, 440), hint = "him", consume = true,
                                  hintPos = new Vector2(-143.5f, -349), hintSize = new Vector2(261, 330) },
            thread = new[] { C("ajarn.eiao", "1h", "ส่งงานมาให้ตรวจได้เลย"), C("Skibidi.Dop", "30m", "F แน่นอน") },
        },
        new Level("Sakamoto", new Color(0.60f, 0.75f, 0.80f))
        {
            id = "sakamoto", user = "eiao.archive", likes = 50_000, comments = 2, shares = 2_000,
            hint = "หาขนมมาให้ครบ 5 ชิ้น",
            caption = "ภาพร่างเก่าของ จารย์เอี่ยว #Darkmode #Light Out",
            pictureLabel = "REAL LIFE", solvedLabel = "Anime",
            // Five snacks, each eaten on drop (count on the spot); the fifth turns him back.
            // Before: real life in the FRY shirt (sakamoto.png); after: the anime self with cup noodles.
            puzzle = new Puzzle { accepts = "snack", needed = 5, pos = new Vector2(0, 40), size = new Vector2(300, 320), hint = "snacks", consume = true,
                                  hintPos = new Vector2(0, -60), hintSize = new Vector2(200, 85) },
            thread = new[] { C("sakamoto.fan", "3h", "ขนมซ่อนอยู่หลายที่เลยนะ ลองหาดู"), C("Skibidi.Dop", "1h", "ร่างเก่าโคตรเท่") },
        },
    };

    // Plain prototype (Tools > Build Phone Scene)
    static Level[] LeftLevels() => new[]
    {
        new Level("Level1", new Color(0.55f, 0.8f, 0.95f), ("Ball", new Color(1f, 0.4f, 0.3f)), ("Key", new Color(1f, 0.85f, 0.2f)))
        {
            user = "chef_tony", caption = "Found a key on the beach today. Whose is it?",
            likes = 500_000, comments = 12, shares = 4563,
            thread = new[] { C("Skibidi.Dop", "2d", "So cool!", false, 3), C("Skibidi.Dop", "2d", "So cool!", true, 1), C("mint.cat", "1d", "That key opens something...") },
        },
        new Level("Level2", new Color(0.6f, 0.9f, 0.6f), ("Leaf", new Color(0.2f, 0.6f, 0.2f)), ("Rock", new Color(0.5f, 0.5f, 0.5f)))
        {
            user = "garden.gram", caption = "Morning walk in the garden", likes = 12_400, comments = 3, shares = 210,
            thread = new[] { C("leafy", "5h", "Beautiful!"), C("rock_fan", "3h", "Nice rock", true) },
        },
        new Level("Level3", new Color(0.3f, 0.3f, 0.5f), ("Moon", new Color(1f, 1f, 0.8f)))
        {
            user = "night.owl", caption = "The moon looks close tonight", likes = 87_000, comments = 2, shares = 1200,
            thread = new[] { C("star.gazer", "1h", "Can I borrow it?", false, 8) },
        },
    };

    static Level[] RightLevels() => new[]
    {
        new Level("Level1", new Color(0.95f, 0.75f, 0.6f), ("Cup", new Color(0.6f, 0.4f, 0.9f)), ("Book", new Color(0.3f, 0.5f, 0.9f)))
        {
            user = "cozy.reads", caption = "Locked diary... need a key", likes = 3_200, comments = 4, shares = 56,
            thread = new[] { C("Skibidi.Dop", "2d", "So cool!"), C("bookworm", "1d", "Check the other feed", true, 2) },
        },
        new Level("Level2", new Color(0.95f, 0.9f, 0.6f), ("Star", new Color(1f, 0.6f, 0.9f)))
        {
            user = "sunny.day", caption = "Missing something round to play with", likes = 940, comments = 1, shares = 12,
            thread = new[] { C("kid.k", "4h", "A ball would be fun!") },
        },
        new Level("Level3", new Color(0.9f, 0.6f, 0.7f), ("Box", new Color(0.6f, 0.4f, 0.2f)), ("Gem", new Color(0.2f, 0.9f, 0.9f)))
        {
            user = "treasure.hunt", caption = "The box only opens at night", likes = 1_250_000, comments = 3, shares = 9800,
            thread = new[] { C("night.owl", "2h", "Moonlight?", false, 40), C("Skibidi.Dop", "1h", "So cool!", true) },
        },
    };

    // ------------------------------------------------------------------ art direction: depth + line VFX

    // Hard drop shadow: #004E7C at 25 %, offset (+16, -16), no blur.
    static readonly Color ShadowColor = new Color(0f, 0.306f, 0.486f, 0.25f);
    static readonly Vector2 ShadowOffset = new Vector2(16f, -16f);
    const string LineFxDir = "Assets/Art/FX/Line/";

    static void HardShadow(Image img, int side)
    {
        if (!img || !img.sprite || img.GetComponent<Shadow>()) return;
        var sh = img.gameObject.AddComponent<Shadow>();
        sh.effectColor = ShadowColor;
        sh.effectDistance = new Vector2(side < 0 ? ShadowOffset.x : -ShadowOffset.x, ShadowOffset.y);
        sh.useGraphicAlpha = true;
    }

    /// <summary>Line-art boil frames from Tools/ArtGen/linefx.mjs, kind-major (kind * 3 + frame).</summary>
    static Sprite[] LineFxSprites()
    {
        var kinds = (LineFx.Kind[])System.Enum.GetValues(typeof(LineFx.Kind));
        var list = new Sprite[kinds.Length * LineFx.Frames];
        int missing = 0;
        foreach (var k in kinds)
            for (int f = 0; f < LineFx.Frames; f++)
            {
                var sp = ArtSprite(LineFxDir + k + "_" + f + ".png");
                if (!sp) missing++;
                list[(int)k * LineFx.Frames + f] = sp;
            }
        if (missing > 0) Debug.LogWarning($"LineFx: {missing} frames missing in {LineFxDir} (run: node Tools/ArtGen/linefx.mjs assets)");
        return list;
    }

    /// <summary>"Interface game" set: BgBedroom.png fills the canvas (= its 1920 x 1080 frame), behind everything.</summary>
    static void MakeRoom(Transform canvas)
    {
        Camera.main.backgroundColor = Color.black;
        var bg = Stretch("BgBedroom", canvas);
        var bi = bg.gameObject.AddComponent<Image>();
        bi.sprite = InterfaceArt.Get("BgBedroom");
        bi.raycastTarget = false;
        bg.SetAsFirstSibling();
    }

    /// <summary>Full-canvas halftone dots at 6 %, scrolling slowly (first child: behind everything).</summary>
    static void MakeBackgroundPattern(Transform canvas)
    {
        const string path = LineFxDir + "Halftone.png";
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogWarning("Background pattern missing: " + path); return; }
        if (ti.wrapMode != TextureWrapMode.Repeat || ti.mipmapEnabled || ti.textureType != TextureImporterType.Default)
        {
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }
        var bg = Stretch("BackgroundPattern", canvas);
        bg.SetAsFirstSibling();
        var raw = bg.gameObject.AddComponent<RawImage>();
        raw.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        raw.color = new Color(1f, 1f, 1f, 0.06f);
        raw.raycastTarget = false;
        var scroll = bg.gameObject.AddComponent<ScrollingPattern>();
        scroll.tile = 48f;
    }

    // ------------------------------------------------------------------ scene and phone

    /// <param name="cameraCanvas">Screen Space - Camera (needed for post-processing on the UI);
    /// otherwise Screen Space - Overlay, which post-processing never touches.</param>
    static UnityEngine.SceneManagement.Scene NewScene(out Transform canvas, Vector2 referenceResolution, bool cameraCanvas = false)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var cam = Camera.main;
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.13f, 0.17f);

        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        var canvasGO = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var c = canvasGO.GetComponent<Canvas>();
        if (cameraCanvas)
        {
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = cam;
            c.planeDistance = 10f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }
        else c.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = referenceResolution;
        scaler.matchWidthOrHeight = 0.5f;
        canvas = canvasGO.transform;
        return scene;
    }

    /// <param name="art">null builds the plain prototype pages; otherwise feed pages with UI.</param>
    static PhoneScreen MakePhone(Transform canvas, string name, float x, Level[] levels, Art art)
    {
        var body = NewUI(name, canvas, new Vector2(x, phoneY),
            art == null ? ScreenSize + new Vector2(40, 80) : InterfaceArt.Present ? InterfaceArt.BodySize : HandArt.PhoneSize);
        var bodyImg = body.gameObject.AddComponent<Image>();
        bodyImg.color = new Color(0.05f, 0.05f, 0.06f);
        if (art != null)
        {
            // The PhoneFrame overlay (added last) draws the body, rounded glass corners and island.
            bodyImg.color = Color.clear;
            bodyImg.raycastTarget = false;
        }

        // Screen: masks the pages and handles reel swiping
        var screen = NewUI("Screen", body, Vector2.zero, ScreenSize);
        var screenImg = screen.gameObject.AddComponent<Image>();
        screenImg.color = Color.black;
        StencilClip.Use(screen.gameObject);                  // stencil mask: clips right when the phone tilts
        var phone = screen.gameObject.AddComponent<PhoneScreen>();

        var content = NewUI("Content", screen, Vector2.zero, ScreenSize);
        phone.content = content;
        phone.loop = true;                                   // infinite reel: A -> B -> C -> A ... both ways

        if (art != null) body.gameObject.AddComponent<PhoneShake>();     // "haptic" shake (visual only)
        CommentSheet sheet = art != null ? MakeCommentSheet(screen, phone, art) : null;

        for (int l = 0; l < levels.Length; l++)
        {
            var page = NewUI(levels[l].name, content, new Vector2(0, -l * ScreenSize.y), ScreenSize);
            if (art == null) SimplePage(page, levels[l]);
            else FeedPage(page, levels[l], art, sheet);
        }

        // Reels top bar over the pages, then the comment sheet over everything.
        if (art != null) MakeReelsChrome(screen, art);
        if (sheet) sheet.transform.SetAsLastSibling();

        if (art != null)
        {
            // Behind everything in the body: hard drop shadow of the phone. (The screen glow is not here:
            // an alpha-blended one laid grey stripes over the black fingers. ScreenGlow is additive and
            // sits over the thumb instead.)
            bool photo = InterfaceArt.Present;
            var box = photo ? new Rect(InterfaceArt.FrameCentre - InterfaceArt.FrameSize / 2, InterfaceArt.FrameSize) : HandArt.FrameBox;
            if (!photo)                                 // Phone.png is used as delivered: no added shadow
            {
                var shadow = NewUI("HardShadow", body, box.center + ShadowOffset, box.size - new Vector2(28, 28));
                var si = shadow.gameObject.AddComponent<Image>();
                Rounded(si, art, 70);
                si.color = ShadowColor;
                si.raycastTarget = false;
                shadow.SetAsFirstSibling();
            }

            // Frame on top of the glass: rounds the screen corners and adds the sticker edge.
            var frame = NewUI("Frame", body, box.center, box.size);
            var fi = frame.gameObject.AddComponent<Image>();
            fi.sprite = photo ? InterfaceArt.Get("Phone") : HandArt.PhoneFrame;
            fi.raycastTarget = false;
            return phone;
        }

        var notch = NewUI("Notch", body, new Vector2(0, ScreenSize.y / 2 + 20), new Vector2(120, 16));
        notch.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.2f, 0.22f);
        return phone;
    }

    static void SimplePage(RectTransform page, Level lv)
    {
        page.gameObject.AddComponent<Image>().color = lv.picture; // assign this level's picture here
        MakeItems(page, lv);
    }

    static void MakeItems(RectTransform parent, Level lv)
    {
        for (int i = 0; i < lv.items.Length; i++)
        {
            var (itemName, c) = lv.items[i];
            var item = NewUI(itemName, parent, new Vector2(-100 + i * 200, -150 + i * 200), new Vector2(96, 96));
            item.gameObject.AddComponent<Image>().color = c; // assign item sprite here
            item.gameObject.AddComponent<DraggableItem>();
        }
    }

    // ------------------------------------------------------------------ feed page

    /// Layers, back to front: Picture -> ItemLayer -> Scrim -> Overlay (info block + action column).
    static void FeedPage(RectTransform page, Level lv, Art art, CommentSheet sheet)
    {
        var post = page.gameObject.AddComponent<FeedPost>();
        // Sounds: Assets/Audio/Feeds/<id>_before.ogg / <id>_after.ogg (Tools/ArtGen/ImportSound.ps1).
        if (lv.id != null)
        {
            var sound = page.gameObject.AddComponent<PostSound>();
            sound.before = AssetDatabase.LoadAssetAtPath<AudioClip>(FeedAudioDir + lv.id + "_before.ogg");
            sound.after = AssetDatabase.LoadAssetAtPath<AudioClip>(FeedAudioDir + lv.id + "_after.ogg");
            // Silent until solved, then its sound once (Flashbang: the bang with the white-out).
            if (lv.soundOnSolveOnce)
            {
                if (!sound.after) sound.after = sound.before;
                sound.before = null;
                sound.loop = false;
            }
        }
        post.username = lv.user;
        post.hintText = lv.hint;
        post.caption = lv.caption;
        post.commentCount = lv.comments;
        post.comments = lv.thread.ToList();
        post.sheet = sheet;

        // 1. Picture (primary, full bleed). Clicks on it bubble to FeedPost for double-tap like.
        //    Final art: Assets/Art/Feeds/<id>.png (and <id>_solved.png); until then a labelled colour.
        var picture = Stretch("Picture", page);
        var pictureImg = picture.gameObject.AddComponent<Image>();
        var pictureArt = lv.id != null ? ArtSprite(FeedArtDir + lv.id + ".png") : null;
        Text pictureLabel = null;
        // Slow "video" zoom pivots on the puzzle spot, so the spot stays put on the picture.
        var focus = lv.puzzle != null && !lv.puzzle.likeSlot ? lv.puzzle.pos : Vector2.zero;
        picture.pivot = new Vector2(0.5f + focus.x / ScreenSize.x, 0.5f + focus.y / ScreenSize.y);
        picture.offsetMin = picture.offsetMax = Vector2.zero;
        if (pictureArt) { pictureImg.sprite = pictureArt; pictureImg.preserveAspect = false; }
        else
        {
            pictureImg.color = lv.picture;
            if (!string.IsNullOrEmpty(lv.pictureLabel))
            {
                var lbl = Place(NewUI("PlaceholderLabel", picture, Vector2.zero, Vector2.zero),
                    new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -56), new Vector2(-64, 120));
                pictureLabel = MakeText(lbl, lv.pictureLabel, 26, new Color(1, 1, 1, 0.75f), art.font, TextAnchor.UpperCenter);
                pictureLabel.fontStyle = FontStyle.Bold;
                var dark = lv.picture.grayscale > 0.6f;
                if (dark) pictureLabel.color = new Color(0, 0, 0, 0.6f);
            }
        }

        // Text on the picture (BREAKING NEWS, VS, ...): part of the "video", zooms with it.
        var solvedDecals = new List<GameObject>();
        foreach (var d in lv.decals)
        {
            var go = MakeDecal(picture, d, art);
            if (d.solvedOnly) { solvedDecals.Add(go); go.SetActive(false); }
        }

        // 2. Items
        var items = Stretch("ItemLayer", page);
        post.itemLayer = items;
        if (lv.id == null) MakeItems(items, lv);
        var started = new Dictionary<string, DraggableItem>();
        foreach (var (itemId, pos) in lv.startItems)
        {
            var it = ItemCatalog.Create(catalog.Get(itemId), items, art.font, art.circle);
            ((RectTransform)it.transform).anchoredPosition = pos;
            started[itemId] = it;
        }
        foreach (var r in lv.restItems)
        {
            var it = ItemCatalog.Create(catalog.Get(r.id), r.onPicture ? picture : items, art.font, art.circle);
            var rt = (RectTransform)it.transform;
            rt.anchoredPosition = r.pos;
            it.carrySize = rt.sizeDelta;                     // the catalog size, once picked up
            rt.sizeDelta = r.size;
            if (r.onPicture && it.visual) it.visual.hideRestShadow = true;
            started[r.id] = it;
        }
        if (lv.puzzle != null)
        {
            MakePuzzle(page, items, lv, art, post, pictureImg, pictureLabel, started);
            page.GetComponent<FeedPuzzle>().showOnSolve = solvedDecals.ToArray();
        }
        if (lv.forcedClip)
        {
            var fc = page.gameObject.AddComponent<ForcedClip>();
            fc.font = art.fontBold;
            // The clip plays over the picture (its poster frame): this phone's half of the
            // side-by-side video (StreamingAssets/level3_clip.mp4).
            var vid = Stretch("ClipVideo", picture);
            var raw = vid.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.uvRect = new Rect(lv.clipHalf * 0.5f, 0f, 0.5f, 1f);
            raw.enabled = false;
            fc.screen = raw;
        }

        // 3. Bottom scrim keeps white text readable on any picture.
        var scrim = Place(NewUI("Scrim", page, Vector2.zero, Vector2.zero),
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, L.ScrimHeight));
        var scrimImg = scrim.gameObject.AddComponent<Image>();
        scrimImg.sprite = art.scrim; scrimImg.raycastTarget = false;

        // 4. Overlay
        var overlay = Stretch("Overlay", page);

        var bigHeart = NewUI("BigHeart", overlay, new Vector2(0, 32), new Vector2(120, 120));
        var bh = bigHeart.gameObject.AddComponent<Image>();
        bh.sprite = art.heartFilled; bh.color = new Color(1, 1, 1, 0); bh.raycastTarget = false;
        post.bigHeart = bh;

        MakeActionColumn(overlay, lv, art, post);
        var marquee = MakeInfoBlock(overlay, lv, art);

        // Hero: the like button is missing until the heart is dropped on its empty slot.
        if (lv.puzzle != null && lv.puzzle.likeSlot) MakeLikeSlot(page, lv, art, post);

        // Reel playback: audio disc, progress bar, slow zoom, scrolling audio line.
        var disc = Place(NewUI("AudioDisc", overlay, Vector2.zero, Vector2.zero),
            new Vector2(1, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f),
            new Vector2(-(L.Margin + L.ActionColumnWidth / 2f), L.Margin + 24), new Vector2(40, 40));
        var di = disc.gameObject.AddComponent<Image>();
        di.sprite = art.avatar; di.raycastTarget = false;
        var track = Place(NewUI("Progress", page, Vector2.zero, Vector2.zero),
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(-48, 3));
        var ti = track.gameObject.AddComponent<Image>();
        ti.color = new Color(1, 1, 1, 0.25f); ti.raycastTarget = false;
        var fill = NewUI("Fill", track, Vector2.zero, Vector2.zero);
        fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1); fill.pivot = new Vector2(0, 0.5f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        var fi = fill.gameObject.AddComponent<Image>();
        fi.color = Color.white; fi.raycastTarget = false;

        var reel = page.gameObject.AddComponent<ReelPlayback>();
        reel.phone = page.GetComponentInParent<PhoneScreen>();
        reel.picture = picture;
        reel.progressFill = fill;
        reel.marquee = marquee;
        reel.disc = disc;
        // Overlay pieces that pop in one after another when the post comes into view.
        var order = new List<RectTransform>();
        foreach (var path in new[] { "InfoBlock/AvatarRow/Avatar", "InfoBlock/AvatarRow/Username", "InfoBlock/AvatarRow/Follow",
                                     "InfoBlock/Caption", "InfoBlock/Audio" })
            if (overlay.Find(path) is RectTransform r) order.Add(r);
        if (overlay.Find("ActionColumn") is RectTransform col)
            foreach (RectTransform c in col) order.Add(c);
        order.Add(disc);
        reel.stagger = order.ToArray();
    }

    class Decal
    {
        public string text; public Vector2 pos; public float width = 300; public int size = 20;
        public Color color = Color.white; public Color? bg; public float rot; public bool bold = true;
        public bool outline; public bool solvedOnly;
    }

    static Decal T(string text, float x, float y, int size, float width = 300) =>
        new Decal { text = text, pos = new Vector2(x, y), size = size, width = width };

    // Bold graphic label on the picture, optionally on a colour block and tilted.
    static GameObject MakeDecal(RectTransform picture, Decal d, Art art)
    {
        var rt = NewUI("Decal", picture, d.pos, new Vector2(d.width, d.size * 1.6f * (d.text.Split('\n').Length)));
        rt.localRotation = Quaternion.Euler(0, 0, d.rot);
        if (d.bg.HasValue)
        {
            var bgImg = rt.gameObject.AddComponent<Image>();
            bgImg.color = d.bg.Value; bgImg.raycastTarget = false;
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = Color.white; o.effectDistance = new Vector2(3, -3);
        }
        var t = MakeText(Stretch("Text", rt), d.text, d.size, d.color, art.font, TextAnchor.MiddleCenter);
        if (d.bold) t.fontStyle = FontStyle.Bold;
        if (d.outline)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.06f, 0.06f, 0.07f); o.effectDistance = new Vector2(3, -3);
        }
        return rt.gameObject;
    }

    // Reels top bar, fixed over the feed: status line, "Reals", camera. Never blocks swipes.
    static void MakeReelsChrome(RectTransform screen, Art art)
    {
        var chrome = Stretch("ReelsChrome", screen);
        var topScrim = Place(NewUI("TopScrim", chrome, Vector2.zero, Vector2.zero),
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -80), new Vector2(0, 160));
        topScrim.localRotation = Quaternion.Euler(0, 0, 180);
        var ts = topScrim.gameObject.AddComponent<Image>();
        ts.sprite = art.scrim; ts.raycastTarget = false;

        var time = Place(NewUI("Time", chrome, Vector2.zero, Vector2.zero),
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(32, -24), new Vector2(80, 20));
        MakeText(time, "9:41", 15, Color.white, art.font, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
        time.gameObject.AddComponent<StatusClock>();
        var net = Place(NewUI("Network", chrome, Vector2.zero, Vector2.zero),
            new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-64, -24), new Vector2(40, 20));
        MakeText(net, "5G", 13, Color.white, art.font, TextAnchor.MiddleRight).fontStyle = FontStyle.Bold;
        var bat = Place(NewUI("Battery", chrome, Vector2.zero, Vector2.zero),
            new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-30, -24), new Vector2(26, 12));
        var bi = bat.gameObject.AddComponent<Image>(); bi.color = Color.white; bi.raycastTarget = false;
        Rounded(bi, art, 3);

        var title = Place(NewUI("Title", chrome, Vector2.zero, Vector2.zero),
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(L.Margin, -68), new Vector2(200, 32));
        var tt = MakeText(title, "Reals", 30, Color.white, art.font, TextAnchor.MiddleLeft);   // the game's own spelling
        tt.fontStyle = FontStyle.Bold;
        SoftShadow(tt.gameObject);
        var cam = Place(NewUI("Camera", chrome, Vector2.zero, Vector2.zero),
            new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-L.Margin, -68), new Vector2(30, 30));
        var ci = cam.gameObject.AddComponent<Image>();
        ci.sprite = art.camera; ci.raycastTarget = false;
        SoftShadow(cam.gameObject);
        foreach (var g in chrome.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
    }

    // ------------------------------------------------------------------ feed puzzles

    static void MakePuzzle(RectTransform page, RectTransform items, Level lv, Art art, FeedPost post, Image picture, Text pictureLabel,
                           Dictionary<string, DraggableItem> started)
    {
        var p = lv.puzzle;
        var puzzle = page.gameObject.AddComponent<FeedPuzzle>();
        puzzle.feedId = lv.id;
        puzzle.picture = picture;
        puzzle.solvedPicture = ArtSprite(FeedArtDir + lv.id + "_solved.png");
        puzzle.pictureLabel = pictureLabel;
        puzzle.solvedLabel = lv.solvedLabel;
        puzzle.burstSprite = art.burst;

        puzzle.flashbang = p.flashbang;
        puzzle.solveOnView = p.solveOnView;
        puzzle.replayOnView = p.replayOnView;
        if (p.viewDelay > 0f) puzzle.viewDelay = p.viewDelay;
        puzzle.countsForProgress = !p.notCounted;
        if (p.takeToSolve != null && started.TryGetValue(p.takeToSolve, out var taken)) puzzle.solveWhenTaken = taken;

        if (!p.likeSlot && p.accepts != null)
        {
            // The spot on the picture (silhouette / hand / face).
            var spot = NewUI("DropSpot_" + p.accepts, items, p.pos, p.size);
            spot.SetAsFirstSibling();                                   // under loose items
            var target = spot.gameObject.AddComponent<DropTarget>();
            target.accepts = p.accepts;
            target.consume = p.consume;
            if (p.blockedBy != null && started.TryGetValue(p.blockedBy, out var blocker)) target.blockedBy = blocker;
            if (!p.noHint) target.hint = MakeSpotHint(spot, p, art).gameObject;
            target.needed = Mathf.Max(1, p.needed);
            if (p.needed > 1 && target.hint)
            {
                // "0/5" under the shape; hidden with the hint once the last one is in.
                var count = Place(NewUI("Count", target.hint.transform, Vector2.zero, Vector2.zero),
                    new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, -36), new Vector2(160, 44));
                var ct = MakeText(count, "0/" + p.needed, 30, Color.white, art.font, TextAnchor.MiddleCenter);
                ct.fontStyle = FontStyle.Bold;
                var o = ct.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0, 0, 0, 0.8f); o.effectDistance = new Vector2(2, -2);
                target.counter = ct;
            }
            puzzle.target = target;
        }

        if (!string.IsNullOrEmpty(p.reward))
        {
            bool worn = p.rewardSize != Vector2.zero;
            var reward = ItemCatalog.Create(catalog.Get(p.reward), worn ? picture.rectTransform : items, art.font, art.circle);
            var rrt = (RectTransform)reward.transform;
            rrt.anchoredPosition = p.rewardPos;
            if (worn)
            {
                reward.carrySize = rrt.sizeDelta;                 // the catalog size, once picked up
                rrt.sizeDelta = p.rewardSize;
                rrt.localRotation = Quaternion.Euler(0, 0, p.rewardRot);
                if (reward.visual) reward.visual.hideRestShadow = true;
            }
            puzzle.reward = rrt;
            reward.gameObject.SetActive(false);
        }
    }

    // Placeholder look of an empty spot: a black silhouette (Brain Rot) or a dashed-looking zone.
    static RectTransform MakeSpotHint(RectTransform spot, Puzzle p, Art art)
    {
        var hint = Stretch("Hint", spot);
        var img = hint.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        img.sprite = art.circle; img.type = Image.Type.Sliced;
        if (p.silhouette)
        {
            img.color = new Color(0.02f, 0.02f, 0.02f, 0.95f);
            img.pixelsPerUnitMultiplier = 31f / 60f;
            var shape = ArtSprite(FeedArtDir + "brainrot_silhouette.png");
            if (shape) { img.sprite = shape; img.type = Image.Type.Simple; img.preserveAspect = true; img.color = Color.white; }
            // Across the middle of the shape (its bottom sits behind the caption on a tall spot).
            var stamp = Place(NewUI("Missing", hint, Vector2.zero, Vector2.zero),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(220, 56));
            stamp.localRotation = Quaternion.Euler(0, 0, 18);
            var t = MakeText(stamp, "MISSING", 34, new Color(0.9f, 0.1f, 0.15f, 0.9f), art.font, TextAnchor.MiddleCenter);
            t.fontStyle = FontStyle.Bold;
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.9f, 0.1f, 0.15f, 0.9f); o.effectDistance = new Vector2(2, -2);
        }
        else if (ArtSprite(ItemArtDir + "Shapes/" + p.accepts + ".png") is Sprite shape)
        {
            // The shape of the item that belongs here (white silhouette, made by
            // Tools/ArtGen/MakeHintShapes.ps1), at the size the player carries it.
            // A soft dark copy behind keeps it visible on white pictures too.
            img.enabled = false;
            var def = catalog.Get(p.accepts);
            Vector2 size = p.hintSize != Vector2.zero ? p.hintSize : def != null ? def.size : p.size;
            Vector2 at = p.hintPos != Vector2.zero ? p.hintPos - p.pos : Vector2.zero;   // spot-local
            var back = NewUI("Edge", hint, at + new Vector2(2, -2), size * 1.06f);
            var bi = back.gameObject.AddComponent<Image>();
            bi.sprite = shape; bi.preserveAspect = true; bi.raycastTarget = false;
            bi.color = new Color(0, 0, 0, 0.35f);
            var fill = NewUI("Shape", hint, at, size);
            var fi = fill.gameObject.AddComponent<Image>();
            fi.sprite = shape; fi.preserveAspect = true; fi.raycastTarget = false;
            fi.color = new Color(1, 1, 1, 0.6f);
            hint.gameObject.AddComponent<HintPulse>();
        }
        else
        {
            // A soft glowing ring: says "something goes here" without spelling it out.
            img.color = new Color(1, 1, 1, 0.14f);
            img.pixelsPerUnitMultiplier = 31f / 60f;
            var o = hint.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(1, 1, 1, 0.55f); o.effectDistance = new Vector2(2, -2);
            hint.gameObject.AddComponent<HintPulse>();
        }
        return hint;
    }

    // Hero: an empty like slot ("???") takes the like button's place in the action column.
    static void MakeLikeSlot(RectTransform page, Level lv, Art art, FeedPost post)
    {
        var puzzle = page.GetComponent<FeedPuzzle>();
        var likeRoot = post.like.gameObject;
        var col = likeRoot.transform.parent;

        var slot = NewUI("HeartSlot", col, Vector2.zero, Vector2.zero);
        slot.SetSiblingIndex(likeRoot.transform.GetSiblingIndex());
        Fixed(slot, L.ActionColumnWidth, L.ActionGroupHeight);
        var hit = slot.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        var hint = Stretch("Hint", slot);
        var t = MakeText(hint, "???", 22, L.LikeRed, art.font, TextAnchor.MiddleCenter);
        t.fontStyle = FontStyle.Bold;
        SoftShadow(t.gameObject);

        var target = slot.gameObject.AddComponent<DropTarget>();
        target.accepts = lv.puzzle.accepts;
        target.consume = true;                 // the heart turns into the like button
        target.hint = hint.gameObject;

        puzzle.target = target;
        puzzle.needsLike = true;
        puzzle.like = post.like;
        puzzle.showOnDrop = new[] { likeRoot };
        puzzle.hideOnDrop = new[] { slot.gameObject };
        likeRoot.SetActive(false);
    }

    // Top-centre counter and the level-clear banner.
    static void MakeLevelProgress(Transform canvas, Art art)
    {
        var progress = canvas.gameObject.AddComponent<LevelProgress>();

        var pill = Place(NewUI("FeedsCounter", canvas, Vector2.zero, Vector2.zero),
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(206, 44));   // fits between the phones
        var pi = pill.gameObject.AddComponent<Image>();
        pi.color = new Color(0.06f, 0.06f, 0.07f); pi.raycastTarget = false;
        Rounded(pi, art, 22);
        var po = pill.gameObject.AddComponent<Outline>();
        po.effectColor = Color.white; po.effectDistance = new Vector2(3, -3);
        var pt = MakeText(Stretch("Label", pill), "0/5 feeds fixed", 22, Color.white, art.font, TextAnchor.MiddleCenter);
        pt.fontStyle = FontStyle.Bold;
        progress.counter = pt;

        var banner = NewUI("LevelClear", canvas, Vector2.zero, new Vector2(640, 220));
        var bi = banner.gameObject.AddComponent<Image>();
        bi.color = new Color(0.06f, 0.06f, 0.07f); bi.raycastTarget = false;
        Rounded(bi, art, 32);
        var bo = banner.gameObject.AddComponent<Outline>();
        bo.effectColor = Color.white; bo.effectDistance = new Vector2(6, -6);
        var title = Place(NewUI("Title", banner, Vector2.zero, Vector2.zero),
            new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 24), new Vector2(-48, 72));
        var tt = MakeText(title, "ALL FEEDS FIXED!", 52, Color.white, art.font, TextAnchor.MiddleCenter);
        tt.fontStyle = FontStyle.Bold;
        var sub = Place(NewUI("Sub", banner, Vector2.zero, Vector2.zero),
            new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -44), new Vector2(-48, 40));
        MakeText(sub, "#TripleT #fyp", 22, new Color(1, 1, 1, 0.7f), art.font, TextAnchor.MiddleCenter);
        progress.clearBanner = banner;
    }

    // Right action column: 48 wide, 16 from the right edge, bottom 96 above the screen bottom.
    static void MakeActionColumn(RectTransform overlay, Level lv, Art art, FeedPost post)
    {
        float h = 3 * L.ActionGroupHeight + 2 * L.ActionSpacing;
        var col = Place(NewUI("ActionColumn", overlay, Vector2.zero, Vector2.zero),
            new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0),
            new Vector2(-L.Margin, L.ActionColumnBottom), new Vector2(L.ActionColumnWidth, h));
        var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = L.ActionSpacing;
        v.childAlignment = TextAnchor.LowerCenter;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = v.childForceExpandHeight = false;

        // Like
        var (likeRoot, likeIcon, likeCount) = ActionGroup(col, "Like", art.heartOutline, art);
        var like = likeRoot.gameObject.AddComponent<LikeButton>();
        like.icon = likeIcon; like.offSprite = art.heartOutline; like.onSprite = art.heartFilled;
        like.offColor = Color.white; like.onColor = L.LikeRed;
        like.countLabel = likeCount; like.count = lv.likes;
        likeCount.text = L.FormatCount(lv.likes);
        post.like = like;

        // Comment
        var (commentRoot, _, commentCount) = ActionGroup(col, "Comment", art.comment, art);
        var btn = commentRoot.gameObject.AddComponent<Button>();
        btn.targetGraphic = commentRoot.GetComponent<Image>();
        btn.transition = Selectable.Transition.None;
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
        commentCount.text = L.FormatCount(lv.comments);
        post.commentButton = btn;
        post.commentCountLabel = commentCount;

        // Share (display only)
        var (_, _, shareCount) = ActionGroup(col, "Share", art.share, art);
        shareCount.text = L.FormatCount(lv.shares);
    }

    // One 48x56 action: icon 32 at the top, 4 gap, count 16, 4 bottom padding.
    static (RectTransform, Image, Text) ActionGroup(RectTransform col, string name, Sprite icon, Art art)
    {
        var root = NewUI(name, col, Vector2.zero, Vector2.zero);
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;                              // whole group is the tap target
        Fixed(root, L.ActionColumnWidth, L.ActionGroupHeight);

        var ic = Place(NewUI("Icon", root, Vector2.zero, Vector2.zero),
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f),
            new Vector2(0, -L.ActionIcon / 2f), new Vector2(L.ActionIcon, L.ActionIcon));
        var img = ic.gameObject.AddComponent<Image>();
        img.sprite = icon; img.raycastTarget = false;
        SoftShadow(img.gameObject);

        var label = Place(NewUI("Count", root, Vector2.zero, Vector2.zero),
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            new Vector2(0, L.Half), new Vector2(0, L.CountHeight));
        var t = MakeText(label, "", L.TypeCount, L.TextSecondary, art.font, TextAnchor.MiddleCenter);
        SoftShadow(t.gameObject);
        return (root, img, t);
    }

    // Bottom info block: 16 margins, 88 tall; avatar row (32) then caption.
    static RectTransform MakeInfoBlock(RectTransform overlay, Level lv, Art art)
    {
        // Translucent black panel behind the text: keeps it readable on any picture colour.
        // Extends one grid unit past the text on every side; clicks pass through to the post.
        var panel = NewUI("InfoPanel", overlay, Vector2.zero, Vector2.zero);
        panel.anchorMin = new Vector2(0, 0); panel.anchorMax = new Vector2(1, 0); panel.pivot = new Vector2(0, 0);
        panel.offsetMin = new Vector2(L.Margin - L.Unit, L.Margin - L.Unit);
        panel.offsetMax = new Vector2(-(L.Margin + L.ActionColumnWidth + L.Gutter) + L.Unit, L.Margin + L.InfoHeight + L.Unit);
        var pi = panel.gameObject.AddComponent<Image>();
        pi.color = L.TextPanel;
        pi.raycastTarget = false;
        Rounded(pi, art, 16);

        var info = NewUI("InfoBlock", overlay, Vector2.zero, Vector2.zero);
        info.anchorMin = new Vector2(0, 0); info.anchorMax = new Vector2(1, 0); info.pivot = new Vector2(0, 0);
        info.offsetMin = new Vector2(L.Margin, L.Margin);
        info.offsetMax = new Vector2(-(L.Margin + L.ActionColumnWidth + L.Gutter), L.Margin + L.InfoHeight);

        var row = NewUI("AvatarRow", info, Vector2.zero, Vector2.zero);
        row.anchorMin = new Vector2(0, 1); row.anchorMax = new Vector2(1, 1); row.pivot = new Vector2(0, 1);
        row.offsetMin = new Vector2(0, -L.AvatarSize); row.offsetMax = Vector2.zero;
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = L.Gutter;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;

        var avatar = NewUI("Avatar", row, Vector2.zero, Vector2.zero);
        var ai = avatar.gameObject.AddComponent<Image>();
        ai.sprite = art.avatar; ai.raycastTarget = false;
        Fixed(avatar, L.AvatarSize, L.AvatarSize);

        var user = NewUI("Username", row, Vector2.zero, Vector2.zero);
        var ut = MakeText(user, lv.user, L.TypeUsername, L.TextPrimary, art.font, TextAnchor.MiddleLeft);
        ut.fontStyle = FontStyle.Bold;
        ut.horizontalOverflow = HorizontalWrapMode.Overflow;
        SoftShadow(ut.gameObject);

        var follow = NewUI("Follow", row, Vector2.zero, Vector2.zero);
        var fi = follow.gameObject.AddComponent<Image>();
        fi.color = new Color(1, 1, 1, 0.18f);
        fi.raycastTarget = false;                             // Follow is display-only for now
        Rounded(fi, art, 8);
        var fh = follow.gameObject.AddComponent<HorizontalLayoutGroup>();
        fh.padding = new RectOffset(8, 8, 4, 4);
        fh.childAlignment = TextAnchor.MiddleCenter;
        fh.childControlWidth = fh.childControlHeight = true;
        fh.childForceExpandWidth = fh.childForceExpandHeight = false;
        var fle = follow.gameObject.AddComponent<LayoutElement>();
        fle.preferredHeight = 30; fle.flexibleWidth = 0;
        var ft = MakeText(NewUI("Label", follow, Vector2.zero, Vector2.zero), "Follow", L.TypeMeta, L.TextPrimary, art.font, TextAnchor.MiddleCenter);
        ft.fontStyle = FontStyle.Bold;
        ft.horizontalOverflow = HorizontalWrapMode.Overflow;

        var cap = NewUI("Caption", info, Vector2.zero, Vector2.zero);
        cap.anchorMin = new Vector2(0, 1); cap.anchorMax = new Vector2(1, 1); cap.pivot = new Vector2(0, 1);
        cap.offsetMin = new Vector2(0, -L.InfoHeight + L.AudioRowHeight + L.Gutter);   // room for the audio line
        cap.offsetMax = new Vector2(0, -(L.AvatarSize + L.Gutter));
        var ct = MakeText(cap, lv.caption, L.TypeCaption, L.TextPrimary, art.font, TextAnchor.UpperLeft);
        ct.verticalOverflow = VerticalWrapMode.Truncate;
        SoftShadow(ct.gameObject);

        // "♪ original audio" line, scrolling inside a mask (ReelPlayback moves it).
        var audio = Place(NewUI("Audio", info, Vector2.zero, Vector2.zero),
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), Vector2.zero, new Vector2(0, L.AudioRowHeight));
        StencilClip.Use(audio.gameObject);
        var line = Place(NewUI("Marquee", audio, Vector2.zero, Vector2.zero),
            new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(10, L.AudioRowHeight));
        string a = $"♪  original audio · {lv.user}          ";
        var at = MakeText(line, a + a, L.TypeMeta, L.TextSecondary, art.font, TextAnchor.MiddleLeft);
        at.horizontalOverflow = HorizontalWrapMode.Overflow;
        SoftShadow(at.gameObject);
        return line;
    }

    // ------------------------------------------------------------------ comment sheet

    static CommentSheet MakeCommentSheet(RectTransform screen, PhoneScreen phone, Art art)
    {
        var root = Stretch("CommentSheet", screen);
        var sheet = root.gameObject.AddComponent<CommentSheet>();
        sheet.phone = phone;
        sheet.font = art.font;
        sheet.avatarSprite = art.circle;
        sheet.roundedSprite = art.circle;
        sheet.heartOff = art.heartOutline;
        sheet.heartOn = art.heartFilled;

        // Dimmed area above the sheet: tap to close.
        var backdrop = Stretch("Backdrop", root);
        var bi = backdrop.gameObject.AddComponent<Image>();
        bi.color = new Color(0, 0, 0, 0);
        var bin = backdrop.gameObject.AddComponent<SheetInput>();
        bin.sheet = sheet; bin.kind = SheetInput.Kind.Backdrop;
        sheet.backdrop = bi;

        // Panel: 488 tall plus 16 that hides below the screen, so only the top corners show round.
        float panelH = L.SheetHeight + L.SheetRadius + L.SheetBounceRoom;
        var panel = Place(NewUI("Panel", root, Vector2.zero, Vector2.zero),
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, -panelH), new Vector2(0, panelH));
        var pi = panel.gameObject.AddComponent<Image>();
        pi.color = L.SheetColor;
        Rounded(pi, art, L.SheetRadius);
        sheet.panel = panel;

        // Header (48): grab handle + title. Drag down to close.
        var header = Place(NewUI("Header", panel, Vector2.zero, Vector2.zero),
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, L.SheetHeaderHeight));
        header.gameObject.AddComponent<Image>().color = Color.clear;
        var hin = header.gameObject.AddComponent<SheetInput>();
        hin.sheet = sheet; hin.kind = SheetInput.Kind.Header;

        var handle = Place(NewUI("Handle", header, Vector2.zero, Vector2.zero),
            new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(40, 4));
        var hi = handle.gameObject.AddComponent<Image>();
        hi.color = new Color(1, 1, 1, 0.35f); hi.raycastTarget = false;
        Rounded(hi, art, 2);

        var title = NewUI("Title", header, Vector2.zero, Vector2.zero);
        title.anchorMin = Vector2.zero; title.anchorMax = Vector2.one;
        title.offsetMin = new Vector2(L.Margin, 0); title.offsetMax = new Vector2(-L.Margin, -L.Margin);
        var tt = MakeText(title, "Comments", L.TypeTitle, L.TextPrimary, art.font, TextAnchor.MiddleCenter);
        tt.fontStyle = FontStyle.Bold;

        var divider = Place(NewUI("Divider", header, Vector2.zero, Vector2.zero),
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 2));
        var di = divider.gameObject.AddComponent<Image>();
        di.color = L.Divider; di.raycastTarget = false;

        // Scrolling list.
        var scrollRT = NewUI("Scroll", panel, Vector2.zero, Vector2.zero);
        scrollRT.anchorMin = Vector2.zero; scrollRT.anchorMax = Vector2.one;
        scrollRT.offsetMin = new Vector2(0, L.SheetRadius + L.SheetBounceRoom);
        scrollRT.offsetMax = new Vector2(0, -L.SheetHeaderHeight);
        var scroll = scrollRT.gameObject.AddComponent<SheetScrollRect>();
        scroll.sheet = sheet;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 24;

        var viewport = Stretch("Viewport", scrollRT);
        viewport.gameObject.AddComponent<Image>().color = Color.clear;   // catches drags for the list
        StencilClip.Use(viewport.gameObject);

        var list = NewUI("List", viewport, Vector2.zero, Vector2.zero);
        list.anchorMin = new Vector2(0, 1); list.anchorMax = new Vector2(1, 1); list.pivot = new Vector2(0.5f, 1);
        list.sizeDelta = Vector2.zero; list.anchoredPosition = Vector2.zero;
        var v = list.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(16, 16, 16, 16);
        v.spacing = L.Margin;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = list;
        sheet.scroll = scroll;
        sheet.listContent = list;

        root.gameObject.SetActive(false);
        return sheet;
    }

    // ------------------------------------------------------------------ hands

    /// <summary>
    /// Hand and phone cut-outs made by Tools/ArtGen/hands.mjs (run `node Tools/ArtGen/hands.mjs assets`).
    /// Where each sprite sits comes from Assets/Art/Hands/layout.json, written by the same script,
    /// in canvas units around the left phone's centre.
    /// </summary>
    static class HandArt
    {
        const string Dir = "Assets/Art/Hands/";

        [System.Serializable] public class Box { public float x, y, w, h; public Rect Rect => new Rect(x, y, w, h); }
        [System.Serializable] public class Point { public float x, y; public Vector2 V => new Vector2(x, y); }
        [System.Serializable] public class Finger { public Box box; public Point pivot; }
        [System.Serializable] public class Layout
        {
            public Box handBack, thumb, frame, phone, screen, canvas;
            public Point thumbPivot;
            public float thumbLength, phoneX;
            public Finger[] fingers;
        }

        static Layout layout;
        public static Layout L
        {
            get
            {
                if (layout != null) return layout;
                var json = AssetDatabase.LoadAssetAtPath<TextAsset>(Dir + "layout.json");
                if (json == null) throw new System.Exception("Missing " + Dir + "layout.json: run node Tools/ArtGen/hands.mjs assets");
                return layout = JsonUtility.FromJson<Layout>(json.text);
            }
        }

        public static Vector2 PhoneSize => L.phone.Rect.size;
        public static Rect HandBackBox => L.handBack.Rect;
        public static Rect ThumbBox => L.thumb.Rect;                      // base joint at 0,0
        public static Rect FrameBox => L.frame.Rect;
        public static Vector2 ThumbPivot => L.thumbPivot.V;

        public static Sprite HandBack => Load("HandBack");
        public static Sprite Thumb => Load("Thumb");
        public static Sprite PhoneFrame => Load("PhoneFrame");
        public static Sprite FingerSprite(int i) => Load("Finger" + i);

        public static void Reset() => layout = null;

        static Sprite Load(string name) => SpriteAt(Dir + name + ".png", "run node Tools/ArtGen/hands.mjs assets");
    }

    /// <summary>Loads a PNG as a Sprite. Only the import settings (.meta) change; the PNG file is never touched.</summary>
    static Sprite SpriteAt(string path, string hint)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogError("Missing " + path + (hint != null ? ": " + hint : "")); return null; }
        if (ti.textureType != TextureImporterType.Sprite || ti.mipmapEnabled ||
            ti.textureCompression != TextureImporterCompression.Uncompressed || ti.maxTextureSize < 4096)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 4096;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    /// <summary>
    /// The "Interface game" art set, used EXACTLY as delivered (Assets/Art/Interface: unedited PNGs,
    /// no crops, no generated art). Every image is drawn whole, where it sits in the designer's
    /// Example.png (a 1920 x 1080 frame):
    ///   BgBedroom 1920x1080 at (0,0) | Hand/Finger_left* 960x1080 at (0,0) | *_right at (960,0)
    ///   Phone.png 580x1090 at (277,-5) and (1068,-5)
    /// Phone.png's transparent screen is 494 x 1003 px and the game's screen is 508 x 1032 units, so
    /// the frame is drawn at K = 1032/1003 and the canvas IS the frame. Each side uses its own PNGs.
    /// </summary>
    static class InterfaceArt
    {
        const string Dir = "Assets/Art/Interface/";
        public static bool Present => AssetImporter.GetAtPath(Dir + "Phone.png") != null;

        public const float K = 1032f / 1003f;
        const float Cx = 564.5f, Cy = 527.5f;                  // left screen centre in the frame (px)
        public static Vector2 Canvas => new Vector2(1920f, 1080f) * K;
        public static float PhoneX => (960f - Cx) * K;
        public static float PhoneY => (540f - Cy) * K;         // the screens sit 12.5 px above the frame centre

        /// <summary>Frame px -> LEFT-phone-local units (y up). The right rig is mirrored, so the same numbers serve it.</summary>
        static Vector2 Local(float px, float py) => new Vector2((px - Cx) * K, (Cy - py) * K);

        public static Vector2 HalfSize => new Vector2(960f, 1080f) * K;   // hand and thumb PNGs
        public static Vector2 HandCentre => Local(480f, 540f);

        // Thumb base joint and fingertips, read off Finger_left1/2.png (px in the 960x1080 image).
        static readonly Vector2 Joint = new Vector2(175f, 735f);
        public static Vector2 ThumbPivot => Local(Joint.x, Joint.y);
        public static Vector2 ThumbPivotNorm => new Vector2(Joint.x / 960f, 1f - Joint.y / 1080f);
        public static Vector2 TipRest => new Vector2(300f - Joint.x, Joint.y - 304f) * K;
        public static Vector2 TipPress => new Vector2(396f - Joint.x, Joint.y - 364f) * K;
        public static float ThumbLength => TipRest.magnitude;

        // Phone.png relative to its own screen centre (same for both phones: neither is mirrored).
        public static Vector2 FrameCentre => new Vector2((277f + 290f) - Cx, Cy - (-5f + 545f)) * K;
        public static Vector2 FrameSize => new Vector2(580f, 1090f) * K;
        public static Vector2 BodySize => new Vector2(551f, 1086f) * K;   // Phone.png's opaque bounds

        public static Sprite Get(string name) => SpriteAt(Dir + name + ".png", null);
        public static Sprite Hand(int side) => Get(side < 0 ? "Hand_left" : "Hand_right");
        public static Sprite Thumb(int side, bool pressed) => Get((side < 0 ? "Finger_left" : "Finger_right") + (pressed ? "2" : "1"));
    }

    // Hands sit in a rig at the phone; the right hand's rig is mirrored (scale x = -1), so one set of
    // positions and thumb angles serves both. Photo art: the right side shows its OWN PNGs, flipped
    // back once inside the mirrored rig (net: drawn exactly as authored).
    static float phoneY;                                         // InterfaceArt.PhoneY, or 0 for the drawn set

    static RectTransform HandRig(Transform canvas, string name, float x, int side)
    {
        var rig = NewUI(name, canvas, new Vector2(x, phoneY), Vector2.zero);
        rig.localScale = new Vector3(side < 0 ? 1 : -1, 1, 1);
        return rig;
    }

    // Wrist, palm and fingers: behind the phone (side -1 = left hand, +1 = right hand).
    static HandGrip MakeHandBack(Transform canvas, string name, float x, int side, PhoneScreen phone)
    {
        var rig = HandRig(canvas, name, x, side);
        var fingers = new List<RectTransform>();
        if (InterfaceArt.Present)
        {
            // One whole PNG per hand (palm + fingers), drawn as is.
            var hand = NewUI("Hand", rig, InterfaceArt.HandCentre, InterfaceArt.HalfSize);
            if (side > 0) hand.localScale = new Vector3(-1, 1, 1);
            var img = hand.gameObject.AddComponent<Image>();
            img.sprite = InterfaceArt.Hand(side);
            img.raycastTarget = false;
        }
        else
        {
            var box = HandArt.HandBackBox;
            var hand = NewUI("Hand", rig, box.center, box.size);
            var img = hand.gameObject.AddComponent<Image>();
            img.sprite = HandArt.HandBack;
            img.raycastTarget = false;

            // Drawn set: each finger is its own image pivoting at its base joint, animated by HandGrip.
            for (int i = 0; i < HandArt.L.fingers.Length; i++)
            {
                var f = HandArt.L.fingers[i];
                var fb = f.box.Rect;
                var finger = NewUI("Finger" + i, rig, Vector2.zero, fb.size);
                finger.pivot = new Vector2((f.pivot.x - fb.x) / fb.width, (f.pivot.y - fb.y) / fb.height);
                finger.anchoredPosition = f.pivot.V;
                var fi = finger.gameObject.AddComponent<Image>();
                fi.sprite = HandArt.FingerSprite(i);
                fi.raycastTarget = false;
                fingers.Add(finger);
            }
        }

        var grip = rig.gameObject.AddComponent<HandGrip>();
        grip.phone = phone;
        grip.fingers = fingers.ToArray();
        return grip;
    }

    // Thumb: in front of the phone, pivoting at its base joint on the phone's edge.
    static ThumbSwipe MakeThumb(Transform canvas, string name, float x, int side, PhoneScreen phone)
    {
        var rig = HandRig(canvas, name, x, side);
        RectTransform thumb;
        Image img;
        if (InterfaceArt.Present)
        {
            // The whole 960x1080 PNG, pivoting at the thumb's base joint. The right side shows
            // Finger_right* flipped back inside the mirrored rig, so its joint is mirrored in the image.
            thumb = NewUI("Thumb", rig, Vector2.zero, InterfaceArt.HalfSize);
            var pv = InterfaceArt.ThumbPivotNorm;
            thumb.pivot = side < 0 ? pv : new Vector2(1f - pv.x, pv.y);
            thumb.anchoredPosition = InterfaceArt.ThumbPivot;
            img = thumb.gameObject.AddComponent<Image>();
            img.sprite = InterfaceArt.Thumb(side, false);
            img.raycastTarget = false;
        }
        else
        {
            var box = HandArt.ThumbBox;
            thumb = NewUI("Thumb", rig, Vector2.zero, box.size);
            thumb.pivot = new Vector2(-box.x / box.width, -box.y / box.height);   // base joint
            thumb.anchoredPosition = HandArt.ThumbPivot;
            img = thumb.gameObject.AddComponent<Image>();
            img.sprite = HandArt.Thumb;
            img.raycastTarget = false;
        }

        var swipe = thumb.gameObject.AddComponent<ThumbSwipe>();
        swipe.phone = phone;
        swipe.rippleSprite = UISpriteFactory.Circle;
        if (InterfaceArt.Present)
        {
            // Like the reference GIF: two drawn poses (resting on the frame / bent onto the glass);
            // rotation only adds a small follow of the swipe.
            swipe.image = img;
            swipe.restSprite = img.sprite;
            swipe.pressSprite = InterfaceArt.Thumb(side, true);
            swipe.mirrorImage = side > 0;
            swipe.tipRest = InterfaceArt.TipRest;
            swipe.tipPress = InterfaceArt.TipPress;
            swipe.tipDistance = InterfaceArt.ThumbLength;
            swipe.restAngle = 0f;
            swipe.touchAngle = -4f;
            swipe.upAngle = 6f;
            swipe.downAngle = -16f;
            swipe.degPerUnit = 0.03f;
            swipe.curl = 0.06f;
            swipe.flickAngle = 6f;
        }
        else swipe.tipDistance = HandArt.L.thumbLength;
        thumb.localRotation = Quaternion.Euler(0, 0, swipe.restAngle);
        if (swipe.mirrorImage) thumb.localScale = new Vector3(-1, 1, 1);
        return swipe;
    }

    // ------------------------------------------------------------------ debug grid

    static GameObject MakeGridOverlay(RectTransform screen, Art art)
    {
        var root = Stretch("GridOverlay", screen);
        root.SetAsLastSibling();

        var grid = Stretch("Grid8", root);
        var gi = grid.gameObject.AddComponent<Image>();
        gi.sprite = art.gridCell; gi.type = Image.Type.Tiled;
        gi.color = new Color(0f, 1f, 1f, 0.18f); gi.raycastTarget = false;

        var margin = new Color(1f, 0.2f, 0.2f, 0.15f);
        Zone(root, "MarginLeft", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(L.Margin, 0), margin);
        Zone(root, "MarginRight", new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, new Vector2(L.Margin, 0), margin);
        Zone(root, "MarginTop", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, L.Margin), margin);
        Zone(root, "MarginBottom", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, L.Margin), margin);

        float colH = 3 * L.ActionGroupHeight + 2 * L.ActionSpacing;
        Zone(root, "ActionColumnZone", new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0),
            new Vector2(-L.Margin, L.ActionColumnBottom), new Vector2(L.ActionColumnWidth, colH), new Color(1f, 0f, 1f, 0.22f));

        var info = NewUI("InfoBlockZone", root, Vector2.zero, Vector2.zero);
        info.anchorMin = new Vector2(0, 0); info.anchorMax = new Vector2(1, 0); info.pivot = new Vector2(0, 0);
        info.offsetMin = new Vector2(L.Margin, L.Margin);
        info.offsetMax = new Vector2(-(L.Margin + L.ActionColumnWidth + L.Gutter), L.Margin + L.InfoHeight);
        var ii = info.gameObject.AddComponent<Image>();
        ii.color = new Color(1f, 0.9f, 0f, 0.2f); ii.raycastTarget = false;

        root.gameObject.SetActive(false);
        return root.gameObject;
    }

    static void Zone(RectTransform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color c)
    {
        var z = Place(NewUI(name, parent, Vector2.zero, Vector2.zero), aMin, aMax, pivot, pos, size);
        var img = z.gameObject.AddComponent<Image>();
        img.color = c; img.raycastTarget = false;
    }

    // ------------------------------------------------------------------ helpers

    class Art
    {
        // Prompt (Google Fonts, SIL OFL): Thai + Latin, clear at phone sizes.
        // Falls back to Unity's built-in font if the files are missing.
        public readonly Font font = LoadFont("Prompt-Medium");
        public readonly Font fontBold = LoadFont("Prompt-Bold");

        static Font LoadFont(string name) =>
            AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Prompt/" + name + ".ttf")
            ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        public readonly Sprite circle = UISpriteFactory.Circle;
        public readonly Sprite heartOutline = UISpriteFactory.HeartOutline;
        public readonly Sprite heartFilled = UISpriteFactory.HeartFilled;
        public readonly Sprite comment = UISpriteFactory.CommentIcon;
        public readonly Sprite share = UISpriteFactory.ShareIcon;
        public readonly Sprite avatar = UISpriteFactory.AvatarRing;
        public readonly Sprite scrim = UISpriteFactory.Scrim;
        public readonly Sprite gridCell = UISpriteFactory.GridCell;
        public readonly Sprite burst = UISpriteFactory.Burst;
        public readonly Sprite camera = UISpriteFactory.CameraIcon;
    }

    static void Rounded(Image img, Art art, float radius)
    {
        img.sprite = art.circle;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 31f / Mathf.Max(1f, radius);   // circle sprite border is 31 px
    }

    static Text MakeText(RectTransform rt, string text, int size, Color color, Font font, TextAnchor align)
    {
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font; t.fontSize = size; t.color = color; t.text = text;
        t.alignment = align; t.raycastTarget = false; t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.lineSpacing = L.ThaiLineSpacing;
        return t;
    }

    static void SoftShadow(GameObject go)
    {
        var s = go.AddComponent<Shadow>();
        s.effectColor = new Color(0, 0, 0, 0.6f);
        s.effectDistance = new Vector2(1.5f, -2f);
        // A thin dark edge keeps white text readable on any part of the picture.
        var o = go.AddComponent<Outline>();
        o.effectColor = new Color(0, 0, 0, 0.35f);
        o.effectDistance = new Vector2(1f, -1f);
    }

    static void Fixed(RectTransform rt, float w, float h)
    {
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = w;
        le.minHeight = le.preferredHeight = h;
        le.flexibleWidth = le.flexibleHeight = 0;
    }

    static RectTransform Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
        rt.sizeDelta = size; rt.anchoredPosition = pos;
        return rt;
    }

    static RectTransform Stretch(string name, Transform parent)
    {
        var rt = NewUI(name, parent, Vector2.zero, Vector2.zero);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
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

    static void AddToBuildSettings(string path)
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == path)) return;
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
