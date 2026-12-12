using System.Collections.Generic;
using GameJam.Core;
using UnityEngine;

namespace GameJam.Game
{
    /// <summary>
    /// 窗口第一视角里的窗台交易。〔2026-12-12 Claude 新建〕
    /// 用户 2026-12-12 定：东西放在窗台上交易。这里只借「柜台上摆货」这个思路，规则全在 Core（GDD 9.4，T04 的 TradeCommand），这里不自己算价。
    ///   - 没开窗：窗台上一张便签写今天会来谁，点「开窗迎客」（第一天没烧暖时显示外婆的便签，点不了，GDD 4.4）。
    ///   - 开了窗：一位客人站在窗口正中，他卖的东西摆在窗台上，上面贴价签；其他客人的小像在窗洞左上角，点一下换他过来。
    ///   - 买：把窗台上的货拖进下面的背包格。卖：把背包里的东西拖到窗台上（客人不收就弹回去，说明原因）。
    ///   - 鼠标停在背包格上会说「卖给乌鸦 +3 冰晶」或「乌鸦不收」；客人收的那几格有暖色边。
    /// 挂在 WindowView 上：窗口画面关着时这个组件也停着。T05 合并后 Session 换成 GameController 的。
    /// </summary>
    public sealed class WindowSill : MonoBehaviour
    {
        public GreyboxController controller;
        public RoomHotspots hotspots;
        public Camera cam;

        [Tooltip("客人立绘，按 GuestId 的顺序（轴心在底边中点）")]
        public Sprite[] guestSprites = new Sprite[15];
        [Tooltip("物品图标，按 ItemId 的顺序；还没有图的留空，用文字牌代替")]
        public Sprite[] itemSprites = new Sprite[8];
        [Tooltip("站在窗口正中的客人")]
        public SpriteRenderer guest;
        [Tooltip("窗台上摆的货（最多 4 样）")]
        public SpriteRenderer[] goods = new SpriteRenderer[4];

        [Header("布局（世界坐标，按窗框图量好，由搭场景菜单填）")]
        public float openingLeft = -4.3f;
        public float openingRight = 3.5f;
        public float openingTop = 1.8f;
        public float sillY = -4.0f;
        public float guestHeight = 6.9f;
        public float guestBottom = -4.6f;
        public float goodsSize = 1.1f;
        public float goodsSpacing = 1.7f;
        [Tooltip("染色取光的位置（房间里窗户那一点）")]
        public Vector2 lightPoint;

        private static readonly string[] ItemNames = { "木头", "木炭", "水果", "坚果", "蘑菇", "茶叶", "鱼肉", "肉类" };

        private readonly List<GuestId> _visitors = new List<GuestId>();
        private int _front;
        private float _guestFade;
        private readonly List<ItemId> _shown = new List<ItemId>();

        private bool _dragging;
        private bool _dragBuy;
        private ItemId _dragItem;
        private Vector2 _pressPos;
        private bool _pressed;

        private string _toast;
        private Color _toastColor;
        private Vector2 _toastPos;
        private float _toastTime;

        private Font _font;
        private Texture2D _slotTex;
        private Texture2D _paperTex;
        private Texture2D _warmTex;

        /// <summary>站在窗口正中的客人（窗没开或没客人 = null）。T05 的聊天、送礼、请帮忙面板读这个，不用自己再选客人。〔2026-12-12 Claude 新建〕</summary>
        public GuestId? FrontGuest
        {
            get { return _visitors.Count > 0 ? _visitors[Mathf.Clamp(_front, 0, _visitors.Count - 1)] : (GuestId?)null; }
        }

        private GameSession Session
        {
            get { return controller != null ? controller.Session : null; }
        }

        private void Awake()
        {
            _font = Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC" }, 20);
            _slotTex = Solid(new Color(0.10f, 0.08f, 0.06f, 0.72f));
            _paperTex = Solid(new Color(0.94f, 0.89f, 0.77f, 0.96f));
            _warmTex = Solid(new Color(1f, 0.80f, 0.42f, 0.95f));
        }

