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
/// 房子外壳是纯色方块，家具用抠好的图，大小都按猫的身高定。
/// 布局坐标来自 ART_BIBLE 5.1（占房间宽高的百分比，原点左上，标的是物件底部中心），
/// 由 RoomLayout 按“地板宽 / 深（猫）”和“房子占画面宽”两个滑块换算成世界坐标。
/// </summary>
public static class GreyboxSceneBuilder
{
    private const string ArtDir = "Assets/Art/Placeholder";
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const float ViewW = 19.2f;
    private const float ViewH = 10.8f;

    // 猫身高（世界单位）。房子、家具都按它定；猫在画面里占多高由 RoomLayout 的镜头远近决定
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
        // 房子外壳现在是方块（T05a 第 0 条：先定比例），旧的整张房间底图不再用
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

    // ---------- 房间搭建小工具（尺寸都以猫身高为单位）----------

    private static Color Hex(string hex)
    {
        Color c;
        return ColorUtility.TryParseHtmlString(hex, out c) ? c : Color.magenta;
    }

    /// <summary>外壳方块：大小和位置由 RoomLayout 定，这里只定颜色和层。</summary>
    private static SpriteRenderer MakeBlock(string name, string layer, int order, string hex, Transform parent)
    {
        return MakeSprite(name, _block, Vector2.zero, Vector2.one, layer, Hex(hex), parent, order, _lit).GetComponent<SpriteRenderer>();
    }

    /// <summary>固定大小的方块（门、窗、壁炉），底部中心对齐。</summary>
    private static Transform BlockAt(string name, string layer, int order, string hex, Vector2 sizeCats, Transform parent)
    {
        return MakeSprite(name, _block, Vector2.zero, sizeCats * CatH, layer, Hex(hex), parent, order, _lit).transform;
    }

