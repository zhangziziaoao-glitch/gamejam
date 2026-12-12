using System.Collections.Generic;
using UnityEngine;

namespace GameJam.Game
{
    /// <summary>
    /// 界面画风（用户 2026-12-12 定：界面用 ui_kit_v1.jpg 的样子，「不要自己独立装一些」）。〔2026-12-12 Claude 新建〕
    /// 图由 tools/art/cut_ui.py 从 ui_kit_v1.jpg 切出来放在 Assets/Art/UI/，搭场景菜单挂到这个组件上。
    /// 这里只管「怎么画」：带雪的木框告示板（九宫格，可大可小）、木框按钮、圆角标、5 格物品栏。
    /// 图没挂上时退回纯色块，功能不受影响。T05 的界面也用这些方法，保持同一个画风。
    /// 〔2026-12-12 Claude 改〕加点击音效（Play）和「鼠标在界面上」判断（OverUi）：点按钮不会同时点到后面的地板、客人。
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

        [Header("音效（tools/audio/gen_sfx.py 合成）〔2026-12-12 Claude 新建〕")]
        [Tooltip("点按钮：木头轻轻一敲")]
        public AudioClip tap;
        [Tooltip("点一下物件、它亮起来")]
        public AudioClip select;
        [Tooltip("进出第一视角")]
        public AudioClip whoosh;
        [Tooltip("成交：冰晶叮一声")]
        public AudioClip coin;
        [Tooltip("不行：闷闷的一下")]
        public AudioClip refuse;
        [Tooltip("添柴：木头落进炉膛")]
        public AudioClip wood;
        [Tooltip("拿起一样东西")]
        public AudioClip pick;
        [Tooltip("东西放回去")]
        public AudioClip drop;

        public enum Sound
        {
            Tap,
            Select,
            Whoosh,
            Coin,
            Refuse,
            Wood,
            Pick,
            Drop
        }

        private AudioSource _source;

        public static UiKit Current { get; private set; }

        /// <summary>告示板九宫格的边（左、上、右、下，ui_board.png 的像素；右、下含投影和卷起的纸角）。要和 cut_ui.py 的 BOARD_BORDER 一致。</summary>
        public static readonly Vector4 BoardBorder = new Vector4(26f, 40f, 74f, 62f);
        /// <summary>告示板里能写字的纸面，相对边框往里再缩多少（同样是图的像素）。</summary>
        private static readonly Vector4 BoardPaper = new Vector4(8f, 4f, -40f, -30f);

        /// <summary>ui_bar.png 里木框本体（不含投影）占整张图多少；8 个格子相对本体的位置。来自 cut_ui.py 的输出。</summary>
        private static readonly Rect BarBody = new Rect(0f, 0f, 744.5f / 757f, 120f / 133f);
        private static readonly float[] SlotX = { 0.0269f, 0.1467f, 0.2665f, 0.3863f, 0.5061f, 0.6259f, 0.7457f, 0.8655f };
        private const float SlotY = 0.1833f, SlotW = 0.1007f, SlotH = 0.6500f;

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕物品栏 5 格（用户定：前 2 格燃料，后 3 格物品）。不另做图：ui_bar.png 取到第 5 格右边框为止，
        /// 再接上第 8 格右边框之后的收边——两处都是「格子右边框」，接缝看不出来（离线拼过）。
        /// </summary>
        public const int BarSlots = 5;
        private static readonly float BarCutA = BarBody.x + (SlotX[BarSlots - 1] + SlotW) * BarBody.width;
        private static readonly float BarCutB = BarBody.x + (SlotX[SlotX.Length - 1] + SlotW) * BarBody.width;
        private static readonly float BarSpan = BarCutA + (1f - BarCutB);

        private static readonly List<Rect> _uiNow = new List<Rect>();
        private static int _uiFrame = -1;

        public static readonly Color Ink = new Color(0.24f, 0.15f, 0.09f, 1f);
        public static readonly Color InkSoft = new Color(0.42f, 0.29f, 0.19f, 1f);
        public static readonly Color InkRed = new Color(0.62f, 0.20f, 0.12f, 1f);
        public static readonly Color Warm = new Color(1f, 0.80f, 0.40f, 1f);

        private static Font _font;
        private static Texture2D _paper;
        private static Texture2D _slot;
        private static Texture2D _soft;
        private static Texture2D _ring;

        private void OnEnable()
        {
            Current = this;
            // 自己单独一个音源（运行时建，不进场景）：同一个物体上还挂着炉火、风声的循环音源，不能借用，否则改音调会把炉火也带跑
            if (_source == null)
            {
                GameObject go = new GameObject("UiKitSfx");
                go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(transform, false);
                _source = go.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.loop = false;
                _source.spatialBlend = 0f;
            }
        }

