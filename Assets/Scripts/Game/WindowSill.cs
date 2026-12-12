using System.Collections.Generic;
using GameJam.Core;
using UnityEngine;

namespace GameJam.Game
{
    /// <summary>
    /// 窗口第一视角：有前后层次的窗外 + 窗台交易。〔2026-12-12 Claude 新建；同日改：分层、客人走过来、界面换 ui_kit 画风〕
    ///
    /// 用户 2026-12-12 定：东西放在窗台上交易；「要大概的空间感，把窗台和外面的风景分离」「要凸显空间的叠加感，不要全都是平面」；
    /// 界面「风格接近那个 UI，不要自己独立装一些」。这里只借「柜台上摆货」这个思路，规则全在 Core（GDD 9.4，TradeCommand），不自己算价。
    ///
    /// 从远到近（图由 tools/art/make_window_layers.py 生成）：远处松林 → 雪地 → 排队的客人 → 雪堆 → 窗口前的客人 → 窗框 → 加深的窗台台面 → 台面上的货。
    ///   - 鼠标移动时各层按远近错开（视差），窗框不动；远的挪得多、近的挪得少，台面往反方向挪一点。
    ///   - 开窗后客人从右边窗柱后面一个个走过来：第一位走到窗口正中，其他的站在后面雪地里（被雪堆挡住下半身）。点雪地里的客人，他走上前、原来那位退回去。
    ///   - 窗口前那位卖的东西摆在台面上（带影子和价钱角标）。买：把货拖进底部物品栏。卖：把物品栏里的东西拖到窗台上。
    ///   - 没开窗：台面上一张告示板写今天会来谁，加「开窗迎客」；第一天没烧暖时是外婆的便签（GDD 4.4）。
    /// 〔2026-12-12 Claude 改〕接新交易规则（GDD 9.4）：价钱、钱包、首访全从 Core 读；物品栏 5 格（前 2 格燃料，后 3 格先放这位客人收的）；
    /// 零卖最多 2 件，拖着东西时滚轮选「整批 3 件 / 5 件」。拿起、成交、不行都有声音；点在按钮、名牌上不会点到后面的客人。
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

        [Header("分层（从远到近；窗框和远处松林由 RoomHotspots 染色）")]
        public SpriteRenderer far;
        public SpriteRenderer ground;
        public SpriteRenderer drift;
        public SpriteRenderer counter;
        public SpriteRenderer lightPool;
        [Tooltip("客人（最多 4 位同时在窗外）")]
        public SpriteRenderer[] guests = new SpriteRenderer[4];
        [Tooltip("台面上的货（最多 4 样）")]
        public SpriteRenderer[] goods = new SpriteRenderer[4];
        [Tooltip("货的影子")]
        public SpriteRenderer[] shadows = new SpriteRenderer[4];

        [Header("视差：鼠标在画面左右边上时各层横着挪多少世界单位（窗框 = 0 不动）")]
        public float parFar = 0.55f;
        public float parGround = 0.42f;
        public float parWaiting = 0.36f;
        public float parDrift = 0.32f;
        public float parFront = 0.18f;
        public float parCounter = -0.10f;
        [Tooltip("上下挪的幅度是左右的几成（台面不上下挪）")]
        public float parVertical = 0.4f;

        [Header("布局（世界坐标，相对 WindowView；搭场景菜单按图量好填）")]
        public float openingLeft = -4.3f;
        public float openingRight = 3.5f;
        public float openingTop = 3.8f;
        public float openingBottom = -1.8f;
        [Tooltip("窗口前那位：x、底边 y、立绘高")]
        public Vector3 frontSlot = new Vector3(-0.60f, -3.04f, 7.33f); // 〔2026-12-12 Claude 改：放大，用户说人物太矮〕
        [Tooltip("排队的客人站在雪地里的位置：x、底边 y、立绘高（越远越小）")]
        public Vector3[] waitSlots =
        {
            new Vector3(2.76f, -0.47f, 2.76f),
            new Vector3(-3.78f, -0.47f, 2.76f),
            new Vector3(1.69f, -0.24f, 2.09f),
            new Vector3(-2.67f, -0.24f, 2.09f),
        };
        [Tooltip("客人从这个 x 走进来（右边窗柱后面）")]
        public float enterX = 4.84f;
        public float walkSpeed = 4.5f; // 〔2026-12-12 Claude 改：客人放大后从窗柱后面走进来的路变长，走快一点〕
        [Tooltip("台面上货的底边 y、中心 x、大小、间距")]
        public float goodsY = -3.76f;
        public float goodsX = -0.42f;
        public float goodsSize = 1.33f;
        public float goodsSpacing = 1.82f;
        [Tooltip("染色取光的位置（房间里窗户那一点）")]
        public Vector2 lightPoint;

        private static readonly string[] ItemNames = { "木头", "木炭", "水果", "坚果", "蘑菇", "茶叶", "鱼肉", "肉类" };

        private sealed class Walker
        {
            public GuestId id;
            public Vector3 pos;      // x、底边 y、立绘高
            public Vector3 target;
            public float delay;      // 还要等多久才出场
            public float phase;      // 走路一颠一颠
            public bool moving;
        }

        private readonly List<GuestId> _visitors = new List<GuestId>();
        private readonly List<Walker> _walkers = new List<Walker>();
        private int _front;
        private readonly List<ItemId> _shown = new List<ItemId>();
        /// <summary>物品栏 5 格里各放什么（null = 空格）。〔2026-12-12 Claude 新建〕</summary>
        private readonly ItemId?[] _slots = new ItemId?[UiKit.BarSlots];
        private int _sellQty = 1;
        private float _goodsFade;

        private Vector2 _par;
        private Vector3 _farBase, _groundBase, _driftBase, _counterBase, _lightBase;
        private bool _basesSaved;

        private bool _dragging;
        private bool _dragBuy;
        private ItemId _dragItem;
        private Vector2 _pressPos;
        private bool _pressed;