        private void OnDisable()
        {
            _dragging = false;
            _pressed = false;
        }

        private void Update()
        {
            GameSession s = Session;
            if (s == null)
                return;

            SyncVisitors(s.State);
            Layout(s);

            if (hotspots != null && !hotspots.Settled)
                return;
            HandleMouse(s);
        }

        // ---------- 客人和货 ----------

        private void SyncVisitors(GameState state)
        {
            IList<GuestId> now = state.WindowOpened ? (IList<GuestId>)state.TodayVisitors : new List<GuestId>();
            bool same = now.Count == _visitors.Count;
            for (int i = 0; same && i < now.Count; i++)
                same = now[i] == _visitors[i];
            if (same)
                return;
            _visitors.Clear();
            _visitors.AddRange(now);
            _front = 0;
            _guestFade = 0f;
        }

        private GuestDef FrontDef(GameSession s)
        {
            if (_visitors.Count == 0)
                return null;
            GuestId id = _visitors[Mathf.Clamp(_front, 0, _visitors.Count - 1)];
            foreach (GuestDef def in s.Config.Guests)
            {
                if (def.Id == id)
                    return def;
            }
            return null;
        }

        private void Layout(GameSession s)
        {
            GuestDef def = FrontDef(s);
            Color inside = controller.LightAt(lightPoint);
            // 客人站在窗外，一半是屋外的光，一半是从窗里透出去的屋里的光
            Color guestTint = Color.Lerp(controller.OutdoorTint, inside, 0.6f);
            _guestFade = Mathf.MoveTowards(_guestFade, 1f, Time.deltaTime / 0.3f);

            if (guest != null)
            {
                Sprite sp = def != null && (int)def.Id < guestSprites.Length ? guestSprites[(int)def.Id] : null;
                guest.sprite = sp;
                guest.enabled = sp != null;
                if (sp != null)
                {
                    float k = guestHeight / Mathf.Max(0.01f, sp.bounds.size.y);
                    guest.transform.localScale = new Vector3(k, k, 1f);
                    float rise = (1f - _guestFade) * -0.4f; // 换人时从下面冒上来一点
                    guest.transform.localPosition = new Vector3((openingLeft + openingRight) * 0.5f, guestBottom + rise, 0f);
                    guest.color = new Color(guestTint.r, guestTint.g, guestTint.b, _guestFade);
                }
            }

            _shown.Clear();
            if (def != null)
            {
                for (int i = 0; i < def.Sells.Count && _shown.Count < goods.Length; i++)
                    _shown.Add(def.Sells[i].Item);
            }

            for (int i = 0; i < goods.Length; i++)
            {
                SpriteRenderer r = goods[i];
                if (r == null)
                    continue;
                bool on = i < _shown.Count;
                Sprite sp = on ? itemSprites[(int)_shown[i]] : null;
                r.sprite = sp;
                r.enabled = on && sp != null && !(_dragging && _dragBuy && _dragItem == _shown[i]);
                if (!on)
                    continue;
                r.transform.localPosition = GoodsCenter(i);
                if (sp != null)
                {
                    float k = goodsSize / Mathf.Max(0.01f, Mathf.Max(sp.bounds.size.x, sp.bounds.size.y));
                    r.transform.localScale = new Vector3(k, k, 1f);
                }
                r.color = new Color(inside.r, inside.g, inside.b, _guestFade);
            }
        }

        private Vector3 GoodsCenter(int i)
        {
            float mid = (openingLeft + openingRight) * 0.5f;
            float x = mid + (i - (_shown.Count - 1) * 0.5f) * goodsSpacing;
            return new Vector3(x, sillY + goodsSize * 0.42f, 0f);
        }

        // ---------- 鼠标 ----------

