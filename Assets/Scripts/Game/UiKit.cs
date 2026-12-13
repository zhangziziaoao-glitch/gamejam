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

        [Header("界面融进场景（ART_BIBLE 8.1）〔2026-12-12 Claude 新建〕")]
        [Tooltip("ui_thermometer.png：用户给的木框温度计（水银、客人头像由 DayHud 画）")]
        public Texture2D thermometer;
        [Tooltip("ui_snow_heavy.png：物品栏顶上的厚雪（冷）")]
        public Texture2D snowHeavy;
        [Tooltip("ui_snow_light.png：物品栏顶上的薄雪（暖和些）")]
        public Texture2D snowLight;
        [Tooltip("ui_bag.png：带雪的挎包，左下角，点开拿出物品栏〔2026-12-12 Claude 改〕")]
        public Texture2D bag;
        [Tooltip("ui_note.png：外婆的便签（木框 + 羊皮纸 + 雪，用户给的对话框图去掉字和按钮）〔2026-12-13 Claude 新建〕")]
        public Texture2D note;
        [Tooltip("ui_bell.png：窗台上的餐铃（用户给的铜铃图）；没有时 WindowSill 运行时画一只〔2026-12-13 Claude 新建〕")]
        public Texture2D bell;
        [Tooltip("〔2026-12-13 Claude 新建〕全游戏的字：Assets/Art/Fonts/MaShanZheng-Regular.ttf（马善政毛笔楷书，OFL 开源可商用，用户定）。没挂就用系统字")]
        public Font uiFont;
        [Tooltip("icon_heart / icon_flame / icon_crystal.png：体温、炉火、冰晶牌上的小图标〔2026-12-13 Claude 新建〕")]
        public Texture2D iconHeart;
        public Texture2D iconFlame;
        public Texture2D iconCrystal;
        [Tooltip("ui_hud_panel.png：左上状态栏整块（木框 + 挂历 + 火柴盒 + 三块原木切片，用户给的图擦掉了会变的字）。没有时 DayHud 用旧的木牌〔2026-12-13 Claude 新建〕")]
        public Texture2D hudPanel;
        [Tooltip("Assets/Art/SilhouetteGlow.shader：沿图的外轮廓画一圈光（OutlineTexture / OutlineSprite）。没挂时退回方块柔光〔2026-12-13 Claude 新建〕")]
        public Shader silhouette;
        [Tooltip("ui_gear.png：齿轮（设置按钮用）")]
        public Texture2D gear;
        [Tooltip("ui_daydial.png：日夜转盘，挂在屏幕正上方〔2026-12-12 Claude 新建〕")]
        public Texture2D daydial;
        [Tooltip("ui_daydial_cap.png / ui_daydial_knob.png：转盘指针的铜扣和圆头，指针由 DayHud 按进度画〔2026-12-12 Claude 新建〕")]
        public Texture2D daydialCap, daydialKnob;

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
        [Tooltip("客人「笃笃」敲窗〔2026-12-12 Claude 新建〕")]
        public AudioClip knock;
        [Tooltip("推开窗，冷风灌进来〔2026-12-12 Claude 新建〕")]
        public AudioClip gust;
        [Tooltip("在结霜的玻璃上擦〔2026-12-12 Claude 新建〕")]
        public AudioClip wipe;

        public enum Sound
        {
            Tap,
            Select,
            Whoosh,
            Coin,
            Refuse,
            Wood,
            Pick,
            Drop,
            Knock, // 〔2026-12-12 Claude 新建〕
            Gust,
            Wipe,
            Bell, // 〔2026-12-13 Claude 新建〕窗台上的餐铃（没有音效文件，运行时合成一声「叮」）
            TreeShake, TeaBoil, ColdWave
        }

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕「不行」的那一刻（PLAY_FEEL 3：「不行」要摇头）。谁放了 Refuse 音效就发一次：
        /// 屋里的猫摇摇头（GreyboxController），刚点的灰按钮左右晃两下（Button）。
        /// </summary>
        public static event System.Action Refused;
        private static float _refusedAt = -10f;
        private static Rect _refusedRect;

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕最近一次「做了件事」的屏幕位置（GUI 坐标）：交易时设成放下东西的地方，
        /// 冰晶从这里飞进左上角的冰晶牌（收钱），或从冰晶牌飞到这里（付钱）。
        /// </summary>
        public static Vector2 ActionPoint { get; set; }
        public static float ActionPointTime { get; private set; } = -10f;

        public static void MarkAction(Vector2 gui)
        {
            ActionPoint = gui;
            ActionPointTime = Time.time;
        }

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕开窗那阵冷风（WindowSill 推开窗时发一次）。屋里挂着、放着的东西一起反应（ART_BIBLE 8.1）：
        /// 温度计在钉子上晃几下、玻璃起一层霜；物品栏上的雪厚一层，回屋后慢慢化、往下滴水；便签纸角翻一翻。
        /// </summary>
        public static float GustAt { get; private set; } = -10f;

        public static void MarkGust()
        {
            GustAt = Time.time;
        }

        private AudioSource _source;
        // 〔2026-12-12 Codex 改〕长音效独立播放，避免按钮变调或连续操作叠响。
        private AudioSource _tea, _tree, _coldWave;

        private void PlayEffect(ref AudioSource track, AudioClip clip, float volume)
        {
            if (!track)
            {
                track = _source.gameObject.AddComponent<AudioSource>();
                track.playOnAwake = false;
                track.spatialBlend = 0f;
            }
            track.clip = clip;
            track.volume = volume;
            track.Play();
        }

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
        /// <summary>〔2026-12-12 Claude 新建〕三种颜色之外的两种提示色（PLAY_FEEL 第 5 节）：变暖是炉火橙，变冷是霜蓝。</summary>
        public static readonly Color FireOrange = new Color(1f, 0.62f, 0.26f, 1f);
        public static readonly Color FrostBlue = new Color(0.62f, 0.82f, 1f, 1f);
        public static readonly Color Shadow = new Color(0.15f, 0.09f, 0.05f, 0.9f);

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕有一张盖满全屏的卡片（睡前确认、夜里日记）：房间里的点击、按键、走路都不处理。
        /// 鼠标点击已经被 Block 挡住，这个给 Update 里读键盘的地方用（E、1、2、Esc）。
        /// </summary>
        public static bool Modal { get; set; }

        private static Font _font;
        private static Texture2D _paper;
        private static Texture2D _slot;
        private static Texture2D _soft;
        private static Texture2D _ring;
        private static Texture2D _dot;
        private static Texture2D _vignette;
        private static Texture2D _arch;
        private static Material _silMat;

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
            if (sound == Sound.Refuse)
            {
                _refusedAt = Time.time;
                if (Refused != null)
                    Refused();
            }
            AudioClip clip = kit.Clip(sound);
            if (clip == null)
                return;
            switch (sound)
            {
                case Sound.TreeShake: kit.PlayEffect(ref kit._tree, clip, volume); return;
                case Sound.TeaBoil: kit.PlayEffect(ref kit._tea, clip, volume); return;
                case Sound.ColdWave: kit.PlayEffect(ref kit._coldWave, clip, volume); return;
            }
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
                case Sound.Knock: return knock;
                case Sound.Gust: return gust;
                case Sound.ColdWave: return Resources.Load<AudioClip>("Winter/cold_wave");
                case Sound.TreeShake: return Resources.Load<AudioClip>("Winter/tree_shake");
                case Sound.TeaBoil: return Resources.Load<AudioClip>("Winter/tea_boil");
                case Sound.Wipe: return wipe;
                case Sound.Bell: return BellClip();
                default: return null;
            }
        }

        private static AudioClip _bellClip;

        /// <summary>〔2026-12-13 Claude 新建〕餐铃「叮——」：几个不成整数倍的泛音，各自按指数衰减（铜铃的声音），开头一下敲击声。</summary>
        private static AudioClip BellClip()
        {
            if (_bellClip != null)
                return _bellClip;
            const int rate = 44100;
            int n = (int)(rate * 1.6f);
            float[] data = new float[n];
            float[] freq = { 1568f, 3920f, 4690f, 7530f };
            float[] amp = { 0.55f, 0.25f, 0.16f, 0.08f };
            float[] decay = { 2.2f, 4.5f, 6f, 11f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float v = 0f;
                for (int h = 0; h < freq.Length; h++)
                    v += amp[h] * Mathf.Exp(-decay[h] * t) * Mathf.Sin(2f * Mathf.PI * freq[h] * t + h);
                v *= Mathf.Clamp01(t / 0.002f);                                  // 别一上来就咔哒
                v += (t < 0.012f ? (1f - t / 0.012f) * 0.25f * Mathf.Sin(t * 52000f) : 0f); // 敲那一下
                data[i] = v * 0.8f;
            }
            _bellClip = AudioClip.Create("bell", n, 1, rate, false);
            _bellClip.SetData(data, 0);
            return _bellClip;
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
                // 〔2026-12-13 Claude 改〕用户定的毛笔字（UI_CHANGES 第 14 条）优先
                if (Current != null && Current.uiFont != null)
                    return Current.uiFont;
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
            // 〔2026-12-13 Claude 改〕毛笔字本身就粗，再加粗会糊成一团：用它时不加粗
            bool brush = Current != null && Current.uiFont != null;
            st.fontStyle = bold && !brush ? FontStyle.Bold : FontStyle.Normal;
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
                    // 〔2026-12-13 Claude 改〕用户：「便签条摇晃的时候中间有井字裂线」——转起来以后九块的接缝落在半像素上，
                    // 两边各采不满一个像素就露出一道缝。每块朝里面那几条边各多盖 1 像素，接缝压在别的块底下
                    const float Seam = 1f;
                    if (i > 0) { dst.x -= Seam; dst.width += Seam; }
                    if (i < 2) dst.width += Seam;
                    if (j > 0) { dst.y -= Seam; dst.height += Seam; }
                    if (j < 2) dst.height += Seam;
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
            if (pressed && !enabled)
                _refusedRect = r;
            if (pressed)
                Play(enabled ? Sound.Tap : Sound.Refuse, 0.8f); // 〔2026-12-12 Claude 改〕点了有声音；灰的按钮点了「闷一下」，不是没反应

            Rect d = r;
            if (hover && !down)
                d.y -= 2f * s;
            // 〔2026-12-12 Claude 新建〕按下去缩到 96%，有分量；灰按钮点了左右晃两下（摇头）
            if (down)
                d = new Rect(r.center.x - r.width * 0.48f, r.center.y - r.height * 0.48f, r.width * 0.96f, r.height * 0.96f);
            d.x += ShakeOffset(r) * s;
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

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕「摇头」的横向偏移（设计像素，乘 Scale 用）：刚被拒绝的那块（按钮）0.4 秒里左右晃两下、越晃越小。
        /// 不是那块返回 0。
        /// </summary>
        public static float ShakeOffset(Rect r)
        {
            return r == _refusedRect ? Shake(_refusedAt) : 0f;
        }

        /// <summary>从 since 开始 0.4 秒的摇头曲线（设计像素）。</summary>
        public static float Shake(float since)
        {
            float t = Time.time - since;
            if (t < 0f || t > 0.4f)
                return 0f;
            return Mathf.Sin(t * 50f) * 9f * (1f - t / 0.4f);
        }

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕屏幕四边一圈渐隐的颜色（冷的时候边上结霜）。alpha 0~1。
        /// </summary>
        public static void Vignette(Color color, float alpha)
        {
            if (alpha <= 0.001f)
                return;
            if (_vignette == null)
                _vignette = SoftVignette(64);
            Color prev = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, alpha * prev.a);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _vignette, ScaleMode.StretchToFill);
            GUI.color = prev;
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

        // ---------- 〔2026-12-12 Claude 新建〕整条 8 格物品栏：屋里、壁炉里用（8 样东西一格一样，按 ItemId 的顺序） ----------

        public const int Bar8Slots = 8;

        /// <summary>整张 ui_bar.png（8 格）画在画面底部正中，格子大小和 5 格时一样。</summary>
        public static Rect Bar8Rect()
        {
            float s = Scale;
            float w = 760f * s;
            float h = w * 133f / 757f;
            return new Rect((Screen.width - w) * 0.5f, Screen.height - h - 6f * s, w, h);
        }

        /// <summary>8 格里第 i 格的格子里面。</summary>
        public static Rect Slot8Rect(Rect barRect, int i)
        {
            int k = Mathf.Clamp(i, 0, Bar8Slots - 1);
            float x = (BarBody.x + SlotX[k] * BarBody.width) * barRect.width;
            float y = (BarBody.y + SlotY * BarBody.height) * barRect.height;
            return new Rect(barRect.x + x, barRect.y + y, SlotW * BarBody.width * barRect.width, SlotH * BarBody.height * barRect.height);
        }

        public static void Bar8(Rect barRect)
        {
            Block(barRect);
            UiKit kit = Current;
            if (kit != null && kit.bar != null)
            {
                GUI.DrawTexture(barRect, kit.bar, ScaleMode.StretchToFill);
                return;
            }
            if (_slot == null)
                _slot = Solid(new Color(0.10f, 0.08f, 0.06f, 0.72f));
            for (int i = 0; i < Bar8Slots; i++)
                GUI.DrawTexture(Slot8Rect(barRect, i), _slot);
        }

        // ---------- 〔2026-12-13 Claude 新建〕UI #60 背包统一：下排 8 格生的（ItemId 0~7），上排 6 格熟的（ItemId 8~13） ----------
        // 屋里、壁炉都用这一个；每样东西固定一格，不会「满」。上排用同一张 ui_bar.png 剪成 6 格（和 5 格栏剪法一样）。

        public const int CookedSlots = 6;
        public const int BagSlots = Bar8Slots + CookedSlots;
        private static readonly float CookCutA = BarBody.x + (SlotX[CookedSlots - 1] + SlotW) * BarBody.width;
        private static readonly float CookSpan = CookCutA + (1f - BarCutB);
        /// <summary>上排压住下排木框顶上多少（图高的比例）。挤了、空了沃克巴蒂调这个数。</summary>
        public const float CookedRowOverlap = 0.10f;

        /// <summary>上排熟食栏：在 8 格栏正上方、居中，格子和下排一样大。</summary>
        public static Rect CookedRowRect(Rect bar8)
        {
            float w = bar8.width * CookSpan;
            float h = bar8.height;
            return new Rect(bar8.center.x - w * 0.5f, bar8.y - h * (1f - CookedRowOverlap), w, h);
        }

        /// <summary>两排一起：上排顶到下排底的整块（挡住点击、算范围用）。</summary>
        public static Rect BagRect(Rect bar8)
        {
            Rect top = CookedRowRect(bar8);
            return new Rect(bar8.x, top.y, bar8.width, bar8.yMax - top.y);
        }

        /// <summary>背包第 i 格（= ItemId i）：0~7 下排生的，8~13 上排熟的。</summary>
        public static Rect BagSlotRect(Rect bar8, int i)
        {
            if (i < Bar8Slots)
                return Slot8Rect(bar8, i);
            Rect row = CookedRowRect(bar8);
            float full = row.width / CookSpan;
            int k = Mathf.Clamp(i - Bar8Slots, 0, CookedSlots - 1);
            float x = (BarBody.x + SlotX[k] * BarBody.width) * full;
            float y = (BarBody.y + SlotY * BarBody.height) * row.height;
            return new Rect(row.x + x, row.y + y, SlotW * BarBody.width * full, SlotH * BarBody.height * row.height);
        }

        /// <summary>鼠标在背包哪一格（= ItemId），不在格子上返回 −1。</summary>
        public static int BagSlotAt(Rect bar8, Vector2 m)
        {
            for (int i = 0; i < BagSlots; i++)
                if (BagSlotRect(bar8, i).Contains(m))
                    return i;
            return -1;
        }

        /// <summary>画两排背包框：先画上排（被下排木框压住一点），再画下排。</summary>
        public static void Bag(Rect bar8)
        {
            Rect row = CookedRowRect(bar8);
            Block(row);
            UiKit kit = Current;
            if (kit != null && kit.bar != null)
            {
                float wa = row.width * CookCutA / CookSpan;
                GUI.DrawTextureWithTexCoords(new Rect(row.x, row.y, wa, row.height), kit.bar, new Rect(0f, 0f, CookCutA, 1f));
                GUI.DrawTextureWithTexCoords(new Rect(row.x + wa, row.y, row.width - wa, row.height), kit.bar, new Rect(BarCutB, 0f, 1f - BarCutB, 1f));
            }
            else
            {
                if (_slot == null)
                    _slot = Solid(new Color(0.10f, 0.08f, 0.06f, 0.72f));
                for (int i = Bar8Slots; i < BagSlots; i++)
                    GUI.DrawTexture(BagSlotRect(bar8, i), _slot);
            }
            Bar8(bar8);
        }

        /// <summary>ui_bar.png 木框顶边在图高的哪儿（雪压在这条线上）；ui_snow_*.png 的尺寸和雪底那一行（tools/art/make_snow.py 的 W、H、BASE）。〔2026-12-12 Claude 新建〕</summary>
        private const float BarTopEdge = 13f / 133f;
        private const float SnowTexW = 1514f, SnowTexH = 96f, SnowBase = 70f;

        /// <summary>物品栏木框顶边（GUI 坐标的 y）。〔2026-12-12 Claude 新建〕</summary>
        public static float BarTop(Rect barRect)
        {
            return barRect.y + BarTopEdge * barRect.height;
        }

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕物品栏顶上的积雪。amount 0–1：0 没有（ui_bar.png 两头自带的一点还在），0.45 左右是薄雪，1 是厚雪带冰溜。
        /// 两张图之间淡入淡出，雪化的时候不会一下跳没。
        /// </summary>
        public static void BarSnow(Rect barRect, float amount)
        {
            UiKit kit = Current;
            if (kit == null || amount <= 0.001f)
                return;
            float h = barRect.width * SnowTexH / SnowTexW;
            Rect r = new Rect(barRect.x, BarTop(barRect) - SnowBase / SnowTexH * h, barRect.width, h);
            float light = Mathf.Clamp01(amount / 0.45f);
            float heavy = Mathf.Clamp01((amount - 0.4f) / 0.6f);
            Color prev = GUI.color;
            if (kit.snowLight != null && light > 0f)
            {
                GUI.color = new Color(prev.r, prev.g, prev.b, prev.a * light);
                GUI.DrawTexture(r, kit.snowLight, ScaleMode.StretchToFill);
            }
            if (kit.snowHeavy != null && heavy > 0f)
            {
                GUI.color = new Color(prev.r, prev.g, prev.b, prev.a * heavy);
                GUI.DrawTexture(r, kit.snowHeavy, ScaleMode.StretchToFill);
            }
            GUI.color = prev;
        }

        /// <summary>把一张 Sprite 等比画进 r（居中）。tint 的 alpha 控制淡入淡出。</summary>
        public static void DrawSprite(Rect r, Sprite sprite, Color tint)
        {
            if (sprite == null || sprite.texture == null)
                return;
            Rect tr = sprite.textureRect;
            float tw = sprite.texture.width, th = sprite.texture.height;
            float k = Mathf.Min(r.width / tr.width, r.height / tr.height);
            Rect d = new Rect(r.center.x - tr.width * k * 0.5f, r.center.y - tr.height * k * 0.5f, tr.width * k, tr.height * k);
            Color prev = GUI.color;
            GUI.color = new Color(prev.r * tint.r, prev.g * tint.g, prev.b * tint.b, prev.a * tint.a);
            GUI.DrawTextureWithTexCoords(d, sprite.texture, new Rect(tr.x / tw, tr.y / th, tr.width / tw, tr.height / th));
            GUI.color = prev;
        }

        /// <summary>只画 Sprite 的一部分（part 是 0–1 的比例，原点左下），等比放进 r。客人头像取立绘的上半截用。</summary>
        public static void DrawSpritePart(Rect r, Sprite sprite, Rect part, Color tint)
        {
            if (sprite == null || sprite.texture == null)
                return;
            Rect tr = sprite.textureRect;
            float tw = sprite.texture.width, th = sprite.texture.height;
            Rect src = new Rect(tr.x + part.x * tr.width, tr.y + part.y * tr.height, part.width * tr.width, part.height * tr.height);
            float k = Mathf.Min(r.width / src.width, r.height / src.height);
            Rect d = new Rect(r.center.x - src.width * k * 0.5f, r.center.y - src.height * k * 0.5f, src.width * k, src.height * k);
            Color prev = GUI.color;
            GUI.color = new Color(prev.r * tint.r, prev.g * tint.g, prev.b * tint.b, prev.a * tint.a);
            GUI.DrawTextureWithTexCoords(d, sprite.texture, new Rect(src.x / tw, src.y / th, src.width / tw, src.height / th));
            GUI.color = prev;
        }

        /// <summary>格子里的一样东西：有图画图，没图画一块小木牌写名字；右下角圆角标写数量。count = 0 时整格变淡。</summary>
        public static void Item(Rect slot, Sprite sprite, string name, int count, float alpha = 1f)
        {
            float s = Scale;
            float a = alpha * (count > 0 ? 1f : 0.35f);
            Rect inner = ItemInner(slot);
            if (sprite != null)
                DrawSprite(inner, sprite, new Color(1f, 1f, 1f, a));
            else
            {
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, a);
                Rect p = Board(new Rect(slot.x + slot.width * 0.04f, slot.center.y - slot.height * 0.28f, slot.width * 0.92f, slot.height * 0.56f), 0.28f * s);
                GUI.Label(p, name, Text(Mathf.RoundToInt(16f * s), Ink, TextAnchor.MiddleCenter, true));
                GUI.color = prev;
            }
            float bs = 34f * s;
            Color pc = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            Badge(new Rect(slot.xMax - bs * 0.62f, slot.yMax - bs * 0.62f, bs, bs), count.ToString(), count > 0 ? Ink : InkSoft, Mathf.RoundToInt(16f * s));
            GUI.color = pc;
        }

        /// <summary>实心的柔边圆点（火柴头、火星、温度计的水银泡）。</summary>
        public static void Dot(Rect r, Color color)
        {
            if (_dot == null)
                _dot = SoftDot(32);
            Color prev = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * prev.a);
            GUI.DrawTexture(r, _dot);
            GUI.color = prev;
        }

        /// <summary>纯色矩形（GUI.color 的 alpha 也算进去）。</summary>
        public static void Fill(Rect r, Color color)
        {
            Color prev = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * prev.a);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        // ---------- 〔2026-12-12 Claude 新建〕飘字：「+3°」「+1 木头」从某处冒出来往上飘、淡掉（PLAY_FEEL 3：变暖橙、变冷蓝） ----------

        private sealed class Pop
        {
            public string text;
            public Vector2 pos;
            public Color color;
            public float born;
            public float size;
        }

        private static readonly List<Pop> _pops = new List<Pop>();

        /// <summary>在 GUI 坐标 pos 冒一个飘字。同一处连着冒的会往上错开，不叠在一起。</summary>
        public static void Float(string text, Vector2 pos, Color color, float size = 30f)
        {
            int near = 0;
            for (int i = 0; i < _pops.Count; i++)
            {
                if (Time.time - _pops[i].born < 0.35f && Vector2.Distance(_pops[i].pos, pos) < 40f * Scale)
                    near++;
            }
            Pop p = new Pop();
            p.text = text;
            p.pos = pos + new Vector2(0f, -near * 32f * Scale);
            p.color = color;
            p.born = Time.time;
            p.size = size;
            _pops.Add(p);
        }

        /// <summary>画所有飘字（DayHud 每帧调一次，画在最上面）。</summary>
        public static void DrawFloats()
        {
            if (Event.current.type != EventType.Repaint)
                return;
            float s = Scale;
            const float life = 1.3f;
            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                Pop p = _pops[i];
                float t = (Time.time - p.born) / life;
                if (t >= 1f)
                {
                    _pops.RemoveAt(i);
                    continue;
                }
                // 先猛地弹出来（放大一点），再慢慢往上飘、淡掉
                float pop = t < 0.12f ? Mathf.Lerp(0.6f, 1.15f, t / 0.12f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((t - 0.12f) / 0.2f));
                float rise = (1f - (1f - t) * (1f - t)) * 46f * s;
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f);
                GUIStyle st = Text(Mathf.RoundToInt(p.size * pop * s), p.color, TextAnchor.MiddleCenter, true);
                Outlined(new Rect(p.pos.x - 200f * s, p.pos.y - rise - 24f * s, 400f * s, 48f * s), p.text, st, Shadow);
                GUI.color = prev;
            }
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
        /// <summary>
        /// 〔2026-12-13 Claude 新建〕用户：「高亮要和齿轮一样，形成外轮廓一个圈，不要是一个正方形的光」。
        /// 把图的剪影（只要透明度，涂成 color）往四周 12 个方向各错开一点画两圈，再由调用方把图本身盖在上面 → 贴着外轮廓的一圈光。
        /// d 是图实际画出来的位置，uv 是取图的哪一块（0~1）。先画这个，再画图。
        /// </summary>
        public static void OutlineTexture(Rect d, Texture tex, Rect uv, Color color, float alpha, float px)
        {
            if (tex == null || alpha <= 0.001f)
                return;
            if (_silMat == null && Current != null && Current.silhouette != null)
                _silMat = new Material(Current.silhouette) { hideFlags = HideFlags.HideAndDontSave };
            if (_silMat == null)
            {
                Glow(d, color, alpha * 0.6f);   // 没挂着色器：退回原来的柔光
                return;
            }
            if (Event.current.type != EventType.Repaint)
                return;
            float a = alpha * GUI.color.a;
            for (int ring = 0; ring < 2; ring++)
            {
                float rad = ring == 0 ? px : px * 0.5f;
                _silMat.color = new Color(color.r, color.g, color.b, a * (ring == 0 ? 0.16f : 0.30f));
                for (int k = 0; k < 12; k++)
                {
                    float ang = k * Mathf.PI / 6f;
                    Rect o = new Rect(d.x + Mathf.Cos(ang) * rad, d.y + Mathf.Sin(ang) * rad, d.width, d.height);
                    Graphics.DrawTexture(o, tex, uv, 0, 0, 0, 0, Color.white, _silMat);
                }
            }
        }

        public static void OutlineTexture(Rect d, Texture tex, Color color, float alpha, float px)
        {
            OutlineTexture(d, tex, new Rect(0f, 0f, 1f, 1f), color, alpha, px);
        }

        /// <summary>〔2026-12-13 Claude 新建〕精灵的外轮廓光，位置和 DrawSprite(r, sprite) 画出来的一样。</summary>
        public static void OutlineSprite(Rect r, Sprite sprite, Color color, float alpha, float px)
        {
            if (sprite == null || sprite.texture == null)
                return;
            Rect tr = sprite.textureRect;
            float tw = sprite.texture.width, th = sprite.texture.height;
            float k = Mathf.Min(r.width / tr.width, r.height / tr.height);
            Rect d = new Rect(r.center.x - tr.width * k * 0.5f, r.center.y - tr.height * k * 0.5f, tr.width * k, tr.height * k);
            OutlineTexture(d, sprite.texture, new Rect(tr.x / tw, tr.y / th, tr.width / tw, tr.height / th), color, alpha, px);
        }

        /// <summary>〔2026-12-13 Claude 新建〕Item() 里物品图画在格子的哪块（给 OutlineSprite 对位置用）。</summary>
        public static Rect ItemInner(Rect slot)
        {
            return new Rect(slot.x + slot.width * 0.1f, slot.y + slot.height * 0.08f, slot.width * 0.8f, slot.height * 0.8f);
        }

        /// <summary>
        /// 〔2026-12-13 Claude 新建〕拱门形的柔光：下面是长方形、顶上是半个椭圆（占高 capFrac），边缘渐隐。
        /// 用户：「锅炉的光要和锅炉中间的那个半圆形要缝合一致」——炉膛口是拱形，方块光的两个上角会露在砖上。
        /// </summary>
        public static void ArchGlow(Rect r, Color color, float alpha)
        {
            if (_arch == null)
                _arch = SoftArch(64, 0.42f);
            Color prev = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, alpha * prev.a);
            GUI.DrawTexture(r, _arch, ScaleMode.StretchToFill);
            GUI.color = prev;
        }

        private static Texture2D SoftArch(int n, float capFrac)
        {
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            const float feather = 0.12f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f;          // -1..1
                    float v = 1f - (y + 0.5f) / n;              // 0 = 顶，1 = 底（贴图 y 从下往上）
                    float inside;
                    if (v < capFrac)
                    {
                        float ev = (capFrac - v) / capFrac;      // 0 = 拱脚，1 = 拱顶
                        inside = 1f - Mathf.Sqrt(u * u + ev * ev);
                    }
                    else
                        inside = Mathf.Min(1f - Mathf.Abs(u), (1f - v) * 4f);
                    float a = Mathf.Clamp01(inside / feather);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
            tex.Apply();
            return tex;
        }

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

        /// <summary>中间透明、四边白的渐变（按矩形距离，角上更浓）。〔2026-12-12 Claude 新建〕</summary>
        private static Texture2D SoftVignette(int n)
        {
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / n * 2f - 1f);
                    float dy = Mathf.Abs((y + 0.5f) / n * 2f - 1f);
                    float d = Mathf.Sqrt(Mathf.Pow(dx, 4f) + Mathf.Pow(dy, 4f));
                    float a = Mathf.Clamp01((d - 0.55f) / 0.45f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>白色实心圆，边上 15% 渐隐。〔2026-12-12 Claude 新建〕</summary>
        private static Texture2D SoftDot(int n)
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
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) / 0.15f)));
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