        private string _toast;
        private Color _toastColor;
        /// <summary>〔2026-12-12 Claude 新建〕点了「开窗迎客」但还来得及请到更挑剔的特殊客人：先问一句（GDD 9.2）。</summary>
        private bool _confirmOpen;
        private Vector2 _toastPos;
        private float _toastTime;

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
            SaveBases();
        }

        private void SaveBases()
        {
            if (_basesSaved)
                return;
            _farBase = far != null ? far.transform.localPosition : Vector3.zero;
            _groundBase = ground != null ? ground.transform.localPosition : Vector3.zero;
            _driftBase = drift != null ? drift.transform.localPosition : Vector3.zero;
            _counterBase = counter != null ? counter.transform.localPosition : Vector3.zero;
            _lightBase = lightPool != null ? lightPool.transform.localPosition : Vector3.zero;
            _basesSaved = true;
        }

        private void OnDisable()
        {
            _dragging = false;
            _pressed = false;
            _confirmOpen = false; // 〔2026-12-12 Claude 新建〕
        }

        private void Update()
        {
            GameSession s = Session;
            if (s == null)
                return;

            float dt = Time.deltaTime;
            SyncVisitors(s.State);
            StepParallax(dt);
            StepWalkers(dt);
            Layout(s, dt);
            FillSlots(s);

            if (hotspots != null && !hotspots.Settled)
                return;
            HandleMouse(s);
        }

        // ---------- 视差 ----------

        private void StepParallax(float dt)
        {
            Vector2 target = Vector2.zero;
            if (hotspots == null || hotspots.Settled)
            {
                Vector2 m = Input.mousePosition;
                target = new Vector2(Mathf.Clamp(m.x / Mathf.Max(1f, Screen.width) * 2f - 1f, -1f, 1f),
                                     Mathf.Clamp(m.y / Mathf.Max(1f, Screen.height) * 2f - 1f, -1f, 1f));
            }
            _par = Vector2.Lerp(_par, target, 1f - Mathf.Exp(-dt * 3.5f));
        }

        private Vector3 Par(float amount, bool vertical = true)
        {
            return new Vector3(_par.x * amount, vertical ? _par.y * amount * parVertical : 0f, 0f);
        }

        // ---------- 客人 ----------

        private void SyncVisitors(GameState state)
        {
            IList<GuestId> now = state.WindowOpened ? (IList<GuestId>)state.TodayVisitors : new List<GuestId>();
            bool same = now.Count == _visitors.Count;
            for (int i = 0; same && i < now.Count; i++)
                same = now[i] == _visitors[i];
            if (same)
                return;

            // 〔2026-12-12 Claude 新建〕开窗后屋里冷下来，特殊客人走了（Core 从 TodayVisitors 里删掉）：只让走的那位消失，其他人原地补位，
            // 不要整队重新从窗柱后面走一遍
            if (now.Count < _visitors.Count && IsSubsequence(now, _visitors))
            {
                GuestId? front = FrontGuest;
                for (int i = _visitors.Count - 1; i >= 0; i--)
                {
                    if (now.Contains(_visitors[i]))
                        continue;
                    GuestDef gone = Session != null ? Def(Session, _visitors[i]) : null;
                    Toast((gone != null ? ShortName(gone) : "客人") + "冷得受不了，走了", new Color(0.72f, 0.85f, 1f),
                        new Vector2(Screen.width * 0.5f, Screen.height * 0.32f));
                    _visitors.RemoveAt(i);
                    if (i < _walkers.Count)
                        _walkers.RemoveAt(i);
                }
                int f = front.HasValue ? _visitors.IndexOf(front.Value) : -1;
                if (f < 0)
                    _goodsFade = 0f;
                _front = Mathf.Max(0, f);
                Retarget();
                return;
            }

            _visitors.Clear();
            _visitors.AddRange(now);
            _front = 0;
            _walkers.Clear();
            for (int i = 0; i < _visitors.Count && i < guests.Length; i++)
            {
                Walker w = new Walker();
                w.id = _visitors[i];
                _walkers.Add(w);
            }
            Retarget();
            // 一个个从右边窗柱后面走进来：先是窗口前那位，后面的隔一会儿
            for (int i = 0; i < _walkers.Count; i++)
            {
                Walker w = _walkers[i];
                w.pos = new Vector3(enterX + w.target.z * 0.3f, w.target.y, w.target.z);
                w.delay = i == _front ? 0.15f : 0.8f + 0.7f * Order(i);
            }
            _goodsFade = 0f;
        }

        private static bool IsSubsequence(IList<GuestId> part, List<GuestId> whole)
        {
            int j = 0;
            for (int i = 0; i < whole.Count && j < part.Count; i++)
            {
                if (whole[i] == part[j])
                    j++;
            }
            return j == part.Count;
        }

        /// <summary>第 i 位在排队的人里排第几（窗口前那位不算）。</summary>
        private int Order(int i)
        {
            return i < _front ? i : i - 1;
        }

        private void Retarget()
        {
            for (int i = 0; i < _walkers.Count; i++)
            {
                if (i == _front)
                    _walkers[i].target = frontSlot;
                else
                {
                    int j = Mathf.Clamp(Order(i), 0, Mathf.Max(0, waitSlots.Length - 1));
                    _walkers[i].target = waitSlots.Length > 0 ? waitSlots[j] : frontSlot;
                }
            }
        }

        private void SetFront(int i)
        {
            if (i == _front || i < 0 || i >= _walkers.Count)
                return;
            _front = i;
            Retarget();
            _goodsFade = 0f;
            UiKit.Play(UiKit.Sound.Select, 0.7f);
        }

        /// <summary>
        /// 物品栏 5 格放什么〔2026-12-12 Claude 新建〕：前 2 格固定木头、木炭（用户定）；后 3 格先放窗口前这位收的、背包里有的，
        /// 剩下的按数量多少补上。这样能卖给他的东西总在手边（客人最多收 3 样非燃料的东西）。
        /// </summary>
        private void FillSlots(GameSession s)
        {
            GameState state = s.State;
            _slots[0] = ItemId.Wood;
            _slots[1] = ItemId.Charcoal;
            int n = 2;
            GuestDef def = state.WindowOpened ? FrontDef(s) : null;
            if (def != null)
            {
                for (int i = 0; i < def.Buys.Count && n < _slots.Length; i++)
                {
                    ItemId item = def.Buys[i].Item;
                    if (item != ItemId.Wood && item != ItemId.Charcoal && state.Inventory[item] > 0 && !InSlots(item, n))
                        _slots[n++] = item;
                }
            }
            while (n < _slots.Length)
            {
                ItemId? best = null;
                for (int i = 2; i < ItemNames.Length; i++)
                {
                    ItemId item = (ItemId)i;
                    if (state.Inventory[item] <= 0 || InSlots(item, n))
                        continue;
                    if (best == null || state.Inventory[item] > state.Inventory[best.Value])
                        best = item;
                }
                _slots[n++] = best;
            }
        }

        private bool InSlots(ItemId item, int upTo)
        {
            for (int i = 0; i < upTo; i++)
            {
                if (_slots[i] == item)
                    return true;
            }
            return false;
        }

        private void StepWalkers(float dt)
        {
            for (int i = 0; i < _walkers.Count; i++)
            {
                Walker w = _walkers[i];
                if (w.delay > 0f)
                {
                    w.delay -= dt;
                    continue;
                }
                Vector3 d = w.target - w.pos;
                w.moving = d.sqrMagnitude > 0.0001f;
                if (w.moving)
                {
                    w.pos = Vector3.MoveTowards(w.pos, w.target, walkSpeed * dt);
                    w.phase += dt * 10f;
                }
                else
                {
                    w.phase = 0f;
                }
            }
        }

        /// <summary>0 = 雪地里最远的，1 = 窗口前。</summary>
        private float Depth(Walker w)
        {
            float far0 = waitSlots.Length > 0 ? waitSlots[waitSlots.Length - 1].z : frontSlot.z * 0.4f;
            return Mathf.InverseLerp(far0, frontSlot.z, w.pos.z);
        }

        private GuestDef Def(GameSession s, GuestId id)
        {
            foreach (GuestDef def in s.Config.Guests)
            {
                if (def.Id == id)
                    return def;
            }
            return null;
        }

        private GuestDef FrontDef(GameSession s)
        {
            if (_walkers.Count == 0)
                return null;
            Walker w = _walkers[Mathf.Clamp(_front, 0, _walkers.Count - 1)];
            // 还没走到窗口前就不能交易
            if (w.delay > 0f || (w.pos - frontSlot).sqrMagnitude > 0.04f)
                return null;
            return Def(s, w.id);
        }

        // ---------- 摆放、染色 ----------

        private void Layout(GameSession s, float dt)
        {
            SaveBases();
            Color outdoor = controller.OutdoorTint;
            Color inside = controller.LightAt(lightPoint);
            float day = Lum(outdoor);

            if (far != null)
                far.transform.localPosition = _farBase + Par(parFar);
            if (ground != null)
            {
                ground.transform.localPosition = _groundBase + Par(parGround);
                ground.color = outdoor;
            }
            if (drift != null)
            {
                drift.transform.localPosition = _driftBase + Par(parDrift);
                drift.color = outdoor;
            }
            if (counter != null)
            {
                counter.transform.localPosition = _counterBase + Par(parCounter, false);
                counter.color = inside;
            }
            if (lightPool != null)
            {
                lightPool.transform.localPosition = _lightBase + Par(parCounter, false);
                lightPool.color = new Color(outdoor.r, outdoor.g, outdoor.b, 0.38f * day);
            }

            // 客人：窗口前那位一半屋外光、一半窗里透出去的屋里光；雪地里的蒙一层冷雾
            Color fog = new Color(0.78f, 0.83f, 0.95f) * Mathf.Max(0.35f, day);
            for (int i = 0; i < guests.Length; i++)
            {
                SpriteRenderer r = guests[i];
                if (r == null)
                    continue;
                Walker w = i < _walkers.Count ? _walkers[i] : null;
                Sprite sp = w != null && (int)w.id < guestSprites.Length ? guestSprites[(int)w.id] : null;
                bool on = sp != null && w.delay <= 0f;
                r.enabled = on;
                if (!on)
                    continue;
                r.sprite = sp;
                float depth = Depth(w);
                float k = w.pos.z / Mathf.Max(0.01f, sp.bounds.size.y);
                float breath = w.moving ? 1f : 1f + 0.012f * Mathf.Sin(Time.time * 2.1f + i * 1.7f);
                r.transform.localScale = new Vector3(k, k * breath, 1f);
                float bob = w.moving ? Mathf.Abs(Mathf.Sin(w.phase)) * 0.09f * w.pos.z / frontSlot.z : 0f;
                r.transform.localRotation = Quaternion.Euler(0f, 0f, w.moving ? Mathf.Sin(w.phase) * 2.5f : 0f);
                r.transform.localPosition = new Vector3(w.pos.x, w.pos.y + bob, 0f) + Par(Mathf.Lerp(parWaiting, parFront, depth));
                r.sortingOrder = depth > 0.5f ? 6 : 2; // 2 在雪堆（3）后面，6 在雪堆前面
                Color c = Color.Lerp(Color.Lerp(outdoor, fog, 0.3f), Color.Lerp(outdoor, inside, 0.45f), depth);
                r.color = new Color(c.r, c.g, c.b, 1f);
            }

            // 台面上的货：窗口前那位卖的
            GuestDef def = FrontDef(s);
            _shown.Clear();
            if (def != null)
            {
                for (int i = 0; i < def.Sells.Count && _shown.Count < goods.Length; i++)
                    _shown.Add(def.Sells[i].Item);
            }
            _goodsFade = def != null ? Mathf.MoveTowards(_goodsFade, 1f, dt / 0.25f) : 0f;

            for (int i = 0; i < goods.Length; i++)
            {
                SpriteRenderer r = goods[i];
                SpriteRenderer sh = i < shadows.Length ? shadows[i] : null;
                bool on = i < _shown.Count;
                Sprite sp = on ? itemSprites[(int)_shown[i]] : null;
                bool lifted = on && _dragging && _dragBuy && _dragItem == _shown[i];
                if (r != null)
                {
                    r.sprite = sp;
                    r.enabled = on && sp != null && !lifted;
                }
                if (sh != null)
                    sh.enabled = on && !lifted;
                if (!on)
                    continue;
                Vector3 c = GoodsBase(i);
                if (r != null && sp != null)
                {
                    float k = goodsSize / Mathf.Max(0.01f, Mathf.Max(sp.bounds.size.x, sp.bounds.size.y));
                    r.transform.localScale = new Vector3(k, k, 1f);
                    r.transform.localPosition = c + new Vector3(0f, sp.bounds.size.y * k * 0.5f - goodsSize * 0.08f, 0f);
                    r.color = new Color(inside.r, inside.g, inside.b, _goodsFade);
                }
                if (sh != null)
                {
                    sh.transform.localPosition = c;
                    float sw = goodsSize * 1.3f / Mathf.Max(0.01f, sh.sprite != null ? sh.sprite.bounds.size.x : 1f);
                    sh.transform.localScale = new Vector3(sw, sw, 1f);
                    sh.color = new Color(1f, 1f, 1f, 0.75f * _goodsFade);
                }
            }
        }

        private static float Lum(Color c)
        {
            return Mathf.Clamp01(0.3f * c.r + 0.59f * c.g + 0.11f * c.b);
        }

        /// <summary>第 i 样货在台面上的底边中点（跟着台面的视差走）。</summary>
        private Vector3 GoodsBase(int i)
        {
            float x = goodsX + (i - (_shown.Count - 1) * 0.5f) * goodsSpacing;
            return new Vector3(x, goodsY, 0f) + Par(parCounter, false);
        }

        // ---------- 鼠标 ----------

        private void HandleMouse(GameSession s)
        {
            Vector2 mouse = Input.mousePosition;
            Vector2 gui = new Vector2(mouse.x, Screen.height - mouse.y);

            if (Input.GetMouseButtonDown(0))
            {
                _pressed = false;
                // 物品栏：开始拖（卖）
                Rect bar = UiKit.BarRect();
                for (int i = 0; i < _slots.Length; i++)
                {
                    ItemId? item = _slots[i];
                    if (item.HasValue && UiKit.SlotRect(bar, i).Contains(gui) && s.State.Inventory[item.Value] > 0)
                    {
                        Press(false, item.Value, gui);
                        return;
                    }
                }
                // 〔2026-12-12 Claude 改〕点在按钮、名牌、告示板、物品栏上：那是界面的事，别点到后面的客人和货
                if (UiKit.OverUi(gui))
                    return;
                // 雪地里排队的客人：点一下请他走上前
                int hit = GuestAt(gui, true);
                if (hit >= 0)
                {
                    SetFront(hit);
                    return;
                }
                // 台面上的货：开始拖（买）
                for (int i = 0; i < _shown.Count; i++)
                {
                    if (GoodsScreenRect(i).Contains(gui))
                    {
                        Press(true, _shown[i], gui);
                        return;
                    }
                }
            }

            if (_pressed && !_dragging && Input.GetMouseButton(0) && (gui - _pressPos).sqrMagnitude > 36f)
            {
                _dragging = true;
                UiKit.Play(UiKit.Sound.Pick, 0.6f);
                if (!_dragBuy)
                    _sellQty = FirstSellQty(s);
            }

            // 拖着要卖的东西时滚轮换数量：1 → 3（整批 −10%）→ 5（整批 −20%），背包里不够的跳过
            if (_dragging && !_dragBuy)
            {
                float wheel = Input.mouseScrollDelta.y;
                if (wheel > 0.01f)
                    StepQty(s, 1);
                else if (wheel < -0.01f)
                    StepQty(s, -1);
            }

            if (Input.GetMouseButtonUp(0))
            {
                if (_dragging)
                    Drop(s, gui);
                _dragging = false;
                _pressed = false;
            }
        }

        private static readonly int[] SellSteps = { 1, 3, 5 };

        /// <summary>开始拖一样要卖的东西：零卖还行就 1 件；零卖卖够了、整批能卖就直接从 3 件开始。〔2026-12-12 Claude 新建〕</summary>
        private int FirstSellQty(GameSession s)
        {
            GuestDef def = FrontDef(s);
            if (def == null)
                return 1;
            CheckResult one = s.Check(new TradeCommand(def.Id, _dragItem, false, 1));
            if (one.Ok || one.ReasonKey != "trade.loose")
                return 1;
            for (int i = 1; i < SellSteps.Length; i++)
            {
                if (s.Check(new TradeCommand(def.Id, _dragItem, false, SellSteps[i])).Ok)
                    return SellSteps[i];
            }
            return 1;
        }

        private void StepQty(GameSession s, int dir)
        {
            int have = s.State.Inventory[_dragItem];
            int at = System.Array.IndexOf(SellSteps, _sellQty);
            for (int i = at + dir; i >= 0 && i < SellSteps.Length; i += dir)
            {
                if (SellSteps[i] <= have)
                {
                    _sellQty = SellSteps[i];
                    UiKit.Play(UiKit.Sound.Tap, 0.5f, 1f + 0.08f * i);
                    return;
                }
            }
        }

        /// <summary>鼠标下面是哪位客人（只看露出来的上半截）；waitingOnly = 只找排队的。</summary>
        private int GuestAt(Vector2 gui, bool waitingOnly)
        {
            int best = -1;
            int bestOrder = int.MinValue;
            for (int i = 0; i < _walkers.Count && i < guests.Length; i++)
            {
                if (waitingOnly && i == _front)
                    continue;
                SpriteRenderer r = guests[i];
                if (r == null || !r.enabled)
                    continue;
                Rect rect = ScreenRect(r.bounds, 0.15f, 0.55f);
                if (rect.Contains(gui) && r.sortingOrder >= bestOrder)
                {
                    best = i;
                    bestOrder = r.sortingOrder;
                }
            }
            return best;
        }

        /// <summary>世界包围盒 → GUI 坐标；左右各收 insetX、只要上面 keepTop 那部分。</summary>
        private Rect ScreenRect(Bounds b, float insetX, float keepTop)
        {
            Vector3 a = cam.WorldToScreenPoint(new Vector3(b.min.x, b.max.y - b.size.y * keepTop, 0f));
            Vector3 c = cam.WorldToScreenPoint(new Vector3(b.max.x, b.max.y, 0f));
            float w = c.x - a.x;
            return new Rect(a.x + w * insetX, Screen.height - c.y, w * (1f - insetX * 2f), c.y - a.y);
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
            {
                UiKit.Play(UiKit.Sound.Drop, 0.6f);
                return;
            }

            if (_dragBuy)
            {
                if (!UiKit.BarRect().Contains(gui))
                {
                    UiKit.Play(UiKit.Sound.Drop, 0.6f); // 没放进物品栏：货回到台面上
                    return;
                }
                Run(s, new TradeCommand(def.Id, _dragItem, true), gui, def);
            }
            else
            {
                if (!SillDropRect().Contains(gui))
                {
                    UiKit.Play(UiKit.Sound.Drop, 0.6f); // 没放到窗台上：东西回物品栏
                    return;
                }
                Run(s, new TradeCommand(def.Id, _dragItem, false, _sellQty), gui, def);
            }
        }

        private void Run(GameSession s, TradeCommand cmd, Vector2 gui, GuestDef def)
        {
            ExecResult r = s.Execute(cmd);
            if (r.Check.Ok)
            {
                int change = r.Check.Preview.CrystalChange;
                string what = cmd.Quantity > 1 ? ItemNames[(int)cmd.Item] + " ×" + cmd.Quantity + "  " : "";
                Toast(what + (change >= 0 ? "+" : "") + change + " 冰晶", change >= 0 ? UiKit.Warm : new Color(0.85f, 0.92f, 1f), gui);
                UiKit.Play(UiKit.Sound.Coin, 0.9f, change >= 0 ? 1.08f : 0.94f); // 卖出叮得亮一点，买入低一点
            }
            else
            {
                Toast(ReasonText(r.Check.ReasonKey, cmd.Buying, def), new Color(1f, 0.62f, 0.52f), gui);
                UiKit.Play(UiKit.Sound.Refuse, 0.9f);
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

        private string ReasonText(string key, bool buying, GuestDef def)
        {
            GameSession s = Session;
            int buyLimit = s != null ? s.Config.BuyLimitPerItem : 2;
            int loose = s != null ? s.Config.SellLooseLimit : 2;
            string who = def != null ? ShortName(def) : "客人";
            switch (key)
            {
                // 〔2026-12-12 Claude 改〕新交易规则的原因（GDD 9.4）；限购数读 Core 的配置，不写死
                case "trade.limit": return "这样东西这次最多买 " + buyLimit + " 份";
                case "trade.cap": return "一次最多买 " + buyLimit + " 份";
                case "trade.loose": return "零卖最多 " + loose + " 件；拖着时滚轮选整批（3 件 / 5 件）";
                case "trade.sellLimit": return who + "这样东西这次收够了";
                case "trade.budget": return who + "身上的冰晶不够了";
                case "trade.funds": return "冰晶不够";
                case "inventory.missing": return "背包里没有了";
                case "trade.unavailable": return def == null ? "客人不在窗口" : buying ? ShortName(def) + "不卖这个" : ShortName(def) + "不收这个";
                case "trade.absent": return "客人不在窗口";
                case "window.tutorial": return "外婆的便签：先把屋子烧暖，客人才肯来";
                case "window.open": return "今天已经开过窗了";
                case "game.finished": return "冬天已经结束了";
                default: return key;
            }
        }

        // ---------- 位置（屏幕 GUI 坐标）----------

        private Vector2 ToGui(Vector3 local)
        {
            Vector3 sp = cam.WorldToScreenPoint(transform.TransformPoint(local));
            return new Vector2(sp.x, Screen.height - sp.y);
        }

        private Rect GoodsScreenRect(int i)
        {
            Vector3 b = GoodsBase(i);
            Vector2 lo = ToGui(b + new Vector3(-goodsSize * 0.5f, -goodsSize * 0.05f, 0f));
            Vector2 hi = ToGui(b + new Vector3(goodsSize * 0.5f, goodsSize * 0.95f, 0f));
            return Rect.MinMaxRect(lo.x, hi.y, hi.x, lo.y);
        }

        /// <summary>窗台、台面和窗洞（物品栏上面的那一块）：东西拖到这里算放上窗台。</summary>
        private Rect SillDropRect()
        {
            Vector2 tl = ToGui(new Vector3(openingLeft - 0.8f, openingTop, 0f));
            Vector2 br = ToGui(new Vector3(openingRight + 0.8f, goodsY - 1.5f, 0f));
            Rect r = Rect.MinMaxRect(tl.x, tl.y, br.x, br.y);
            float barTop = UiKit.BarRect().y;
            if (r.yMax > barTop)
                r.yMax = barTop;
            return r;
        }

        // ---------- 画 ----------

        private void OnGUI()
        {
            GameSession s = Session;
            if (s == null || cam == null)
                return;
            GUI.depth = -5; // 在纸纹、调试面板上面，在 RoomHotspots 的按钮和黑场下面

            GameState state = s.State;
            float sc = UiKit.Scale;
            Vector2 mouse = Event.current.mousePosition;

            if (!state.WindowOpened)
                DrawClosed(s, sc);
            else if (_visitors.Count == 0)
                DrawNote("今天没有客人来", sc);
            else
                DrawOpen(s, sc, mouse);

            DrawBar(s, sc, mouse);
            DrawDrag(s, sc, mouse);

            if (!string.IsNullOrEmpty(_toast) && Time.time - _toastTime < 1.6f)
            {
                float t = (Time.time - _toastTime) / 1.6f;
                GUIStyle st = UiKit.Text(Mathf.RoundToInt(28f * sc), _toastColor, TextAnchor.MiddleCenter, true);
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 1f - t * t);
                UiKit.Outlined(new Rect(_toastPos.x - 220f * sc, _toastPos.y - 64f * sc - t * 40f * sc, 440f * sc, 40f * sc), _toast, st, new Color(0.15f, 0.09f, 0.05f, 0.9f));
                GUI.color = prev;
            }
        }

        /// <summary>台面上正中一块告示板（窗没开 / 没客人时）。返回告示板的纸面。</summary>
        private Rect NoteRect(float w, float h, float sc)
        {
            Vector2 c = ToGui(new Vector3((openingLeft + openingRight) * 0.5f, goodsY + 0.9f, 0f));
            float bottom = Mathf.Min(c.y + h * 0.5f, UiKit.BarRect().y - 6f * sc);
            return new Rect(c.x - w * 0.5f, bottom - h, w, h);
        }

        private void DrawNote(string text, float sc)
        {
            Rect box = NoteRect(380f * sc, 120f * sc, sc);
            Rect paper = UiKit.Board(box, 0.7f * sc);
            GUI.Label(paper, text, UiKit.Text(Mathf.RoundToInt(22f * sc), UiKit.Ink, TextAnchor.MiddleCenter));
        }

        /// <summary>
        /// 没开窗：台面上一块告示板，写今天会来谁，加「开窗迎客」。
        /// 〔2026-12-12 Claude 改：特殊客人进来了（GDD 9.2）〕多写一行「再升 4°，猫头鹰也会来」；还来得及烧到时点开窗先问一句「再等等 / 就现在」。
        /// 第一天还锁着时也写今天会来谁，下面是外婆的便签。
        /// </summary>
        private void DrawClosed(GameSession s, float sc)
        {
            CheckResult check = s.Check(new OpenWindowCommand());
            List<string> names = new List<string>();
            if (check.Preview != null && check.Preview.Visitors != null)
            {
                foreach (GuestId id in check.Preview.Visitors)
                {
                    GuestDef def = Def(s, id);
                    if (def != null)
                        names.Add(ShortName(def));
                }
            }
            GuestDef next = check.Preview != null && check.Preview.NextGuest.HasValue ? Def(s, check.Preview.NextGuest.Value) : null;
            int degrees = check.Preview != null && check.Preview.DegreesNeeded.HasValue ? check.Preview.DegreesNeeded.Value : 0;

            Rect box = NoteRect(560f * sc, 250f * sc, sc);
            Rect paper = UiKit.Board(box, 0.7f * sc);
            GUIStyle text = UiKit.Text(Mathf.RoundToInt(20f * sc), UiKit.Ink, TextAnchor.MiddleCenter);
            text.wordWrap = true;
            GUIStyle small = UiKit.Text(Mathf.RoundToInt(18f * sc), UiKit.InkSoft, TextAnchor.MiddleCenter);
            small.wordWrap = true;

            if (_confirmOpen && check.Ok && check.Preview.RequiresConfirmation && next != null)
            {
                // 「室温 46°，再升 4° 猫头鹰也会来。现在就开窗吗？」
                GUI.Label(new Rect(paper.x, paper.y, paper.width, paper.height * 0.55f),
                    "室温 " + s.State.RoomTemperature + "°，再升 " + degrees + "° " + ShortName(next) + "也会来。\n现在就开窗吗？", text);
                float bw = 190f * sc, bh = 54f * sc, y = paper.y + paper.height * 0.58f;
                if (UiKit.Button(new Rect(paper.center.x - bw - 8f * sc, y, bw, bh), "再等等", null, Mathf.RoundToInt(21f * sc)))
                    _confirmOpen = false;
                Rect now = new Rect(paper.center.x + 8f * sc, y, bw, bh);
                if (UiKit.Button(now, "就现在", null, Mathf.RoundToInt(21f * sc)))
                    OpenNow(s, now);
                return;
            }
            _confirmOpen = false;

            string who = names.Count > 0 ? "现在开窗会来：" + string.Join("、", names.ToArray()) : "今天会来的客人还没定";
            GUI.Label(new Rect(paper.x, paper.y, paper.width, paper.height * 0.30f), who, text);
            if (next != null)
                GUI.Label(new Rect(paper.x, paper.y + paper.height * 0.27f, paper.width, paper.height * 0.22f),
                    "再升 " + degrees + "°，" + ShortName(next) + "也会来", small);

            if (check.Ok)
            {
                Rect btn = new Rect(paper.center.x - 105f * sc, paper.y + paper.height * 0.54f, 210f * sc, 54f * sc);
                if (UiKit.Button(btn, "开窗迎客", null, Mathf.RoundToInt(22f * sc)))
                {
                    if (check.Preview.RequiresConfirmation)
                    {
                        _confirmOpen = true;
                        UiKit.Play(UiKit.Sound.Select, 0.7f);
                    }
                    else
                        OpenNow(s, btn);
                }
            }
            else
            {
                text.normal.textColor = UiKit.InkRed;
                GUI.Label(new Rect(paper.x, paper.y + paper.height * 0.50f, paper.width, paper.height * 0.45f), ReasonText(check.ReasonKey, false, null), text);
            }
        }

        private void OpenNow(GameSession s, Rect btn)
        {
            _confirmOpen = false;
            ExecResult r = s.Execute(new OpenWindowCommand());
            if (!r.Check.Ok)
            {
                Toast(ReasonText(r.Check.ReasonKey, false, null), new Color(1f, 0.62f, 0.52f), btn.center);
                UiKit.Play(UiKit.Sound.Refuse, 0.9f);
            }
            else
                UiKit.Play(UiKit.Sound.Whoosh, 0.6f, 1.15f); // 推开窗
        }

        private void DrawOpen(GameSession s, float sc, Vector2 mouse)
        {
            // 鼠标停在客人身上：头顶写名字；排队的人加一句「点一下请过来」
            int hover = _dragging ? -1 : GuestAt(mouse, false);
            if (hover >= 0)
            {
                GuestDef hd = Def(s, _walkers[hover].id);
                if (hd != null)
                {
                    Rect gr = ScreenRect(guests[hover].bounds, 0f, 1f);
                    string label = hover == _front ? hd.Name : hd.Name + "（点一下请过来）";
                    GUIStyle st = UiKit.Text(Mathf.RoundToInt(19f * sc), new Color(1f, 0.96f, 0.88f), TextAnchor.LowerCenter, true);
                    UiKit.Outlined(new Rect(gr.center.x - 200f * sc, gr.y - 30f * sc, 400f * sc, 28f * sc), label, st, new Color(0.15f, 0.09f, 0.05f, 0.9f));
                }
            }

            GuestDef def = FrontDef(s);
            if (def == null)
                return;

            DrawGuestCard(s, def, sc);

            // 台面上的货：右上角一个圆角标写价钱；买不了的写红字。还没有图的货画一块小告示板写名字
            for (int i = 0; i < _shown.Count; i++)
            {
                if (_dragging && _dragBuy && _dragItem == _shown[i])
                    continue;
                Rect g = GoodsScreenRect(i);
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, _goodsFade);
                if (itemSprites[(int)_shown[i]] == null)
                {
                    Rect p = UiKit.Board(g, 0.3f * sc);
                    GUI.Label(p, ItemNames[(int)_shown[i]], UiKit.Text(Mathf.RoundToInt(17f * sc), UiKit.Ink, TextAnchor.MiddleCenter));
                }
                CheckResult c = s.Check(new TradeCommand(def.Id, _shown[i], true));
                string price = c.Ok ? (-c.Preview.CrystalChange).ToString() : s.UnitCrystals(def.Id, _shown[i], true).ToString();
                float bs = 40f * sc;
                UiKit.Badge(new Rect(g.xMax - bs * 0.55f, g.y - bs * 0.35f, bs, bs), price, c.Ok ? UiKit.Ink : UiKit.InkRed, Mathf.RoundToInt(18f * sc));
                GUI.color = prev;
            }
        }

        /// <summary>
        /// 窗口前那位的名牌：挂在窗户右边墙上的告示板（ui_kit 的木框）。写名字、钱包、他收什么（物品图标 + 卖给他一件的价钱）。
        /// 〔2026-12-12 Claude 改：换 ui_kit 画风；接新交易规则——价钱读 Core，加钱包 x/y 和「第一次来」〕
        /// </summary>
        private void DrawGuestCard(GameSession s, GuestDef def, float sc)
        {
            bool first = s.IsFirstVisit(def.Id);
            float w = 300f * sc;
            float h = (first ? 252f : 228f) * sc;
            Rect box = new Rect(Screen.width - w - 22f * sc, 150f * sc, w, h);
            Rect paper = UiKit.Board(box, 0.72f * sc);
            float y = paper.y;
            GUI.Label(new Rect(paper.x, y, paper.width, 34f * sc), def.Name, UiKit.Text(Mathf.RoundToInt(24f * sc), UiKit.Ink, TextAnchor.MiddleCenter, true));
            y += 34f * sc;
            int left = s.GuestBudgetRemaining(def.Id);
            int all = s.GuestBudget(def.Id);
            GUI.Label(new Rect(paper.x, y, paper.width, 24f * sc), "身上的冰晶 " + left + " / " + all,
                UiKit.Text(Mathf.RoundToInt(17f * sc), left > 0 ? UiKit.Ink : UiKit.InkRed, TextAnchor.MiddleCenter, true));
            y += 24f * sc;
            if (first)
            {
                GUI.Label(new Rect(paper.x, y, paper.width, 22f * sc), "第一次来：从它手里买便宜 1/4",
                    UiKit.Text(Mathf.RoundToInt(15f * sc), UiKit.InkRed, TextAnchor.MiddleCenter));
                y += 24f * sc;
            }
            GUI.Label(new Rect(paper.x, y, paper.width, 22f * sc), "想要（拖到窗台上卖给它）", UiKit.Text(Mathf.RoundToInt(15f * sc), UiKit.InkSoft, TextAnchor.MiddleCenter));
            y += 26f * sc;

            int n = def.Buys.Count;
            float cell = Mathf.Min(78f * sc, paper.width / Mathf.Max(1, n));
            float x0 = paper.center.x - cell * n * 0.5f;
            for (int i = 0; i < n; i++)
            {
                ItemId item = def.Buys[i].Item;
                Rect icon = new Rect(x0 + i * cell + cell * 0.12f, y, cell * 0.62f, cell * 0.62f);
                Sprite sp = itemSprites[(int)item];
                if (sp != null)
                    GUI.DrawTexture(icon, sp.texture, ScaleMode.ScaleToFit);
                else
                    GUI.Label(icon, ItemNames[(int)item], UiKit.Text(Mathf.RoundToInt(15f * sc), UiKit.Ink, TextAnchor.MiddleCenter));
                GUI.Label(new Rect(icon.xMax - 4f * sc, icon.y + icon.height * 0.45f, cell * 0.5f, icon.height * 0.55f), "+" + s.UnitCrystals(def.Id, item, false),
                    UiKit.Text(Mathf.RoundToInt(17f * sc), UiKit.Ink, TextAnchor.MiddleLeft, true));
            }
        }

        /// <summary>
        /// 底部 5 格物品栏（GDD 15.1，ui_kit 的木框；前 2 格燃料，后 3 格先放这位客人收的）。客人收的那几格亮一层暖光；
        /// 鼠标停上去说卖多少或为什么不收。〔2026-12-12 Claude 改：8 格 → 5 格；价钱、整批读 Core〕
        /// </summary>
        private void DrawBar(GameSession s, float sc, Vector2 mouse)
        {
            GameState state = s.State;
            GuestDef def = state.WindowOpened ? FrontDef(s) : null;
            Rect bar = UiKit.BarRect();
            string hover = null;
            bool buyTarget = _dragging && _dragBuy;

            UiKit.Bar(bar);
            if (buyTarget)
                UiKit.Glow(bar, UiKit.Warm, bar.Contains(mouse) ? 0.35f : 0.18f);

            for (int i = 0; i < _slots.Length; i++)
            {
                Rect r = UiKit.SlotRect(bar, i);
                if (!_slots[i].HasValue)
                    continue;
                ItemId item = _slots[i].Value;
                int count = state.Inventory[item];
                CheckResult sell = null;
                int qty = 1;
                if (def != null && count > 0)
                {
                    sell = s.Check(new TradeCommand(def.Id, item, false, 1));
                    // 零卖卖够了，看整批还能不能卖
                    for (int k = 1; !sell.Ok && sell.ReasonKey == "trade.loose" && k < SellSteps.Length; k++)
                    {
                        CheckResult batch = s.Check(new TradeCommand(def.Id, item, false, SellSteps[k]));
                        if (batch.Ok)
                        {
                            sell = batch;
                            qty = SellSteps[k];
                        }
                    }
                }
                bool sellable = sell != null && sell.Ok;
                if (sellable)
                    UiKit.Glow(r, UiKit.Warm, 0.30f + 0.10f * Mathf.Sin(Time.time * 3f));

                bool draggingThis = _dragging && !_dragBuy && _dragItem == item;
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, count > 0 && !draggingThis ? 1f : 0.28f);
                Sprite sp = itemSprites[(int)item];
                Rect icon = new Rect(r.x + r.width * 0.12f, r.y + r.height * 0.08f, r.width * 0.76f, r.height * 0.76f);
                if (sp != null)
                    GUI.DrawTexture(icon, sp.texture, ScaleMode.ScaleToFit);
                else
                    GUI.Label(icon, ItemNames[(int)item], UiKit.Text(Mathf.RoundToInt(17f * sc), UiKit.Ink, TextAnchor.MiddleCenter));
                GUI.color = prev;
                UiKit.Outlined(new Rect(r.x, r.yMax - 24f * sc, r.width - 4f * sc, 22f * sc), count.ToString(),
                    UiKit.Text(Mathf.RoundToInt(18f * sc), count > 0 ? new Color(1f, 0.97f, 0.9f) : new Color(0.75f, 0.72f, 0.68f), TextAnchor.LowerRight, true), new Color(0.2f, 0.12f, 0.06f, 0.95f));

                if (!_dragging && r.Contains(mouse))
                {
                    if (def == null)
                        hover = ItemNames[(int)item] + " × " + count;
                    else if (count <= 0)
                        hover = ItemNames[(int)item] + "：背包里没有";
                    else if (sellable && qty > 1)
                        hover = "拖到窗台上整批卖 " + qty + " 件给" + ShortName(def) + "：+" + sell.Preview.CrystalChange + " 冰晶";
                    else if (sellable)
                        hover = "拖到窗台上卖给" + ShortName(def) + "：+" + sell.Preview.CrystalChange + " 冰晶" + (count >= 3 ? "（拖着时滚轮可整批卖）" : "");
                    else
                        hover = ReasonText(sell != null ? sell.ReasonKey : "trade.unavailable", false, def);
                }
            }

            // 冰晶：物品栏右边一块小告示板
            Rect cr = new Rect(bar.xMax + 6f * sc, bar.y + bar.height * 0.12f, 150f * sc, bar.height * 0.72f);
            Rect cp = UiKit.Board(cr, 0.42f * sc);
            GUI.Label(cp, "冰晶 " + state.Crystals, UiKit.Text(Mathf.RoundToInt(21f * sc), UiKit.Ink, TextAnchor.MiddleCenter, true));

            if (def != null && !_dragging && hover == null)
            {
                for (int i = 0; i < _shown.Count; i++)
                {
                    if (!GoodsScreenRect(i).Contains(mouse))
                        continue;
                    CheckResult c = s.Check(new TradeCommand(def.Id, _shown[i], true));
                    hover = c.Ok ? ItemNames[(int)_shown[i]] + " " + (-c.Preview.CrystalChange) + " 冰晶 · 拖进下面的格子买下"
                                 : ItemNames[(int)_shown[i]] + "：" + ReasonText(c.ReasonKey, true, def);
                }
            }

            if (hover != null)
            {
                GUIStyle st = UiKit.Text(Mathf.RoundToInt(20f * sc), new Color(1f, 0.96f, 0.88f), TextAnchor.MiddleCenter);
                UiKit.Outlined(new Rect(bar.center.x - 400f * sc, bar.y - 32f * sc, 800f * sc, 28f * sc), hover, st, new Color(0.15f, 0.09f, 0.05f, 0.9f));
            }
        }

        /// <summary>拖着的东西跟着鼠标走，旁边一行字说放下去会怎样；能放的地方亮一层暖光。</summary>
        private void DrawDrag(GameSession s, float sc, Vector2 m)
        {
            if (!_dragging)
                return;
            GuestDef def = FrontDef(s);
            if (!_dragBuy)
            {
                Rect drop = SillDropRect();
                UiKit.Glow(new Rect(drop.x, drop.yMax - drop.height * 0.35f, drop.width, drop.height * 0.35f), UiKit.Warm, drop.Contains(m) ? 0.30f : 0.14f);
            }

            float size = 84f * sc;
            Rect r = new Rect(m.x - size * 0.5f, m.y - size * 0.5f, size, size);
            Sprite sp = itemSprites[(int)_dragItem];
            if (sp != null)
                GUI.DrawTexture(r, sp.texture, ScaleMode.ScaleToFit);
            else
            {
                Rect p = UiKit.Board(r, 0.3f * sc);
                GUI.Label(p, ItemNames[(int)_dragItem], UiKit.Text(Mathf.RoundToInt(18f * sc), UiKit.Ink, TextAnchor.MiddleCenter));
            }

            int qty = _dragBuy ? 1 : _sellQty;
            if (qty > 1)
            {
                float bs = 38f * sc;
                UiKit.Badge(new Rect(r.xMax - bs * 0.7f, r.yMax - bs * 0.8f, bs, bs), "×" + qty, UiKit.Ink, Mathf.RoundToInt(15f * sc));
            }

            if (def == null)
                return;
            CheckResult c = s.Check(new TradeCommand(def.Id, _dragItem, _dragBuy, qty));
            string hint;
            if (!c.Ok)
                hint = ReasonText(c.ReasonKey, _dragBuy, def);
            else if (_dragBuy)
                hint = "放进格子：" + c.Preview.CrystalChange + " 冰晶";
            else if (qty > 1)
                hint = "整批 " + qty + " 件（便宜 " + s.BatchDiscountPercent(qty) + "%）：+" + c.Preview.CrystalChange + " 冰晶";
            else
                hint = "放到窗台上：+" + c.Preview.CrystalChange + " 冰晶";
            GUIStyle st = UiKit.Text(Mathf.RoundToInt(20f * sc), c.Ok ? new Color(1f, 0.95f, 0.8f) : new Color(1f, 0.66f, 0.56f), TextAnchor.MiddleLeft, true);
            UiKit.Outlined(new Rect(m.x + size * 0.55f, m.y - 16f * sc, 460f * sc, 32f * sc), hint, st, new Color(0.15f, 0.09f, 0.05f, 0.9f));
            if (!_dragBuy && s.State.Inventory[_dragItem] >= 3)
            {
                GUIStyle small = UiKit.Text(Mathf.RoundToInt(16f * sc), new Color(1f, 0.92f, 0.8f), TextAnchor.MiddleLeft);
                UiKit.Outlined(new Rect(m.x + size * 0.55f, m.y + 14f * sc, 460f * sc, 26f * sc), "滚轮：1 件 / 整批 3 件 / 整批 5 件", small, new Color(0.15f, 0.09f, 0.05f, 0.9f));
            }
        }
    }
}
