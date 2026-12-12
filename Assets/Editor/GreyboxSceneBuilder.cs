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
/// T05a 场景搭建器。全部通过编辑器 API 生成，不手写 Unity 序列化文件。
/// 〔2026-12-12 Claude 改：房间不再用方块白盒，改成一整张画好的房间图〕
/// 房间图和布局数据在 Assets/Art/Room/：room_main.jpg（整张图）、room_main.json（地板、家具、炉口等的像素坐标）。
/// 先跑 tools/art/cut_room.py 把图切成“屋里一层 + 会挡住猫的家具”，这里再按 JSON 摆进场景：
///   屋外整张图（只吃屋外光）→ 屋里一层（吃屋里的光和炉火）→ 家具前景（和猫一起按脚底排前后）。
/// 图片铺满整个画面：图高 = 画面高 10.8，像素每单位 = 图高 / 10.8。猫的身高 = 门高 / 1.6。
/// </summary>
public static class GreyboxSceneBuilder
{
    private const string ArtDir = "Assets/Art/Placeholder";
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const float ViewH = 10.8f;


    private static Material _lit;
    private static Material _unlit;
    private static Sprite _block;
    private static Sprite _soft;

    private const string RoomDir = "Assets/Art/Room";
    private const string RoomJson = RoomDir + "/room_main.json";

    private static RoomData _room;
    private static float _ppu;
    private static float _catH;