        private void HandleMouse(GameSession s)
        {
            Vector2 mouse = Input.mousePosition;
            Vector2 gui = new Vector2(mouse.x, Screen.height - mouse.y);

            if (Input.GetMouseButtonDown(0))
            {
                _pressed = false;
                // 后面排队的客人：点一下换过来
                for (int i = 0; i < _visitors.Count; i++)
                {
                    if (i != _front && CardRect(i).Contains(gui))
                    {
                        _front = i;
                        _guestFade = 0f;
                        return;
                    }
                }
                // 窗台上的货：开始拖（买）
                for (int i = 0; i < _shown.Count; i++)
                {
                    if (GoodsScreenRect(i).Contains(gui))
                    {
                        Press(true, _shown[i], gui);
                        return;
                    }
                }
                // 背包格：开始拖（卖）
                for (int i = 0; i < ItemNames.Length; i++)
                {
                    if (SlotRect(i).Contains(gui) && s.State.Inventory[(ItemId)i] > 0)
                    {
                        Press(false, (ItemId)i, gui);
                        return;
                    }
                }
            }

            if (_pressed && !_dragging && Input.GetMouseButton(0) && (gui - _pressPos).sqrMagnitude > 36f)
                _dragging = true;

            if (Input.GetMouseButtonUp(0))
            {
                if (_dragging)
                    Drop(s, gui);
                _dragging = false;
                _pressed = false;
            }
        }

        private void Press(bool buy, ItemId item, Vector2 gui)
        {
            _pressed = true;
            _dragBuy = buy;
            _dragItem = item;
            _pressPos = gui;
        }

        private void Drop(GameSession s, Vector2 gui)
        {
            GuestDef def = FrontDef(s);
            if (def == null)
                return;

            if (_dragBuy)
            {
                if (!BarRect().Contains(gui))
                    return; // 没放进背包：货回到窗台上
                Run(s, new TradeCommand(def.Id, _dragItem, true), gui, def);
            }
            else
            {
                if (!SillDropRect().Contains(gui))
                    return; // 没放到窗台上：东西回背包
                Run(s, new TradeCommand(def.Id, _dragItem, false), gui, def);
            }
        }

        private void Run(GameSession s, TradeCommand cmd, Vector2 gui, GuestDef def)
        {
            ExecResult r = s.Execute(cmd);
            if (r.Check.Ok)
            {
                int change = r.Check.Preview.CrystalChange;
                Toast((change >= 0 ? "+" : "") + change + " 冰晶", change >= 0 ? new Color(1f, 0.86f, 0.45f) : new Color(0.85f, 0.92f, 1f), gui);
            }
            else
            {
                Toast(ReasonText(r.Check.ReasonKey, cmd.Buying, def), new Color(1f, 0.6f, 0.5f), gui);
            }
        }

        private void Toast(string text, Color color, Vector2 gui)
        {
            _toast = text;
            _toastColor = color;
            _toastPos = gui;
            _toastTime = Time.time;
        }

        private static string ShortName(GuestDef def)
        {
            int dot = def.Name.IndexOf('·');
            return dot > 0 ? def.Name.Substring(0, dot) : def.Name;
        }

        private static string ReasonText(string key, bool buying, GuestDef def)
        {
            switch (key)
            {
                case "trade.limit": return "这样东西这次最多买 2 份";
                case "trade.funds": return "冰晶不够";
                case "inventory.missing": return "背包里没有了";
                case "trade.unavailable": return buying ? ShortName(def) + "不卖这个" : ShortName(def) + "不收这个";
                case "trade.absent": return "客人不在窗口";
                case "window.tutorial": return "外婆的便签：先把屋子烧暖，客人才肯来";
                case "window.open": return "今天已经开过窗了";
                case "game.finished": return "冬天已经结束了";
                default: return key;
            }
        }

        // ---------- 位置（屏幕 GUI 坐标）----------

        private float S
        {
            get { return Screen.height / 1080f; }
        }

        private Vector2 ToGui(Vector3 local)
        {
            Vector3 sp = cam.WorldToScreenPoint(transform.TransformPoint(local));
            return new Vector2(sp.x, Screen.height - sp.y);
        }

