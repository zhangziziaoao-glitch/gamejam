using System;
using System.Collections.Generic;
using GameJam.Core;
using GameJam.Game;
using UnityEngine;

namespace GameJam.UI
{
    /// <summary>
    /// T05 界面开发版：HUD + 窗口 / 壁炉 / 树 / 床四个面板，全部用 OnGUI 画在 UI_Dev 场景里。
    /// 规则全在 Core：能不能点、点了会怎样、多少钱都问 GameController.Check，这里不自己算。
    /// 〔2026-12-12 沃克巴蒂 新建〕
    /// </summary>
    public sealed class UiDevRoot : MonoBehaviour
    {
        public GameController game;

        [Header("调试")]
        public bool showHud = true;

        private Hotspot? _open;
        private HotspotObject _highlighted;
        private string _message = string.Empty;
        private Font _font;
        private GUIStyle _label;
        private GUIStyle _title;
        private GUIStyle _button;
        private GUIStyle _buttonLabel;
        private GUIStyle _disabledButton;
        private GUIStyle _disabledLabel;
        private GUIStyle _box;
        private GUIStyle _labelSmall;
        private bool _stylesReady;

        private static readonly ItemId[] AllItems =
        {
            ItemId.Wood, ItemId.Charcoal, ItemId.Fruit, ItemId.Nut,
            ItemId.Mushroom, ItemId.Tea, ItemId.Fish, ItemId.Meat
        };

        private void Awake()
        {
            if (game == null)
                game = FindFirstObjectByType<GameController>();

            // 〔2026-12-12 DSH 改〕交易和底栏必须是同一个 GameController：场景里多挂一个，
            // 就会出现「冰晶和库存变了、底栏不动」的假象（用户 2026-12-12 实机反馈）。
            var controllers = FindObjectsByType<GameController>(FindObjectsSortMode.None);
            if (controllers.Length > 1)
                Debug.LogWarning("UiDevRoot：场景里有 " + controllers.Length +
                    " 个 GameController，交易和底栏可能不在同一个 Session 上。");

            _kit = Resources.Load<Texture2D>("T05UiKit");
            _dialoguePaper = Resources.Load<Texture2D>("T05DialoguePaper");
            _roomPreview = Resources.Load<Texture2D>("T05RoomPreview");
            _woodIcon = Resources.Load<Texture2D>("T05HudWood");
            _visitorBoard = Resources.Load<Texture2D>("T05VisitorBoard");
            _windowView = Resources.Load<Texture2D>("T05WindowView");
            _windowForeground = Resources.Load<Texture2D>("T05WindowForeground");
            _font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 18);
        }

        private void Start()
        {
            if (game != null && game.Session != null)
                OnStateChanged(game.Session.State);
        }

        private void OnEnable()
        {
            if (game != null)
            {
                game.InteractRequested += OnInteract;
                game.StateChanged += OnStateChanged;
            }
        }

        private void OnDisable()
        {
            if (game != null)
            {
                game.InteractRequested -= OnInteract;
                game.StateChanged -= OnStateChanged;
            }
        }

        private void OnInteract(Hotspot hotspot)
        {
            OpenPanel(hotspot);
        }

        private void OnStateChanged(GameState state)
        {
            // 〔2026-12-12 DSH 改〕事件里也同步一次，但底栏不依赖它——见 SyncRecentItems。
            SyncRecentItems(state);
        }

        /// <summary>
        /// 把新入袋的物品同步到底栏，数量始终从 Core 读取。
        /// 〔2026-12-12 DSH 改〕每帧也调一次：买入后底栏没更新的问题
        /// （用户 2026-12-12 实机报告）不再依赖 StateChanged 一定送达。
        /// 〔2026-12-12 沃克巴蒂 改〕首次调用（开局、读档）时 _previousInventory 还是 null，
        /// 原来整个填充块被跳过，开局自带的物品从来没进过底栏。现在首次调用按库存数量
        /// 降序填满，和后续的增量逻辑接上。
        /// </summary>
        private void SyncRecentItems(GameState state)
        {
            if (_previousInventory == null)
            {
                _recentItems.Clear();
                var owned = new List<ItemId>();
                foreach (ItemId item in AllItems)
                {
                    if (item == ItemId.Wood || item == ItemId.Charcoal) continue; // 前两格固定是燃料
                    if (state.Inventory[item] > 0) owned.Add(item);
                }
                owned.Sort((a, b) => state.Inventory[b].CompareTo(state.Inventory[a]));
                _recentItems.AddRange(owned);
            }
            else
            {
                foreach (ItemId item in AllItems)
                {
                    if (item == ItemId.Wood || item == ItemId.Charcoal
                        || state.Inventory[item] <= _previousInventory[(int)item])
                        continue;

                    _recentItems.Remove(item);
                    _recentItems.Insert(0,item);
                }
            }
            _previousInventory = (int[])state.Inventory.Counts.Clone();
        }

