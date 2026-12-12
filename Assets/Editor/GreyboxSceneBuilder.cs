using System.Collections.Generic;
using System.IO;
using GameJam.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// T05a 白盒场景搭建器。全部通过编辑器 API 生成，不手写 Unity 序列化文件。
/// 布局坐标来自 ART_BIBLE 5.1（占画面宽高的百分比，原点左上，标的是物件底部中心）。
/// 房间整体缩小到 RoomScale，让屋外在四周露出来（审查第 6 条）。
/// </summary>
public static class GreyboxSceneBuilder
{
    private const string ArtDir = "Assets/Art/Placeholder";
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const float ViewW = 19.2f;
    private const float ViewH = 10.8f;

    // 房间占画面的比例，剩下的露出屋外的雪和夜色
    private const float RoomScale = 0.86f;

    // 角色高度：画面高的 12%（ART_BIBLE 9.1：全景时 8–12%）
    private const float CatH = ViewH * 0.12f;

    private static Material _lit;
    private static Material _unlit;
    private static Sprite _block;
    private static Sprite _soft;

    [MenuItem("GameJam/T05a Build Greybox")]
    public static void Build()
    {
        EnsureFolders();
        MoveLegacyArt();
        CreateBlockTexture();
        CreateSoftTexture();
        AssetDatabase.Refresh();
        ConfigureImports();

        _lit = CreateLitMaterial();
        _unlit = CreateUnlitMaterial();
        _block = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/block.png");
        _soft = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/soft.png");

        BuildScene();
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Art"))
            AssetDatabase.CreateFolder("Assets", "Art");
        if (!AssetDatabase.IsValidFolder(ArtDir))
            AssetDatabase.CreateFolder("Assets/Art", "Placeholder");
    }

    private static void MoveLegacyArt()
    {
        MoveIfExists("Assets/T15Round2Import/Rooms/room_bg.png", ArtDir + "/room_bg.png");
        MoveIfExists("Assets/T15Round2Import/Rooms/room_fg_table.png", ArtDir + "/room_fg_table.png");

        string[] leftovers = new string[]
        {
            "Assets/T15Round2Import/Rooms",
            "Assets/T15Round2Import/Characters",
            "Assets/T15Round2Import/Items",
            "Assets/T15Round2Import",
        };
        for (int i = 0; i < leftovers.Length; i++)
        {
            if (AssetDatabase.IsValidFolder(leftovers[i]))
                AssetDatabase.DeleteAsset(leftovers[i]);
        }
    }