        private Rect GoodsScreenRect(int i)
        {
            Vector2 c = ToGui(GoodsCenter(i));
            Vector2 c2 = ToGui(GoodsCenter(i) + new Vector3(goodsSize * 0.5f, goodsSize * 0.5f, 0f));
            float half = Mathf.Max(Mathf.Abs(c2.x - c.x), 20f);
            return new Rect(c.x - half, c.y - half, half * 2f, half * 2f);
        }

        private Rect SlotRect(int i)
        {
            float s = S;
            float size = 84f * s;
            float gap = 8f * s;
            float total = ItemNames.Length * size + (ItemNames.Length - 1) * gap;
            float x0 = (Screen.width - total) * 0.5f;
            return new Rect(x0 + i * (size + gap), Screen.height - size - 14f * s, size, size);
        }

        private Rect BarRect()
        {
            Rect a = SlotRect(0);
            Rect b = SlotRect(ItemNames.Length - 1);
            float pad = 30f * S;
            return new Rect(a.x - pad, a.y - pad, b.xMax - a.x + pad * 2f, Screen.height - a.y + pad);
        }

        /// <summary>窗台和窗洞（背包格上面的那一块）：东西拖到这里算放上窗台。</summary>
        private Rect SillDropRect()
        {
            Vector2 tl = ToGui(new Vector3(openingLeft, openingTop, 0f));
            Vector2 br = ToGui(new Vector3(openingRight, sillY - 0.4f, 0f));
            Rect r = new Rect(tl.x, tl.y, br.x - tl.x, br.y - tl.y);
            float barTop = BarRect().y;
            if (r.yMax > barTop)
                r.yMax = barTop;
            return r;
        }

        private Rect CardRect(int i)
        {
            float s = S;
            Vector2 tl = ToGui(new Vector3(openingLeft, openingTop, 0f));
            float size = 74f * s;
            return new Rect(tl.x + 12f * s + i * (size + 8f * s), tl.y + 12f * s, size, size);
        }

        // ---------- 画 ----------

        private void OnGUI()
        {
            GameSession s = Session;
            if (s == null || cam == null)
                return;
            GUI.depth = -5; // 在纸纹、调试面板上面，在 RoomHotspots 的按钮和黑场下面

            GameState state = s.State;
            float sc = S;

            if (!state.WindowOpened)
                DrawClosed(s, sc);
            else if (_visitors.Count == 0)
                DrawNote(new Rect((Screen.width - 380f * sc) * 0.5f, ToGui(new Vector3(0f, sillY + 1.2f, 0f)).y, 380f * sc, 60f * sc), "今天没有客人来", sc);
            else
                DrawOpen(s, sc);

            DrawBar(s, sc);
            DrawDrag(s, sc);

            if (!string.IsNullOrEmpty(_toast) && Time.time - _toastTime < 1.6f)
            {
                float t = (Time.time - _toastTime) / 1.6f;
                GUIStyle st = Style(Mathf.RoundToInt(26f * sc), _toastColor, TextAnchor.MiddleCenter);
                st.fontStyle = FontStyle.Bold;
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 1f - t * t);
                GUI.Label(new Rect(_toastPos.x - 220f * sc, _toastPos.y - 60f * sc - t * 40f * sc, 440f * sc, 40f * sc), _toast, st);
                GUI.color = prev;
            }
        }