    private static Sprite LoadProp(string file)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/" + file + ".png");
        if (sprite == null)
            Debug.LogWarning("T05a: 找不到 " + ArtDir + "/" + file + ".png，先用灰方块代替");
        return sprite;
    }

    /// <summary>按宽度缩放，高度跟着图的比例走（图不变形）。</summary>
    private static Vector2 WidthFit(Sprite sprite, float widthCats)
    {
        Vector2 n = sprite.bounds.size;
        float wv = widthCats * CatH;
        return new Vector2(wv, n.x > 0.0001f ? wv * n.y / n.x : wv);
    }

    /// <summary>按高度缩放，宽度跟着图的比例走（图不变形）。</summary>
    private static Vector2 HeightFit(Sprite sprite, float heightCats)
    {
        Vector2 n = sprite.bounds.size;
        float hv = heightCats * CatH;
        return new Vector2(n.y > 0.0001f ? hv * n.x / n.y : hv, hv);
    }

    /// <summary>和猫同层的东西按脚底（轴心）排前后，不按图中心。</summary>
    private static void SortByFeet(GameObject go)
    {
        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        if (sr != null)
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
    }

    /// <summary>
    /// 摆一件抠好的家具图。widthCats > 0 按宽缩放，否则按 heightCats 缩放；图不变形。
    /// 找不到图时用灰方块代替，场景照样能搭。
    /// </summary>
    private static Transform Prop(string name, string file, float widthCats, float heightCats, string layer, int order, Transform parent)
    {
        Sprite sprite = LoadProp(file);
        GameObject go;
        if (sprite == null)
        {
            Vector2 size = new Vector2(widthCats > 0f ? widthCats : heightCats * 0.6f, heightCats > 0f ? heightCats : widthCats * 0.8f);
            go = MakeSprite(name, _block, Vector2.zero, size * CatH, layer, Hex("#808080"), parent, order, _lit);
        }
        else
        {
            Vector2 size = widthCats > 0f ? WidthFit(sprite, widthCats) : HeightFit(sprite, heightCats);
            go = MakeSprite(name, sprite, Vector2.zero, size, layer, Color.white, parent, order, _lit);
        }

        if (layer == "Characters")
            SortByFeet(go);
        return go.transform;
    }

    /// <summary>登记给 RoomLayout：布局点（%）+ 偏移（猫）+ 夹边半宽（猫）。</summary>
    private static void Add(RoomLayout layout, string label, Transform target, float px, float py,
        float offsetXCats, float offsetYCats, float halfWidthCats)
    {
        RoomLayout.Item item = new RoomLayout.Item();
        item.label = label;
        item.target = target;
        item.layout = new Vector2(px, py);
        item.offsetCats = new Vector2(offsetXCats, offsetYCats);
        item.halfWidthCats = halfWidthCats;
        layout.items.Add(item);
    }

    /// <summary>家具脚下挡路的那块地：底边和家具底边对齐。</summary>
    private static BoxCollider2D Footprint(RoomLayout layout, string name, Vector2 sizeCats, float px, float py,
        float offsetXCats, float halfWidthCats, Transform parent)
    {
        BoxCollider2D collider = MakeCollider(name, Vector2.zero, sizeCats * CatH, parent);
        Add(layout, null, collider.transform, px, py, offsetXCats, sizeCats.y * 0.5f, halfWidthCats);
        return collider;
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
        shape.randomDirectionAmount = 0f;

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

        Sprite table = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/room_fg_table.png");
        Sprite[] walkFrames = LoadFrames("cat_side_walk_", 5);
        if (table == null || _block == null || _soft == null || walkFrames[0] == null)
        {
            Debug.LogError("T05a: 缺少素材（桌子、猫走路帧、block.png 或 soft.png），先跑一次 GameJam/T05a Slice Art");
            return;
        }

        GameObject world = new GameObject("World");
        GameObject roomGo = new GameObject("Room");
        roomGo.transform.SetParent(world.transform, false);
        RoomLayout layout = roomGo.AddComponent<RoomLayout>();
        layout.catHeight = CatH;
        layout.cam = cam;

        GameObject blockersRoot = new GameObject("Blockers");
        blockersRoot.transform.SetParent(world.transform, false);
        Transform w = world.transform;

        // ---- 房子外壳：纯色方块，位置和大小由 RoomLayout 按滑块算 ----
        // 屋外雪地：只接收屋外光
        layout.snowGround = MakeBlock("SnowGround", "Default", -5, "#CCCAD5", w);
        layout.backWall = MakeBlock("BackWall", "Background", 0, "#7A5E4A", w);
        layout.leftWall = MakeBlock("LeftWall", "Background", 1, "#6E5442", w);
        layout.rightWall = MakeBlock("RightWall", "Background", 1, "#6E5442", w);
        layout.floorBlock = MakeBlock("FloorBlock", "Floor", 0, "#B39074", w);
        layout.frontWall = MakeBlock("FrontWall", "Foreground", -1, "#5A4434", w);

        BoxCollider2D floor = MakeCollider("Floor", Vector2.zero, Vector2.one, w);
        layout.floorCollider = floor;

        // 落雪三层：在 Default 层，被房子挡住，只在屋外露出来
        layout.snow.Add(MakeParticles("SnowFar", w, Vector3.zero, "Default", 1,
            22f, 0.9f, 1.4f, 0.05f, 0.08f, 9f, new Color(0.86f, 0.88f, 0.95f, 0.55f), new Vector2(ViewW, 0.4f)));
        layout.snow.Add(MakeParticles("SnowMid", w, Vector3.zero, "Default", 1,
            14f, 1.4f, 2.1f, 0.09f, 0.14f, 7f, new Color(0.90f, 0.92f, 0.97f, 0.7f), new Vector2(ViewW, 0.4f)));
        layout.snow.Add(MakeParticles("SnowNear", w, Vector3.zero, "Default", 1,
            7f, 2.0f, 3.0f, 0.16f, 0.24f, 5.5f, new Color(0.94f, 0.95f, 0.98f, 0.8f), new Vector2(ViewW, 0.4f)));

        // ---- 门、窗、壁炉：先用方块，标上名字（尺寸以猫身高为单位）----
        // 门在左墙带正中，高约 1.6 个猫；侧墙是斜着看的，门画得窄
        // （墙、壁炉、门窗在 Background 层，比地板低一层，所以都不能伸进地板范围，否则被地板盖住）
        Add(layout, "门", BlockAt("Door", "Background", 2, "#4A372C", new Vector2(0.45f, 1.6f), w), 3f, 48f, 0f, 0f, 0f);
        // 窗嵌在后墙上
        Add(layout, "窗", BlockAt("Window", "Background", 2, "#3A4060", new Vector2(1.3f, 0.8f), w), 36f, 26f, 0f, 0f, 0.65f);

        // 壁炉：贴着后墙底边立着（白盒先不做凸出来的炉台）；炉口、烟囱、火光、烟都跟着它走
        const float FireHalf = 0.75f;
        Vector2 fireplaceSize = new Vector2(1.5f, 1.5f);
        Add(layout, "壁炉", BlockAt("Fireplace", "Background", 3, "#8A8580", fireplaceSize, w), 62f, 31f, 0f, 0f, FireHalf);
        Add(layout, null, BlockAt("Chimney", "Background", 2, "#7E7974", new Vector2(0.55f, 0.5f), w), 62f, 31f, 0f, fireplaceSize.y - 0.05f, FireHalf);
        Add(layout, null, BlockAt("FireMouthBlock", "Background", 4, "#2A1E1A", new Vector2(0.8f, 0.6f), w), 62f, 31f, 0f, 0.05f, FireHalf);

        GameObject mouth = new GameObject("FireMouth");
        mouth.transform.SetParent(w, false);
        Add(layout, null, mouth.transform, 62f, 31f, 0f, 0.35f, FireHalf);
        layout.fireMouth = mouth.transform;

        // 壁炉的碰撞：整块（点它添柴；底边压进地板一点点，猫走到炉前就停）
        BoxCollider2D fireplace = MakeCollider("FireplaceCollider", Vector2.zero, fireplaceSize * CatH, blockersRoot.transform);
        Add(layout, null, fireplace.transform, 62f, 31f, 0f, fireplaceSize.y * 0.5f, FireHalf);

        // 炉口发光：柔和光斑，不是实心方块
        GameObject glowGo = MakeSprite("FireGlow", _soft, Vector2.zero, new Vector2(1.2f, 1.2f) * CatH,
            "FX", Color.white, w, 1, CreateGlowMaterial());
        Add(layout, null, glowGo.transform, 62f, 31f, 0f, 0.35f, FireHalf);
        SpriteRenderer glow = glowGo.GetComponent<SpriteRenderer>();

        // 烟囱冒烟
        ParticleSystem smoke = MakeParticles("ChimneySmoke", w, Vector3.zero, "FX", 2,
            3.5f, 0.35f, 0.6f, 0.25f, 0.5f, 4.5f, new Color(0.72f, 0.72f, 0.78f, 0.35f), new Vector2(0.15f, 0.1f));
        Add(layout, null, smoke.transform, 62f, 31f, 0f, fireplaceSize.y + 0.45f, FireHalf);

        // ---- 墙带上的小件（玩家走不到）----
        Add(layout, null, Prop("Hooks", "prop_hooks", 0f, 0.85f, "Props", 0, w), 93f, 38f, 0f, 0f, 0f);
        // 温度计挂在壁炉右边的墙上，横向跟着壁炉走
        Add(layout, null, Prop("Thermometer", "prop_thermometer", 0f, 0.6f, "Props", 0, w), 62f, 22f, FireHalf + 0.25f, 0f, FireHalf);
        // 木牌挂在后墙左角（房子缩小后门上方放不下）
        Add(layout, null, Prop("Board", "prop_board", 0.5f, 0f, "Props", 0, w), 14f, 24f, 0f, 0f, 0.25f);

        // ---- 地上的家具：大小按猫定，和猫同一层，按脚底 Y 排序 ----
        // 地毯压成 2:1 的椭圆，铺在地板上
        GameObject rug = MakeSprite("Rug", LoadProp("prop_rug"), Vector2.zero, new Vector2(2.2f, 1.1f) * CatH,
            "Floor", Color.white, w, 1, _lit);
        Add(layout, null, rug.transform, 18f, 62f, 0f, 0f, 1.1f);

        GameObject tableGo = MakeSprite("Table", table, Vector2.zero, WidthFit(table, 1.85f), "Characters", Color.white, w, 0, _lit);
        SortByFeet(tableGo);
        Add(layout, null, tableGo.transform, 38f, 76f, 0f, 0f, 0.925f);

        // 凳子紧挨桌子右边，横向跟着桌子走
        Add(layout, null, Prop("StoolCat", "prop_stoolcat", 0.85f, 0f, "Characters", 0, w), 38f, 80f, 1.425f, 0f, 0.925f);
        Add(layout, null, Prop("Bed", "prop_bed", 1.7f, 0f, "Characters", 0, w), 84f, 80f, 0f, 0f, 0.85f);
        // 柴堆在壁炉右边地上，横向跟着壁炉走
        Add(layout, null, Prop("Woodpile", "prop_woodpile", 1.0f, 0f, "Characters", 0, w), 62f, 42f, FireHalf + 0.55f, 0f, FireHalf);
        Add(layout, null, Prop("TeaTree", "prop_teatree", 0f, 1.2f, "Characters", 0, w), 26f, 38f, 0f, 0f, 0.4f);

        // 挡路的只是家具脚下那块地（猫能走到桌子、床后面，被它们挡住）
        List<Collider2D> blockers = new List<Collider2D>();
        blockers.Add(fireplace);
        blockers.Add(Footprint(layout, "TableCollider", new Vector2(1.55f, 0.35f), 38f, 76f, 0f, 0.925f, blockersRoot.transform));
        blockers.Add(Footprint(layout, "StoolsCollider", new Vector2(0.7f, 0.3f), 38f, 80f, 1.425f, 0.925f, blockersRoot.transform));
        blockers.Add(Footprint(layout, "BedCollider", new Vector2(1.5f, 0.8f), 84f, 80f, 0f, 0.85f, blockersRoot.transform));
        blockers.Add(Footprint(layout, "WoodpileCollider", new Vector2(0.9f, 0.4f), 62f, 42f, FireHalf + 0.55f, FireHalf, blockersRoot.transform));
        blockers.Add(Footprint(layout, "TeaTreeCollider", new Vector2(0.45f, 0.25f), 26f, 38f, 0f, 0.4f, blockersRoot.transform));

        // 暗处排线叠加：盖住整间屋，地板中间留干净（位置由 RoomLayout 算）
        Material hatch = CreateHatchMaterial();
        GameObject hatchGo = MakeSprite("HatchOverlay", _block, Vector2.zero, Vector2.one,
            "Foreground", Color.white, w, 0, hatch);
        layout.hatchOverlay = hatchGo.GetComponent<SpriteRenderer>();
        layout.hatchMaterial = hatch;
        // 找不到排线着色器时关掉这层，不然会是一块白板盖住整间屋
        layout.hatchOverlay.enabled = hatch != null;

        // ---- 玩家：侧面走路 5 帧，身高 = 1 个猫 ----
        GameObject playerGo = MakeSprite("Player", walkFrames[0], Vector2.zero, HeightFit(walkFrames[0], 1f),
            "Characters", Color.white, w, 0, _lit);
        SortByFeet(playerGo);
        SpriteRenderer playerRenderer = playerGo.GetComponent<SpriteRenderer>();
        // 碰撞框只框脚下一小块（本地坐标，要除掉精灵的缩放）
        float playerScale = playerGo.transform.localScale.y;
        BoxCollider2D playerCollider = playerGo.AddComponent<BoxCollider2D>();
        playerCollider.size = new Vector2(0.4f * CatH, 0.2f * CatH) / playerScale;
        playerCollider.offset = new Vector2(0f, 0.1f * CatH) / playerScale;
        layout.player = playerGo.transform;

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
        Add(layout, null, fireGo.transform, 62f, 31f, 0f, 0.5f, FireHalf);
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
        // 马灯在桌子右端
        Add(layout, null, lanternGo.transform, 38f, 76f, 0.7f, 0.72f, 0.925f);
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
        controller.layout = layout;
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

        // 按上次拖好的比例（没有就用默认）摆一遍，存进场景
        layout.controller = controller;
        layout.LoadSaved();
        layout.Apply();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        Debug.Log("T05a: 白盒场景搭建完成，物件 " + world.GetComponentsInChildren<SpriteRenderer>().Length + " 个精灵");
    }
}