    [MenuItem("GameJam/T05a Build Room")] // 〔2026-12-12 Claude 改：菜单改名，先读房间 JSON〕
    public static void Build()
    {
        EnsureFolders();
        MoveLegacyArt();
        CreateBlockTexture();
        CreateSoftTexture();
        AssetDatabase.Refresh();

        _room = LoadRoom();
        if (_room == null)
            return;
        _ppu = _room.height / ViewH;
        _catH = _room.doorHeightPx / 1.6f / _ppu;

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

    // 〔2026-12-12 Claude 改：加房间图、屋里层、立着的东西的导入设置〕
    private static void ConfigureImports()
    {
        for (int i = 0; i < 5; i++)
            ConfigureSprite(ArtDir + "/cat_side_walk_0" + i + ".png", 540f, SpriteAlignment.BottomCenter, 2048, TextureImporterCompression.Uncompressed);

        ConfigureSprite(ArtDir + "/soft.png", 100f, SpriteAlignment.Center, 512, TextureImporterCompression.Uncompressed);
        ConfigureSprite(ArtDir + "/block.png", 8f, SpriteAlignment.BottomCenter, 512, TextureImporterCompression.Uncompressed);

        // 房间各层：和原图同一个像素每单位、不压缩，叠起来才能严丝合缝
        ConfigureSprite(RoomDir + "/" + _room.image, _ppu, SpriteAlignment.Center, 2048, TextureImporterCompression.Uncompressed);
        ConfigureSprite(RoomDir + "/" + InsideFile(), _ppu, SpriteAlignment.Center, 2048, TextureImporterCompression.Uncompressed);
        for (int i = 0; i < _room.occluders.Length; i++)
        {
            RoomPoly occ = _room.occluders[i];
            RectInt box = Box(occ.points, OutlineMargin());
            Vector2 pivot = new Vector2(0.5f, box.height > 0 ? (box.yMax - occ.sortY) / box.height : 0f);
            ConfigureSprite(RoomDir + "/" + OccluderFile(occ), _ppu, SpriteAlignment.Custom, 2048, TextureImporterCompression.Uncompressed, pivot);
        }
    }

    private static void ConfigureSprite(string path, float ppu, SpriteAlignment alignment, int maxSize, TextureImporterCompression compression)
    {
        ConfigureSprite(path, ppu, alignment, maxSize, compression, new Vector2(0.5f, 0.5f));
    }

    private static void ConfigureSprite(string path, float ppu, SpriteAlignment alignment, int maxSize, TextureImporterCompression compression, Vector2 pivot)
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
        settings.spritePivot = pivot;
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

    // ---------- 房间图的数据和坐标换算 ----------〔2026-12-12 Claude 新建〕

    [System.Serializable]
    private sealed class RoomPoly
    {
        public string name;
        public float sortY;
        public float scale; // 〔2026-12-12 Claude 改〕不写 = 0，按 1 处理
        public float[] points;
    }

    [System.Serializable]
    private sealed class RoomData
    {
        public string image;
        public int width;
        public int height;
        public float doorHeightPx;
        public float[] house;
        public float[] floor;
        public float[] fireplace;
        public RoomPoly[] blockers;
        public RoomPoly[] occluders;
        public float[] fireMouth;
        public float[] chimneyTop;
        public float[] lantern;
        public float[] playerStart;
        public float[] cleanRect;
        public float[] demo;
        public int outlinePx; // 〔2026-12-12 Claude 改〕立着的东西外面描的轮廓宽度（像素）
    }

    private static RoomData LoadRoom()
    {
        if (!File.Exists(RoomJson))
        {
            Debug.LogError("T05a: 找不到 " + RoomJson);
            return null;
        }

        RoomData data = JsonUtility.FromJson<RoomData>(File.ReadAllText(RoomJson));
        if (data == null || data.width <= 0 || data.height <= 0 || data.floor == null || data.occluders == null || data.blockers == null)
        {
            Debug.LogError("T05a: " + RoomJson + " 内容不完整");
            return null;
        }

        string missing = null;
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(RoomDir + "/" + InsideFile(data)) == null)
            missing = InsideFile(data);
        for (int i = 0; i < data.occluders.Length && missing == null; i++)
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(RoomDir + "/" + OccluderFile(data.occluders[i])) == null)
                missing = OccluderFile(data.occluders[i]);
        }
        if (missing != null)
        {
            Debug.LogError("T05a: 缺少 " + RoomDir + "/" + missing + "，先在仓库根目录跑 python3 tools/art/cut_room.py " + RoomJson);
            return null;
        }

        return data;
    }

    private static string InsideFile()
    {
        return InsideFile(_room);
    }

    private static string InsideFile(RoomData data)
    {
        return Path.GetFileNameWithoutExtension(data.image) + "_inside.png";
    }

    private static string OccluderFile(RoomPoly occ)
    {
        return "occ_" + occ.name.ToLowerInvariant() + ".png";
    }

    /// <summary>图片像素（原点左上）换成世界坐标（原点在画面中心）。</summary>
    private static Vector2 W(float px, float py)
    {
        return new Vector2((px - _room.width * 0.5f) / _ppu, (_room.height * 0.5f - py) / _ppu);
    }

    private static Vector2 W(float[] xy)
    {
        return W(xy[0], xy[1]);
    }

    private static Vector2[] WPoints(float[] flat)
    {
        Vector2[] pts = new Vector2[flat.Length / 2];
        for (int i = 0; i < pts.Length; i++)
            pts[i] = W(flat[i * 2], flat[i * 2 + 1]);
        return pts;
    }

    /// <summary>
    /// 外接矩形，算法和 tools/art/cut_room.py 的 bbox() 一样（取整数，往外扩 margin，夹在图内）。
    /// 〔2026-12-12 Claude 改：加 margin，给描出来的轮廓留位置〕
    /// </summary>
    private static RectInt Box(float[] flat, int margin)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < flat.Length; i += 2)
        {
            minX = Mathf.Min(minX, flat[i]);
            maxX = Mathf.Max(maxX, flat[i]);
            minY = Mathf.Min(minY, flat[i + 1]);
            maxY = Mathf.Max(maxY, flat[i + 1]);
        }
        int x0 = Mathf.Max(0, (int)minX - margin);
        int y0 = Mathf.Max(0, (int)minY - margin);
        int x1 = Mathf.Min(_room.width, (int)maxX + margin);
        int y1 = Mathf.Min(_room.height, (int)maxY + margin);
        return new RectInt(x0, y0, x1 - x0, y1 - y0);
    }

    /// <summary>立着的东西的图比多边形大一圈：轮廓宽 + 1 像素（和 cut_room.py 一致）。</summary>
    private static int OutlineMargin()
    {
        return _room.outlinePx > 0 ? _room.outlinePx + 1 : 0;
    }

    private static PolygonCollider2D MakePolygon(string name, float[] flat, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        PolygonCollider2D collider = go.AddComponent<PolygonCollider2D>();
        collider.points = WPoints(flat);
        return collider;
    }

    /// <summary>按高度缩放，宽度跟着图的比例走（图不变形）。</summary>
    private static Vector2 HeightFit(Sprite sprite, float heightWorld)
    {
        Vector2 n = sprite.bounds.size;
        return new Vector2(n.y > 0.0001f ? heightWorld * n.x / n.y : heightWorld, heightWorld);
    }

    /// <summary>和猫同层的东西按脚底（轴心）排前后，不按图中心。</summary>
    private static void SortByFeet(GameObject go)
    {
        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        if (sr != null)
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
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

    // 〔2026-12-12 Claude 改：整段重写。房间改成一整张图分层摆放，去掉方块白盒和 RoomLayout 滑块〕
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
        }

        // 图高正好铺满画面
        float viewH = _room.height / _ppu;
        float viewW = viewH * 16f / 9f;
        cam.orthographic = true;
        cam.orthographicSize = viewH * 0.5f;
        cam.transform.position = new Vector3(0f, 0f, -10f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        Color bg;
        if (ColorUtility.TryParseHtmlString("#1E1F38", out bg))
            cam.backgroundColor = bg;

        UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();
        if (camData == null)
            camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;

        Sprite outsideSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RoomDir + "/" + _room.image);
        Sprite insideSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RoomDir + "/" + InsideFile());
        Sprite[] walkFrames = LoadFrames("cat_side_walk_", 5);
        if (outsideSprite == null || insideSprite == null || _block == null || _soft == null || walkFrames[0] == null)
        {
            Debug.LogError("T05a: 缺少素材（房间图、屋里层、猫走路帧、block.png 或 soft.png）");
            return;
        }

        GameObject world = new GameObject("World");
        Transform w = world.transform;
        GameObject roomGo = new GameObject("Room");
        roomGo.transform.SetParent(w, false);
        Transform room = roomGo.transform;
        GameObject blockersRoot = new GameObject("Blockers");
        blockersRoot.transform.SetParent(w, false);

        // ---- 第 1 层 屋外：整张图，Default 层，只吃屋外光（ART_BIBLE 5.2）----
        MakeLayer("Outside", outsideSprite, "Default", -5, room);

        // 落雪三层：也在 Default 层，被屋里那层盖住，只在屋外露出来
        Vector3 snowTop = new Vector3(0f, viewH * 0.5f + 0.3f, 0f);
        Vector2 snowBox = new Vector2(viewW * 1.1f, 0.4f);
        MakeParticles("SnowFar", w, snowTop, "Default", 1,
            22f, 0.9f, 1.4f, 0.05f, 0.08f, 9f, new Color(0.86f, 0.88f, 0.95f, 0.55f), snowBox);
        MakeParticles("SnowMid", w, snowTop, "Default", 1,
            14f, 1.4f, 2.1f, 0.09f, 0.14f, 7f, new Color(0.90f, 0.92f, 0.97f, 0.7f), snowBox);
        MakeParticles("SnowNear", w, snowTop, "Default", 1,
            7f, 2.0f, 3.0f, 0.16f, 0.24f, 5.5f, new Color(0.94f, 0.95f, 0.98f, 0.8f), snowBox);

        // ---- 第 2 层 屋里：墙 + 地板 + 贴墙的小东西，Floor 层，吃屋里的光和炉火 ----
        MakeLayer("Inside", insideSprite, "Floor", 0, room);

        // ---- 第 3 层 立着的东西：每件一张图，和猫同在 Characters 层，按脚底线排前后 ----
        // 图片的轴心在它的脚底线（sortY）上，摆在 W(外接矩形中心 x, sortY)，像素和底图严丝合缝。
        // 猫的脚比这条线高（更靠里）→ 猫被它挡住；猫的脚比这条线低（更靠外）→ 猫挡住它。
        int outline = OutlineMargin();
        GameObject occRoot = new GameObject("StandingObjects");
        occRoot.transform.SetParent(room, false);
        for (int i = 0; i < _room.occluders.Length; i++)
        {
            RoomPoly occ = _room.occluders[i];
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(RoomDir + "/" + OccluderFile(occ));
            if (sprite == null)
                continue;
            RectInt box = Box(occ.points, outline);
            GameObject go = MakeLayer(occ.name, sprite, "Characters", 0, occRoot.transform);
            go.transform.position = W(box.x + box.width * 0.5f, occ.sortY);
            // scale 不写就是 1；大于 1 时以脚底线中点为中心放大，原图那件会被盖住
            float s = occ.scale > 0f ? occ.scale : 1f;
            go.transform.localScale = new Vector3(s, s, 1f);
            SortByFeet(go);
        }

        // ---- 走路范围和挡路 ----
        PolygonCollider2D floor = MakePolygon("Floor", _room.floor, w);
        PolygonCollider2D fireplace = MakePolygon("Fireplace", _room.fireplace, blockersRoot.transform);
        List<Collider2D> blockers = new List<Collider2D>();
        blockers.Add(fireplace);
        for (int i = 0; i < _room.blockers.Length; i++)
            blockers.Add(MakePolygon(_room.blockers[i].name + "Footprint", _room.blockers[i].points, blockersRoot.transform));

        // ---- 炉火：发光、烟、火光 ----
        Vector2 mouth = W(_room.fireMouth);
        GameObject glowGo = MakeSprite("FireGlow", _soft, mouth, new Vector2(1f, 1f) * _catH,
            "FX", Color.white, w, 1, CreateGlowMaterial());
        SpriteRenderer glow = glowGo.GetComponent<SpriteRenderer>();

        MakeParticles("ChimneySmoke", w, W(_room.chimneyTop), "FX", 2,
            3.5f, 0.35f, 0.6f, 0.25f, 0.5f, 4.5f, new Color(0.72f, 0.72f, 0.78f, 0.35f), new Vector2(0.15f, 0.1f));

        // 暗处排线叠加：盖住房子范围，地板中间留一块干净的
        Material hatch = CreateHatchMaterial();
        RectInt houseBox = Box(_room.house, 0);
        Vector2 houseSize = new Vector2(houseBox.width, houseBox.height) / _ppu;
        GameObject hatchGo = MakeSprite("HatchOverlay", _block, W(houseBox.x + houseBox.width * 0.5f, houseBox.yMax), houseSize,
            "Foreground", Color.white, w, 0, hatch);
        hatchGo.GetComponent<SpriteRenderer>().enabled = hatch != null;
        if (hatch != null && _room.cleanRect != null && _room.cleanRect.Length >= 4)
        {
            Vector2 c = W(_room.cleanRect[0], _room.cleanRect[1]);
            hatch.SetVector("_CleanRect", new Vector4(c.x, c.y, _room.cleanRect[2] / _ppu, _room.cleanRect[3] / _ppu));
            EditorUtility.SetDirty(hatch); // 改的是材质资源，要标脏才会存盘
        }

        // ---- 玩家：侧面走路 5 帧，身高 = 门高 / 1.6 ----
        GameObject playerGo = MakeSprite("Player", walkFrames[0], W(_room.playerStart), HeightFit(walkFrames[0], _catH),
            "Characters", Color.white, w, 0, _lit);
        SortByFeet(playerGo);
        SpriteRenderer playerRenderer = playerGo.GetComponent<SpriteRenderer>();
        // 碰撞框只框脚下一小块（本地坐标，要除掉精灵的缩放）
        float playerScale = playerGo.transform.localScale.y;
        BoxCollider2D playerCollider = playerGo.AddComponent<BoxCollider2D>();
        playerCollider.size = new Vector2(0.4f * _catH, 0.2f * _catH) / playerScale;
        playerCollider.offset = new Vector2(0f, 0.1f * _catH) / playerScale;

        SpriteAnimator animator = playerGo.AddComponent<SpriteAnimator>();
        animator.target = playerRenderer;
        animator.frames = walkFrames;
        animator.fps = 10f;

        // ---- 灯光：屋外光只照 Default；屋里环境光照屋里各层；炉火和马灯照屋里（ART_BIBLE 9.1）----
        string[] indoorLayers = new string[] { "Floor", "Props", "Characters", "Foreground", "FX" };
        Color dayColor = new Color(0.604f, 0.651f, 0.737f, 1f);

        Light2D outdoorLight = MakeGlobalLight("OutdoorLight", w, 0.75f, dayColor, new string[] { "Default" });
        Light2D indoorLight = MakeGlobalLight("IndoorAmbient", w, 0.5f, dayColor, indoorLayers);
        // 墙已经和地板在同一张“屋里”图上，这盏只照 Background 层（现在是空的，留给以后单独的墙件）
        Light2D wallLight = MakeGlobalLight("WallLight", w, 0.3f, dayColor, new string[] { "Background" });

        string[] fireLayers = new string[] { "Floor", "Props", "Characters" };
        Light2D fireLight = MakePointLight("FireLight", w, mouth, 0f, 0.4f, 2f, fireLayers);
        Light2D lanternLight = MakePointLight("LanternLight", w, W(_room.lantern), 0.25f, 0.3f, 1.2f, fireLayers);

        // 后期：暗角 + 调色
        GameObject volumeGo = new GameObject("PostProcess");
        volumeGo.transform.SetParent(w, false);
        Volume volume = volumeGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.profile = CreatePostProcessProfile();

        // ---- 控制器 + 声音 ----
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
        controller.glowMaterial = glow.sharedMaterial;
        controller.hatchMaterial = hatch;
        controller.glowBaseScale = glowGo.transform.localScale;
        controller.playerBaseScale = playerGo.transform.localScale;
        controller.firePosition = mouth;
        // 火光外半径上限 = 画面宽的一半；猫横穿整块地板 0.6 秒（TASKS T05a 要求 ≤ 0.8 秒）
        controller.fireRadiusMax = viewW * 0.5f;
        controller.moveSpeed = floor.bounds.size.x / 0.6f;

        controller.fireSource = MakeLoop(controllerGo, "Assets/Audio/fire_loop.wav", 0f);
        controller.windSource = MakeLoop(controllerGo, "Assets/Audio/wind_loop.wav", 0.5f);
        controller.bgmSource = MakeLoop(controllerGo, "Assets/Audio/bgm_loop.wav", 0.35f);

        GreyboxCapture capture = controllerGo.AddComponent<GreyboxCapture>();
        capture.controller = controller;
        if (_room.demo != null)
        {
            capture.demoPoints = new Vector2[_room.demo.Length / 2];
            for (int i = 0; i < capture.demoPoints.Length; i++)
                capture.demoPoints[i] = W(_room.demo[i * 2], _room.demo[i * 2 + 1]);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        Debug.Log("T05a: 房间场景搭建完成，立着的东西 " + occRoot.transform.childCount + " 件，挡路 " + blockers.Count + " 块");
    }

    /// <summary>房间的一层图：轴心已经在导入设置里定好，这里只管放进场景、上灯光材质。</summary>
    private static GameObject MakeLayer(string name, Sprite sprite, string layer, int order, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (_lit != null)
            sr.material = _lit;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return go;
    }

    private static Light2D MakeGlobalLight(string name, Transform parent, float intensity, Color color, string[] layers)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Light2D light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Global;
        light.intensity = intensity;
        light.color = color;
        for (int i = 0; i < layers.Length; i++)
            light.AddTargetSortingLayer(layers[i]);
        return light;
    }

    private static Light2D MakePointLight(string name, Transform parent, Vector2 position, float intensity,
        float innerRadius, float outerRadius, string[] layers)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        Light2D light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = new Color(1f, 0.690f, 0.400f, 1f);
        light.intensity = intensity;
        light.falloffIntensity = 0.7f;
        light.pointLightInnerRadius = innerRadius;
        light.pointLightOuterRadius = outerRadius;
        for (int i = 0; i < layers.Length; i++)
            light.AddTargetSortingLayer(layers[i]);
        return light;
    }

    private static AudioSource MakeLoop(GameObject host, string clipPath, float volume)
    {
        AudioSource source = host.AddComponent<AudioSource>();
        source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
        source.loop = true;
        source.playOnAwake = false;
        source.volume = volume;
        return source;
    }
}
