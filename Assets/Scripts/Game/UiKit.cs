using UnityEngine;

namespace GameJam.Game
{
    /// <summary>
    /// 界面画风（用户 2026-12-12 定：界面用 ui_kit_v1.jpg 的样子，「不要自己独立装一些」）。〔2026-12-12 Claude 新建〕
    /// 图由 tools/art/cut_ui.py 从 ui_kit_v1.jpg 切出来放在 Assets/Art/UI/，搭场景菜单挂到这个组件上。
    /// 这里只管「怎么画」：带雪的木框告示板（九宫格，可大可小）、木框按钮、圆角标、8 格物品栏。
    /// 图没挂上时退回纯色块，功能不受影响。T05（DSH）的界面也可以直接用这些方法，保持同一个画风。
    /// </summary>
    public sealed class UiKit : MonoBehaviour
    {
        [Tooltip("ui_board.png：带雪的木框告示板（字已擦掉）")]
        public Texture2D board;
        [Tooltip("ui_bar.png：8 格物品栏")]
        public Texture2D bar;
        [Tooltip("ui_badge.png：圆形角标")]
        public Texture2D badge;
        [Tooltip("ui_scroll.png：卷轴小图标")]
        public Texture2D scroll;

        public static UiKit Current { get; private set; }

        /// <summary>告示板九宫格的边（左、上、右、下，ui_board.png 的像素；右、下含投影和卷起的纸角）。要和 cut_ui.py 的 BOARD_BORDER 一致。</summary>
        public static readonly Vector4 BoardBorder = new Vector4(26f, 40f, 74f, 62f);
        /// <summary>告示板里能写字的纸面，相对边框往里再缩多少（同样是图的像素）。</summary>
        private static readonly Vector4 BoardPaper = new Vector4(8f, 4f, -40f, -30f);

        /// <summary>ui_bar.png 里木框本体（不含投影）占整张图多少；8 个格子相对本体的位置。来自 cut_ui.py 的输出。</summary>
        private static readonly Rect BarBody = new Rect(0f, 0f, 744.5f / 757f, 120f / 133f);
        private static readonly float[] SlotX = { 0.0269f, 0.1467f, 0.2665f, 0.3863f, 0.5061f, 0.6259f, 0.7457f, 0.8655f };
        private const float SlotY = 0.1833f, SlotW = 0.1007f, SlotH = 0.6500f;

        public static readonly Color Ink = new Color(0.24f, 0.15f, 0.09f, 1f);
        public static readonly Color InkSoft = new Color(0.42f, 0.29f, 0.19f, 1f);
        public static readonly Color InkRed = new Color(0.62f, 0.20f, 0.12f, 1f);
        public static readonly Color Warm = new Color(1f, 0.80f, 0.40f, 1f);

        private static Font _font;
        private static Texture2D _paper;
        private static Texture2D _slot;
        private static Texture2D _soft;

        private void OnEnable()
        {
            Current = this;
        }

        private void OnDisable()
        {
            if (Current == this)
                Current = null;
        }

        /// <summary>按 1080 高的画面设计，其他分辨率等比缩放。</summary>
        public static float Scale
        {
            get { return Screen.height / 1080f; }
        }

        public static Font Font
        {
            get
            {
                if (_font == null)
                    _font = Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC" }, 22);
                return _font;
            }
        }

        public static GUIStyle Text(int size, Color color, TextAnchor anchor, bool bold = false)
        {
            GUIStyle st = new GUIStyle(GUI.skin.label);
            st.fontSize = Mathf.Max(8, size);
            st.alignment = anchor;
            st.normal.textColor = color;
            st.wordWrap = false;
            st.clipping = TextClipping.Overflow;
            st.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            if (Font != null)
                st.font = Font;
            return st;
        }