    private static void MoveIfExists(string from, string to)
    {
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(from) == null)
            return;

        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(to) != null)
        {
            AssetDatabase.DeleteAsset(from);
            return;
        }

        AssetDatabase.MoveAsset(from, to);
    }

    private static void CreateBlockTexture()
    {
        string path = ArtDir + "/block.png";
        if (File.Exists(path))
            return;

        Texture2D tex = new Texture2D(8, 8, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[64];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.white;
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    /// <summary>
    /// 柔和的圆形光斑：中心实、边缘渐隐。给炉口发光、落雪粒子、烟共用。
    /// </summary>
    private static void CreateSoftTexture()
    {
        string path = ArtDir + "/soft.png";
        if (File.Exists(path))
            return;

        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size - 0.5f;
                float dy = (y + 0.5f) / size - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    private static void ConfigureImports()
    {
        // 房间三层：按 3840 宽、PPU 200 导入
        ConfigureSprite(ArtDir + "/room_bg_floor.png", 200f, SpriteAlignment.Center, 4096, TextureImporterCompression.CompressedHQ);
        ConfigureSprite(ArtDir + "/room_bg_walls.png", 200f, SpriteAlignment.Center, 4096, TextureImporterCompression.CompressedHQ);
        ConfigureSprite(ArtDir + "/room_bg_snow.png", 200f, SpriteAlignment.Center, 4096, TextureImporterCompression.CompressedHQ);
        ConfigureSprite(ArtDir + "/room_fg_table.png", 400f, SpriteAlignment.BottomCenter, 2048, TextureImporterCompression.Uncompressed);

        for (int i = 0; i < 5; i++)
            ConfigureSprite(ArtDir + "/cat_side_walk_0" + i + ".png", 540f, SpriteAlignment.BottomCenter, 2048, TextureImporterCompression.Uncompressed);

        string[] props = new string[]
        {
            "prop_woodpile", "prop_teatree", "prop_rug", "prop_bed",
            "prop_stoolcat", "prop_hooks", "prop_thermometer", "prop_board"
        };
        for (int i = 0; i < props.Length; i++)
            ConfigureSprite(ArtDir + "/" + props[i] + ".png", 540f, SpriteAlignment.BottomCenter, 2048, TextureImporterCompression.Uncompressed);

        ConfigureSprite(ArtDir + "/soft.png", 100f, SpriteAlignment.Center, 512, TextureImporterCompression.Uncompressed);
        ConfigureSprite(ArtDir + "/block.png", 8f, SpriteAlignment.BottomCenter, 512, TextureImporterCompression.Uncompressed);
    }

    private static void ConfigureSprite(string path, float ppu, SpriteAlignment alignment, int maxSize, TextureImporterCompression compression)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("T05a: 找不到要设置的贴图 " + path);
            return;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = ppu;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
        importer.maxTextureSize = maxSize;
        importer.textureCompression = compression;
        importer.alphaIsTransparency = true;

        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)alignment;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);

        importer.SaveAndReimport();
    }

    private static Material CreateLitMaterial()
    {
        string path = ArtDir + "/SpriteLit.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
            return material;

        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
        if (shader == null)
        {
            Debug.LogWarning("T05a: 找不到 Sprite-Lit-Default 着色器，精灵不会受 2D 灯光影响");
            return null;
        }

        material = new Material(shader);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Material CreateUnlitMaterial()
    {
        string path = ArtDir + "/SpriteUnlit.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
            return material;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogWarning("T05a: 找不到 Sprites/Default 着色器");
            return null;
        }

        material = new Material(shader);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Material CreateGlowMaterial()
    {
        string path = ArtDir + "/FireGlow.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
            return material;

        Shader shader = Shader.Find("GameJam/AdditiveGlow");
        if (shader == null)
        {
            Debug.LogWarning("T05a: 找不到 GameJam/AdditiveGlow 着色器");
            return _unlit;
        }

        material = new Material(shader);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Material CreateHatchMaterial()
    {
        string path = ArtDir + "/HatchOverlay.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
            return material;

        Shader shader = Shader.Find("GameJam/HatchOverlay");
        if (shader == null)
        {
            Debug.LogWarning("T05a: 找不到 GameJam/HatchOverlay 着色器");
            return null;
        }

        material = new Material(shader);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    /// <summary>
    /// 房间里按画面百分比摆的坐标，换算成世界坐标（已经乘上房间缩放）。
    /// </summary>
    private static Vector2 P(float px, float py)
    {
        return new Vector2((px / 100f - 0.5f) * ViewW * RoomScale, (0.5f - py / 100f) * ViewH * RoomScale);
    }

    private static GameObject MakeSprite(string name, Sprite sprite, Vector2 bottomCenter, Vector2 size,
        string layer, Color color, Transform parent, int order, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (material != null)
            sr.material = material;
        sr.color = color;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;

        Vector2 native = sprite.bounds.size;
        float sx = native.x > 0.0001f ? size.x / native.x : 1f;
        float sy = native.y > 0.0001f ? size.y / native.y : 1f;
        go.transform.localScale = new Vector3(sx, sy, 1f);
        go.transform.position = new Vector3(bottomCenter.x, bottomCenter.y, 0f);

        return go;
    }

    private static GameObject MakeSpriteCentered(string name, Sprite sprite, Vector2 center, Vector2 size,
        string layer, Color color, Transform parent, int order, Material material)
    {
        return MakeSprite(name, sprite, center, size, layer, color, parent, order, material);
    }

    private static BoxCollider2D MakeCollider(string name, Vector2 center, Vector2 size, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(center.x, center.y, 0f);

        BoxCollider2D collider = go.AddComponent<BoxCollider2D>();
        collider.size = size;
        return collider;
    }

    private static Sprite[] LoadFrames(string prefix, int count)
    {
        Sprite[] frames = new Sprite[count];
        for (int i = 0; i < count; i++)
        {
            string path = ArtDir + "/" + prefix + i.ToString("D2") + ".png";
            frames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (frames[i] == null)
                Debug.LogWarning("T05a: 缺帧 " + path);
        }
        return frames;
    }

    private static ParticleSystem MakeParticles(string name, Transform parent, Vector3 position,
        string sortingLayer, int order, float rate, float speedMin, float speedMax,
        float sizeMin, float sizeMax, float lifetime, Color color, Vector2 boxSize)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = lifetime;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startColor = color;
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        main.prewarm = true;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = rate;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(boxSize.x, boxSize.y, 1f);
        shape.randomDirection = false;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        if (_unlit != null)
            renderer.material = _unlit;
        renderer.sortingLayerName = sortingLayer;
        renderer.sortingOrder = order;

        return ps;
    }

    private static VolumeProfile CreatePostProcessProfile()
    {
        string path = "Assets/Settings/PostProcess_2D.asset";
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile != null)
            return profile;

        profile = ScriptableObject.CreateInstance<VolumeProfile>();

        Vignette vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.35f);
        vignette.smoothness.Override(0.5f);

        ColorAdjustments grading = profile.Add<ColorAdjustments>(true);
        grading.contrast.Override(12f);
        grading.saturation.Override(-6f);

        SplitToning toning = profile.Add<SplitToning>(true);
        toning.shadows.Override(new Color(0.30f, 0.30f, 0.55f, 1f));
        toning.highlights.Override(new Color(1.0f, 0.86f, 0.66f, 1f));
        toning.balance.Override(0f);

        AssetDatabase.CreateAsset(profile, path);
        return profile;
    }

    private static void BuildScene()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        Camera cam = null;
        List<GameObject> toRemove = new List<GameObject>();
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Camera rootCam = roots[i].GetComponent<Camera>();
            if (rootCam != null)
                cam = rootCam;
            else
                toRemove.Add(roots[i]);
        }
        for (int i = 0; i < toRemove.Count; i++)
            UnityEngine.Object.DestroyImmediate(toRemove[i]);

        if (cam == null)
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            camGo.transform.position = new Vector3(0f, 0f, -10f);
        }

        cam.orthographic = true;
        cam.orthographicSize = 5.4f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        Color bg;
        if (ColorUtility.TryParseHtmlString("#1E1F38", out bg))
            cam.backgroundColor = bg;

        UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();
        if (camData == null)
            camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;

        Sprite floorSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/room_bg_floor.png");
        Sprite wallSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/room_bg_walls.png");
        Sprite snowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/room_bg_snow.png");
        Sprite table = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/room_fg_table.png");

        if (floorSprite == null || wallSprite == null || snowSprite == null || table == null || _block == null || _soft == null)
        {
            Debug.LogError("T05a: 缺少素材，先跑一次 GameJam/T05a Slice Art 和 Split Room Snow");
            return;
        }

        GameObject world = new GameObject("World");
        GameObject blockersRoot = new GameObject("Blockers");
        blockersRoot.transform.SetParent(world.transform, false);

        Vector2 roomSize = new Vector2(ViewW * RoomScale, ViewH * RoomScale);

        // 屋外雪：不接收屋里任何光，只接收屋外光
        MakeSpriteCentered("RoomSnow", snowSprite, Vector2.zero, roomSize,
            "Default", Color.white, world.transform, 0, _lit);

        // 落雪粒子三层：放在 Default 层，会被房间挡住，只在屋外露出来
        MakeParticles("SnowFar", world.transform, new Vector3(0f, 5.6f, 0f), "Default", 1,
            22f, 0.9f, 1.4f, 0.05f, 0.08f, 9f, new Color(0.86f, 0.88f, 0.95f, 0.55f), new Vector2(ViewW, 0.4f));
        MakeParticles("SnowMid", world.transform, new Vector3(0f, 5.6f, 0f), "Default", 1,
            14f, 1.4f, 2.1f, 0.09f, 0.14f, 7f, new Color(0.90f, 0.92f, 0.97f, 0.7f), new Vector2(ViewW, 0.4f));
        MakeParticles("SnowNear", world.transform, new Vector3(0f, 5.6f, 0f), "Default", 1,
            7f, 2.0f, 3.0f, 0.16f, 0.24f, 5.5f, new Color(0.94f, 0.95f, 0.98f, 0.8f), new Vector2(ViewW, 0.4f));

        // 墙、壁炉、门窗：只接收屋里环境光 × 0.6，不接收炉火点光（审查第 4 条）
        MakeSpriteCentered("RoomWalls", wallSprite, Vector2.zero, roomSize,
            "Background", Color.white, world.transform, 2, _lit);

        // 地板：接收炉火光
        MakeSpriteCentered("RoomFloor", floorSprite, Vector2.zero, roomSize,
            "Floor", Color.white, world.transform, 0, _lit);

        BoxCollider2D floor = MakeCollider("Floor", new Vector2(0f, -0.9f * RoomScale),
            new Vector2(16.4f * RoomScale, 6.2f * RoomScale), world.transform);

        // 墙带上的小件（玩家走不到）
        MakeSprite("Board", AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/prop_board.png"),
            P(7f, 26f), new Vector2(0.6f, 0.55f) * CatH, "Props", Color.white, world.transform, 0, _lit);
        MakeSprite("Thermometer", AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/prop_thermometer.png"),
            P(71f, 20f), new Vector2(0.3f, 0.6f) * CatH, "Props", Color.white, world.transform, 0, _lit);
        MakeSprite("Hooks", AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/prop_hooks.png"),
            P(93f, 38f), new Vector2(0.7f, 0.85f) * CatH, "Props", Color.white, world.transform, 0, _lit);

        // 地毯：压扁成椭圆，铺在地板上
        MakeSprite("Rug", AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/prop_rug.png"),
            P(18f, 62f), new Vector2(2.5f, 1.1f) * CatH, "Floor", Color.white, world.transform, 1, _lit);

        // 会挡住玩家的家具：和玩家同一层，靠 Y 轴排序
        MakeSprite("Table", table, P(38f, 76f), new Vector2(1.85f, 0.9f) * CatH, "Characters", Color.white, world.transform, 0, _lit);
        MakeSprite("StoolCat", AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/prop_stoolcat.png"),
            P(50f, 80f), new Vector2(0.8f, 0.7f) * CatH, "Characters", Color.white, world.transform, 0, _lit);
        MakeSprite("Bed", AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/prop_bed.png"),
            P(84f, 80f), new Vector2(2.2f, 1.15f) * CatH, "Characters", Color.white, world.transform, 0, _lit);
        MakeSprite("Woodpile", AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/prop_woodpile.png"),
            P(74f, 42f), new Vector2(0.95f, 0.8f) * CatH, "Characters", Color.white, world.transform, 0, _lit);
        MakeSprite("TeaTree", AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/prop_teatree.png"),
            P(26f, 38f), new Vector2(0.85f, 1.2f) * CatH, "Characters", Color.white, world.transform, 0, _lit);

        // 壁炉：点击区 + 柔和的发光精灵（不是实心方块，审查第 2 条）
        Vector2 firePos = P(67.5f, 30.1f);
        BoxCollider2D fireplace = MakeCollider("FireplaceCollider",
            new Vector2(P(62f, 37f).x, P(62f, 37f).y + 1.5f * RoomScale),
            new Vector2(3.84f * RoomScale, 3.45f * RoomScale), blockersRoot.transform);

        GameObject glowGo = MakeSprite("FireGlow", _soft, firePos, new Vector2(1.6f, 1.6f),
            "FX", Color.white, world.transform, 1, CreateGlowMaterial());
        SpriteRenderer glow = glowGo.GetComponent<SpriteRenderer>();

        // 暗处排线叠加：盖在墙和家具上，地板中间留干净
        Material hatch = CreateHatchMaterial();
        Vector2 hatchCenter = P(50f, 55f);
        GameObject hatchGo = MakeSpriteCentered("HatchOverlay", _block, hatchCenter,
            new Vector2(roomSize.x * 0.94f, roomSize.y * 0.94f),
            "Foreground", Color.white, world.transform, 0, hatch);
        if (hatch != null)
        {
            hatch.SetVector("_FirePos", new Vector4(firePos.x, firePos.y, 0f, 0f));
            hatch.SetVector("_CleanRect", new Vector4(P(50f, 62f).x, P(50f, 62f).y, 5.2f * RoomScale, 2.2f * RoomScale));
        }

        // 烟囱冒烟
        Vector2 chimneyPos = P(62f, 6f);
        MakeParticles("ChimneySmoke", world.transform, new Vector3(chimneyPos.x, chimneyPos.y, 0f), "FX", 2,
            3.5f, 0.35f, 0.6f, 0.25f, 0.5f, 4.5f, new Color(0.72f, 0.72f, 0.78f, 0.35f), new Vector2(0.15f, 0.1f));

        List<Collider2D> blockers = new List<Collider2D>();
        blockers.Add(fireplace);
        blockers.Add(MakeCollider("TableCollider", new Vector2(P(38f, 76f).x, P(38f, 76f).y + 0.3f * RoomScale), new Vector2(2.2f, 0.6f) * RoomScale, blockersRoot.transform));
        blockers.Add(MakeCollider("StoolsCollider", new Vector2(P(50f, 80f).x, P(50f, 80f).y + 0.35f * RoomScale), new Vector2(1.0f, 0.6f) * RoomScale, blockersRoot.transform));
        blockers.Add(MakeCollider("BedCollider", new Vector2(P(84f, 80f).x, P(84f, 80f).y + 0.7f * RoomScale), new Vector2(2.6f, 1.3f) * RoomScale, blockersRoot.transform));
        blockers.Add(MakeCollider("WoodpileCollider", new Vector2(P(74f, 42f).x, P(74f, 42f).y + 0.45f * RoomScale), new Vector2(1.1f, 0.8f) * RoomScale, blockersRoot.transform));
        blockers.Add(MakeCollider("TeaTreeCollider", new Vector2(P(26f, 38f).x, P(26f, 38f).y + 0.45f * RoomScale), new Vector2(0.9f, 0.8f) * RoomScale, blockersRoot.transform));

        // 玩家：侧面走路 5 帧
        Sprite[] walkFrames = LoadFrames("cat_side_walk_", 5);
        GameObject playerGo = MakeSprite("Player", walkFrames[0], new Vector2(0f, -1.1f),
            new Vector2(CatH * 0.95f, CatH * 1.15f), "Characters", Color.white, world.transform, 0, _lit);
        SpriteRenderer playerRenderer = playerGo.GetComponent<SpriteRenderer>();
        BoxCollider2D playerCollider = playerGo.AddComponent<BoxCollider2D>();
        playerCollider.size = new Vector2(CatH * 0.6f, CatH * 0.95f);
        playerCollider.offset = new Vector2(0f, CatH * 0.48f);

        SpriteAnimator animator = playerGo.AddComponent<SpriteAnimator>();
        animator.target = playerRenderer;
        animator.frames = walkFrames;
        animator.fps = 10f;

        // 灯光：屋外光 / 屋里环境光 / 墙光 三套，各照各的层（ART_BIBLE 9.1）
        string[] indoorLayers = new string[] { "Floor", "Props", "Characters", "Foreground", "FX" };

        GameObject outdoorGo = new GameObject("OutdoorLight");
        outdoorGo.transform.SetParent(world.transform, false);
        Light2D outdoorLight = outdoorGo.AddComponent<Light2D>();
        outdoorLight.lightType = Light2D.LightType.Global;
        outdoorLight.intensity = 0.75f;
        outdoorLight.color = new Color(0.604f, 0.651f, 0.737f, 1f);
        outdoorLight.AddTargetSortingLayer("Default");

        GameObject indoorGo = new GameObject("IndoorAmbient");
        indoorGo.transform.SetParent(world.transform, false);
        Light2D indoorLight = indoorGo.AddComponent<Light2D>();
        indoorLight.lightType = Light2D.LightType.Global;
        indoorLight.intensity = 0.5f;
        indoorLight.color = new Color(0.604f, 0.651f, 0.737f, 1f);
        for (int i = 0; i < indoorLayers.Length; i++)
            indoorLight.AddTargetSortingLayer(indoorLayers[i]);

        GameObject wallGo = new GameObject("WallLight");
        wallGo.transform.SetParent(world.transform, false);
        Light2D wallLight = wallGo.AddComponent<Light2D>();
        wallLight.lightType = Light2D.LightType.Global;
        wallLight.intensity = 0.3f;
        wallLight.color = new Color(0.604f, 0.651f, 0.737f, 1f);
        wallLight.AddTargetSortingLayer("Background");

        string[] fireLayers = new string[] { "Floor", "Props", "Characters" };

        GameObject fireGo = new GameObject("FireLight");
        fireGo.transform.SetParent(world.transform, false);
        fireGo.transform.position = new Vector3(firePos.x, firePos.y + 0.2f, 0f);
        Light2D fireLight = fireGo.AddComponent<Light2D>();
        fireLight.lightType = Light2D.LightType.Point;
        fireLight.color = new Color(1f, 0.690f, 0.400f, 1f);
        fireLight.intensity = 0f;
        fireLight.falloffIntensity = 0.7f;
        fireLight.pointLightInnerRadius = 0.4f;
        fireLight.pointLightOuterRadius = 2f;
        for (int i = 0; i < fireLayers.Length; i++)
            fireLight.AddTargetSortingLayer(fireLayers[i]);

        GameObject lanternGo = new GameObject("LanternLight");
        lanternGo.transform.SetParent(world.transform, false);
        lanternGo.transform.position = new Vector3(P(38f, 76f).x + 0.3f, P(38f, 76f).y + 0.75f, 0f);
        Light2D lanternLight = lanternGo.AddComponent<Light2D>();
        lanternLight.lightType = Light2D.LightType.Point;
        lanternLight.color = new Color(1f, 0.690f, 0.400f, 1f);
        lanternLight.intensity = 0.25f;
        lanternLight.falloffIntensity = 0.7f;
        lanternLight.pointLightInnerRadius = 0.3f;
        lanternLight.pointLightOuterRadius = 1.2f;
        for (int i = 0; i < fireLayers.Length; i++)
            lanternLight.AddTargetSortingLayer(fireLayers[i]);

        // 后期：暗角 + 调色
        GameObject volumeGo = new GameObject("PostProcess");
        volumeGo.transform.SetParent(world.transform, false);
        Volume volume = volumeGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.profile = CreatePostProcessProfile();

        // 控制器 + 声音
        GameObject controllerGo = new GameObject("GreyboxController");
        GreyboxController controller = controllerGo.AddComponent<GreyboxController>();
        controller.cam = cam;
        controller.player = playerGo.transform;
        controller.playerCollider = playerCollider;
        controller.playerRenderer = playerRenderer;
        controller.animator = animator;
        controller.floor = floor;
        controller.fireplace = fireplace;
        controller.blockers = blockers;
        controller.fireLight = fireLight;
        controller.lanternLight = lanternLight;
        controller.outdoorLight = outdoorLight;
        controller.indoorLight = indoorLight;
        controller.wallLight = wallLight;
        controller.glowSprite = glow;
        controller.glowMaterial = glowGo.GetComponent<SpriteRenderer>().sharedMaterial;
        controller.hatchMaterial = hatch;
        controller.firePosition = firePos;
        controller.glowBaseScale = glowGo.transform.localScale;
        controller.playerBaseScale = playerGo.transform.localScale;

        AudioSource fireSource = controllerGo.AddComponent<AudioSource>();
        fireSource.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/fire_loop.wav");
        fireSource.loop = true;
        fireSource.playOnAwake = false;
        fireSource.volume = 0f;
        controller.fireSource = fireSource;

        AudioSource windSource = controllerGo.AddComponent<AudioSource>();
        windSource.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/wind_loop.wav");
        windSource.loop = true;
        windSource.playOnAwake = false;
        windSource.volume = 0.5f;
        controller.windSource = windSource;

        AudioSource bgmSource = controllerGo.AddComponent<AudioSource>();
        bgmSource.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/bgm_loop.wav");
        bgmSource.loop = true;
        bgmSource.playOnAwake = false;
        bgmSource.volume = 0.35f;
        controller.bgmSource = bgmSource;

        GreyboxCapture capture = controllerGo.AddComponent<GreyboxCapture>();
        capture.controller = controller;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        Debug.Log("T05a: 白盒场景搭建完成，物件 " + world.GetComponentsInChildren<SpriteRenderer>().Length + " 个精灵");
    }
}