        /// <summary>没开窗：窗台上一张便签，写今天会来谁，加「开窗迎客」。</summary>
        private void DrawClosed(GameSession s, float sc)
        {
            CheckResult check = s.Check(new OpenWindowCommand());
            List<string> names = new List<string>();
            if (check.Preview != null && check.Preview.Visitors != null)
            {
                foreach (GuestId id in check.Preview.Visitors)
                {
                    foreach (GuestDef def in s.Config.Guests)
                    {
                        if (def.Id == id)
                            names.Add(def.Name);
                    }
                }
            }

            float w = 460f * sc;
            float h = 150f * sc;
            Vector2 c = ToGui(new Vector3((openingLeft + openingRight) * 0.5f, sillY + 2.2f, 0f));
            Rect box = new Rect(c.x - w * 0.5f, c.y - h * 0.5f, w, h);
            GUI.DrawTexture(box, _paperTex);
            GUIStyle text = Style(Mathf.RoundToInt(20f * sc), new Color(0.22f, 0.15f, 0.10f), TextAnchor.MiddleCenter);
            string who = names.Count > 0 ? "今天会来：" + string.Join("、", names.ToArray()) : "今天会来的客人还没定";
            GUI.Label(new Rect(box.x, box.y + 8f * sc, w, 40f * sc), who, text);

            Rect btn = new Rect(box.x + w * 0.5f - 110f * sc, box.y + 62f * sc, 220f * sc, 48f * sc);
            GUIStyle bs = new GUIStyle(GUI.skin.button);
            bs.fontSize = Mathf.RoundToInt(22f * sc);
            if (_font != null)
                bs.font = _font;
            if (check.Ok)
            {
                if (GUI.Button(btn, "开窗迎客", bs))
                {
                    ExecResult r = s.Execute(new OpenWindowCommand());
                    if (!r.Check.Ok)
                        Toast(ReasonText(r.Check.ReasonKey, false, null), new Color(1f, 0.6f, 0.5f), btn.center);
                }
            }
            else
            {
                GUIStyle note = Style(Mathf.RoundToInt(19f * sc), new Color(0.45f, 0.20f, 0.12f), TextAnchor.MiddleCenter);
                GUI.Label(new Rect(box.x, box.y + 58f * sc, w, 70f * sc), ReasonText(check.ReasonKey, false, null), note);
            }
        }

        private void DrawOpen(GameSession s, float sc)
        {
            GuestDef def = FrontDef(s);
            if (def == null)
                return;

            // 后面排队的客人：窗洞左上角的小像，点一下换过来
            if (_visitors.Count > 1)
            {
                for (int i = 0; i < _visitors.Count; i++)
                {
                    Rect r = CardRect(i);
                    GUI.DrawTexture(new Rect(r.x - 3f * sc, r.y - 3f * sc, r.width + 6f * sc, r.height + 6f * sc), i == _front ? _warmTex : _paperTex);
                    Sprite sp = (int)_visitors[i] < guestSprites.Length ? guestSprites[(int)_visitors[i]] : null;
                    if (sp != null)
                    {
                        // 取上半身一块正方形（按图片宽高比算，免得小像被拉宽）〔2026-12-12 Claude 改〕
                        Texture2D tex = sp.texture;
                        float uw = 0.6f;
                        float uh = Mathf.Min(0.95f, uw * tex.width / Mathf.Max(1f, tex.height));
                        GUI.DrawTextureWithTexCoords(r, tex, new Rect(0.2f, 0.95f - uh, uw, uh));
                    }
                }
            }

            // 名字 + 收什么
            List<string> buys = new List<string>();
            for (int i = 0; i < def.Buys.Count; i++)
                buys.Add(ItemNames[(int)def.Buys[i].Item] + " " + def.Buys[i].Crystals);
            Vector2 top = ToGui(new Vector3(openingRight, openingTop, 0f));
            float w = 300f * sc;
            Rect tag = new Rect(top.x - w - 12f * sc, top.y + 12f * sc, w, 70f * sc);
            GUI.DrawTexture(tag, _paperTex);
            GUIStyle name = Style(Mathf.RoundToInt(22f * sc), new Color(0.22f, 0.15f, 0.10f), TextAnchor.UpperCenter);
            name.fontStyle = FontStyle.Bold;
            GUI.Label(new Rect(tag.x, tag.y + 4f * sc, w, 30f * sc), def.Name, name);
            GUIStyle small = Style(Mathf.RoundToInt(16f * sc), new Color(0.35f, 0.25f, 0.18f), TextAnchor.UpperCenter);
            GUI.Label(new Rect(tag.x, tag.y + 36f * sc, w, 28f * sc), "收：" + string.Join(" · ", buys.ToArray()), small);

            // 窗台上的价签（贴在货上面）；还没有图的货画一张文字牌
            for (int i = 0; i < _shown.Count; i++)
            {
                if (_dragging && _dragBuy && _dragItem == _shown[i])
                    continue;
                Rect g = GoodsScreenRect(i);
                if (itemSprites[(int)_shown[i]] == null)
                {
                    GUI.DrawTexture(g, _paperTex);
                    GUI.Label(g, ItemNames[(int)_shown[i]], Style(Mathf.RoundToInt(20f * sc), new Color(0.22f, 0.15f, 0.10f), TextAnchor.MiddleCenter));
                }
                CheckResult c = s.Check(new TradeCommand(def.Id, _shown[i], true));
                string price = c.Ok ? (-c.Preview.CrystalChange).ToString() : PriceOf(def, _shown[i]).ToString();
                string label = ItemNames[(int)_shown[i]] + " " + price + " 冰晶";
                if (!c.Ok)
                    label += "\n" + ReasonText(c.ReasonKey, true, def);
                Rect pt = new Rect(g.center.x - 75f * sc, g.y - (c.Ok ? 30f : 52f) * sc, 150f * sc, (c.Ok ? 26f : 48f) * sc);
                GUI.DrawTexture(pt, _paperTex);
                GUI.Label(pt, label, Style(Mathf.RoundToInt(15f * sc), c.Ok ? new Color(0.22f, 0.15f, 0.10f) : new Color(0.55f, 0.22f, 0.15f), TextAnchor.MiddleCenter));
            }
        }

