using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 把 AI 出的序列图（纯白底）切成一张张透明底精灵。
/// 做法：从图像四边做泛洪填充抠掉白底（只抠和边界连通的白色，物件内部的白色保留），
/// 然后按空白间隙先把整张图分成若干行，每一行再按空白间隙分成若干格。
/// 另外负责把房间底图拆成「屋内」和「屋外雪」两层，让雪不被炉火照暖。
/// 全部在编辑器里用 Texture2D 完成，不依赖外部图像库。
/// </summary>
public static class ArtSlicer
{
    private const string OutDir = "Assets/Art/Placeholder";
    private const byte WhiteThreshold = 228;

    [MenuItem("GameJam/T05a Slice Art")]
    public static void SliceAll()
    {
        EnsureFolders();

        // 侧面走路 5 帧：补齐到同一画布，脚底对齐，动画才不会抖
        SliceSheet("Art_Source/T05a/gen/sheet_cat_walk.png", OutDir, new string[]
        {
            "cat_side_walk_00", "cat_side_walk_01", "cat_side_walk_02", "cat_side_walk_03", "cat_side_walk_04"
        }, true);

        // 道具图：上排 4 个，下排 5 个（第一个是比例尺用的猫，不要）
        SliceSheet("Art_Source/T05a/gen/sheet_props.png", OutDir, new string[]
        {
            "prop_woodpile", "prop_teatree", "prop_rug", "prop_bed",
            "prop_scalecat", "prop_stoolcat", "prop_hooks", "prop_thermometer", "prop_board"
        }, false);

        AssetDatabase.Refresh();
        Debug.Log("T05a: 切图完成");
    }

    [MenuItem("GameJam/T05a Split Room Snow")]
    public static void SplitRoomSnow()
    {
        EnsureFolders();

        string src = OutDir + "/room_bg.png";
        if (!File.Exists(src))
        {
            Debug.LogWarning("T05a: 找不到房间底图 " + src);
            return;
        }

        Texture2D tex = LoadPng(src);
        if (tex == null)
        {
            Debug.LogWarning("T05a: 读不了房间底图");
            return;
        }

        int w = tex.width;
        int h = tex.height;
        Color32[] src32 = tex.GetPixels32();
        bool[] snow = FloodSnow(src32, w, h);

        // 地板：亮、偏棕的木头。用「最大值够亮 + 饱和差够大」判定，
        // 再做一次形态学闭运算，把板缝这种细缝补回地板层（否则板缝不接收炉火光会很怪）。
        bool[] floor = new bool[w * h];
        for (int i = 0; i < src32.Length; i++)
        {
            if (snow[i])
                continue;

            Color32 c = src32[i];
            int max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            int min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            floor[i] = max >= 150 && (max - min) >= 35;
        }
        floor = Dilate(floor, w, h, 4);
        floor = Erode(floor, w, h, 4);

        Color32[] floorLayer = new Color32[src32.Length];
        Color32[] wallLayer = new Color32[src32.Length];
        Color32[] snowLayer = new Color32[src32.Length];
        int snowCount = 0;
        int floorCount = 0;

        for (int i = 0; i < src32.Length; i++)
        {
            int x = i % w;
            int y = i / w;

            // 雪层四周做一圈淡出，房间缩小后能和夜色的背景色融在一起
            float fade = 1f;
            float edgeX = Mathf.Min(x, w - 1 - x) / (float)w;
            float edgeY = Mathf.Min(y, h - 1 - y) / (float)h;
            float edge = Mathf.Min(edgeX * 1.6f, edgeY);
            fade = Mathf.Clamp01(edge / 0.05f);

            if (snow[i])
            {
                snowLayer[i] = new Color32(src32[i].r, src32[i].g, src32[i].b, (byte)(src32[i].a * fade));
                floorLayer[i] = new Color32(src32[i].r, src32[i].g, src32[i].b, 0);
                wallLayer[i] = new Color32(src32[i].r, src32[i].g, src32[i].b, 0);
                snowCount++;
            }
            else if (floor[i])
            {
                floorLayer[i] = src32[i];
                wallLayer[i] = new Color32(src32[i].r, src32[i].g, src32[i].b, 0);
                snowLayer[i] = new Color32(src32[i].r, src32[i].g, src32[i].b, 0);
                floorCount++;
            }
            else
            {
                wallLayer[i] = src32[i];
                floorLayer[i] = new Color32(src32[i].r, src32[i].g, src32[i].b, 0);
                snowLayer[i] = new Color32(src32[i].r, src32[i].g, src32[i].b, 0);
            }
        }

        WritePng(floorLayer, w, h, OutDir + "/room_bg_floor.png");
        WritePng(wallLayer, w, h, OutDir + "/room_bg_walls.png");
        WritePng(snowLayer, w, h, OutDir + "/room_bg_snow.png");

        Object.DestroyImmediate(tex);
        AssetDatabase.Refresh();

        Debug.Log("T05a: 房间底图已拆成地板 / 墙 / 雪三层。雪占 " +
            (100f * snowCount / src32.Length).ToString("F1") + "%，地板占 " +
            (100f * floorCount / src32.Length).ToString("F1") + "%");
    }

