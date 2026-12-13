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
    private const float CrossSeconds = 1.6f;      // 〔2026-12-12 Claude 新建〕横穿整块地板用几秒（GDD 3.1：约 1.5 秒，不超过 2 秒）
    private const float StrideCatHeights = 2f;    // 〔2026-12-12 Claude 新建〕走路动画一个循环走几个猫身高

    private const string RoomDir = "Assets/Art/Room";
    private const string RoomJson = RoomDir + "/room_main.json";
    private const string ViewDir = "Assets/Art/Views"; // 〔2026-12-12 Claude 新建〕窗口、壁炉第一视角的图
    private const string CharDir = "Assets/Art/Characters"; // 〔2026-12-12 Claude 新建〕客人立绘（窗台交易）
    private const string ItemDir = "Assets/Art/Items";      // 〔2026-12-12 Claude 新建〕物品图标（窗台交易）
    private const string UiDir = "Assets/Art/UI";            // 〔2026-12-12 Claude 新建〕界面图（tools/art/cut_ui.py 从 ui_kit_v1.jpg 切的）
    private const int HighlightMargin = 22; // 〔2026-12-12 Claude 新建；同日改 10→22，外光要地方〕要和 tools/art/cut_room.py 的 HL_MARGIN 一致

    // 〔2026-12-12 Claude 新建〕窗框图 view_window_frame.png（864×486）上量的位置，像素，原点左上：窗洞左右、窗洞上沿（横撑下面）、窗台面
    private const float FrameW = 864f, FrameH = 486f;
    private const float OpeningLeftPx = 238f, OpeningRightPx = 588f, OpeningTopPx = 160f, SillTopPx = 425f;
    // 〔2026-12-12 Claude 新建〕窗口画面分层（tools/art/make_window_layers.py）：窗框整体往上挪多少像素，腾出下面给加深的台面；要和脚本的 FRAME_SHIFT 一致
    private const float FrameShiftPx = 96f;
    private static readonly string[] WindowLayers = { "view_window_far", "view_window_ground", "view_window_drift", "view_window_sill", "view_window_light", "view_shadow" };
    private static readonly string[] UiFiles = { "ui_board", "ui_bar", "ui_badge", "ui_scroll",
        "ui_thermometer", "ui_snow_heavy", "ui_snow_light", "ui_bag", "ui_gear", "ui_book", "ui_daydial", "ui_daydial_cap", "ui_daydial_knob", "ui_note", "ui_bell", "icon_flame", "icon_crystal", "ui_hud_panel" }; // 〔2026-12-13 Claude 改〕加餐铃、状态牌图标、左上状态栏 // 〔2026-12-12 Claude 改〕加界面道具图（ART_BIBLE 8.1）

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
        ConfigureSprite(RoomDir + "/" + ShadeFile(), _ppu, SpriteAlignment.Center, 2048, TextureImporterCompression.Uncompressed); // 〔2026-12-12 Claude 改〕
        for (int i = 0; i < _room.occluders.Length; i++)
        {
            RoomPoly occ = _room.occluders[i];
            RectInt box = Box(occ.points, OutlineMargin());
            Vector2 pivot = new Vector2(0.5f, box.height > 0 ? (box.yMax - occ.sortY) / box.height : 0f);
            ConfigureSprite(RoomDir + "/" + OccluderFile(occ), _ppu, SpriteAlignment.Custom, 2048, TextureImporterCompression.Uncompressed, pivot);
        }

        // 第一视角的图：居中，搭场景时按画面大小缩放铺满〔2026-12-12 Claude 新建〕
        string[] views = { "view_window_bg", "view_window_frame", "view_fireplace_mid" };
        for (int i = 0; i < views.Length; i++)
        {
            string path = ViewDir + "/" + views[i] + ".png";
            if (AssetImporter.GetAtPath(path) != null)
                ConfigureSprite(path, 100f, SpriteAlignment.Center, 2048, TextureImporterCompression.Uncompressed);
        }
        // 窗口画面的分层和货的影子、界面图：一样居中、不压缩〔2026-12-12 Claude 新建〕
        for (int i = 0; i < WindowLayers.Length; i++)
        {
            string path = ViewDir + "/" + WindowLayers[i] + ".png";
            if (AssetImporter.GetAtPath(path) != null)
                ConfigureSprite(path, 100f, SpriteAlignment.Center, 2048, TextureImporterCompression.Uncompressed);
        }
        for (int i = 0; i < UiFiles.Length; i++)
        {
            string path = UiDir + "/" + UiFiles[i] + ".png";
            if (AssetImporter.GetAtPath(path) != null)
                ConfigureSprite(path, 100f, SpriteAlignment.Center, 2048, TextureImporterCompression.Uncompressed);
        }

        // 交互点高亮：提亮图和描边图，和房间图同一个像素每单位〔2026-12-12 Claude 新建〕
        if (_room.hotspots != null)
        {
            for (int i = 0; i < _room.hotspots.Length; i++)
            {
                string n = _room.hotspots[i].name.ToLowerInvariant();
                string[] files = { RoomDir + "/hl_" + n + ".png", RoomDir + "/hlo_" + n + ".png" };
                for (int f = 0; f < files.Length; f++)
                {
                    if (AssetImporter.GetAtPath(files[f]) != null)
                        ConfigureSprite(files[f], _ppu, SpriteAlignment.Center, 2048, TextureImporterCompression.Uncompressed);
                }
            }
        }

        // 窗台交易用的客人立绘（轴心在底边）和物品图标（居中）〔2026-12-12 Claude 新建〕
        for (int i = 0; i < 15; i++)
        {
            string path = GuestFile((GameJam.Core.GuestId)i);
            if (AssetImporter.GetAtPath(path) != null)
                ConfigureSprite(path, 100f, SpriteAlignment.BottomCenter, 1024, TextureImporterCompression.Uncompressed);
        }
        for (int i = 0; i < 8; i++)
        {
            string path = ItemFile((GameJam.Core.ItemId)i);
            if (AssetImporter.GetAtPath(path) != null)
                ConfigureSprite(path, 100f, SpriteAlignment.Center, 512, TextureImporterCompression.Uncompressed);
        }
        // 〔2026-12-12 Claude 新建〕烤好的样子（壁炉里烤完从炉口冒出来）：和物品图标一样居中
        // 〔2026-12-12 Claude 改〕加上拖着走用的不带影子的图（item_*_drag / cooked_*_drag）
        for (int i = 0; i < 8; i++)
        {
            GameJam.Core.ItemId id = (GameJam.Core.ItemId)i;
            foreach (string path in new[] { CookedFile(id), DragFile(id), CookedFile(id).Replace(".png", "_drag.png") })
                if (AssetImporter.GetAtPath(path) != null)
                    ConfigureSprite(path, 100f, SpriteAlignment.Center, 512, TextureImporterCompression.Uncompressed);
        }
        // 〔2026-12-13 Claude 新建〕五件特殊道具（special_*.png，512×512）
        foreach (GameJam.Core.ItemId id in System.Enum.GetValues(typeof(GameJam.Core.ItemId)))
        {
            if (!GameJam.Core.ItemKinds.IsSpecial(id))
                continue;
            string path = ItemFile(id);
            if (AssetImporter.GetAtPath(path) != null)
                ConfigureSprite(path, 100f, SpriteAlignment.Center, 512, TextureImporterCompression.Uncompressed);
        }
        // 〔2026-12-12 Claude 新建〕T15 第二阶段的玩家猫精灵（47 张，256×256，ART_BIBLE 第 10 节：底部中心、PPU 200）。
        // .meta 由编辑器生成，导入设置在这里统一设，不手写 .meta。〔2026-12-12 Claude 改：已接进房间，见 BuildRoom 的 CatAnimator〕
        foreach (string guid in AssetDatabase.FindAssets("player_cat_ t:Texture2D", new[] { CharDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileName(path).StartsWith("player_cat_"))
                ConfigureSprite(path, 200f, SpriteAlignment.BottomCenter, 256, TextureImporterCompression.Uncompressed);
        }
    }

    // 〔2026-12-12 Claude 新建〕客人立绘、物品图标的文件名（ART_BIBLE 第 11 节）
    private static string GuestFile(GameJam.Core.GuestId id)
    {
        return CharDir + "/guest_" + id.ToString().ToLowerInvariant() + ".png";
    }

    private static string ItemFile(GameJam.Core.ItemId id)
    {
        if (GameJam.Core.ItemKinds.IsCooked(id)) // 〔2026-12-13 Claude 新建〕UI #28：熟食格用 cooked_<生的>.png
            return CookedFile(GameJam.Core.ItemKinds.RawOf(id));
        if (GameJam.Core.ItemKinds.IsSpecial(id)) // 〔2026-12-13 Claude 新建〕第 10 条：special_<道具>.png（tools/art/cut_specials.py）
            return ItemDir + "/special_" + id.ToString().ToLowerInvariant() + ".png";
        return ItemDir + "/item_" + id.ToString().ToLowerInvariant() + ".png";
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

    // 〔2026-12-12 Claude 新建：粒子用柔和圆点，不再是没贴图的方块〕
    private static Material CreateParticleMaterial()
    {
        string path = ArtDir + "/SoftParticle.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                return _unlit;
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        if (_soft != null)
            material.mainTexture = _soft.texture;
        EditorUtility.SetDirty(material);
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
        public float[] demo;
        public int outlinePx; // 〔2026-12-12 Claude 改〕立着的东西外面描的轮廓宽度（像素）
        public RoomHotspotData[] hotspots; // 〔2026-12-12 Claude 新建〕窗口、壁炉等走近按 E 的交互点
    }

    // 〔2026-12-12 Claude 新建〕字段说明见 room_main.json 的 note
    [System.Serializable]
    private sealed class RoomHotspotData
    {
        public string name;
        public string label;
        public float[] stand;
        public float[] prompt;
        public float[] light;
        public float[] area;
        public float reachPx;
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

    // 〔2026-12-12 Claude 新建〕暗处遮罩，排线只画在这里
    private static string ShadeFile()
    {
        return Path.GetFileNameWithoutExtension(_room.image) + "_shade.png";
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

    /// <summary>〔2026-12-12 Claude 新建〕正式猫精灵的一组帧：Characters/player_cat_&lt;name&gt;_00.png 起，读到缺号为止。</summary>
    /// <remarks>
    /// 〔2026-12-13 Claude 改〕用户：「猫走动的时候有虚影残影」。查了：走路 12 帧里后 6 帧（06~11）、待机 8 帧里后 4 帧（04~07）
    /// 都是相邻两帧半透明叠在一起生成的过渡帧（和前后两帧的差一样大、半透明像素多 3~8 倍），一播就是重影。
    /// 只读前面清楚的那几帧（max），帧率由调用处减半，走一步的节奏不变。文件留着不删。
    /// </remarks>
    private const int CatCleanWalk = 6, CatCleanIdle = 4;   // 〔2026-12-13 Claude 新建〕走路、待机只用前面不带叠影的帧
    private static Sprite[] LoadCatFrames(string name, int max = 16)
    {
        List<Sprite> frames = new List<Sprite>();
        for (int i = 0; i < max; i++)
        {
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(CharDir + "/player_cat_" + name + "_" + i.ToString("D2") + ".png");
            if (sp == null)
                break;
            frames.Add(sp);
        }
        return frames.ToArray();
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

    // 〔2026-12-12 Claude 改：实测粒子沿本地 Z（朝镜头）飞，烟叠成一个白方块、雪落不下来。
    //   现在把发射器转到 direction 方向；粒子用柔和圆点贴图；drift 是左右飘；fade 时粒子由小变大、先显后隐（烟用）。〕
    private static ParticleSystem MakeParticles(string name, Transform parent, Vector3 position,
        string sortingLayer, int order, float rate, float speedMin, float speedMax,
        float sizeMin, float sizeMax, float lifetime, Color color, Vector2 boxSize,
        Vector2 direction, float drift, bool fade)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        // 粒子沿本地 +Z 发射：把本地 +Z 转到 direction；本地 X 仍是水平方向
        go.transform.rotation = Quaternion.LookRotation(new Vector3(direction.x, direction.y, 0f).normalized, Vector3.forward);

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
        shape.scale = new Vector3(boxSize.x, 0.01f, boxSize.y); // 本地 Y 转成了深度方向，厚度放到本地 Z（沿飞行方向）
        shape.randomDirectionAmount = 0f;

        if (drift > 0f)
        {
            ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-drift, drift);
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        }

        if (fade)
        {
            ParticleSystem.SizeOverLifetimeModule grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.8f));

            ParticleSystem.ColorOverLifetimeModule fadeColor = ps.colorOverLifetime;
            fadeColor.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            fadeColor.color = new ParticleSystem.MinMaxGradient(g);
        }

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        Material particle = CreateParticleMaterial();
        if (particle != null)
            renderer.material = particle;
        renderer.sortingLayerName = sortingLayer;
        renderer.sortingOrder = order;

        return ps;
    }

    // 〔2026-12-12 Claude 改：①已有的配置也每次按这里的数改（以前只在第一次新建时写，改了数不生效）；
    //   ②效果组件存成配置文件的子资源，重开工程不会丢；③亮部不再染暖色——实测雪地被染成黄褐色，
    //   暖色只来自屋里的灯和炉火，屋外保持冷色（ART_BIBLE 9.1）。〕
    private static VolumeProfile CreatePostProcessProfile()
    {
        string path = "Assets/Settings/PostProcess_2D.asset";
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }
        // 旧版本建的配置，效果组件没存成子资源，重开工程后是空的，先清掉
        profile.components.RemoveAll(c => c == null);

        Vignette vignette = GetOrAdd<Vignette>(profile);
        vignette.intensity.Override(0.25f); // 〔2026-12-12 Claude 改：后期修好后实测 0.35 太重，屋角压到一成多亮度〕
        vignette.smoothness.Override(0.5f);

        ColorAdjustments grading = GetOrAdd<ColorAdjustments>(profile);
        grading.contrast.Override(12f);
        grading.saturation.Override(-6f);

        SplitToning toning = GetOrAdd<SplitToning>(profile);
        toning.shadows.Override(new Color(0.42f, 0.44f, 0.58f, 1f)); // 暗部微微偏蓝
        toning.highlights.Override(new Color(0.5f, 0.5f, 0.5f, 1f)); // 灰 = 不染色
        toning.balance.Override(0f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T component;
        if (profile.TryGet(out component))
            return component;
        component = profile.Add<T>(true);
        component.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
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
        if (cam.GetComponent<AudioListener>() == null)
            cam.gameObject.AddComponent<AudioListener>(); // 〔2026-12-12 Claude 改：实测场景没有 AudioListener，听不到声音〕

        Sprite outsideSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RoomDir + "/" + _room.image);
        Sprite insideSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RoomDir + "/" + InsideFile());
        Sprite[] walkFrames = LoadFrames("cat_side_walk_", 5);
        // 〔2026-12-12 Claude 新建〕正式猫精灵（T15 第二阶段）：齐了就用它，缺了还用上面的占位猫
        Sprite[] catSideWalk = LoadCatFrames("side_walk", CatCleanWalk);
        bool realCat = catSideWalk.Length > 0;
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
            22f, 0.9f, 1.4f, 0.05f, 0.08f, 9f, new Color(0.86f, 0.88f, 0.95f, 0.55f), snowBox, Vector2.down, 0.15f, false);
        MakeParticles("SnowMid", w, snowTop, "Default", 1,
            14f, 1.4f, 2.1f, 0.09f, 0.14f, 7f, new Color(0.90f, 0.92f, 0.97f, 0.7f), snowBox, Vector2.down, 0.25f, false);
        MakeParticles("SnowNear", w, snowTop, "Default", 1,
            7f, 2.0f, 3.0f, 0.16f, 0.24f, 5.5f, new Color(0.94f, 0.95f, 0.98f, 0.8f), snowBox, Vector2.down, 0.35f, false);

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
            3.5f, 0.25f, 0.4f, 0.25f, 0.45f, 3f, new Color(0.72f, 0.72f, 0.78f, 0.3f), new Vector2(0.15f, 0.1f), new Vector2(0.25f, 1f), 0.08f, true);

        // 暗处排线叠加〔2026-12-12 Claude 改：实测整块矩形盖满房子、连屋外雪地都有线。
        //   现在用 cut_room.py 生成的「暗处遮罩」（<图名>_shade.png，和原图同尺寸、同位置），只在房子里本来就暗的地方画线〕
        Material hatch = CreateHatchMaterial();
        Sprite shadeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RoomDir + "/" + ShadeFile());
        GameObject hatchGo = MakeLayer("HatchOverlay", shadeSprite, "Foreground", 0, room);
        SpriteRenderer hatchRenderer = hatchGo.GetComponent<SpriteRenderer>();
        hatchRenderer.enabled = hatch != null && shadeSprite != null;
        if (hatch != null)
            hatchRenderer.sharedMaterial = hatch;
        if (shadeSprite == null)
            Debug.LogWarning("T05a: 缺少暗处遮罩 " + ShadeFile() + "，先运行 python3 tools/art/cut_room.py Assets/Art/Room/room_main.json");

        // ---- 玩家：侧面走路 5 帧，身高 = 门高 / 1.6 ----
        // 〔2026-12-12 Claude 改〕正式猫精灵是 256×256 的画布，猫只占下面约 231 像素：按「猫本身 = 门高 / 1.6」放大画布
        Sprite firstFrame = realCat ? catSideWalk[0] : walkFrames[0];
        float frameH = realCat ? _catH * 256f / 231f : _catH;
        GameObject playerGo = MakeSprite("Player", firstFrame, W(_room.playerStart), HeightFit(firstFrame, frameH),
            "Characters", Color.white, w, 0, _lit);
        SortByFeet(playerGo);
        SpriteRenderer playerRenderer = playerGo.GetComponent<SpriteRenderer>();
        // 碰撞框只框脚下一小块（本地坐标，要除掉精灵的缩放）
        float playerScale = playerGo.transform.localScale.y;
        BoxCollider2D playerCollider = playerGo.AddComponent<BoxCollider2D>();
        playerCollider.size = new Vector2(0.4f * _catH, 0.2f * _catH) / playerScale;
        playerCollider.offset = new Vector2(0f, 0.1f * _catH) / playerScale;

        // 〔2026-12-12 Claude 改〕有正式猫精灵时用 CatAnimator（四向走 / 站 / 摇树 / 伸爪 / 睡觉），不再加只会走路的 SpriteAnimator
        SpriteAnimator animator = null;
        CatAnimator catAnim = null;
        if (realCat)
        {
            catAnim = playerGo.AddComponent<CatAnimator>();
            catAnim.target = playerRenderer;
            catAnim.downIdle = LoadCatFrames("down_idle", CatCleanIdle);
            catAnim.downWalk = LoadCatFrames("down_walk", CatCleanWalk);
            catAnim.sideIdle = LoadCatFrames("side_idle", CatCleanIdle);
            catAnim.sideWalk = catSideWalk;
            catAnim.sideReach = LoadCatFrames("side_reach");
            catAnim.sideShake = LoadCatFrames("side_shake");
            catAnim.sideSleep = LoadCatFrames("side_sleep");
            catAnim.upIdle = LoadCatFrames("up_idle", CatCleanIdle);
            catAnim.upWalk = LoadCatFrames("up_walk", CatCleanWalk);
            catAnim.upReach = LoadCatFrames("up_reach");
            catAnim.upShake = LoadCatFrames("up_shake");
            // 〔2026-12-13 沃克巴蒂 新建〕UI #24：猫脚下的影子，用窗台货物底下那张 view_shadow.png
            catAnim.shadowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ViewDir + "/view_shadow.png");
            if (catAnim.downIdle.Length > 0)
                playerRenderer.sprite = catAnim.downIdle[0]; // 开局面朝玩家
        }
        else
        {
            animator = playerGo.AddComponent<SpriteAnimator>();
            animator.target = playerRenderer;
            animator.frames = walkFrames;
            animator.fps = 10f; // 下面按走路速度重新算〔2026-12-12 Claude 改〕
        }

        // ---- 灯光：屋外光只照 Default；屋里环境光照屋里各层；炉火和马灯照屋里（ART_BIBLE 9.1）----
        string[] indoorLayers = new string[] { "Floor", "Props", "Characters", "Foreground", "FX" };
        Color dayColor = new Color(0.880f, 0.950f, 1.000f, 1f); // 只是初值，运行时由 GreyboxController 按时间和火势算〔2026-12-12 Claude 改〕

        Light2D outdoorLight = MakeGlobalLight("OutdoorLight", w, 1.4f, dayColor, new string[] { "Default" });
        Light2D indoorLight = MakeGlobalLight("IndoorAmbient", w, 1.12f, dayColor, indoorLayers);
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
        // 〔2026-12-12 Claude 改：原来写的是 volume.profile——那是运行时的临时副本，不存进场景，
        //   Main.unity 里存下的是空的（sharedProfile: {fileID: 0}），暗角和调色从来没生效。要赋 sharedProfile。〕
        volume.sharedProfile = CreatePostProcessProfile();

        // ---- 控制器 + 声音 ----
        GameObject controllerGo = new GameObject("GreyboxController");
        GreyboxController controller = controllerGo.AddComponent<GreyboxController>();
        controller.cam = cam;
        controller.player = playerGo.transform;
        controller.playerCollider = playerCollider;
        controller.playerRenderer = playerRenderer;
        controller.animator = animator;
        controller.cat = catAnim; // 〔2026-12-12 Claude 新建〕
        if (catAnim != null)
            catAnim.controller = controller;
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
        // 火光外半径上限 = 画面宽的一半
        controller.fireRadiusMax = viewW * 0.5f;
        // 〔2026-12-12 Claude 改：用户和实机都说 0.6 秒横穿太快、腿跟不上，像贴地滑。
        //   改成横穿整块地板 CrossSeconds 秒（GDD 3.1），走路动画的帧率跟着速度算：一个循环（5 帧）走 StrideCatHeights 个猫身高。〕
        controller.moveSpeed = floor.bounds.size.x / CrossSeconds;
        if (animator != null)
            animator.fps = Mathf.Clamp(walkFrames.Length * controller.moveSpeed / (StrideCatHeights * _catH), 10f, 20f);
        if (catAnim != null)
        {
            // 〔2026-12-13 Claude 改〕走路只剩 6 帧，帧率跟着减半（下限 10 → 5），一个循环走的距离不变；待机 4 帧放慢到 2 帧/秒（原来 8 帧 4 帧/秒）
            catAnim.walkFps = Mathf.Clamp(catSideWalk.Length * controller.moveSpeed / (StrideCatHeights * _catH), 5f, 20f);
            catAnim.idleFps = 2f;
        }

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

        // ---- 交互点和第一视角：走近窗口 / 壁炉按 E 切画面（GDD 2.3、2.4、3.3）〔2026-12-12 Claude 新建〕----
        RoomHotspots hotspots = controllerGo.AddComponent<RoomHotspots>();
        hotspots.controller = controller;
        hotspots.cam = cam;
        controller.hotspots = hotspots;
        BuildUiKit(controllerGo);
        BuildHotspots(hotspots, w, room, controller, cam, viewW, viewH);

        // ---- 一天的循环（docs/design/PLAY_FEEL.md）〔2026-12-12 Claude 新建〕----
        // DayHud：第几天 + 火柴、体温 / 火 / 冰晶、温度计和特殊客人头像、外婆的便签、屋里的物品栏、夜里日记。
        // RoomActions：茶树（屋里摇）、床（睡前卡片）。调试面板默认藏起来，H 打开。
        controller.showHud = false;
        DayHud hud = controllerGo.AddComponent<DayHud>();
        hud.controller = controller;
        hud.hotspots = hotspots;
        hud.guestSprites = GuestSprites();
        hud.itemSprites = ItemSprites();
        RoomActions actions = controllerGo.AddComponent<RoomActions>();
        actions.controller = controller;
        actions.hotspots = hotspots;
        actions.cam = cam;
        actions.tree = occRoot.transform.Find("TeaTree");
        if (actions.tree == null)
            Debug.LogWarning("T05a: StandingObjects 里没有 TeaTree（room_main.json 的 occluders），摇树时树不会晃");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        Debug.Log("T05a: 房间场景搭建完成，立着的东西 " + occRoot.transform.childCount + " 件，挡路 " + blockers.Count + " 块");
    }

    /// <summary>界面画风：把 Assets/Art/UI 的图挂到 UiKit 上（按钮、告示板、物品栏都从这里取图）。图不在就退回纯色块。〔2026-12-12 Claude 新建〕</summary>
    private static void BuildUiKit(GameObject host)
    {
        UiKit kit = host.AddComponent<UiKit>();
        kit.board = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_board.png");
        kit.note = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_note.png"); // 〔2026-12-13 Claude 新建〕外婆的便签
        kit.bell = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_bell.png"); // 〔2026-12-13 Claude 新建〕窗台餐铃（没这张图时游戏里自己画）
        kit.uiFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/MaShanZheng-Regular.ttf"); // 〔2026-12-13 Claude 新建〕全游戏的毛笔字（用户定）
        kit.iconHeart = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/icon_heart.png"); // 〔2026-12-13 Claude 新建〕状态牌图标
        kit.iconFlame = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/icon_flame.png");
        kit.iconCrystal = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/icon_crystal.png");
        kit.hudPanel = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_hud_panel.png"); // 〔2026-12-13 Claude 新建〕左上状态栏
        kit.bar = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_bar.png");
        kit.badge = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_badge.png");
        kit.scroll = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_scroll.png");
        // 〔2026-12-12 Claude 新建〕界面道具图：木框温度计、物品栏上的雪、挎包、齿轮（ART_BIBLE 8.1）。缺了就用原来的画法
        kit.thermometer = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_thermometer.png");
        kit.snowHeavy = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_snow_heavy.png");
        kit.snowLight = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_snow_light.png");
        kit.bag = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_bag.png");
        kit.gear = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_gear.png");
        kit.silhouette = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/SilhouetteGlow.shader"); // 〔2026-12-13 Claude 新建〕外轮廓高光
        kit.daydial = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_daydial.png"); // 〔2026-12-12 Claude 新建〕
        kit.daydialCap = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_daydial_cap.png"); // 〔2026-12-12 Claude 新建〕会动的指针
        kit.daydialKnob = AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + "/ui_daydial_knob.png");
        if (kit.board == null || kit.bar == null || kit.badge == null)
            Debug.LogWarning("T05a: " + UiDir + " 里缺界面图（ui_board / ui_bar / ui_badge），按钮会是纯色块。先拉 main（图在 main 上），或跑 python3 tools/art/cut_ui.py <ui_kit_v1.jpg>");

        // 〔2026-12-12 Claude 新建〕点击、成交、不行、添柴的短音效（tools/audio/gen_sfx.py 合成）
        kit.tap = Sfx("sfx_tap");
        kit.select = Sfx("sfx_select");
        kit.whoosh = Sfx("sfx_whoosh");
        kit.coin = Sfx("sfx_coin");
        kit.refuse = Sfx("sfx_refuse");
        kit.wood = Sfx("sfx_wood");
        kit.pick = Sfx("sfx_pick");
        kit.drop = Sfx("sfx_drop");
        kit.knock = Sfx("sfx_knock"); // 〔2026-12-12 Claude 新建〕敲窗、冷风、擦霜
        kit.gust = Sfx("sfx_gust");
        kit.wipe = Sfx("sfx_wipe");
        if (kit.tap == null || kit.coin == null)
            Debug.LogWarning("T05a: Assets/Audio 里缺音效 sfx_*.wav，点击没有声音。跑 python3 tools/audio/gen_sfx.py");
    }

    private static AudioClip Sfx(string name)
    {
        return AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + name + ".wav");
    }

    /// <summary>
    /// 按 room_main.json 的 hotspots 摆交互点：点击区（多边形，不挡路）、猫站的位置、提示框位置，
    /// 再给窗口、壁炉各搭一个第一视角画面（UI 排序层、不吃灯光，运行时由 RoomHotspots 按房间的光染色），默认隐藏。
    /// 〔2026-12-12 Claude 新建〕
    /// </summary>
    private static void BuildHotspots(RoomHotspots hotspots, Transform parent, Transform room, GreyboxController controller, Camera cam, float viewW, float viewH)
    {
        hotspots.spots.Clear();
        if (_room.hotspots == null || _room.hotspots.Length == 0)
        {
            Debug.LogWarning("T05a: " + RoomJson + " 里没有 hotspots，走近按 E 不会生效");
            return;
        }

        GameObject areaRoot = new GameObject("Hotspots");
        areaRoot.transform.SetParent(parent, false);
        GameObject viewRoot = new GameObject("FirstPersonViews");
        viewRoot.transform.SetParent(parent, false);

        for (int i = 0; i < _room.hotspots.Length; i++)
        {
            RoomHotspotData h = _room.hotspots[i];
            RoomHotspot id;
            if (h == null || !System.Enum.TryParse(h.name, out id) || id == RoomHotspot.None || h.stand == null || h.stand.Length < 2)
            {
                Debug.LogWarning("T05a: hotspots 第 " + i + " 项名字不认识或缺 stand，跳过（名字要和 RoomHotspot 一致）");
                continue;
            }

            RoomHotspotDef def = new RoomHotspotDef();
            def.id = id;
            def.label = h.label;
            def.standPoint = W(h.stand);
            def.promptPoint = h.prompt != null && h.prompt.Length >= 2 ? W(h.prompt) : def.standPoint;
            def.reach = h.reachPx > 0f ? h.reachPx / _ppu : 1.6f;
            bool hasArea = h.area != null && h.area.Length >= 6;
            if (hasArea)
                def.clickArea = MakePolygon(h.name + "Area", h.area, areaRoot.transform);
            if (h.light != null && h.light.Length >= 2)
                def.lightPoint = W(h.light);
            else if (hasArea)
            {
                RectInt box = Box(h.area, 0);
                def.lightPoint = W(box.x + box.width * 0.5f, box.y + box.height * 0.5f);
            }
            else
                def.lightPoint = def.promptPoint;

            // 点一下的高亮：提亮图吃灯光、描边图不吃，都放在 Props 层（屋里层上面、猫和立着的东西下面，不会盖住猫）〔2026-12-12 Claude 新建〕
            if (hasArea)
            {
                RectInt hb = Box(h.area, HighlightMargin);
                Vector2 hc = W(hb.x + hb.width * 0.5f, hb.y + hb.height * 0.5f);
                string n = h.name.ToLowerInvariant();
                Sprite fill = AssetDatabase.LoadAssetAtPath<Sprite>(RoomDir + "/hl_" + n + ".png");
                Sprite edge = AssetDatabase.LoadAssetAtPath<Sprite>(RoomDir + "/hlo_" + n + ".png");
                if (fill != null)
                {
                    GameObject go = MakeLayer(h.name + "Highlight", fill, "Props", 0, room);
                    go.transform.position = hc;
                    def.highlight = go.GetComponent<SpriteRenderer>();
                    def.highlight.enabled = false;
                }
                if (edge != null)
                {
                    GameObject go = MakeLayer(h.name + "Outline", edge, "Props", 1, room);
                    go.transform.position = hc;
                    def.outline = go.GetComponent<SpriteRenderer>();
                    if (_unlit != null)
                        def.outline.sharedMaterial = _unlit;
                    def.outline.enabled = false;
                }
                if (fill == null || edge == null)
                    Debug.LogWarning("T05a: 缺少 hl_" + n + ".png / hlo_" + n + ".png，先在仓库根目录跑 python3 tools/art/cut_room.py " + RoomJson);
            }

            BuildView(def, viewRoot.transform, viewW, viewH, controller, hotspots, cam);
            hotspots.spots.Add(def);
        }
    }

    /// <summary>窗口：窗外（吃屋外光）→ 窗外落雪 → 窗框和墙（吃屋里光，窗洞是透明的）；壁炉：一张图（吃屋里光和炉火）。〔2026-12-12 Claude 新建〕</summary>
    private static void BuildView(RoomHotspotDef def, Transform parent, float viewW, float viewH,
        GreyboxController controller, RoomHotspots hotspots, Camera cam)
    {
        GameObject root = null;
        if (def.id == RoomHotspot.Window)
        {
            Sprite frame = AssetDatabase.LoadAssetAtPath<Sprite>(ViewDir + "/view_window_frame.png");
            Sprite farSp = AssetDatabase.LoadAssetAtPath<Sprite>(ViewDir + "/view_window_far.png");
            if (frame == null || farSp == null)
            {
                Debug.LogWarning("T05a: 缺少 " + ViewDir + "/view_window_frame.png 或 view_window_far.png（先跑 python3 tools/art/make_window_layers.py），窗口没有第一视角");
                return;
            }
            // 〔2026-12-12 Claude 改：用户要「空间的叠加感」，窗口画面拆成前后好几层，见 WindowSill 的说明〕
            // 每层都是和画面同比例的画布（四周多 48 像素留给视差），放在画面正中、同一个缩放；窗框往上挪 FrameShiftPx。
            float k = viewH / FrameH;
            root = new GameObject("WindowView");
            root.transform.SetParent(parent, false);
            SpriteRenderer far = ViewLayer("Far", farSp, 0, root.transform, k, Vector2.zero);
            SpriteRenderer ground = ViewLayer("Ground", AssetDatabase.LoadAssetAtPath<Sprite>(ViewDir + "/view_window_ground.png"), 1, root.transform, k, Vector2.zero);
            SpriteRenderer drift = ViewLayer("Drift", AssetDatabase.LoadAssetAtPath<Sprite>(ViewDir + "/view_window_drift.png"), 3, root.transform, k, Vector2.zero);
            MakeParticles("WindowSnow", root.transform, new Vector3(0f, viewH * 0.5f + 0.3f, 0f), "UI", 10,
                16f, 0.7f, 1.1f, 0.10f, 0.22f, 14f, new Color(0.88f, 0.90f, 0.96f, 0.75f), new Vector2(viewW * 1.1f, 0.4f), Vector2.down, 0.25f, false);
            SpriteRenderer frameR = ViewLayer("Frame", frame, 20, root.transform, k, new Vector2(0f, FrameShiftPx * k));
            SpriteRenderer counter = ViewLayer("Counter", AssetDatabase.LoadAssetAtPath<Sprite>(ViewDir + "/view_window_sill.png"), 25, root.transform, k, Vector2.zero);
            SpriteRenderer pool = ViewLayer("WindowLight", AssetDatabase.LoadAssetAtPath<Sprite>(ViewDir + "/view_window_light.png"), 26, root.transform, k, Vector2.zero);
            def.outsideLayer = far;
            def.insideLayer = frameR;
            BuildSill(root, def, controller, hotspots, cam, k, far, ground, drift, counter, pool);
        }
        else if (def.id == RoomHotspot.Fireplace)
        {
            Sprite mid = AssetDatabase.LoadAssetAtPath<Sprite>(ViewDir + "/view_fireplace_mid.png");
            if (mid == null)
            {
                Debug.LogWarning("T05a: 缺少 " + ViewDir + "/view_fireplace_mid.png，壁炉没有第一视角");
                return;
            }
            root = new GameObject("FireplaceView");
            root.transform.SetParent(parent, false);
            def.insideLayer = MakeView("Fireplace", mid, 0, root.transform, viewW, viewH);
            // 〔2026-12-12 Claude 新建〕拖柴、烤东西（替掉临时的「添木头」按钮）
            FireplaceView fv = root.AddComponent<FireplaceView>();
            fv.controller = controller;
            fv.hotspots = hotspots;
            fv.cam = cam;
            fv.image = def.insideLayer;
            fv.itemSprites = ItemSprites();
            fv.dragSprites = DragSprites(); // 〔2026-12-12 Claude 新建〕
            fv.cookedSprites = CookedSprites(); // 〔2026-12-12 Claude 新建〕烤鱼、烤果、烤肉
        }

        if (root == null)
            return;
        root.SetActive(false);
        def.view = root;
    }

    /// <summary>
    /// 窗台交易（用户 2026-12-12 定：东西放在窗台上交易）：客人站在窗外（排队的在雪堆后面，order 2；窗口前那位 order 6），
    /// 货摆在加深的台面上（影子 order 29，货 order 30）。位置都按「画面像素」（864×486 铺满画面，窗框已上移）换算。〔2026-12-12 Claude 新建；同日改：分层〕
    /// </summary>
    private static void BuildSill(GameObject root, RoomHotspotDef def, GreyboxController controller, RoomHotspots hotspots, Camera cam, float k,
        SpriteRenderer far, SpriteRenderer ground, SpriteRenderer drift, SpriteRenderer counter, SpriteRenderer pool)
    {
        WindowSill sill = root.AddComponent<WindowSill>();
        sill.controller = controller;
        sill.hotspots = hotspots;
        sill.cam = cam;
        sill.lightPoint = def.lightPoint;
        sill.far = far;
        sill.ground = ground;
        sill.drift = drift;
        sill.counter = counter;
        sill.lightPool = pool;

        // 画面像素（原点左上）→ WindowView 里的世界坐标
        System.Func<float, float> X = px => (px - FrameW * 0.5f) * k;
        System.Func<float, float> Y = py => (FrameH * 0.5f - py) * k;
        sill.openingLeft = X(OpeningLeftPx);
        sill.openingRight = X(OpeningRightPx);
        sill.openingTop = Y(OpeningTopPx - FrameShiftPx);
        sill.openingBottom = Y(SillTopPx - 4f - FrameShiftPx);
        // 窗口前：底边藏在窗台后面；排队的：底边藏在雪堆（make_window_layers.py 的 DRIFT_Y = 236）后面，越远越小、越靠上
        // 〔2026-12-12 Claude 改：用户说「人物太矮了」，窗口前那位从 215 放大到 330 像素高、往上抬，胸口以上露出窗台；排队的也放大〕
        sill.frontSlot = new Vector3(X(405f), Y(380f), 330f * k);
        sill.waitSlots = new Vector3[]
        {
            new Vector3(X(556f), Y(264f), 124f * k),
            new Vector3(X(262f), Y(264f), 124f * k),
            new Vector3(X(508f), Y(254f), 94f * k),
            new Vector3(X(312f), Y(254f), 94f * k),
        };
        sill.enterX = X(650f);              // 右边窗柱后面
        sill.goodsY = Y(412f);              // 台面第二块板上（make_window_layers.py 的 SILL_TOP = 369）
        sill.goodsX = X(413f);
        sill.goodsSize = 60f * k;
        sill.goodsSpacing = 82f * k;

        sill.guestSprites = GuestSprites();
        sill.itemSprites = ItemSprites();
        sill.dragSprites = DragSprites(); // 〔2026-12-12 Claude 新建〕

        sill.guests = new SpriteRenderer[4];
        for (int i = 0; i < sill.guests.Length; i++)
            sill.guests[i] = ViewSprite("Guest" + i, null, 2, root.transform);

        Sprite shadow = AssetDatabase.LoadAssetAtPath<Sprite>(ViewDir + "/view_shadow.png");
        sill.goods = new SpriteRenderer[4];
        sill.shadows = new SpriteRenderer[4];
        for (int i = 0; i < sill.goods.Length; i++)
        {
            sill.shadows[i] = ViewSprite("SillShadow" + i, shadow, 29, root.transform);
            sill.goods[i] = ViewSprite("SillGood" + i, null, 30, root.transform);
        }
    }

    /// <summary>第一视角里一个精灵：UI 排序层、不吃灯光（颜色由脚本按房间的光染）。〔2026-12-12 Claude 新建〕</summary>
    /// <summary>〔2026-12-12 Claude 新建〕客人立绘，按 GuestId 的顺序（窗台、温度计头像共用）。</summary>
    private static Sprite[] GuestSprites()
    {
        Sprite[] a = new Sprite[15];
        for (int i = 0; i < a.Length; i++)
            a[i] = AssetDatabase.LoadAssetAtPath<Sprite>(GuestFile((GameJam.Core.GuestId)i));
        return a;
    }

    /// <summary>〔2026-12-12 Claude 新建〕物品图标，按 ItemId 的顺序（木炭、蘑菇、茶叶还没有图，留空用文字牌）。</summary>
    /// <summary>〔2026-12-12 Claude 新建〕烤好的样子 Items/cooked_&lt;物品&gt;.png，按 ItemId 排；现在只有水果、鱼、肉三张，其余为空。</summary>
    private static Sprite[] CookedSprites()
    {
        Sprite[] a = new Sprite[8];
        for (int i = 0; i < a.Length; i++)
            a[i] = AssetDatabase.LoadAssetAtPath<Sprite>(CookedFile((GameJam.Core.ItemId)i));
        return a;
    }

    private static string CookedFile(GameJam.Core.ItemId id)
    {
        return ItemDir + "/cooked_" + id.ToString().ToLowerInvariant() + ".png";
    }

    // 〔2026-12-12 Claude 新建〕拖着走用的不带影子的图：item_*_drag.png（tools/art/cut_items.py）
    private static string DragFile(GameJam.Core.ItemId id)
    {
        if (GameJam.Core.ItemKinds.IsCooked(id)) // 〔2026-12-13 Claude 新建〕
            return CookedFile(GameJam.Core.ItemKinds.RawOf(id)).Replace(".png", "_drag.png");
        if (GameJam.Core.ItemKinds.IsSpecial(id)) // 〔2026-12-13 Claude 新建〕道具图本来就没影子，拖着也用它
            return ItemFile(id);
        return ItemDir + "/item_" + id.ToString().ToLowerInvariant() + "_drag.png";
    }

    private static Sprite[] DragSprites()
    {
        Sprite[] a = new Sprite[System.Enum.GetValues(typeof(GameJam.Core.ItemId)).Length]; // 〔2026-12-13 Claude 改〕8 → 14
        for (int i = 0; i < a.Length; i++)
            a[i] = AssetDatabase.LoadAssetAtPath<Sprite>(DragFile((GameJam.Core.ItemId)i));
        return a;
    }

    private static Sprite[] ItemSprites()
    {
        Sprite[] a = new Sprite[System.Enum.GetValues(typeof(GameJam.Core.ItemId)).Length]; // 〔2026-12-13 Claude 改〕8 → 14
        for (int i = 0; i < a.Length; i++)
            a[i] = AssetDatabase.LoadAssetAtPath<Sprite>(ItemFile((GameJam.Core.ItemId)i));
        return a;
    }

    private static SpriteRenderer ViewSprite(string name, Sprite sprite, int order, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (_unlit != null)
            sr.sharedMaterial = _unlit;
        sr.sortingLayerName = "UI";
        sr.sortingOrder = order;
        return sr;
    }

    /// <summary>窗口画面的一层：图的 1 像素 = 画面像素（缩放 k×100，图是 100 像素每单位），放在 offset。图不在就返回 null。〔2026-12-12 Claude 新建〕</summary>
    private static SpriteRenderer ViewLayer(string name, Sprite sprite, int order, Transform parent, float k, Vector2 offset)
    {
        if (sprite == null)
        {
            Debug.LogWarning("T05a: 窗口画面缺一层 " + name + "（先跑 python3 tools/art/make_window_layers.py）");
            return null;
        }
        SpriteRenderer sr = ViewSprite(name, sprite, order, parent);
        float scale = k * sprite.pixelsPerUnit;
        sr.transform.localScale = new Vector3(scale, scale, 1f);
        sr.transform.localPosition = new Vector3(offset.x, offset.y, 0f);
        return sr;
    }

    /// <summary>第一视角的一层：UI 排序层、不吃灯光的材质，等比缩放铺满画面（多出来的裁掉）。〔2026-12-12 Claude 新建〕</summary>
    private static SpriteRenderer MakeView(string name, Sprite sprite, int order, Transform parent, float viewW, float viewH)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (_unlit != null)
            sr.sharedMaterial = _unlit;
        sr.sortingLayerName = "UI";
        sr.sortingOrder = order;
        Vector2 n = sprite.bounds.size;
        float s = Mathf.Max(n.x > 0.0001f ? viewW / n.x : 1f, n.y > 0.0001f ? viewH / n.y : 1f);
        go.transform.localScale = new Vector3(s, s, 1f);
        return sr;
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
        SetTargetLayers(light, layers);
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
        SetTargetLayers(light, layers);
        return light;
    }

    // 〔2026-12-12 Claude 新建：Unity 实测新建的 Light2D 默认照全部 8 层，只往上加等于没限制，
    //   结果几盏全局光叠在同一层（Console 报冲突）、炉火照到屋外雪地。先全部去掉再加需要的层。〕
    private static void SetTargetLayers(Light2D light, string[] layers)
    {
        SortingLayer[] all = SortingLayer.layers;
        for (int i = 0; i < all.Length; i++)
            light.RemoveTargetSortingLayer(all[i].id);
        for (int i = 0; i < layers.Length; i++)
            light.AddTargetSortingLayer(layers[i]);
        light.shadowsEnabled = false; // 场景里没有投影物，关掉省开销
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
