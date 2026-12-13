using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 〔2026-12-12 Claude 新建〕全屏大图（主界面、好结局、坏结局、第一视角背景……）一律清楚地导入。
///
/// 为什么糊：Unity 默认导入一张 1920×1080 的图时——
///   ① 类型是 Default 的话，「Non-Power of 2」默认 ToNearest，会被拉成 2048×1024，竖着少了一截再拉回来；
///   ② 默认开 mipmap，画面比原图小一点（编辑器里的 Game 窗口常常只有 1280 宽）就去采更小的那一级，整张发虚；
///   ③ 默认按「普通质量」压缩（Windows 上是 DXT），渐变和毛笔字的边都起块。
///
/// 规则：放在 Assets/Art/Screens/ 下的图，或者宽 ≥ 1280、长宽比 16:9 的图（Placeholder 文件夹除外）：
///   〔2026-12-12 Claude 改〕Assets/Art/UI/ 下的界面图（温度计、告示板……）也一样，界面画上去才不发虚。
///   不改尺寸、不开 mipmap、双线性、不压缩、最大尺寸够装下原图（最多 4096），PC 平台的覆盖设置也一样。
///   贴图类型、PPU、轴心不动（Build Room 设的照旧）。
/// 新放进来的图导入时自动套用；已经导入过的，打开工程时扫一遍、不对的重新导入；也可以点菜单「Tools/全屏图变清楚」。
/// 只改导入设置（.meta 由编辑器写），不碰场景、不碰谁的界面代码。
/// </summary>
[InitializeOnLoad]
public sealed class ScreenArtImport : AssetPostprocessor
{
    private const string ScreensDir = "Assets/Art/Screens/";
    private const string UiDir = "Assets/Art/UI/";   // 〔2026-12-12 Claude 改〕界面图也按这个规则
    private const string SkipDir = "Assets/Art/Placeholder/";
    private const int MinWidth = 1280;
    private const string ScannedKey = "ScreenArtImport.Scanned";

    static ScreenArtImport()
    {
        EditorApplication.delayCall += ScanOncePerSession;
    }

    private void OnPreprocessTexture()
    {
        TextureImporter ti = assetImporter as TextureImporter;
        if (ti == null)
            return;
        int w, h;
        if (!IsScreenArt(assetPath, out w, out h))
            return;
        Apply(ti, Mathf.Max(w, h));
    }

    [MenuItem("Tools/全屏图变清楚")]
    private static void FixAll()
    {
        int n = Scan();
        Debug.Log("全屏图变清楚：重新导入了 " + n + " 张（主界面、结局、第一视角这类 16:9 大图）");
    }

    private static void ScanOncePerSession()
    {
        if (SessionState.GetBool(ScannedKey, false) || EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        SessionState.SetBool(ScannedKey, true);
        int n = Scan();
        if (n > 0)
            Debug.Log("全屏图变清楚：" + n + " 张大图的导入设置会让它发糊，已改好并重新导入");
    }

    /// <summary>找出导入设置不对的全屏大图，改好、重新导入。返回改了几张。</summary>
    private static int Scan()
    {
        List<TextureImporter> todo = new List<TextureImporter>();
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            int w, h;
            if (!IsScreenArt(path, out w, out h))
                continue;
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null && NeedsFix(ti, Mathf.Max(w, h)))
                todo.Add(ti);
        }
        if (todo.Count == 0)
            return 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (TextureImporter ti in todo)
            {
                int w, h;
                IsScreenArt(ti.assetPath, out w, out h);
                Apply(ti, Mathf.Max(w, h));
                ti.SaveAndReimport();
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        return todo.Count;
    }

    private static bool IsScreenArt(string path, out int w, out int h)
    {
        w = h = 0;
        if (string.IsNullOrEmpty(path) || path.StartsWith(SkipDir))
            return false;
        bool inScreens = path.StartsWith(ScreensDir) || path.StartsWith(UiDir) || path.StartsWith("Assets/Resources/Winter/screen_");   // 〔2026-12-12 Claude 改〕
        if (!ReadSize(path, out w, out h))
            return inScreens;
        if (inScreens)
            return true;
        if (w < MinWidth || h <= 0)
            return false;
        float aspect = (float)w / h;
        return Mathf.Abs(aspect - 16f / 9f) < 0.05f;
    }

    private static int MaxSizeFor(int longSide)
    {
        int s = 2048;
        while (s < longSide && s < 4096)
            s *= 2;
        return s;
    }

    private static bool NeedsFix(TextureImporter ti, int longSide)
    {
        if (ti.mipmapEnabled || ti.textureCompression != TextureImporterCompression.Uncompressed || ti.filterMode != FilterMode.Bilinear)
            return true;
        if (ti.maxTextureSize < MaxSizeFor(longSide))
            return true;
        if (ti.textureType != TextureImporterType.Sprite && ti.npotScale != TextureImporterNPOTScale.None)
            return true;
        TextureImporterPlatformSettings pc = ti.GetPlatformTextureSettings("Standalone");
        return pc.overridden && (pc.textureCompression != TextureImporterCompression.Uncompressed || pc.maxTextureSize < MaxSizeFor(longSide) || pc.format != TextureImporterFormat.Automatic);
    }

    private static void Apply(TextureImporter ti, int longSide)
    {
        int max = MaxSizeFor(longSide);
        ti.mipmapEnabled = false;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.filterMode = FilterMode.Bilinear;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        if (ti.maxTextureSize < max)
            ti.maxTextureSize = max;
        TextureImporterPlatformSettings pc = ti.GetPlatformTextureSettings("Standalone");
        if (pc.overridden)
        {
            pc.textureCompression = TextureImporterCompression.Uncompressed;
            pc.format = TextureImporterFormat.Automatic;
            if (pc.maxTextureSize < max)
                pc.maxTextureSize = max;
            ti.SetPlatformTextureSettings(pc);
        }
    }

    /// <summary>读 PNG / JPG 文件头里的宽高（不用等 Unity 导入完）。</summary>
    private static bool ReadSize(string path, out int w, out int h)
    {
        w = h = 0;
        string ext = Path.GetExtension(path).ToLowerInvariant();
        try
        {
            using (FileStream fs = File.OpenRead(path))
            using (BinaryReader br = new BinaryReader(fs))
            {
                if (ext == ".png")
                {
                    byte[] head = br.ReadBytes(24);
                    if (head.Length < 24 || head[1] != (byte)'P' || head[2] != (byte)'N' || head[3] != (byte)'G')
                        return false;
                    w = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
                    h = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
                    return true;
                }
                if (ext == ".jpg" || ext == ".jpeg")
                {
                    if (br.ReadByte() != 0xFF || br.ReadByte() != 0xD8)
                        return false;
                    while (fs.Position < fs.Length)
                    {
                        int b = br.ReadByte();
                        if (b != 0xFF)
                            continue;
                        int marker = br.ReadByte();
                        while (marker == 0xFF)
                            marker = br.ReadByte();
                        if (marker == 0xD8 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7))
                            continue;
                        int len = (br.ReadByte() << 8) | br.ReadByte();
                        bool sof = marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
                        if (sof)
                        {
                            br.ReadByte(); // 位深
                            h = (br.ReadByte() << 8) | br.ReadByte();
                            w = (br.ReadByte() << 8) | br.ReadByte();
                            return true;
                        }
                        if (len < 2)
                            return false;
                        fs.Seek(len - 2, SeekOrigin.Current);
                    }
                }
            }
        }
        catch (IOException)
        {
        }
        return false;
    }
}