    private static bool[] Dilate(bool[] mask, int w, int h, int r)
    {
        bool[] horizontal = new bool[w * h];
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                bool any = false;
                int x0 = Mathf.Max(0, x - r);
                int x1 = Mathf.Min(w - 1, x + r);
                for (int k = x0; k <= x1; k++)
                {
                    if (mask[row + k])
                    {
                        any = true;
                        break;
                    }
                }
                horizontal[row + x] = any;
            }
        }

        bool[] result = new bool[w * h];
        for (int y = 0; y < h; y++)
        {
            int y0 = Mathf.Max(0, y - r);
            int y1 = Mathf.Min(h - 1, y + r);
            for (int x = 0; x < w; x++)
            {
                bool any = false;
                for (int k = y0; k <= y1; k++)
                {
                    if (horizontal[k * w + x])
                    {
                        any = true;
                        break;
                    }
                }
                result[y * w + x] = any;
            }
        }

        return result;
    }

    private static bool[] Erode(bool[] mask, int w, int h, int r)
    {
        bool[] inverted = new bool[mask.Length];
        for (int i = 0; i < mask.Length; i++)
            inverted[i] = !mask[i];

        bool[] dilated = Dilate(inverted, w, h, r);

        bool[] result = new bool[mask.Length];
        for (int i = 0; i < mask.Length; i++)
            result[i] = !dilated[i];

        return result;
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Art"))
            AssetDatabase.CreateFolder("Assets", "Art");
        if (!AssetDatabase.IsValidFolder(OutDir))
            AssetDatabase.CreateFolder("Assets/Art", "Placeholder");
    }

    private static void SliceSheet(string srcPath, string outDir, string[] names, bool padToCommon)
    {
        if (!File.Exists(srcPath))
        {
            Debug.LogWarning("T05a: 找不到序列图 " + srcPath);
            return;
        }

        Texture2D tex = LoadPng(srcPath);
        if (tex == null)
        {
            Debug.LogWarning("T05a: 读不了序列图 " + srcPath);
            return;
        }

        int w = tex.width;
        int h = tex.height;
        Color32[] px = tex.GetPixels32();

        RemoveWhiteBackground(px, w, h);

        List<RectInt> cells = FindCells(px, w, h);
        Debug.Log("T05a: " + srcPath + " 切出 " + cells.Count + " 格（预设名字 " + names.Length + " 个）");

        int maxW = 0;
        int maxH = 0;
        for (int i = 0; i < cells.Count; i++)
        {
            if (cells[i].width > maxW) maxW = cells[i].width;
            if (cells[i].height > maxH) maxH = cells[i].height;
        }

        int count = Mathf.Min(cells.Count, names.Length);
        for (int i = 0; i < count; i++)
        {
            RectInt r = cells[i];

            int cw = padToCommon ? maxW : r.width;
            int ch = padToCommon ? maxH : r.height;
            Color32[] cell = new Color32[cw * ch];

            int offsetX = padToCommon ? (maxW - r.width) / 2 : 0;
            int offsetY = 0; // 底部对齐

            for (int y = 0; y < r.height; y++)
            {
                int srcY = r.y + y;
                for (int x = 0; x < r.width; x++)
                {
                    int srcX = r.x + x;
                    int dst = (y + offsetY) * cw + (x + offsetX);
                    cell[dst] = px[srcY * w + srcX];
                }
            }

            WritePng(cell, cw, ch, outDir + "/" + names[i] + ".png");
            Debug.Log("T05a: 写出 " + names[i] + "  " + cw + "x" + ch);
        }

        if (cells.Count != names.Length)
            Debug.LogWarning("T05a: 格数和名字数不一致，请看上面的日志核对顺序");

        Object.DestroyImmediate(tex);
    }

    private static void WritePng(Color32[] pixels, int w, int h, string path)
    {
        Texture2D outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        outTex.SetPixels32(pixels);
        outTex.Apply();
        File.WriteAllBytes(path, outTex.EncodeToPNG());
        Object.DestroyImmediate(outTex);
    }

    private static Texture2D LoadPng(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        bool ok = tex.LoadImage(bytes);
        if (!ok)
        {
            Object.DestroyImmediate(tex);
            return null;
        }
        return tex;
    }

    private static bool IsWhite(Color32 c)
    {
        return c.a > 0 && c.r >= WhiteThreshold && c.g >= WhiteThreshold && c.b >= WhiteThreshold;
    }

    /// <summary>
    /// 雪：亮、几乎无色，而且必须和画面边界连通（屋里的浅色木地板不算）。
    /// </summary>
    private static bool IsSnowLike(Color32 c)
    {
        int max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
        int min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
        return c.a > 0 && min >= 150 && (max - min) <= 40;
    }

    private static bool[] FloodSnow(Color32[] px, int w, int h)
    {
        bool[] snow = new bool[w * h];
        bool[] visited = new bool[w * h];
        Stack<int> stack = new Stack<int>();

        for (int x = 0; x < w; x++)
        {
            PushIfSnow(px, visited, stack, x, w);
            PushIfSnow(px, visited, stack, x + (h - 1) * w, w);
        }
        for (int y = 0; y < h; y++)
        {
            PushIfSnow(px, visited, stack, y * w, w);
            PushIfSnow(px, visited, stack, y * w + w - 1, w);
        }

        while (stack.Count > 0)
        {
            int idx = stack.Pop();
            snow[idx] = true;

            int x = idx % w;
            int y = idx / w;

            if (x > 0) PushIfSnow(px, visited, stack, idx - 1, w);
            if (x < w - 1) PushIfSnow(px, visited, stack, idx + 1, w);
            if (y > 0) PushIfSnow(px, visited, stack, idx - w, w);
            if (y < h - 1) PushIfSnow(px, visited, stack, idx + w, w);
        }

        return snow;
    }

    private static void PushIfSnow(Color32[] px, bool[] visited, Stack<int> stack, int idx, int w)
    {
        if (idx < 0 || idx >= px.Length || visited[idx])
            return;
        visited[idx] = true;
        if (IsSnowLike(px[idx]))
            stack.Push(idx);
    }

    /// <summary>
    /// 从四条边界向内泛洪，只把和边界连通的白色变成透明；物件内部的白色保留。
    /// </summary>
    private static void RemoveWhiteBackground(Color32[] px, int w, int h)
    {
        bool[] visited = new bool[w * h];
        Stack<int> stack = new Stack<int>();

        for (int x = 0; x < w; x++)
        {
            PushIfWhite(px, visited, stack, x, w);
            PushIfWhite(px, visited, stack, x + (h - 1) * w, w);
        }
        for (int y = 0; y < h; y++)
        {
            PushIfWhite(px, visited, stack, y * w, w);
            PushIfWhite(px, visited, stack, y * w + w - 1, w);
        }

        while (stack.Count > 0)
        {
            int idx = stack.Pop();
            px[idx].a = 0;

            int x = idx % w;
            int y = idx / w;

            if (x > 0) PushIfWhite(px, visited, stack, idx - 1, w);
            if (x < w - 1) PushIfWhite(px, visited, stack, idx + 1, w);
            if (y > 0) PushIfWhite(px, visited, stack, idx - w, w);
            if (y < h - 1) PushIfWhite(px, visited, stack, idx + w, w);
        }
    }

    private static void PushIfWhite(Color32[] px, bool[] visited, Stack<int> stack, int idx, int w)
    {
        if (idx < 0 || idx >= px.Length || visited[idx])
            return;
        visited[idx] = true;
        if (IsWhite(px[idx]))
            stack.Push(idx);
    }

    /// <summary>
    /// 先按整张图的水平空白切成行，再在每一行里按竖直空白切成格。
    /// </summary>
    private static List<RectInt> FindCells(Color32[] px, int w, int h)
    {
        List<RectInt> cells = new List<RectInt>();

        bool[] rowHas = new bool[h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (px[y * w + x].a > 8)
                {
                    rowHas[y] = true;
                    break;
                }
            }
        }

        List<int[]> rows = FindRuns(rowHas, 6);
        // Unity 贴图的 y=0 在最下面，FindRuns 是自下而上扫出来的；翻过来才是画面上从上到下
        rows.Reverse();

        for (int r = 0; r < rows.Count; r++)
        {
            int y0 = rows[r][0];
            int y1 = rows[r][1];

            bool[] colHas = new bool[w];
            for (int x = 0; x < w; x++)
            {
                for (int y = y0; y <= y1; y++)
                {
                    if (px[y * w + x].a > 8)
                    {
                        colHas[x] = true;
                        break;
                    }
                }
            }

            List<int[]> cols = FindRuns(colHas, 6);
            for (int c = 0; c < cols.Count; c++)
            {
                int x0 = cols[c][0];
                int x1 = cols[c][1];

                // 在这一格里再收紧一次上下边界
                int top = y1;
                int bottom = y0;
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        if (px[y * w + x].a > 8)
                        {
                            if (y < top) top = y;
                            if (y > bottom) bottom = y;
                            break;
                        }
                    }
                }

                int cw = x1 - x0 + 1;
                int ch = bottom - top + 1;
                if (cw < 24 || ch < 24)
                    continue;

                cells.Add(new RectInt(x0, top, cw, ch));
            }
        }

        return cells;
    }

    /// <summary>
    /// 找出连续为 true 的区间；gap 用来把被细小噪点断开的同一段连起来。
    /// </summary>
    private static List<int[]> FindRuns(bool[] flags, int gap)
    {
        List<int[]> runs = new List<int[]>();
        int start = -1;
        int last = -1;

        for (int i = 0; i < flags.Length; i++)
        {
            if (flags[i])
            {
                if (start < 0)
                    start = i;
                last = i;
            }
            else if (start >= 0 && i - last > gap)
            {
                runs.Add(new int[] { start, last });
                start = -1;
            }
        }

        if (start >= 0)
            runs.Add(new int[] { start, last });

        return runs;
    }
}
