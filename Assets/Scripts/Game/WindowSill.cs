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
    /// 〔2026-12-12 Claude 改：PLAY_FEEL 3「开窗」、4A「窗上的霜」〕
    ///   - 开窗前：今天会来的客人已经站在外面雪地里等，但窗玻璃结了霜（屋里越冷霜越厚）。按住鼠标在窗上擦，擦开的地方才看得见谁在等；
    ///     不擦，霜会慢慢长回来。走到窗口时外面的客人「笃笃」敲窗。
    ///   - 开窗：冷风灌进来（风声、一阵雪粒朝屏幕扑过来、屏幕一闪冷蓝），霜没了，排在最前面的客人从雪地里走到窗口。
    ///   - 交易成交：冰晶从放下东西的地方一颗颗飞进左上角的冰晶牌（DayHud）。
    /// </summary>
    public sealed class WindowSill : MonoBehaviour
    {
        public GreyboxController controller;
        public RoomHotspots hotspots;
        public Camera cam;

        [Tooltip("客人立绘，按 GuestId 的顺序（轴心在底边中点）")]
        public Sprite[] guestSprites = new Sprite[15];
        [Tooltip("物品图标，按 ItemId 的顺序；还没有图的留空，用文字牌代替")]
        public Sprite[] itemSprites = new Sprite[UiKit.BagSlots]; // 〔2026-12-13 Claude 改〕8 → 14
        [Tooltip("〔2026-12-12 Claude 新建〕拖着走时用的物品图（*_drag.png，不带影子），按 ItemId 的顺序；没有就用上面带影子的")]
        public Sprite[] dragSprites = new Sprite[UiKit.BagSlots]; // 〔2026-12-13 Claude 改〕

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

        [Header("窗上的霜（PLAY_FEEL 4A）〔2026-12-12 Claude 新建〕")]
        [Tooltip("霜图横向多少像素（运行时生成，不存进场景）")]
        public int frostTexWidth = 256;
        [Tooltip("擦一下抹开多大一块（世界单位，半径）")]
        public float wipeRadius = 0.6f;
        [Tooltip("擦开的地方每秒长回来多少（霜最厚时；屋里越暖长得越慢）")]
        public float frostRegrow = 0.035f;

        private static readonly string[] ItemNames = GameText.ItemNames; // 〔2026-12-13 Claude 改〕和屋里共用一份，含 6 样熟食

        private sealed class Walker
        {
            public GuestId id;
            public Vector3 pos;      // x、底边 y、立绘高
            public Vector3 target;
            public float delay;      // 还要等多久才出场
            public float phase;      // 走路一颠一颠
            public bool moving;
            public bool fresh;       // 〔2026-12-12 Claude 新建〕这次同步新来的（要从窗柱后面走进来）
            public bool gone;        // 〔2026-12-13 Claude 新建〕按餐铃送走了：往左边滑出去，走到头就不画了
        }

        private readonly List<GuestId> _visitors = new List<GuestId>();
        private readonly List<Walker> _walkers = new List<Walker>();
        private int _front;
        // 〔2026-12-13 Claude 新建〕餐铃（用户：「点一下他就过来，再点一下就把那个人送走，然后再过来一个新的」）
        private readonly HashSet<GuestId> _sent = new HashSet<GuestId>();   // 今天已经送走的
        private int _sentDay = -1;
        private float _bellAt = -10f;
        private Rect _bellRect;
        private Color _inside = Color.white; // 〔2026-12-13 Claude 新建〕台面上的光色：餐铃和货染一样的色
        private static Texture2D _bellTex;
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

        // 〔2026-12-12 Claude 新建〕开窗前客人在外面等（预览）；霜；敲窗；冷风
        private bool _preview;
        private Texture2D _frostTex;
        private SpriteRenderer _frostR;
        private float[] _frostBase;
        private float[] _frostWipe;
        private Color32[] _frostPix;
        private int _fw, _fh;
        private float _frostFade;
        private float _frostTick;
        private bool _frostDirty;
        private bool _wasClosed;
        private Vector2 _lastWipeUv = new Vector2(-1f, -1f);
        private float _lastWipeSound;
        private float _wiped;          // 擦开了多少（0–1，粗算），告示板上的提示看它
        private float _enterTime;
        private bool _knocked;
        private float _gustAt = -10f;
        private readonly List<Vector4> _gustFlakes = new List<Vector4>(); // x、y（相对窗洞中心的方向）、速度、大小
        private Vector2 _toastPos;
        private float _toastTime;

        /// <summary>站在窗口正中的客人（窗没开或没客人 = null）。T05 的聊天、送礼、请帮忙面板读这个，不用自己再选客人。〔2026-12-12 Claude 新建〕</summary>
        public GuestId? FrontGuest
        {
            get { return !_preview && _front >= 0 && _visitors.Count > 0 ? _visitors[Mathf.Clamp(_front, 0, _visitors.Count - 1)] : (GuestId?)null; }
        }

        private GameSession Session
        {
            get { return controller != null ? controller.Session : null; }
        }

        private void Awake()
        {
            SaveBases();
            BuildFrost();
        }

        private void OnEnable()
        {
            _enterTime = Time.time; // 〔2026-12-12 Claude 新建〕走到窗口：过一会儿外面的客人敲窗
            _knocked = false;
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
            _dialog.Clear();
            _confirmOpen = false; // 〔2026-12-12 Claude 新建〕
        }

        private void Update()
        {
            GameSession s = Session;
            if (s == null)
                return;

            float dt = Time.deltaTime;
            SyncVisitors(s);
            StepParallax(dt);
            StepWalkers(dt);
            Layout(s, dt);
            FillSlots(s);
            StepFrost(s, dt);
            StepKnock(s);

            if (hotspots != null && !hotspots.Settled)
                return;
            if (UiKit.Modal)
                return;
            if (_dialog.Count != 0)
            {
                bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                if (Input.GetKeyDown(KeyCode.LeftBracket) || Input.GetKeyDown(KeyCode.RightBracket) ||
                    Input.GetKeyDown(KeyCode.LeftParen) || Input.GetKeyDown(KeyCode.RightParen) ||
                    (shift && (Input.GetKeyDown(KeyCode.Alpha9) || Input.GetKeyDown(KeyCode.Alpha0))))
                    _dialog.Clear();
                else if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
                    _dialog.Dequeue();
                return;
            }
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

        /// <summary>
        /// 窗外站着谁。〔2026-12-12 Claude 改〕开窗前也有人：现在开窗会来的客人站在雪地里等（_preview，没人站到窗口前）；
        /// 开窗后是今天的访客。按名字对上：还在的人原地不动或走到新位置，新来的从右边窗柱后面一个个走进来，
        /// 开窗后冷走的那位消失、冒一句（不再整队重走一遍）。
        /// </summary>
        private void SyncVisitors(GameSession s)
        {
            GameState state = s.State;
            if (_sentDay != state.Day)
            {
                _sent.Clear();
                _sentDay = state.Day;
            }
            bool preview = !state.WindowOpened;
            List<GuestId> now = preview ? new List<GuestId>(s.VisitorsIfOpened(state)) : state.TodayVisitors;
            bool same = preview == _preview && now.Count == _visitors.Count;
            for (int i = 0; same && i < now.Count; i++)
                same = now[i] == _visitors[i];
            if (same)
                return;

            GuestId? oldFront = FrontGuest;
            if (!preview && !_preview)
            {
                foreach (GuestId id in _visitors)
                {
                    if (now.Contains(id))
                        continue;
                    GuestDef gone = Def(s, id);
                    Toast((gone != null ? ShortName(gone) : "客人") + "冷得受不了，走了", new Color(0.72f, 0.85f, 1f),
                        new Vector2(Screen.width * 0.5f, Screen.height * 0.32f));
                }
            }

            List<Walker> old = new List<Walker>(_walkers);
            _visitors.Clear();
            _visitors.AddRange(now);
            _walkers.Clear();
            for (int i = 0; i < _visitors.Count && i < guests.Length; i++)
            {
                Walker w = old.Find(x => x.id == _visitors[i]);
                if (w == null)
                {
                    w = new Walker();
                    w.id = _visitors[i];
                    w.fresh = true;
                }
                else
                    w.fresh = false;
                w.gone = _sent.Contains(w.id);
                _walkers.Add(w);
            }
            _preview = preview;
            if (preview)
                _front = -1;
            else
            {
                // 〔2026-12-13 Claude 改〕开窗后没人自己走上来：按餐铃才请第一位
                int f = oldFront.HasValue ? _visitors.IndexOf(oldFront.Value) : -1;
                _front = f;
            }
            Retarget();
            // 新来的一个个从右边窗柱后面走进来：开窗后先是窗口前那位，后面的隔一会儿
            int entering = 0;
            for (int i = 0; i < _walkers.Count; i++)
            {
                Walker w = _walkers[i];
                if (!w.fresh || w.gone)
                    continue;
                w.pos = new Vector3(enterX + w.target.z * 0.3f, w.target.y, w.target.z);
                w.delay = !preview && i == _front ? 0.15f : 0.5f + 0.7f * entering;
                entering++;
            }
            // 〔2026-12-13 Claude 改〕用户：「动物客人出场全部统一为从右侧滑动出现，包括第一次点击出场」——
            // 开窗时原来站在雪地里的那位走到窗口前，也先挪到右边窗柱后面再滑进来（不从左边雪地斜穿过来）
            if (!preview && _front >= 0 && _front < _walkers.Count && !_walkers[_front].fresh && oldFront != FrontGuest)
                EnterFromRight(_walkers[_front], 0.15f);
            if (oldFront != FrontGuest)
                _goodsFade = 0f;
        }

        /// <summary>〔2026-12-13 Claude 新建〕让这位从右边窗柱后面滑到窗口前（所有走到窗口前的客人都这样进来）。</summary>
        private void EnterFromRight(Walker w, float delay)
        {
            w.pos = new Vector3(enterX + frontSlot.z * 0.3f, frontSlot.y, frontSlot.z);
            w.delay = delay;
        }

        /// <summary>第 i 位在排队的人里排第几（窗口前那位不算）。</summary>
        private int Order(int i)
        {
            // 〔2026-12-13 Claude 改〕窗口前那位、已经送走的都不占雪地里的位置，后面的依次往前挪
            int n = 0;
            for (int j = 0; j < i && j < _walkers.Count; j++)
            {
                if (j != _front && !_walkers[j].gone)
                    n++;
            }
            return n;
        }

        private void Retarget()
        {
            for (int i = 0; i < _walkers.Count; i++)
            {
                if (_walkers[i].gone)
                    _walkers[i].target = LeavePoint();
                else if (i == _front)
                    _walkers[i].target = frontSlot;
                else
                {
                    int j = Mathf.Clamp(Order(i), 0, Mathf.Max(0, waitSlots.Length - 1));
                    _walkers[i].target = waitSlots.Length > 0 ? waitSlots[j] : frontSlot;
                }
            }
        }

        /// <summary>〔2026-12-13 Claude 新建〕送走的客人往左滑到窗柱外面（和进来的方向相反）。</summary>
        private Vector3 LeavePoint()
        {
            return new Vector3(openingLeft - frontSlot.z * 0.45f - 1f, frontSlot.y, frontSlot.z);
        }

        /// <summary>
        /// 〔2026-12-13 Claude 新建〕按一下餐铃：窗口前有人就送他从左边走，然后请雪地里排最前的下一位从右边滑进来；
        /// 都送走了就说一句。只是谁站在窗口前，不改 Core（今天的访客、夜里的取暖费照旧按开窗时来的人算）。
        /// </summary>
        private void RingBell(GameSession s)
        {
            _bellAt = Time.time;
            UiKit.Play(UiKit.Sound.Bell, 0.7f);
            bool sentOne = false;
            if (_front >= 0 && _front < _walkers.Count)
            {
                Walker w = _walkers[_front];
                w.gone = true;
                w.delay = 0f;
                _sent.Add(w.id);
                sentOne = true;
            }
            _front = -1;
            for (int i = 0; i < _walkers.Count; i++)
            {
                if (!_walkers[i].gone)
                {
                    _front = i;
                    break;
                }
            }
            Retarget();
            _goodsFade = 0f;
            _dragging = false;
            _pressed = false;
            if (_front >= 0)
                EnterFromRight(_walkers[_front], sentOne ? 0.6f : 0.15f); // 上一位先走开一点，下一位再进来
            else
                Toast("外面没有客人了", new Color(0.72f, 0.85f, 1f), new Vector2(Screen.width * 0.5f, Screen.height * 0.32f));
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
                // 〔2026-12-13 Claude 新建〕UI #28：熟食每位客人都收——包里有的接着放进来，这位客人喜欢的先放
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int i = 0; i < ItemNames.Length && n < _slots.Length; i++)
                    {
                        ItemId item = (ItemId)i;
                        if (!ItemKinds.IsCooked(item) || state.Inventory[item] <= 0 || InSlots(item, n))
                            continue;
                        bool liked = s.Config.CookedLikers.TryGetValue(item, out var likers) && System.Array.IndexOf(likers, def.Id) >= 0;
                        if (liked == (pass == 0))
                            _slots[n++] = item;
                    }
                }
            }
            while (n < _slots.Length)
            {
                ItemId? best = null;
                for (int i = 2; i < ItemNames.Length; i++)
                {
                    ItemId item = (ItemId)i;
                    if (ItemKinds.IsSpecial(item) || state.Inventory[item] <= 0 || InSlots(item, n)) // 〔2026-12-13 Claude 改〕特殊道具不卖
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
            if (_walkers.Count == 0 || _preview || _front < 0)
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
            _inside = inside; // 〔2026-12-13 Claude 新建〕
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
                bool on = sp != null && w.delay <= 0f && !(w.gone && !w.moving); // 〔2026-12-13 Claude 改〕送走的走出窗口就不画了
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
                // 〔2026-12-13 Claude 新建〕GDD 数值总表第 10 条：特殊动物把自己那件道具摆在最前面（台面只有 4 个位子，多的挤掉最后一样）
                foreach (KeyValuePair<ItemId, (GuestId Seller, int Crystals)> sp in s.Config.SpecialItems)
                    if (sp.Value.Seller == def.Id && _shown.Count < goods.Length)
                        _shown.Add(sp.Key);
                for (int i = 0; i < def.Sells.Count && _shown.Count < goods.Length; i++)
                    _shown.Add(def.Sells[i].Item);
            }
            _goodsFade = def != null ? Mathf.MoveTowards(_goodsFade, 1f, dt / 0.25f) : 0f;

            for (int i = 0; i < goods.Length; i++)
            {
                SpriteRenderer r = goods[i];
                SpriteRenderer sh = i < shadows.Length ? shadows[i] : null;
                bool on = _dialog.Count == 0 && i < _shown.Count;
                Sprite sp = on ? ItemSprite(_shown[i]) : null;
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
                // 〔2026-12-13 Claude 改〕排队的客人不再点了就上前，统一按餐铃（RingBell，在 OnGUI 里点）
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
            UiKit.MarkAction(gui); // 〔2026-12-12 Claude 新建〕冰晶从这里飞进 / 飞出左上的冰晶牌
            ExecResult r = s.Execute(cmd);
            if (r.Check.Ok)
            {
                int change = r.Check.Preview.CrystalChange;
                string what = cmd.Quantity > 1 ? ItemNames[(int)cmd.Item] + " ×" + cmd.Quantity + "  " : "";
                string story = TradeStoryLine(s, r, def); // 〔2026-12-13 Claude 新建〕GDD 数值总表第 3 条随机剧情，成交金额放在纸框标题
                string receipt=what+(change>=0?"+":"")+change+" 冰晶";
                if(story!=null) _dialog.Enqueue((ShortName(def)+"   "+receipt,story));
                else Toast(receipt,change>=0?UiKit.Warm:new Color(.85f,.92f,1),gui);
                // 〔2026-12-12 Claude 改〕「叮」改由飞进冰晶牌的冰晶一颗颗响（DayHud）；这里只是东西落下
                UiKit.Play(UiKit.Sound.Drop, 0.7f, change >= 0 ? 1.15f : 0.95f);
            }
            else
            {
                Toast(ReasonText(r.Check.ReasonKey, cmd.Buying, def), new Color(1f, 0.62f, 0.52f), gui);
                UiKit.Play(UiKit.Sound.Refuse, 0.9f);
            }
        }

        /// <summary>〔2026-12-13 Claude 新建〕成交日志里有 story.trade.* 就换成一句话；没有返回 null。交给窗台对话框显示。</summary>
        private static string TradeStoryLine(GameSession s, ExecResult r, GuestDef def)
        {
            foreach (LogEntry e in r.Log)
            {
                if (!e.Key.StartsWith("story.trade."))
                    continue;
                string[] p = e.Key.Split('.');
                int line;
                if (p.Length < 5 || !int.TryParse(p[4], out line))
                    return null;
                return GameText.TradeStory(def, p[3], line, s.NextSpecialAbove(s.State.RoomTemperature));
            }
            return null;
        }

        /// <summary>〔2026-12-13 Claude 新建〕物品图（越界返回 null）：场景没重新 Build Room 时数组还是旧的 8 张，熟食、道具不会报错。</summary>
        private Sprite ItemSprite(ItemId item)
        {
            int i = (int)item;
            return itemSprites != null && i >= 0 && i < itemSprites.Length ? itemSprites[i] : null;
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
            if (s == null || cam == null || UiKit.Modal) // 〔2026-12-12 Codex 改〕#54
                return;
            GUI.depth = -5; // 在纸纹、调试面板上面，在 RoomHotspots 的按钮和黑场下面

            GameState state = s.State;
            float sc = UiKit.Scale;
            Vector2 mouse = Event.current.mousePosition;

            if (_dialog.Count > 0)
            {
                DrawBar(s,sc,new Vector2(-100,-100));
                DrawGust(sc);
                DrawDialogue(sc);
                return;
            }
            if (!state.WindowOpened)
            {
                DrawWaitingNames(s, sc, mouse);
                DrawClosed(s, sc);
            }
            else if (_visitors.Count == 0)
                DrawNote("今天没有客人来", sc);
            else
                DrawOpen(s, sc, mouse);

            if (state.WindowOpened && _visitors.Count > 0)
                DrawBell(s, sc, mouse); // 〔2026-12-13 Claude 新建〕
            DrawBar(s, sc, mouse);
            DrawDrag(s, sc, mouse);
            DrawGust(sc);

            // 〔2026-12-13 Claude 改〕长句子（剧情）多停一会儿、多行、放宽，不出屏幕
            bool longToast = !string.IsNullOrEmpty(_toast) && (_toast.Length > 16 || _toast.Contains("\n"));
            float toastLife = longToast ? 4f : 1.6f;
            if (!string.IsNullOrEmpty(_toast) && Time.time - _toastTime < toastLife)
            {
                float t = (Time.time - _toastTime) / toastLife;
                GUIStyle st = UiKit.Text(Mathf.RoundToInt((longToast ? 24f : 28f) * sc), _toastColor, TextAnchor.MiddleCenter, true);
                st.wordWrap = true;
                float tw = (longToast ? 760f : 440f) * sc;
                float th = longToast ? st.CalcHeight(new GUIContent(_toast), tw) + 8f * sc : 40f * sc;
                float tx = Mathf.Clamp(_toastPos.x - tw * 0.5f, 8f * sc, Screen.width - tw - 8f * sc);
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 1f - t * t * t);
                UiKit.Outlined(new Rect(tx, _toastPos.y - 24f * sc - th - t * 40f * sc, tw, th), _toast, st, new Color(0.15f, 0.09f, 0.05f, 0.9f));
                GUI.color = prev;
            }
        }

        /// <summary>
        /// 〔2026-12-13 Claude 新建〕台面左边的餐铃。窗口前没人、外面还有人等时轻轻发亮、头上写「按一下请客人过来」；
        /// 按下去铃身往下一压、左右晃几下，「叮——」。图先在运行时画（铜铃 + 按钮），DSH 出了正式图再换。
        /// </summary>
        private void DrawBell(GameSession s, float sc, Vector2 mouse)
        {
            // 〔2026-12-13 Claude 改〕用户给了铜铃图（ui_bell.png）：按图的宽高比摆，底边落在台面上
            Texture2D tex = UiKit.Current != null && UiKit.Current.bell != null ? UiKit.Current.bell : BellTex();
            float size = 130f * sc;
            float bh = size * tex.height / Mathf.Max(1f, tex.width);
            // 〔2026-12-13 Claude 改〕用户：「铃铛位置再靠侧边一点，有点挡」→ 贴屏幕左边，底边还落在台面上
            // 〔2026-12-13 Claude 改〕用户：餐铃和台面上的货不在同一层 → 底边落在货的那条线上，跟台面一起视差移动、一起染光色（不再被物品栏顶上去）
            Vector3 foot = new Vector3(openingLeft + 0.35f, goodsY, 0f);
            Vector2 left = ToGui(foot + Par(parCounter, false));
            float shift = left.x - ToGui(foot).x;
            _bellRect = new Rect(Mathf.Min(left.x, 26f * sc + shift), left.y - bh, size, bh);
            bool waiting = false;
            for (int i = 0; i < _walkers.Count; i++)
                waiting |= !_walkers[i].gone && i != _front;
            bool hover = !_dragging && _bellRect.Contains(mouse);
            Event ev = Event.current;
            if (ev.type == EventType.MouseDown && ev.button == 0 && hover)
            {
                RingBell(s);
                ev.Use();
            }
            UiKit.Block(_bellRect);
            float since = Time.time - _bellAt;
            float press = since >= 0f && since < 0.12f ? 1f - since / 0.12f : 0f;
            float wobble = since >= 0f && since < 1.2f ? 6f * Mathf.Exp(-since * 4f) * Mathf.Sin(since * 30f) : 0f;
            bool hint = _front < 0 && waiting;
            Rect r = new Rect(_bellRect.x, _bellRect.y + press * 8f * sc, size, bh - press * 8f * sc);
            Matrix4x4 prev = GUI.matrix;
            if (Mathf.Abs(wobble) > 0.01f)
                GUIUtility.RotateAroundPivot(wobble, new Vector2(r.center.x, r.yMax));
            if (hover || hint)   // 〔2026-12-13 Claude 改〕用户：高亮和齿轮一样沿外轮廓一圈，不要方块光
                UiKit.OutlineTexture(r, tex, UiKit.Warm, hover ? 1f : 0.55f + 0.25f * Mathf.Sin(Time.time * 3f), 5f * sc);
            Color prevColor = GUI.color;
            GUI.color = new Color(prevColor.r * _inside.r, prevColor.g * _inside.g, prevColor.b * _inside.b, prevColor.a); // 〔2026-12-13 Claude 新建〕和货一样染台面的光
            GUI.DrawTexture(r, tex, ScaleMode.StretchToFill);
            GUI.color = prevColor;
            GUI.matrix = prev;
            if (hover || hint)
            {
                string label = _front < 0 ? (waiting ? "按一下餐铃，请客人过来" : "外面没有客人了")
                    : (waiting ? "餐铃：送走这位，请下一位" : "餐铃：送走这位");
                GUIStyle st = UiKit.Text(Mathf.RoundToInt(19f * sc), new Color(1f, 0.96f, 0.88f), TextAnchor.LowerLeft, true);
                UiKit.Outlined(new Rect(_bellRect.x, _bellRect.y - 32f * sc, 420f * sc, 28f * sc), label, st, new Color(0.15f, 0.09f, 0.05f, 0.9f));
            }
        }

        /// <summary>〔2026-12-13 Claude 新建〕运行时画一只铜餐铃：顶上小圆钮、半圆铃身、底下一圈托盘，深棕描边，左边一道高光。</summary>
        private static Texture2D BellTex()
        {
            if (_bellTex != null)
                return _bellTex;
            const int N = 128;
            _bellTex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            _bellTex.wrapMode = TextureWrapMode.Clamp;
            Color line = new Color(0.24f, 0.14f, 0.07f, 1f);
            Color[] px = new Color[N * N];
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float gy = N - 1 - y; // 从上往下数
                    float d = BellShape(x, gy, 0f), din = BellShape(x, gy, 3.5f);
                    Color c = new Color(0f, 0f, 0f, 0f);
                    if (din > 0f)
                    {
                        bool plate = gy > 100f;
                        float lx = (x - 64f) / 50f;
                        float shine = Mathf.Clamp01(1f - Mathf.Abs(lx + 0.45f) * 3.2f) * (plate ? 0.3f : 0.8f);
                        Color baseC = plate ? new Color(0.55f, 0.34f, 0.17f) : new Color(0.86f, 0.64f, 0.26f);
                        Color dark = plate ? new Color(0.36f, 0.21f, 0.10f) : new Color(0.62f, 0.40f, 0.14f);
                        c = Color.Lerp(baseC, dark, Mathf.Clamp01(lx * 0.9f + 0.15f));
                        c = Color.Lerp(c, new Color(1f, 0.93f, 0.70f), shine);
                        c.a = 1f;
                    }
                    else if (d > 0f)
                        c = line;
                    px[y * N + x] = c;
                }
            }
            _bellTex.SetPixels(px);
            _bellTex.Apply();
            return _bellTex;
        }

        /// <summary>&gt; 0 在铃里（往里缩 inset 像素）：顶钮 + 钮杆 + 半圆铃身 + 托盘。</summary>
        private static float BellShape(float x, float y, float inset)
        {
            float best = -1f;
            float knob = 9f - inset - Mathf.Sqrt((x - 64f) * (x - 64f) + (y - 20f) * (y - 20f));
            best = Mathf.Max(best, knob);
            if (y > 24f && y < 46f)
                best = Mathf.Max(best, 4.5f - inset - Mathf.Abs(x - 64f));
            if (y < 100f - inset)
            {
                float ex = (x - 64f) / (46f - inset), ey = (y - 98f) / (56f - inset);
                best = Mathf.Max(best, 1f - (ex * ex + ey * ey));
            }
            if (y > 96f + inset && y < 114f - inset)
                best = Mathf.Max(best, 58f - inset - Mathf.Abs(x - 64f));
            return best;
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
            string sub = next != null ? "再升 " + degrees + "°，" + ShortName(next) + "也会来" : string.Empty;
            // 〔2026-12-12 Claude 新建〕霜还厚、几乎没擦过：提示可以擦
            if (_frostFade * FrostThickness(s.State.RoomTemperature) > 0.3f && _wiped < 0.04f)
                sub = (sub.Length > 0 ? sub + "　·　" : string.Empty) + "按住鼠标擦擦窗上的霜，看看外面谁在等";
            if (sub.Length > 0)
                GUI.Label(new Rect(paper.x, paper.y + paper.height * 0.27f, paper.width, paper.height * 0.22f), sub, small);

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
                if (check.ReasonKey == "window.tutorial")
                    DrawTutorialPrompt(s.State, sc);
            }
        }

        /// <summary>
        /// 〔2026-12-13 Claude 新建〕UI #59：第一天便签没做完就来开窗，屏幕正中一块小木牌「先完成外婆的便签」，
        /// 下面写还差哪一件；走到窗口后 3 秒慢慢淡到半透明，别一直挡着。回屋后便签会一闪一闪（DayHud.NoteHint）。
        /// </summary>
        private void DrawTutorialPrompt(GameState st, float sc)
        {
            DayHud.NoteHint = true;
            string task = DayHud.FirstUnfinishedTutorialTask(st);
            float since = Time.time - _enterTime;
            float a = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01((since - 3f) / 1f));
            Color prev = GUI.color;
            GUI.color = new Color(prev.r, prev.g, prev.b, prev.a * a);
            float w = 520f * sc, h = (task != null ? 150f : 110f) * sc;
            Rect box = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.36f - h * 0.5f, w, h);
            Rect paper = UiKit.Board(box, 0.7f * sc);
            GUI.Label(new Rect(paper.x, paper.y + 6f * sc, paper.width, 44f * sc), "先完成外婆的便签",
                UiKit.Text(Mathf.RoundToInt(30f * sc), UiKit.Ink, TextAnchor.MiddleCenter, true));
            if (task != null)
                GUI.Label(new Rect(paper.x, paper.y + 54f * sc, paper.width, 34f * sc), "还差：" + task + "（便签在屋里右上角）",
                    UiKit.Text(Mathf.RoundToInt(20f * sc), UiKit.InkRed, TextAnchor.MiddleCenter));
            GUI.color = prev;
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
            {
                Gust(); // 〔2026-12-12 Claude 改〕推开窗：冷风灌进来
                ShowFirstStory(r); // 〔2026-12-13 Claude 新建〕
            }
        }

        // 首次来访和成交剧情共用队列。
        // 〔2026-12-12 Codex 改〕#56 #63 文本队列与已结算的交易、奖励分离。
        readonly Queue<(string speaker,string body)> _dialog = new Queue<(string,string)>();
        Texture2D _dialogPaper;
        void DrawDialogue(float sc)
        {
            var line = _dialog.Peek();
            Rect bar = UiKit.BarRect();
            var style = UiKit.Text(Mathf.RoundToInt(22*sc),UiKit.Ink,TextAnchor.MiddleLeft);
            style.wordWrap = true;
            float pad=30*sc, width=bar.width-2*pad;
            float h=Mathf.Max(55*sc,style.CalcHeight(new GUIContent(line.body),width));
            var box=new Rect(bar.x,bar.y-h-114*sc,bar.width,h+98*sc);
            UiKit.Block(box);
            if (!_dialogPaper) _dialogPaper=Resources.Load<Texture2D>("Winter/ui_dialog");
            if (_dialogPaper) UiKit.Nine(box,_dialogPaper,new Vector4(40,40,40,40),sc);
            else UiKit.Board(box,sc);
            GUI.Label(new Rect(box.x+pad,box.y+12*sc,width,32*sc),line.speaker,
                UiKit.Text(Mathf.RoundToInt(21*sc),UiKit.InkRed,TextAnchor.MiddleLeft,true));
            GUI.Label(new Rect(box.x+pad,box.y+46*sc,width,h),line.body,style);
            GUI.Label(new Rect(box.x+pad,box.yMax-43*sc,width,29*sc),"点击或空格继续    [ ] 跳过",
                UiKit.Text(Mathf.RoundToInt(17*sc),UiKit.InkSoft,TextAnchor.MiddleRight));
            if (GUI.Button(box,GUIContent.none,GUIStyle.none)) _dialog.Dequeue();
        }

        private void ShowFirstStory(ExecResult r)
        {
            foreach (LogEntry e in r.Log)
            {
                GuestId id;
                if (!e.Key.StartsWith("story.first.") || !System.Enum.TryParse(e.Key.Substring("story.first.".Length), out id))
                    continue;
                string line = GameText.FirstStory(id);
                if (line != null)
                    _dialog.Enqueue((ShortName(Def(Session,id))+"   +"+Session.Config.FirstStoryCrystals+" 冰晶",line));

            }
        }

        // ---------- 〔2026-12-12 Claude 新建〕敲窗、冷风 ----------

        /// <summary>走到窗口 0.8 秒后，外面等着的客人「笃笃」敲一下窗（每次走到窗口一次）。</summary>
        private void StepKnock(GameSession s)
        {
            if (_knocked || !_preview || s.State.WindowOpened || Time.time - _enterTime < 0.8f)
                return;
            if (hotspots != null && !hotspots.Settled)
                return;
            bool someone = false;
            foreach (Walker w in _walkers)
                someone |= w.delay <= 0f && !w.moving;
            if (!someone)
                return;
            _knocked = true;
            UiKit.Play(UiKit.Sound.Knock, 0.9f);
        }

        private void Gust()
        {
            UiKit.Play(UiKit.Sound.Gust, 0.9f);
            UiKit.Play(UiKit.Sound.Whoosh, 0.4f, 0.8f);
            UiKit.MarkGust(); // 〔2026-12-12 Claude 改〕屋里的温度计、物品栏上的雪、便签跟着这阵风起反应
            _gustAt = Time.time;
            _gustFlakes.Clear();
            for (int i = 0; i < 60; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                float r = Random.Range(0f, 1f);
                _gustFlakes.Add(new Vector4(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.6f, Random.Range(0.6f, 1.4f), Random.Range(3f, 9f)));
            }
        }

        /// <summary>开窗那一下：屏幕一闪冷蓝，雪粒从窗洞朝屏幕外扑过来、越飞越大。</summary>
        private void DrawGust(float sc)
        {
            float t = (Time.time - _gustAt) / 1.0f;
            if (t < 0f || t > 1f)
                return;
            UiKit.Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.80f, 0.90f, 1f, 0.30f * (1f - t) * (1f - t)));
            Vector2 c = ToGui(new Vector3((openingLeft + openingRight) * 0.5f, (openingTop + openingBottom) * 0.5f, 0f));
            float spread = Screen.width * 0.75f;
            for (int i = 0; i < _gustFlakes.Count; i++)
            {
                Vector4 f = _gustFlakes[i];
                float k = Mathf.Clamp01(t * f.z);
                float e = k * k;
                Vector2 p = c + new Vector2(f.x, f.y) * spread * (0.15f + e) + new Vector2(Mathf.Sin(i + t * 6f) * 10f * sc, 0f);
                float size = f.w * sc * (1f + e * 3f);
                UiKit.Dot(new Rect(p.x - size * 0.5f, p.y - size * 0.5f, size, size), new Color(0.95f, 0.97f, 1f, 0.85f * (1f - k)));
            }
        }

        // ---------- 〔2026-12-12 Claude 新建〕窗上的霜 ----------

        private float FrostW
        {
            get { return (openingRight - openingLeft) * 1.12f; }
        }

        private float FrostH
        {
            get { return (openingTop - openingBottom) * 1.12f; }
        }

        /// <summary>
        /// 运行时画一张霜图（不存进场景）：四边厚、中间薄，几层噪声叠出冰花的纹理。
        /// 挂在窗洞后面一层（客人 2/6 之上，窗框 20、台面 25 之下），窗框和台面自然把边挡住。
        /// </summary>
        private void BuildFrost()
        {
            if (_frostR != null || far == null)
                return;
            float w = FrostW, h = FrostH;
            if (w <= 0.01f || h <= 0.01f)
                return;
            _fw = Mathf.Max(32, frostTexWidth);
            _fh = Mathf.Max(16, Mathf.RoundToInt(_fw * h / w));
            _frostTex = new Texture2D(_fw, _fh, TextureFormat.RGBA32, false);
            _frostTex.wrapMode = TextureWrapMode.Clamp;
            _frostTex.filterMode = FilterMode.Bilinear;
            _frostTex.hideFlags = HideFlags.DontSave;
            _frostBase = new float[_fw * _fh];
            _frostWipe = new float[_fw * _fh];
            _frostPix = new Color32[_fw * _fh];
            float seed = 13.7f;
            for (int y = 0; y < _fh; y++)
            {
                for (int x = 0; x < _fw; x++)
                {
                    float u = (x + 0.5f) / _fw, v = (y + 0.5f) / _fh;
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v) * 1.3f);
                    float e = 1f - Mathf.Clamp01(edge / 0.32f);
                    float n = Mathf.PerlinNoise(seed + u * 5f, seed + v * 5f * h / w) * 0.55f
                            + Mathf.PerlinNoise(seed * 2f + u * 13f, v * 13f * h / w) * 0.30f
                            + Mathf.PerlinNoise(u * 34f, seed + v * 34f * h / w) * 0.15f;
                    // 冰花：细长的亮纹（顺着一个斜方向拉长的噪声）
                    float fern = Mathf.PerlinNoise(seed + (u + v * 0.6f) * 40f, (v - u * 0.3f) * 6f);
                    fern = Mathf.Pow(Mathf.Clamp01((fern - 0.55f) / 0.45f), 2f);
                    _frostBase[y * _fw + x] = Mathf.Clamp01(0.30f + 0.45f * e + 0.55f * (n - 0.45f) + 0.35f * fern);
                }
            }
            GameObject go = new GameObject("Frost");
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3((openingLeft + openingRight) * 0.5f, (openingTop + openingBottom) * 0.5f, 0f);
            _frostR = go.AddComponent<SpriteRenderer>();
            _frostR.sprite = Sprite.Create(_frostTex, new Rect(0f, 0f, _fw, _fh), new Vector2(0.5f, 0.5f), _fw / w);
            _frostR.sprite.hideFlags = HideFlags.DontSave;
            _frostR.sharedMaterial = far.sharedMaterial;
            _frostR.sortingLayerID = far.sortingLayerID;
            _frostR.sortingOrder = 10;
            _frostDirty = true;
            _frostFade = 1f;    // 第一次走到窗口时霜已经在了（不然会先看见外面的客人再结霜）
            _wasClosed = true;
        }

        /// <summary>屋里越冷霜越厚：室温 30° 以下最厚，58° 以上只剩一点。</summary>
        private static float FrostThickness(int room)
        {
            return Mathf.Clamp((58f - room) / 28f, 0.12f, 1f);
        }

        private void StepFrost(GameSession s, float dt)
        {
            if (_frostR == null)
                return;
            bool closed = !s.State.WindowOpened;
            if (closed && !_wasClosed)
            {
                System.Array.Clear(_frostWipe, 0, _frostWipe.Length); // 新的一天，窗又关上：霜重新结满
                _wiped = 0f;
                _frostDirty = true;
            }
            _wasClosed = closed;
            _frostFade = Mathf.MoveTowards(_frostFade, closed ? 1f : 0f, dt / (closed ? 1.2f : 0.3f));
            float thick = FrostThickness(s.State.RoomTemperature);

            // 擦：按住左键在窗洞上拖（不在界面上、没拿着东西）
            bool canWipe = closed && (hotspots == null || hotspots.Settled) && !UiKit.Modal && !_pressed && !_dragging;
            if (canWipe && Input.GetMouseButton(0) && !UiKit.OverUiScreen(Input.mousePosition))
            {
                Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
                Vector3 local = transform.InverseTransformPoint(world);
                Vector2 uv = new Vector2((local.x - (openingLeft + openingRight) * 0.5f) / FrostW + 0.5f,
                                         (local.y - (openingTop + openingBottom) * 0.5f) / FrostH + 0.5f);
                if (uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f)
                {
                    Vector2 from = _lastWipeUv.x < 0f ? uv : _lastWipeUv;
                    float rpx = wipeRadius / FrostW * _fw;
                    float dist = Vector2.Distance(new Vector2(from.x * _fw, from.y * _fh), new Vector2(uv.x * _fw, uv.y * _fh));
                    int steps = Mathf.Max(1, Mathf.CeilToInt(dist / Mathf.Max(1f, rpx * 0.4f)));
                    for (int k = 1; k <= steps; k++)
                        Stamp(Vector2.Lerp(from, uv, (float)k / steps), rpx);
                    if (dist > 2f && Time.time - _lastWipeSound > 0.09f)
                    {
                        _lastWipeSound = Time.time;
                        UiKit.Play(UiKit.Sound.Wipe, 0.6f, Random.Range(0.9f, 1.15f));
                    }
                    _lastWipeUv = uv;
                }
                else
                    _lastWipeUv = new Vector2(-1f, -1f);
            }
            else
                _lastWipeUv = new Vector2(-1f, -1f);

            // 不擦就慢慢长回来；隔 0.25 秒更新一次贴图
            _frostTick += dt;
            if (closed && _frostTick >= 0.25f)
            {
                float back = frostRegrow * thick * _frostTick;
                for (int i = 0; i < _frostWipe.Length; i++)
                {
                    if (_frostWipe[i] > 0f)
                        _frostWipe[i] = Mathf.Max(0f, _frostWipe[i] - back);
                }
                _frostDirty = true;
            }
            if (_frostTick >= 0.25f)
                _frostTick = 0f;
            if (_frostDirty)
            {
                _frostDirty = false;
                float sum = 0f;
                for (int i = 0; i < _frostPix.Length; i++)
                {
                    float a = _frostBase[i] * thick * (1f - _frostWipe[i]);
                    sum += _frostWipe[i];
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255);
                    _frostPix[i] = new Color32(255, 255, 255, b);
                }
                _wiped = sum / Mathf.Max(1, _frostPix.Length);
                _frostTex.SetPixels32(_frostPix);
                _frostTex.Apply(false);
            }
            // 霜的颜色跟屋外的光（夜里发暗发蓝）
            Color outdoor = controller != null ? controller.OutdoorTint : Color.white;
            float day = Lum(outdoor);
            Color c = Color.Lerp(new Color(0.55f, 0.62f, 0.78f), new Color(0.92f, 0.96f, 1f), day);
            _frostR.color = new Color(c.r, c.g, c.b, _frostFade);
            _frostR.enabled = _frostFade > 0.001f;
        }

        /// <summary>在霜上抹开一块（软边圆刷）。</summary>
        private void Stamp(Vector2 uv, float rpx)
        {
            int cx = Mathf.RoundToInt(uv.x * _fw), cy = Mathf.RoundToInt(uv.y * _fh);
            int r = Mathf.CeilToInt(rpx);
            for (int y = Mathf.Max(0, cy - r); y < Mathf.Min(_fh, cy + r + 1); y++)
            {
                for (int x = Mathf.Max(0, cx - r); x < Mathf.Min(_fw, cx + r + 1); x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / Mathf.Max(1f, rpx);
                    if (d >= 1f)
                        continue;
                    float k = Mathf.Clamp01((1f - d) / 0.45f);
                    int i = y * _fw + x;
                    _frostWipe[i] = Mathf.Max(_frostWipe[i], k * k * (3f - 2f * k));
                }
            }
            _frostDirty = true;
        }

        /// <summary>屏幕上某一点现在的霜有多厚（0–1）：鼠标停在客人身上时，擦开了才说是谁。</summary>
        private float FrostAt(Vector2 gui)
        {
            if (_frostR == null || !_frostR.enabled)
                return 0f;
            Vector3 world = cam.ScreenToWorldPoint(new Vector3(gui.x, Screen.height - gui.y, 0f));
            Vector3 local = transform.InverseTransformPoint(world);
            float u = (local.x - (openingLeft + openingRight) * 0.5f) / FrostW + 0.5f;
            float v = (local.y - (openingTop + openingBottom) * 0.5f) / FrostH + 0.5f;
            if (u < 0f || u > 1f || v < 0f || v > 1f)
                return 0f;
            int i = Mathf.Clamp(Mathf.FloorToInt(v * _fh), 0, _fh - 1) * _fw + Mathf.Clamp(Mathf.FloorToInt(u * _fw), 0, _fw - 1);
            return _frostPix[i].a / 255f * _frostFade;
        }

        /// <summary>〔2026-12-12 Claude 新建〕开窗前鼠标停在外面等着的客人身上：霜擦开了才认得出是谁，没擦开只说「看不清」。</summary>
        private void DrawWaitingNames(GameSession s, float sc, Vector2 mouse)
        {
            if (_dragging)
                return;
            int hover = GuestAt(mouse, false);
            if (hover < 0)
                return;
            GuestDef hd = Def(s, _walkers[hover].id);
            if (hd == null)
                return;
            Rect gr = ScreenRect(guests[hover].bounds, 0f, 1f);
            bool clear = FrostAt(new Vector2(gr.center.x, gr.y + gr.height * 0.25f)) < 0.35f;
            string label = clear ? hd.Name + "（在外面等着）" : "霜太厚，看不清是谁";
            GUIStyle st = UiKit.Text(Mathf.RoundToInt(19f * sc), new Color(1f, 0.96f, 0.88f), TextAnchor.LowerCenter, true);
            UiKit.Outlined(new Rect(gr.center.x - 200f * sc, gr.y - 30f * sc, 400f * sc, 28f * sc), label, st, new Color(0.15f, 0.09f, 0.05f, 0.9f));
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
                    string label = hover == _front ? hd.Name : hd.Name + "（在外面等着，按餐铃请过来）"; // 〔2026-12-13 Claude 改〕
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
                if (ItemSprite(_shown[i]) == null)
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
            bool first = s.IsFirstVisit(def.Id) && s.Config.FirstVisitDiscount > 0; // 〔2026-12-13 Claude 改〕数值总表没有首访折扣，默认不显示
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
                Sprite sp = ItemSprite(item);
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
                // 〔2026-12-13 Claude 改〕用户：「背包的高亮也要描边，淡淡的就可以，不要大方块的光格子」→ 能卖的东西沿物品图外轮廓亮一圈
                Sprite osp = ItemSprite(item);
                if (sellable && osp != null && !(_dragging && !_dragBuy && _dragItem == item))
                {
                    Rect ir = new Rect(r.x + r.width * 0.12f, r.y + r.height * 0.08f, r.width * 0.76f, r.height * 0.76f);
                    float fk = Mathf.Min(ir.width / osp.texture.width, ir.height / osp.texture.height);
                    Rect fit = new Rect(ir.center.x - osp.texture.width * fk * 0.5f, ir.center.y - osp.texture.height * fk * 0.5f, osp.texture.width * fk, osp.texture.height * fk);
                    UiKit.OutlineTexture(fit, osp.texture, UiKit.Warm, 0.55f + 0.15f * Mathf.Sin(Time.time * 3f), 3f * sc);
                }

                bool draggingThis = _dragging && !_dragBuy && _dragItem == item;
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, count > 0 && !draggingThis ? 1f : 0.28f);
                Sprite sp = ItemSprite(item);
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
            DayHud.StatLabel(cp, UiKit.Current != null ? UiKit.Current.iconCrystal : null, "冰晶 ", state.Crystals.ToString(), UiKit.Ink, sc);   // 〔2026-12-13 Claude 改〕用户：售卖界面右下角冰晶换图标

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
            Sprite sp = ItemSprite(_dragItem);
            if (dragSprites != null && (int)_dragItem < dragSprites.Length && dragSprites[(int)_dragItem] != null)
                sp = dragSprites[(int)_dragItem]; // 〔2026-12-12 Claude 改〕拖着走不带影子（用户：「影子保留，但是鼠标拖动的时候没有」）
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