        /// <summary>带一圈深色描边的字：画在场景上（雪地、木头）也看得清。</summary>
        public static void Outlined(Rect r, string text, GUIStyle st, Color outline)
        {
            Color c = st.normal.textColor;
            st.normal.textColor = outline;
            float o = Mathf.Max(1f, 1.5f * Scale);
            GUI.Label(new Rect(r.x - o, r.y, r.width, r.height), text, st);
            GUI.Label(new Rect(r.x + o, r.y, r.width, r.height), text, st);
            GUI.Label(new Rect(r.x, r.y - o, r.width, r.height), text, st);
            GUI.Label(new Rect(r.x, r.y + o, r.width, r.height), text, st);
            st.normal.textColor = c;
            GUI.Label(r, text, st);
        }

        /// <summary>九宫格：四个角原样，四条边和中间拉伸。border 是图的像素，scale 是画到屏幕上放大几倍。</summary>
        public static void Nine(Rect r, Texture2D tex, Vector4 border, float scale)
        {
            if (tex == null)
                return;
            float w = tex.width, h = tex.height;
            float l = border.x * scale, t = border.y * scale, rr = border.z * scale, b = border.w * scale;
            // 框太小时边按比例缩，不重叠
            float kx = Mathf.Min(1f, r.width / Mathf.Max(1f, l + rr));
            float ky = Mathf.Min(1f, r.height / Mathf.Max(1f, t + b));
            l *= kx; rr *= kx; t *= ky; b *= ky;
            float[] dx = { r.x, r.x + l, r.xMax - rr, r.xMax };
            float[] dy = { r.y, r.y + t, r.yMax - b, r.yMax };
            float[] sx = { 0f, border.x, w - border.z, w };
            float[] sy = { 0f, border.y, h - border.w, h };
            for (int j = 0; j < 3; j++)
            {
                for (int i = 0; i < 3; i++)
                {
                    Rect dst = new Rect(dx[i], dy[j], dx[i + 1] - dx[i], dy[j + 1] - dy[j]);
                    if (dst.width <= 0f || dst.height <= 0f)
                        continue;
                    Rect uv = new Rect(sx[i] / w, 1f - sy[j + 1] / h, (sx[i + 1] - sx[i]) / w, (sy[j + 1] - sy[j]) / h);
                    GUI.DrawTextureWithTexCoords(dst, tex, uv);
                }
            }
        }

        /// <summary>带雪的木框告示板。scale 越小边框越细（按钮用 0.4 左右，名牌、便签用 0.7 左右）。返回能写字的纸面。</summary>
        public static Rect Board(Rect r, float scale)
        {
            UiKit kit = Current;
            if (kit != null && kit.board != null)
                Nine(r, kit.board, BoardBorder, scale);
            else
            {
                if (_paper == null)
                    _paper = Solid(new Color(0.94f, 0.89f, 0.77f, 0.96f));
                GUI.DrawTexture(r, _paper);
            }
            return Paper(r, scale);
        }

        public static Rect Paper(Rect r, float scale)
        {
            float l = (BoardBorder.x + BoardPaper.x) * scale;
            float t = (BoardBorder.y + BoardPaper.y) * scale;
            float rr = (BoardBorder.z + BoardPaper.z) * scale;
            float b = (BoardBorder.w + BoardPaper.w) * scale;
            return new Rect(r.x + l, r.y + t, Mathf.Max(0f, r.width - l - rr), Mathf.Max(0f, r.height - t - b));
        }

        /// <summary>
        /// 木框按钮：小告示板 + 左边一个圆角标写按键（key 为空就不画）。鼠标停上去微微抬起、变亮；按下去变暗。
        /// 点了返回 true。enabled = false 时画成灰的、点不了。
        /// </summary>
        public static bool Button(Rect r, string label, string key, int fontSize, bool enabled = true)
        {
            float s = Scale;
            Event e = Event.current;
            bool hover = enabled && r.Contains(e.mousePosition);
            bool down = hover && Input.GetMouseButton(0);
            bool clicked = GUI.Button(r, GUIContent.none, GUIStyle.none) && enabled;

            Rect d = r;
            if (hover && !down)
                d.y -= 2f * s;
            Color prev = GUI.color;
            GUI.color = !enabled ? new Color(0.70f, 0.68f, 0.66f, 0.85f) : down ? new Color(0.86f, 0.82f, 0.78f, 1f) : hover ? Color.white : new Color(0.95f, 0.93f, 0.90f, 1f);
            Rect paper = Board(d, 0.40f * s);
            GUI.color = prev;

            float badgeSize = 0f;
            if (!string.IsNullOrEmpty(key))
            {
                badgeSize = (key.Length > 1 ? 46f : 40f) * s;
                Rect br = new Rect(paper.x - 6f * s, paper.center.y - badgeSize * 0.5f, badgeSize, badgeSize);
                Badge(br, key, enabled ? Ink : InkSoft, Mathf.RoundToInt((key.Length > 1 ? 12f : 18f) * s));
                badgeSize += 4f * s;
            }
            GUIStyle st = Text(fontSize, enabled ? Ink : InkSoft, TextAnchor.MiddleCenter, hover);
            GUI.Label(new Rect(paper.x + badgeSize, paper.y, paper.width - badgeSize, paper.height), label, st);
            return clicked;
        }