        /// <summary>价签上的数：能买时用 Core 预览的扣款；买不了（冰晶不够、买够了）时显示客人的标价。</summary>
        private static int PriceOf(GuestDef def, ItemId item)
        {
            for (int i = 0; i < def.Sells.Count; i++)
            {
                if (def.Sells[i].Item == item)
                    return def.Sells[i].Crystals;
            }
            return 0;
        }

        /// <summary>底部 8 格背包（GDD 15.1）。客人收的那几格有暖色边；鼠标停上去说卖多少或为什么不收。</summary>
        private void DrawBar(GameSession s, float sc)
        {
            GameState state = s.State;
            GuestDef def = state.WindowOpened ? FrontDef(s) : null;
            Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            string hover = null;

            for (int i = 0; i < ItemNames.Length; i++)
            {
                ItemId item = (ItemId)i;
                Rect r = SlotRect(i);
                int count = state.Inventory[item];
                bool sellable = false;
                CheckResult sell = null;
                if (def != null && count > 0)
                {
                    sell = s.Check(new TradeCommand(def.Id, item, false));
                    sellable = sell.Ok;
                }
                if (sellable)
                    GUI.DrawTexture(new Rect(r.x - 3f * sc, r.y - 3f * sc, r.width + 6f * sc, r.height + 6f * sc), _warmTex);
                GUI.DrawTexture(r, _slotTex);

                bool draggingThis = _dragging && !_dragBuy && _dragItem == item;
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, count > 0 && !draggingThis ? 1f : 0.3f);
                Sprite sp = itemSprites[i];
                Rect icon = new Rect(r.x + 8f * sc, r.y + 6f * sc, r.width - 16f * sc, r.height - 22f * sc);
                if (sp != null)
                    GUI.DrawTexture(icon, sp.texture, ScaleMode.ScaleToFit);
                else
                    GUI.Label(icon, ItemNames[i], Style(Mathf.RoundToInt(18f * sc), new Color(0.95f, 0.90f, 0.80f), TextAnchor.MiddleCenter));
                GUI.color = prev;
                GUI.Label(new Rect(r.x, r.yMax - 24f * sc, r.width - 6f * sc, 22f * sc), count.ToString(),
                    Style(Mathf.RoundToInt(17f * sc), Color.white, TextAnchor.LowerRight));

                if (!_dragging && r.Contains(mouse))
                {
                    if (def == null)
                        hover = ItemNames[i] + " × " + count;
                    else if (count <= 0)
                        hover = ItemNames[i] + "：背包里没有";
                    else if (sellable)
                        hover = "拖到窗台上卖给" + ShortName(def) + "：+" + sell.Preview.CrystalChange + " 冰晶";
                    else
                        hover = ReasonText(sell != null ? sell.ReasonKey : "trade.unavailable", false, def);
                }
            }