        private void Update()
        {
            // 快捷键保留（GDD 3.1），但主要交互改成点物件。
            if (Input.GetKeyDown(KeyCode.Alpha1)) OpenPanel(Hotspot.Window);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) OpenPanel(Hotspot.Fireplace);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) OpenPanel(Hotspot.Tree);
            else if (Input.GetKeyDown(KeyCode.Alpha4)) OpenPanel(Hotspot.Bed);
            else if (Input.GetKeyDown(KeyCode.Alpha5)) ClosePanel();
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_bagOpen) _bagOpen=false;
                else if (_open.HasValue) ClosePanel();
                else _equippedFuel = null;
            }

            // 点场景物件：点一下高亮，再点同一个打开面板。〔2026-12-12 DSH 改〕
            if (Input.GetMouseButtonDown(0))
            {
                var point = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                if (_windowIntroduction || (showHud && (HotbarRect.Contains(point) || BagButtonRect.Contains(point) || (_bagOpen && BagPanelRect.Contains(point))))
                    || (!_open.HasValue && (RoomWindowRect.Contains(point) || RoomFireplaceRect.Contains(point)))) return;
                if (_open == Hotspot.Window ? BillRect.Contains(point) :
                    (_open.HasValue ? point.x >= Screen.width*.5f : TicketRect.Contains(point))) return;
                Camera cam = Camera.main;
                if (cam == null)
                    return;

                Vector3 wp = cam.ScreenToWorldPoint(Input.mousePosition);
                RaycastHit2D hit = Physics2D.Raycast(new Vector2(wp.x, wp.y), Vector2.zero);
                if (hit.collider != null)
                {
                    HotspotObject hs = hit.collider.GetComponent<HotspotObject>();
                    if (hs != null)
                        HandleHotspotClick(hs);
                }
                else
                {
                    ClosePanel();
                }
            }
        }

        private void OpenPanel(Hotspot hotspot)
        {
            _guestIndex=0;
            _confirmOpen=false;
            _tradeScroll=Vector2.zero;
            _tradeQuantity=1;
            _open = hotspot;
            _windowIntroduction = hotspot == Hotspot.Window && game != null && game.Session != null
                && !game.Session.State.WindowOpened;
            ClearHighlight();
        }

        private void ClosePanel()
        {
            _open = null;
            _windowIntroduction = false;
            ClearHighlight();
        }

        private void ClearHighlight()
        {
            if (_highlighted != null)
            {
                _highlighted.SetHighlighted(false);
                _highlighted = null;
            }
        }

        private void HandleHotspotClick(HotspotObject hs)
        {
            if (_highlighted == hs)
            {
                // 第二次点同一个物件 → 打开面板
                OpenPanel(hs.hotspot);
            }
            else
            {
                ClearHighlight();
                _highlighted = hs;
                hs.SetHighlighted(true);
            }
        }

        private void EnsureStyles()
        {
            if (_stylesReady)
                return;

            _label = new GUIStyle(GUI.skin.label);
            _title = new GUIStyle(GUI.skin.label);
            _button = new GUIStyle(GUI.skin.button);
            _buttonLabel = new GUIStyle(GUI.skin.label);
            _disabledButton = new GUIStyle(GUI.skin.button);
            _disabledLabel = new GUIStyle(GUI.skin.label);
            _box = new GUIStyle(GUI.skin.box);
            _labelSmall = new GUIStyle(GUI.skin.label);

            if (_font != null)
            {
                _label.font = _font;
                _title.font = _font;
                _button.font = _font;
                _buttonLabel.font = _font;
                _disabledButton.font = _font;
                _disabledLabel.font = _font;
                _box.font = _font;
                _labelSmall.font = _font;
            }

            _title.fontSize = 22;
            _label.fontSize = 18;
            _button.fontSize = 17;
            _buttonLabel.fontSize = 16;
            _disabledButton.fontSize = 17;
            _disabledLabel.fontSize = 16;
            _labelSmall.fontSize = 14;
            _label.wordWrap = true;
            _buttonLabel.wordWrap = false;
            _disabledLabel.wordWrap = false;
            _labelSmall.normal.textColor = new Color(0.88f, 0.85f, 0.78f, 1f);
            _buttonLabel.normal.textColor = new Color(0.96f, 0.93f, 0.86f, 1f);
            _disabledLabel.normal.textColor = new Color(0.62f, 0.62f, 0.62f, 1f);
            _disabledButton.normal.textColor = new Color(0.55f, 0.55f, 0.55f, 1f);

            _stylesReady = true;
        }

        private void OnGUI()
        {
            if (game == null || game.Session == null)
                return;

            EnsureStyles();

            // 〔2026-12-12 Codex 改〕先画窗台，再叠告示板和状态。
            if (_open == Hotspot.Window && !_windowIntroduction && _windowView != null)
                DrawWindowView();
            else if (_roomPreview != null)
                GUI.DrawTexture(RoomViewRect, _roomPreview);

            if (showHud)
                DrawHud();

            if (_windowIntroduction)
                DrawWindowIntroduction();
            else if (_open.HasValue)
                DrawPanel(_open.Value);
            else if (showHud)
            {
                DrawTicket();
                DrawRoomFireplaceTarget();
            }

            if (showHud && _bagOpen && !_windowIntroduction)
                DrawBag(game.Session.State);

            if (!string.IsNullOrEmpty(_message))
                GUI.Label(new Rect(24f, Screen.height - 46f, Screen.width - 48f, 30f), _message, _label);
        }

        // ---------- HUD ----------

        // 〔2026-12-12 Codex 改〕房间 HUD 位置沿用参考图，数值直接来自 Core。
        private void DrawHud()
        {
            GameState state = game.Session.State;
            SyncRecentItems(state);
            float scale = Mathf.Clamp(Screen.height / 720f, .55f, 1.25f);
            var frame = new Rect(24f * scale, 20f * scale, 275f * scale, 158f * scale);
            Board(frame);
            var paper = new Rect(frame.x + 19f * scale, frame.y + 20f * scale, frame.width - 38f * scale, frame.height - 39f * scale);
            Fill(paper, new Color32(234, 221, 190, 255));
            GUI.BeginGroup(paper);
            float w = paper.width;
            string[] days = { "", "一", "二", "三", "四", "五", "六", "七", "八", "九", "十" };
            string day = state.Day >= 1 && state.Day < days.Length ? days[state.Day] : state.Day.ToString();
            Write(new Rect(8*scale, 2*scale, w-16*scale, 38*scale), "第 " + day + " 天", Mathf.RoundToInt(29*scale), Ink, false, true);
            Write(new Rect(9*scale, 37*scale, w-18*scale, 15*scale), "D A Y  " + state.Day.ToString("00"), Mathf.RoundToInt(11*scale), Rust);
            Fill(new Rect(8*scale, 57*scale, w-16*scale, 1), new Color32(142, 114, 83, 165));

            int total = game.Session.Config.ActionsPerDay;
            int textSize = Mathf.RoundToInt(13 * scale);
            Write(new Rect(8*scale, 60*scale, 45*scale, 24*scale), "行动", textSize, Ink);
            for (int i = 0; i < total; i++)
            {
                float spacing = 114f * scale / Mathf.Max(1,total);
                var dot = new Rect(52*scale + spacing*i, 69*scale, 8*scale, 8*scale);
                RoundMark(dot, i < state.ActionsRemaining ? Ink : new Color32(162,148,126,180));
            }
            Write(new Rect(w-58*scale, 60*scale, 50*scale, 24*scale),
                state.ActionsRemaining + " / " + total, textSize, Ink, true, true);
            Fill(new Rect(8*scale, 87*scale, w-16*scale, 1), new Color32(142, 114, 83, 125));

            Write(new Rect(8*scale, 91*scale, 43*scale, 23*scale), "体温", textSize, Ink);
            var track = new Rect(52*scale, 100*scale, 110*scale, 7*scale);
            Fill(track, new Color32(109,96,78,110));
            float ratio = Mathf.Clamp01((float)state.BodyTemperature / game.Session.Config.MaxBodyTemperature);
            Color cold = new Color32(116,158,181,255);
            Color warm = new Color32(210,139,74,255);
            Color low = new Color32(174,59,50,255);
            for (int i=0;i<Mathf.CeilToInt(28*ratio);i++)
            {
                float offset=i/28f;
                Fill(new Rect(track.x+track.width*offset,track.y,Mathf.Min(track.width/28f,track.width*(ratio-offset)),track.height),
                    Color.Lerp(cold,ratio<.33f?low:warm,offset));
            }
            Write(new Rect(w-65*scale, 91*scale, 57*scale, 23*scale), UiText.Body(state.BodyTemperature), textSize, Ink, true, true);
            GUI.EndGroup();

            DrawHotbar(state, scale);
        }

        private static float HudScale => Mathf.Clamp(Screen.height / 720f, .55f, 1.25f);

        private static Rect HotbarRect
        {
            get
            {
                float scale=HudScale;
                float width=(HotbarSlotCount*64f+(HotbarSlotCount-1)*8f)*scale, height=64f*scale;
                return new Rect((Screen.width-width)*.5f,Screen.height-height-24f*scale,width,height);
            }
        }

        // 〔2026-12-12 Codex 改〕燃料选中后仍需在壁炉确认，库存和行动扣除交给 Core。
        private void DrawHotbar(GameState state, float scale)
        {
            Rect bar=HotbarRect;
            float size=bar.height, gap=8*scale;
            int textSize=Mathf.RoundToInt(13*scale);
            if (_equippedFuel.HasValue && state.Inventory[_equippedFuel.Value]==0)
                _equippedFuel=null;

            int nextRecent=0;
            for (int i=0;i<HotbarSlotCount;i++)
            {
                var slot=new Rect(bar.x+i*(size+gap),bar.y,size,size);
                ItemId? item=null;
                if (i<FuelSlots.Length) item=FuelSlots[i];
                else
                {
                    while (nextRecent<_recentItems.Count && state.Inventory[_recentItems[nextRecent]]==0)
                        nextRecent++;
                    if (nextRecent<_recentItems.Count)
                        item=_recentItems[nextRecent++];
                }
                int count=item.HasValue ? state.Inventory[item.Value] : 0;
                bool selected=item.HasValue && _equippedFuel==item;
                bool interactive=!_windowIntroduction && item.HasValue && count>0;
                bool hover=!_windowIntroduction && item.HasValue && slot.Contains(Event.current.mousePosition);

                Fill(slot,selected ? new Color32(230,178,103,255)
                    : hover ? new Color32(176,129,81,255) : new Color32(104,77,48,235));
                float border=selected ? 4f : 3f;
                Fill(new Rect(slot.x+border,slot.y+border,size-2*border,size-2*border),new Color32(36,26,24,235));
                if (item.HasValue)
                {
                    var icon=new Rect(slot.x+size*.18f,slot.y+size*.14f,size*.64f,size*.54f);
                    DrawItemIcon(icon, item.Value, count, scale);

                    Write(new Rect(slot.x+3,slot.y+size*.71f,size-6,size*.26f),"×"+count,
                        textSize,new Color32(255,238,210,255),true,true);
                }

                if (interactive && GUI.Button(slot, GUIContent.none, GUIStyle.none))
                {
                    if (i < FuelSlots.Length) _equippedFuel=selected ? null : item;
                    else _bagOpen=!_bagOpen;
                }

                if (hover)
                {
                    var tip=new Rect(slot.center.x-77*scale,slot.y-35*scale,154*scale,28*scale);
                    Fill(tip,new Color32(54,36,26,249));
                    string value=UiText.Item(item.Value)+" ×"+count+(count==0 ? " · 已用完" : selected ? " · 已选中" : "");
                    Write(tip,value,textSize,new Color32(255,239,213,255),true,true);
                }
            }

            if (!_windowIntroduction && PaperButton(BagButtonRect,"背包",true,Ink))
                _bagOpen=!_bagOpen;
        }

        private static Rect BagButtonRect
        {
            get
            {
                Rect bar=HotbarRect;
                return new Rect(bar.xMax+8*HudScale,bar.y+bar.height*.24f,58*HudScale,bar.height*.52f);
            }
        }

        private static Rect BagPanelRect
        {
            get
            {
                Rect bar=HotbarRect;
                float w=270*HudScale,h=193*HudScale;
                return new Rect(bar.center.x-w*.5f,bar.y-h-8*HudScale,w,h);
            }
        }

        private void DrawItemIcon(Rect icon, ItemId item, int count, float scale)
        {
            if (!_itemIcons.TryGetValue(item,out Texture2D art))
            {
                art=item==ItemId.Wood ? _woodIcon
                    : Resources.Load<Texture2D>("T05ItemIcons/"+item.ToString().ToLowerInvariant());
                _itemIcons[item]=art;
            }
            if (art!=null)
            {
                Color old=GUI.color;
                if (count<=0) GUI.color=new Color(1f,1f,1f,.32f);
                GUI.DrawTexture(icon,art,ScaleMode.ScaleToFit,true);
                GUI.color=old;
            }
            else
            {
                Color color=count>0 ? new Color32(217,198,168,255) : new Color32(129,114,98,255);
                string label=item==ItemId.Charcoal ? "◆" : UiText.Item(item);
                Write(icon,label,Mathf.RoundToInt(17*scale),color,true);
            }
        }

        private void DrawBag(GameState state)
        {
            Rect r=BagPanelRect;
            float scale=HudScale;
            Fill(r,new Color32(67,46,31,255));
            Fill(new Rect(r.x+4,r.y+4,r.width-8,r.height-8),new Color32(232,215,182,255));
            Write(new Rect(r.x+13*scale,r.y+7*scale,r.width-48*scale,31*scale),"背包",Mathf.RoundToInt(19*scale),Ink,false,true);
            if (PaperButton(new Rect(r.xMax-38*scale,r.y+10*scale,27*scale,25*scale),"×",true,Rust))
                _bagOpen=false;

            for (int i=0;i<AllItems.Length;i++)
            {
                ItemId item=AllItems[i];
                int count=state.Inventory[item];
                var cell=new Rect(r.x+12*scale+(i%2)*123*scale,r.y+44*scale+(i/2)*34*scale,117*scale,29*scale);
                bool latest=_recentItems.Count>0 && _recentItems[0]==item;
                Fill(cell,latest ? new Color32(211,178,129,255) : new Color32(215,199,169,255));
                Write(new Rect(cell.x+7*scale,cell.y,cell.width-14*scale,cell.height),
                    UiText.Item(item)+" ×"+count,Mathf.RoundToInt(14*scale),Ink,false,latest);
            }
        }

        private static void RoundMark(Rect rect, Color color)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                color, 0, Mathf.Min(rect.width, rect.height) * .5f);
        }

        // ---------- 面板 ----------

        private void DrawPanel(Hotspot hotspot)
        {
            // 简约：去掉深色底框，面板内容直接画在右侧。〔2026-12-12 DSH 改：用户要求删底框〕
            float x = Screen.width * 0.5f;
            float y = 20f;
            float w = Screen.width * 0.48f;

            switch (hotspot)
            {
                case Hotspot.Window:
                    DrawWindowPanel();
                    break;
                case Hotspot.Fireplace:
                    DrawFireplacePanel(x, y, w);
                    break;
                case Hotspot.Tree:
                    DrawTreePanel(x, y, w);
                    break;
                case Hotspot.Bed:
                    DrawBedPanel(x, y, w);
                    break;
            }
        }

        // 〔2026-12-12 Codex 改〕账单只取原稿的边框和空白纸纹，数字由 Core 提供。
        private Texture2D _kit;
        private Texture2D _dialoguePaper;
        private Texture2D _roomPreview;
        private Texture2D _woodIcon;
        private bool _windowIntroduction;
        private ItemId? _equippedFuel;
        private const int HotbarSlotCount = 5;
        private readonly List<ItemId> _recentItems = new List<ItemId>();
        private bool _bagOpen;
        private int[] _previousInventory;
        // 〔2026-12-12 DSH 新建〕一笔成交几件：1 / 3 / 5，3 和 5 吃整批折扣（只有卖东西时生效）。
        private int _tradeQuantity = 1;
        private readonly Dictionary<ItemId, Texture2D> _itemIcons = new Dictionary<ItemId, Texture2D>();
        private static readonly ItemId[] FuelSlots = { ItemId.Wood, ItemId.Charcoal };
        private Texture2D _visitorBoard;
        private Texture2D _windowView;
        private Texture2D _windowForeground;
        private readonly Dictionary<GuestId, Texture2D> _portraits = new Dictionary<GuestId, Texture2D>();
        private int _guestIndex;
        private bool _confirmOpen;
        private Vector2 _tradeScroll;
        private string _windowReceipt;
        private float _receiptUntil;
        private static readonly Color Ink = new Color32(66, 39, 29, 255);
        private static readonly Color Rust = new Color32(143, 54, 37, 255);
        private static readonly Color Pine = new Color32(44, 89, 78, 255);

        private Rect RoomViewRect
        {
            get
            {
                if (_roomPreview == null) return new Rect(0, 0, Screen.width, Screen.height);
                float scale = Mathf.Max((float)Screen.width / _roomPreview.width, (float)Screen.height / _roomPreview.height);
                float w = _roomPreview.width * scale, h = _roomPreview.height * scale;
                return new Rect((Screen.width-w)*.5f, (Screen.height-h)*.5f, w, h);
            }
        }

        private Rect RoomWindowRect
        {
            get
            {
                Rect room=RoomViewRect;
                return new Rect(room.x+room.width*.354f,room.y+room.height*.132f,room.width*.106f,room.height*.205f);
            }
        }

        private Rect RoomFireplaceRect
        {
            get
            {
                Rect room=RoomViewRect;
                return new Rect(room.x+room.width*.526f,room.y+room.height*.172f,room.width*.137f,room.height*.275f);
            }
        }

        private void DrawRoomFireplaceTarget()
        {
            if (_roomPreview == null) return;

            Rect target=RoomFireplaceRect;
            if (_equippedFuel.HasValue)
            {
                bool hover=target.Contains(Event.current.mousePosition);
                var label=new Rect(target.center.x-72,target.yMax-30,144,29);
                Fill(label,hover ? new Color32(112,67,40,252) : new Color32(54,36,26,236));
                Write(label,"壁炉 · 添"+UiText.Item(_equippedFuel.Value),14,new Color32(255,237,205,255),true,true);
            }
            if (GUI.Button(target,GUIContent.none,GUIStyle.none))
                OpenPanel(Hotspot.Fireplace);
        }

        private Rect TicketRect
        {
            get
            {
                Rect window=RoomWindowRect;
                float d=Mathf.Clamp(Screen.height*.061f,31,54);
                return new Rect(window.xMax-d*.76f,Mathf.Max(16,window.y-d*.3f),d,d);
            }
        }
        private Rect BillRect
        {
            get
            {
                float w = Mathf.Min(410, Screen.width * .36f);
                return new Rect(Screen.width - w - 14, 86, w, Mathf.Min(512, Screen.height - 142));
            }
        }

        private void Patch(Rect rect, float x, float y, float w, float h)
        {
            if (_kit == null) return;
            GUI.DrawTextureWithTexCoords(rect, _kit,
                new Rect(x / 1535f, 1 - (y+h) / 1536f, w / 1535f, h / 1536f));
        }

        private void Board(Rect r)
        {
            if (_visitorBoard == null)
            {
                Fill(r, new Color32(241, 224, 192, 255));
                return;
            }

            GUI.DrawTexture(r, _visitorBoard, ScaleMode.StretchToFill, true);
        }

        private static void Fill(Rect r, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void Write(Rect r, string text, int size, Color ink, bool center=false, bool bold=false)
        {
            var style = new GUIStyle(_label);
            style.fontSize = size;
            style.alignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            style.normal.textColor = ink;
            style.hover.textColor = ink;
            GUI.Label(r,text,style);
        }

        // 〔2026-12-12 Codex 改〕感叹号跟随房间窗框，点窗或提示都先进入来客对话。
        private void DrawTicket()
        {
            Rect badge = TicketRect;
            if (!game.Session.State.WindowOpened)
            {
                var halo = new Rect(badge.x-9,badge.y-9,badge.width+18,badge.height+18);
                float pulse = .12f+.055f*Mathf.Sin(Time.unscaledTime*3f);
                RoundMark(halo,new Color(1f,.24f,.12f,pulse));
                RoundMark(badge,new Color32(246,186,144,255));
                RoundMark(new Rect(badge.x+2,badge.y+2,badge.width-4,badge.height-4),new Color32(177,55,42,255));
                Write(badge,"!",Mathf.RoundToInt(badge.height*.59f),new Color32(255,237,205,255),true,true);
            }

            bool badgeClicked = GUI.Button(badge, GUIContent.none, GUIStyle.none);
            bool windowClicked = GUI.Button(RoomWindowRect, GUIContent.none, GUIStyle.none);
            if (badgeClicked || windowClicked)
                OpenPanel(Hotspot.Window);
        }

        private void DrawWindowIntroduction()
        {
            var command = new OpenWindowCommand();
            CheckResult check = game.Check(command);
            Fill(new Rect(0,0,Screen.width,Screen.height),new Color(0f,0f,0f,.48f));
            float width = Mathf.Min(790f, Mathf.Min(Screen.width*.86f,Screen.height*1.38f));
            var panel = new Rect((Screen.width-width)*.5f,(Screen.height-width*.505f)*.5f,width,width*.505f);
            if (_dialoguePaper != null)
                GUI.DrawTexture(panel,_dialoguePaper,ScaleMode.StretchToFill,true);
            else
                Board(panel);

            GUI.BeginGroup(panel);
            float content=panel.width*.72f, left=(panel.width-content)*.5f;
            float size=Mathf.Clamp(panel.width/760f,.57f,1.12f);
            Write(new Rect(left,panel.height*.21f,content,46*size),"今日来客",Mathf.RoundToInt(31*size),Ink,true,true);
            Write(new Rect(left,panel.height*.39f,content,42*size),GuestNames(check.Preview.Visitors),
                Mathf.RoundToInt(24*size),Pine,true,true);
            string detail = check.Ok
                ? (check.CostsAction ? "开窗消耗 1 次行动" : "开窗不消耗行动")
                : check.ReasonKey == "window.tutorial" ? "烹饪 2 次或用掉 6 次行动后可开窗" : UiText.Reason(check.ReasonKey);
            Write(new Rect(left,panel.height*.54f,content,33*size),detail,Mathf.RoundToInt(17*size),Ink,true);
            float bw=126*size, by=panel.height*.69f, bh=37*size;
            if (PaperButton(new Rect(panel.width*.5f-bw-7*size,by,bw,bh),"先不打开",true,Ink))
                ClosePanel();
            if (PaperButton(new Rect(panel.width*.5f+7*size,by,bw,bh),"打开窗户",check.Ok,Rust))
            {
                var result=game.Execute(command);
                if (result.Check.Ok) _windowIntroduction=false;
            }
            GUI.EndGroup();
        }

        private bool PaperButton(Rect r, string text, bool enabled, Color color)
        {
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            Fill(r, enabled ? color : new Color32(149,128,105,255));
            Fill(new Rect(r.x+1,r.y+1,r.width-2,r.height-2),
                hover ? new Color32(255,235,185,255) : new Color32(236,213,176,255));
            Write(r,text,15,enabled ? color : Ink,true,true);
            return enabled && GUI.Button(r,GUIContent.none,GUIStyle.none);
        }

        // 〔2026-12-12 Codex 改〕雪景、窗外客人和室内窗台依次叠放。
        private void DrawWindowView()
        {
            float scale = Mathf.Max((float)Screen.width / _windowView.width, (float)Screen.height / _windowView.height);
            float width = _windowView.width * scale;
            float height = _windowView.height * scale;
            var view = new Rect((Screen.width - width) * .5f, Screen.height - height, width, height);
            GUI.DrawTexture(view, _windowView);

            GameState state = game.Session.State;
            if (_windowForeground == null)
                return;

            DrawWindowSnow(view, false);
            if (!state.WindowOpened || state.TodayVisitors.Count == 0)
            {
                DrawWindowSnow(view, true);
                GUI.DrawTexture(view, _windowForeground, ScaleMode.StretchToFill, true);
                return;
            }

            GuestId id = state.TodayVisitors[Mathf.Clamp(_guestIndex, 0, state.TodayVisitors.Count - 1)];
            if (!_portraits.TryGetValue(id, out Texture2D portrait))
            {
                string name = id.ToString().ToLowerInvariant();
                portrait = Resources.Load<Texture2D>("T05Visitors/window_" + name)
                    ?? Resources.Load<Texture2D>("T05Visitors/guest_" + name);
                _portraits[id] = portrait;
            }

            if (portrait != null)
            {
                bool hasHalfBody = portrait.name.StartsWith("window_", StringComparison.Ordinal);
                float portraitHeight = height * (hasHalfBody ? .62f : .444f);
                float footLine = hasHalfBody ? .923f : .93f;
                float portraitWidth = portraitHeight * portrait.width / portrait.height;
                var position = new Rect(view.x + width * .48f - portraitWidth * .5f,
                    view.y + height * footLine - portraitHeight, portraitWidth, portraitHeight);

                Color previousColor = GUI.color;
                GUI.color = new Color(.91f, .94f, 1f);
                GUI.DrawTexture(position, portrait, ScaleMode.ScaleToFit, true);
                GUI.color = previousColor;
            }

            DrawWindowSnow(view, true);
            GUI.DrawTexture(view, _windowForeground, ScaleMode.StretchToFill, true);
        }

        // 〔2026-12-12 Codex 改〕远雪在客人身后，近雪从客人前方掠过，窗框遮住两层。
        private static void DrawWindowSnow(Rect view, bool near)
        {
            if (Event.current.type != EventType.Repaint)
                return;

            float time = Time.unscaledTime;
            float speed = near ? .33f : .13f;
            int count = near ? 14 : 22;
            for (int i = 0; i < count; i++)
            {
                float phase = i * .618034f + (near ? .17f : 0f);
                float x = Mathf.Repeat(phase + time * speed * .42f, 1f);
                float y = Mathf.Repeat(i * .414214f + time * speed, 1f);
                float radius = view.height * (near ? .0028f : .0015f) * (1 + (i % 3) * .36f);
                float opacity = near ? .57f : .35f;
                var flake = new Rect(view.x + view.width * (.252f + .46f * x),
                    view.y + view.height * (.29f + .63f * y), radius * 2, radius * 2);
                GUI.DrawTexture(flake, Texture2D.whiteTexture, ScaleMode.StretchToFill, true,
                    0f, new Color(.86f, .92f, 1f, opacity), 0f, radius);
            }
        }

        private void DrawWindowPanel()
        {
            GameState s = game.Session.State;
            Rect r = BillRect;
            Board(r);
            GUI.BeginGroup(r);
            float x = r.width*.12f, w = r.width-2*x;
            Write(new Rect(x,r.height*.063f,w-25,29),"第 " + s.Day + " 天   ·   来 客 簿",18,new Color32(255,242,208,255),true,true);
            if (PaperButton(new Rect(r.width - 68, r.height * .076f, 29, 25), "×", true, Rust)) ClosePanel();
            float top = 96;
            var open = new OpenWindowCommand();
            CheckResult check = game.Check(open);
            int count = s.TodayVisitors.Count;
            float height = Mathf.Max(65,r.height-top-60);
            GuestDef guest = null;
            if (s.WindowOpened && count>0)
            {
                _guestIndex = Mathf.Clamp(_guestIndex,0,count-1);
                guest = FindGuest(s.TodayVisitors[_guestIndex]);
            }
            float contentH = guest==null ? 210 : 198+47*(guest.Sells.Count+guest.Buys.Count);
            _tradeScroll = GUI.BeginScrollView(new Rect(x, top, w + 19, height), _tradeScroll,
                new Rect(0, 0, w, contentH), false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            if (!s.WindowOpened)
            {
                Write(new Rect(0,5,w,28),"今日预计来客",18,Ink,false,true);
                Write(new Rect(0,37,w,45),GuestNames(check.Preview.Visitors),20,Pine,false,true);
                Fill(new Rect(0,88,w,1),new Color(0.45f,.26f,.14f,.45f));
                string reason = check.ReasonKey == "window.tutorial"
                    ? "首日烹饪 2 次或用掉 6 次行动后可开窗"
                    : UiText.Reason(check.ReasonKey);
                Write(new Rect(0,94,w,53),check.Ok ? PreviewText(s,check.Preview,true) : reason,15,Ink);
                string cost = check.CostsAction ? "行动 −1" : "免费";
                if (PaperButton(new Rect(0,153,w,39), check.Ok ?
                    (_confirmOpen ? "确认开窗" : "打开窗户") + "   ·   " + cost : "暂未解锁",check.Ok,Rust))
                {
                    if (_confirmOpen) { ExecuteReceipt(open,"开窗"); _confirmOpen=false; }
                    else _confirmOpen=true;
                }
            }
            else if (guest==null) Write(new Rect(0,10,w,45),"今天没有客人进门。",17,Ink);
            else
            {
                float tab=w/count;
                for(int i=0;i<count;i++)
                {
                    var def=FindGuest(s.TodayVisitors[i]);
                    if (PaperButton(new Rect(tab*i,0,tab-3,32),def.Name,true,i==_guestIndex?Rust:Pine))
                    { _guestIndex=i; _tradeScroll=Vector2.zero; }
                }
                Write(new Rect(0,37,w,25),guest.Name+"   "+UiText.Hearts(s.Affinity[guest.Id]),16,Rust,false,true);
                int fee = game.Session.HeatingFee(guest.Id, s.RoomTemperature);
                int gap = Mathf.Max(0, guest.RequiredTemperature - s.RoomTemperature);
                string warmth = gap > 0 ? "离取暖需求差 " + gap + "° · 不付取暖费"
                    : "室温 " + s.RoomTemperature + "° · 取暖费 " + fee + " 冰晶";
                Write(new Rect(0,63,w,26), warmth, 14, gap > 0 ? Rust : Pine);
                // 〔2026-12-12 DSH 改〕客人的钱包和首访标记：钱包扣完就买不动了，交易自然结束。
                Write(new Rect(0,90,w,21),"钱包 "+game.Session.GuestBudgetRemaining(guest.Id)+"/"+game.Session.GuestBudget(guest.Id)
                    +" 冰晶"+(game.Session.IsFirstVisit(guest.Id)?"    首访进价 −"+game.Session.Config.FirstVisitDiscount+"%":""),13,Ink);
                DrawQuantityRow(w,112);
                float y=147;
                DrawOffers(guest.Id,guest.Sells,true,w,ref y);
                DrawOffers(guest.Id,guest.Buys,false,w,ref y);
            }
            GUI.EndScrollView();
            if (!string.IsNullOrEmpty(_windowReceipt) && Time.unscaledTime < _receiptUntil)
                Write(new Rect(x, r.height - 61, w, 26), _windowReceipt, 14, Pine, false, true);
            GUI.EndGroup();
        }

        /// <summary>
        /// 一笔几件：1 / 3 / 5，按钮上直接写整批折扣。
        /// 〔2026-12-12 DSH 新建〕只有卖东西给客人时生效；买货仍是每样每访 2 件。
        /// </summary>
        private void DrawQuantityRow(float w,float y)
        {
            int[] quantities={1,3,5};
            float gap=4f;
            float bw=(w-gap*2)/3f;
            for(int i=0;i<quantities.Length;i++)
            {
                int q=quantities[i];
                int discount=game.Session.BatchDiscountPercent(q);
                string label="卖 ×"+q+(discount>0?"  −"+discount+"%":"");
                if(PaperButton(new Rect((bw+gap)*i,y,bw,30),label,true,_tradeQuantity==q?Rust:Pine))
                    _tradeQuantity=q;
            }
        }

        private void DrawOffers(GuestId id,IReadOnlyList<TradePrice> offers,bool buy,float w,ref float y)
        {
            if (offers.Count == 0)
                return;

            Fill(new Rect(0, y, w, 1), new Color32(164, 126, 89, 130));
            Write(new Rect(0, y + 2, w, 22), buy ? "来客出售" : "来客收购", 13, Rust, false, true);
            y += 24;

            foreach (var offer in offers)
            {
                // 〔2026-12-12 DSH 改〕买入恒为 1 件（每样每访 2 件上限），卖出按选中的数量凑整批。
                int quantity=buy?1:_tradeQuantity;
                var cmd=new TradeCommand(id,offer.Item,buy,quantity);
                var check=game.Check(cmd);
                string name=UiText.Item(offer.Item);
                int owned = game.Session.State.Inventory[offer.Item];
                int bought;
                game.Session.State.Purchases.TryGetValue((id,offer.Item),out bought);
                string delta=check.Preview.CrystalChange.ToString("+0;-0;0");
                string stock = buy
                    ? "  余 " + Mathf.Max(0, game.Session.Config.BuyLimitPerItem - bought) + " 件"
                    : "  持有 " + owned + " 件";
                int unit = game.Session.UnitCrystals(id,offer.Item,buy);
                Write(new Rect(0,y,w-79,21),name+stock+"  ·  "+unit+" 冰晶",15,Ink,false,true);
                Write(new Rect(0,y+19,w-75,23),check.Ok?
                    "冰晶 "+delta+(quantity>1?"  ·  "+quantity+" 件整批":"  ·  不耗行动"):
                    UiText.Reason(check.ReasonKey),13,check.Ok?Pine:Rust);
                string verb=buy?"买入":"卖出";
                if (PaperButton(new Rect(w-68,y+3,67,34),verb,check.Ok,buy?Rust:Pine))
                {
                    var result = game.Execute(cmd);
                    _windowReceipt = result.Check.Ok ? verb + name + " · 冰晶 " + delta : UiText.Reason(result.Check.ReasonKey);
                    _receiptUntil = Time.unscaledTime + 4f;
                }
                y+=47;
            }
        }

        private void ExecuteReceipt(IGameCommand cmd,string name)
        {
            var result=game.Execute(cmd);
            _message=result.Check.Ok?name+"成功":UiText.Reason(result.Check.ReasonKey);
        }

        private void DrawFireplacePanel(float x, float y, float w)
        {
            GameState s = game.Session.State;
            Fill(new Rect(x-12,y-8,w+13,Screen.height-y-100),new Color32(30,20,16,221));
            GUI.Label(new Rect(x, y, w, 30f), "壁炉", _title);
            y += 36f;

            GUI.Label(new Rect(x, y, w, 26f), "火 " + s.Fire + "    室温 " + s.RoomTemperature + "°", _label);
            y += 32f;

            if (_equippedFuel.HasValue)
            {
                ItemId fuel=_equippedFuel.Value;
                string name=UiText.Item(fuel);
                var selectedCommand=new DayCommand(DayAction.Fuel,fuel);
                y=DrawCommandRow(x,y,w,"添加已选"+name,selectedCommand);
            }
            else
            {
                y=DrawCommandRow(x,y,w,"添木头",new DayCommand(DayAction.Fuel,ItemId.Wood));
                y=DrawCommandRow(x,y,w,"添木炭",new DayCommand(DayAction.Fuel,ItemId.Charcoal));
            }

            y += 8f;
            GUI.Label(new Rect(x, y, w, 26f), "烤 / 煮（要壁炉等级够）", _label);
            y += 30f;

            y = DrawCommandRow(x, y, w, "烤果子", new DayCommand(DayAction.Cook, ItemId.Fruit));
            y = DrawCommandRow(x, y, w, "烤坚果", new DayCommand(DayAction.Cook, ItemId.Nut));
            y = DrawCommandRow(x, y, w, "烤蘑菇", new DayCommand(DayAction.Cook, ItemId.Mushroom));
            y = DrawCommandRow(x, y, w, "烤鱼", new DayCommand(DayAction.Cook, ItemId.Fish));
            y = DrawCommandRow(x, y, w, "烤肉", new DayCommand(DayAction.Cook, ItemId.Meat));
            y = DrawCommandRow(x, y, w, "煮茶", new DayCommand(DayAction.Cook, ItemId.Tea));

            y += 8f;
            GUI.Label(new Rect(x, y, w, 26f), "生吃（不花行动）", _label);
            y += 30f;
            y = DrawCommandRow(x, y, w, "生吃果子", new DayCommand(DayAction.EatRaw, ItemId.Fruit));
        }

        private void DrawTreePanel(float x, float y, float w)
        {
            GUI.Label(new Rect(x, y, w, 30f), "树", _title);
            y += 36f;

            y = DrawCommandRow(x, y, w, "摇树", new DayCommand(DayAction.Shake));
            y = DrawCommandRow(x, y, w, "摇小树苗", new DayCommand(DayAction.ShakeSapling));
        }

        private void DrawBedPanel(float x, float y, float w)
        {
            GUI.Label(new Rect(x, y, w, 30f), "床", _title);
            y += 36f;

            CheckResult check = game.Check(new SleepCommand());
            DrawCommandButton(new Rect(x, y, w, 54f), "睡下", new SleepCommand(), check);
            y += 66f;

            if (check.Preview.Night != null)
            {
                NightPreview night = check.Preview.Night;
                GUI.Label(new Rect(x, y, w, 26f), "今夜：室温降 " + night.Loss + "°，明早室温 " +
                    night.MorningRoomTemperature + "°", _label);
                y += 28f;
                GUI.Label(new Rect(x, y, w, 26f), "明早体温 " + UiText.Body(night.MorningBodyTemperature) +
                    "（" + (night.BodyChange >= 0 ? "+" : "") + (night.BodyChange / 10f).ToString("0.0") + "）", _label);
                y += 28f;
                if (night.Ending != Ending.None)
                {
                    GUI.Label(new Rect(x, y, w, 26f), "结局：" + UiText.EndingName(night.Ending), _title);
                    y += 28f;
                }
            }
        }

        // ---------- 通用按钮 ----------

        private float DrawCommandRow(float x, float y, float w, string label, IGameCommand command)
        {
            CheckResult check = game.Check(command);
            DrawCommandButton(new Rect(x, y, w, 54f), label, command, check);
            return y + 60f;
        }

        /// <summary>
        /// 画一个按钮：第一行「名字 + ⏳1 / 免费」，第二行是这一步做完后的落点；
        /// 不能点时第二行换成原因。返回是否点了。
        /// </summary>
        private bool DrawCommandButton(Rect rect, string label, IGameCommand command, CheckResult check, bool compact = false)
        {
            GameState s = game.Session.State;
            string cost = check.CostsAction ? "⏳1" : "免费";
            string head = label + "   " + cost;

            if (!check.Ok)
            {
                GUI.Box(rect, string.Empty, _box);
                GUI.Label(new Rect(rect.x + 10f, rect.y + 4f, rect.width - 20f, 24f), head, _disabledLabel);
                GUI.Label(new Rect(rect.x + 10f, rect.y + 28f, rect.width - 20f, 24f),
                    UiText.Reason(check.ReasonKey), _disabledLabel);
                return false;
            }

            bool clicked = GUI.Button(rect, string.Empty, _button);
            GUI.Label(new Rect(rect.x + 10f, rect.y + 4f, rect.width - 20f, 24f), head, _buttonLabel);
            GUI.Label(new Rect(rect.x + 10f, rect.y + 28f, rect.width - 20f, 24f),
                PreviewText(s, check.Preview, compact), _buttonLabel);

            if (clicked)
            {
                ExecResult result = game.Execute(command);
                _message = result.Check.Ok ? "做了：" + label : UiText.Reason(result.Check.ReasonKey);
                return true;
            }

            return false;
        }

        /// <summary>
        /// 落点预览。compact=true 时只显示真正会变的项——交易按钮只有 200px 宽，
        /// 全写会被截断。〔2026-12-12 DSH 改：交易行原先把四项全拼在一行，右侧被切掉〕
        /// </summary>
        private string PreviewText(GameState now, Preview preview, bool compact = false)
        {
            if (compact)
            {
                string changed = string.Empty;
                if (preview.CrystalChange != 0)
                    changed += "冰晶 " + (preview.CrystalChange > 0 ? "+" : "") + preview.CrystalChange + "  ";
                if (preview.Fire != now.Fire)
                    changed += "火 " + preview.Fire + "  ";
                if (preview.RoomTemperature != now.RoomTemperature)
                    changed += "室温 " + preview.RoomTemperature + "°  ";
                if (preview.BodyTemperature != now.BodyTemperature)
                    changed += "体温 " + UiText.Body(preview.BodyTemperature);
                return changed.Length > 0 ? changed.TrimEnd() : "无变化";
            }

            string text = "火 " + now.Fire + "→" + preview.Fire +
                "   室温 " + now.RoomTemperature + "→" + preview.RoomTemperature +
                "   体温 " + UiText.Body(now.BodyTemperature) + "→" + UiText.Body(preview.BodyTemperature);

            if (preview.CrystalChange != 0)
                text += "   冰晶 " + (preview.CrystalChange > 0 ? "+" : "") + preview.CrystalChange;

            return text;
        }

        private string GuestNames(IReadOnlyList<GuestId> ids)
        {
            if (ids == null)
                return string.Empty;

            string text = string.Empty;
            for (int i = 0; i < ids.Count; i++)
            {
                GuestDef def = FindGuest(ids[i]);
                if (def == null)
                    continue;
                if (text.Length > 0)
                    text += "、";
                text += def.Name;
            }
            return text;
        }

        private GuestDef FindGuest(GuestId id)
        {
            IReadOnlyList<GuestDef> guests = game.Session.Config.Guests;
            for (int i = 0; i < guests.Count; i++)
                if (guests[i].Id == id)
                    return guests[i];
            return null;
        }
    }
}