        /// <summary>圆角标，里面写字（按键、价钱、数量）。</summary>
        public static void Badge(Rect r, string text, Color textColor, int fontSize)
        {
            UiKit kit = Current;
            if (kit != null && kit.badge != null)
                GUI.DrawTexture(r, kit.badge, ScaleMode.ScaleToFit);
            else
            {
                if (_paper == null)
                    _paper = Solid(new Color(0.94f, 0.89f, 0.77f, 0.96f));
                GUI.DrawTexture(r, _paper);
            }
            // 角标图右下有投影：字往左上挪一点才在圆心
            Rect c = new Rect(r.x, r.y, r.width * 0.86f, r.height * 0.86f);
            GUI.Label(c, text, Text(fontSize, textColor, TextAnchor.MiddleCenter, true));
        }

        /// <summary>底部 8 格物品栏的位置（GDD 15.1）：画面底部正中，按 1080 高时约 760 像素宽。</summary>
        public static Rect BarRect()
        {
            float s = Scale;
            float w = 760f * s;
            float h = w * 133f / 757f;
            return new Rect((Screen.width - w) * 0.5f, Screen.height - h - 6f * s, w, h);
        }

        /// <summary>第 i 格（0~7）的格子里面（放图标的地方）。</summary>
        public static Rect SlotRect(Rect barRect, int i)
        {
            Rect body = new Rect(barRect.x + BarBody.x * barRect.width, barRect.y + BarBody.y * barRect.height,
                BarBody.width * barRect.width, BarBody.height * barRect.height);
            int k = Mathf.Clamp(i, 0, SlotX.Length - 1);
            return new Rect(body.x + SlotX[k] * body.width, body.y + SlotY * body.height, SlotW * body.width, SlotH * body.height);
        }

        public static void Bar(Rect barRect)
        {
            UiKit kit = Current;
            if (kit != null && kit.bar != null)
            {
                GUI.DrawTexture(barRect, kit.bar, ScaleMode.StretchToFill);
                return;
            }
            if (_slot == null)
                _slot = Solid(new Color(0.10f, 0.08f, 0.06f, 0.72f));
            for (int i = 0; i < SlotX.Length; i++)
                GUI.DrawTexture(SlotRect(barRect, i), _slot);
        }

        /// <summary>格子里一层暖色的光（客人收的东西、能放下的地方）。alpha 0~1。</summary>
        public static void Glow(Rect r, Color color, float alpha)
        {
            if (_soft == null)
                _soft = SoftSquare(32);
            Color prev = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, alpha);
            GUI.DrawTexture(new Rect(r.x - r.width * 0.12f, r.y - r.height * 0.12f, r.width * 1.24f, r.height * 1.24f), _soft);
            GUI.color = prev;
        }

        private static Texture2D Solid(Color c)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, c);
            tex.Apply();
            return tex;
        }

        /// <summary>中间实、四边渐隐的白方块（画柔和的光）。</summary>
        private static Texture2D SoftSquare(int n)
        {
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - n * 0.5f) / (n * 0.5f);
                    float dy = Mathf.Abs(y + 0.5f - n * 0.5f) / (n * 0.5f);
                    float d = Mathf.Max(dx, dy);
                    float a = Mathf.Clamp01((1f - d) / 0.35f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