        /// <summary>放一个短音效（没挂音效就不响，不报错）。〔2026-12-12 Claude 新建〕</summary>
        public static void Play(Sound sound, float volume = 1f, float pitch = 1f)
        {
            UiKit kit = Current;
            if (kit == null || kit._source == null)
                return;
            AudioClip clip = kit.Clip(sound);
            if (clip == null)
                return;
            kit._source.pitch = pitch;
            kit._source.PlayOneShot(clip, volume);
        }

        private AudioClip Clip(Sound sound)
        {
            switch (sound)
            {
                case Sound.Tap: return tap;
                case Sound.Select: return select;
                case Sound.Whoosh: return whoosh;
                case Sound.Coin: return coin;
                case Sound.Refuse: return refuse;
                case Sound.Wood: return wood;
                case Sound.Pick: return pick;
                case Sound.Drop: return drop;
                default: return null;
            }
        }

        /// <summary>
        /// 记下这一帧画在屏幕上的一块界面（按钮、告示板、物品栏）。〔2026-12-12 Claude 新建〕
        /// 房间里点地板、窗口画面里点客人这些在 Update 里处理，比 OnGUI 早——用 OverUi 问一下，鼠标在界面上就别处理。
        /// </summary>
        public static void Block(Rect r)
        {
            if (Event.current != null && Event.current.type != EventType.Repaint)
                return;
            if (Time.frameCount != _uiFrame)
            {
                _uiNow.Clear();
                _uiFrame = Time.frameCount;
            }
            _uiNow.Add(r);
        }

        /// <summary>鼠标（GUI 坐标，原点在左上）在上一帧画出来的界面上吗。</summary>
        public static bool OverUi(Vector2 gui)
        {
            if (_uiFrame < Time.frameCount - 1)
                return false; // 上一帧没画界面
            for (int i = 0; i < _uiNow.Count; i++)
            {
                if (_uiNow[i].Contains(gui))
                    return true;
            }
            return false;
        }

        /// <summary>同上，传 Input.mousePosition（原点在左下）。</summary>
        public static bool OverUiScreen(Vector3 mouse)
        {
            return OverUi(new Vector2(mouse.x, Screen.height - mouse.y));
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
            Block(r);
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
            bool pressed = GUI.Button(r, GUIContent.none, GUIStyle.none);
            bool clicked = pressed && enabled;
            if (pressed)
                Play(enabled ? Sound.Tap : Sound.Refuse, 0.8f); // 〔2026-12-12 Claude 改〕点了有声音；灰的按钮点了「闷一下」，不是没反应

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

        /// <summary>底部 5 格物品栏的位置（GDD 15.1）：画面底部正中，格子大小和原来 8 格时一样。〔2026-12-12 Claude 改：8 格 → 5 格〕</summary>
        public static Rect BarRect()
        {
            float s = Scale;
            float full = 760f * s; // 整张 8 格图画出来的宽
            float w = full * BarSpan;
            float h = full * 133f / 757f;
            return new Rect((Screen.width - w) * 0.5f, Screen.height - h - 6f * s, w, h);
        }

        /// <summary>第 i 格（0~4）的格子里面（放图标的地方）。</summary>
        public static Rect SlotRect(Rect barRect, int i)
        {
            float full = barRect.width / BarSpan; // 换回整张 8 格图的宽
            int k = Mathf.Clamp(i, 0, BarSlots - 1);
            float x = (BarBody.x + SlotX[k] * BarBody.width) * full;
            float y = (BarBody.y + SlotY * BarBody.height) * barRect.height;
            return new Rect(barRect.x + x, barRect.y + y, SlotW * BarBody.width * full, SlotH * BarBody.height * barRect.height);
        }

        public static void Bar(Rect barRect)
        {
            Block(barRect);
            UiKit kit = Current;
            if (kit != null && kit.bar != null)
            {
                float wa = barRect.width * BarCutA / BarSpan;
                GUI.DrawTextureWithTexCoords(new Rect(barRect.x, barRect.y, wa, barRect.height), kit.bar, new Rect(0f, 0f, BarCutA, 1f));
                GUI.DrawTextureWithTexCoords(new Rect(barRect.x + wa, barRect.y, barRect.width - wa, barRect.height), kit.bar, new Rect(BarCutB, 0f, 1f - BarCutB, 1f));
                return;
            }
            if (_slot == null)
                _slot = Solid(new Color(0.10f, 0.08f, 0.06f, 0.72f));
            for (int i = 0; i < BarSlots; i++)
                GUI.DrawTexture(SlotRect(barRect, i), _slot);
        }

        /// <summary>一圈柔和的光环（点地板时脚下那一圈）。alpha 0~1。〔2026-12-12 Claude 新建〕</summary>
        public static void Ring(Rect r, Color color, float alpha)
        {
            if (_ring == null)
                _ring = SoftRing(64);
            Color prev = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, alpha);
            GUI.DrawTexture(r, _ring);
            GUI.color = prev;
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

        /// <summary>白色圆环，内外边渐隐。</summary>
        private static Texture2D SoftRing(int n)
        {
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.78f) / 0.18f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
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