            Rect last = SlotRect(ItemNames.Length - 1);
            GUI.Label(new Rect(last.xMax + 14f * sc, last.y, 160f * sc, last.height), "冰晶 " + state.Crystals,
                Style(Mathf.RoundToInt(22f * sc), new Color(0.85f, 0.93f, 1f), TextAnchor.MiddleLeft));

            if (def != null && !_dragging && hover == null)
            {
                for (int i = 0; i < _shown.Count; i++)
                {
                    if (GoodsScreenRect(i).Contains(mouse))
                        hover = "拖进下面的背包里买下";
                }
            }

            if (hover != null)
            {
                Rect first = SlotRect(0);
                GUI.Label(new Rect(first.x, first.y - 36f * sc, last.xMax - first.x, 30f * sc), hover,
                    Style(Mathf.RoundToInt(19f * sc), new Color(1f, 0.95f, 0.85f), TextAnchor.MiddleCenter));
            }
        }

        /// <summary>拖着的东西跟着鼠标走，旁边一行字说放下去会怎样。</summary>
        private void DrawDrag(GameSession s, float sc)
        {
            if (!_dragging)
                return;
            GuestDef def = FrontDef(s);
            Vector2 m = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            float size = 80f * sc;
            Rect r = new Rect(m.x - size * 0.5f, m.y - size * 0.5f, size, size);
            Sprite sp = itemSprites[(int)_dragItem];
            if (sp != null)
                GUI.DrawTexture(r, sp.texture, ScaleMode.ScaleToFit);
            else
            {
                GUI.DrawTexture(r, _paperTex);
                GUI.Label(r, ItemNames[(int)_dragItem], Style(Mathf.RoundToInt(20f * sc), new Color(0.22f, 0.15f, 0.10f), TextAnchor.MiddleCenter));
            }

            if (def == null)
                return;
            CheckResult c = s.Check(new TradeCommand(def.Id, _dragItem, _dragBuy));
            string hint;
            if (!c.Ok)
                hint = ReasonText(c.ReasonKey, _dragBuy, def);
            else if (_dragBuy)
                hint = "放进背包：" + c.Preview.CrystalChange + " 冰晶";
            else
                hint = "放到窗台上：+" + c.Preview.CrystalChange + " 冰晶";
            GUI.Label(new Rect(m.x + size * 0.55f, m.y - 16f * sc, 360f * sc, 32f * sc), hint,
                Style(Mathf.RoundToInt(19f * sc), c.Ok ? new Color(1f, 0.95f, 0.8f) : new Color(1f, 0.65f, 0.55f), TextAnchor.MiddleLeft));
        }

        private void DrawNote(Rect r, string text, float sc)
        {
            GUI.DrawTexture(r, _paperTex);
            GUI.Label(r, text, Style(Mathf.RoundToInt(20f * sc), new Color(0.22f, 0.15f, 0.10f), TextAnchor.MiddleCenter));
        }

        private GUIStyle Style(int size, Color color, TextAnchor anchor)
        {
            GUIStyle st = new GUIStyle(GUI.skin.label);
            st.fontSize = size;
            st.alignment = anchor;
            st.normal.textColor = color;
            st.wordWrap = false;
            if (_font != null)
                st.font = _font;
            return st;
        }

        private static Texture2D Solid(Color c)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, c);
            tex.Apply();
            return tex;
        }
    }
}
