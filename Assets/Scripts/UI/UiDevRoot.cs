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

            _kit = Resources.Load<Texture2D>("T05UiKit");
            _visitorBoard = Resources.Load<Texture2D>("T05VisitorBoard");
            _windowView = Resources.Load<Texture2D>("T05WindowView");
            _windowForeground = Resources.Load<Texture2D>("T05WindowForeground");
            _font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 18);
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
            // 状态变了什么都不用做，OnGUI 每帧重画。
        }

        private void Update()
        {
            // 快捷键保留（GDD 3.1），但主要交互改成点物件。
            if (Input.GetKeyDown(KeyCode.Alpha1)) OpenPanel(Hotspot.Window);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) OpenPanel(Hotspot.Fireplace);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) OpenPanel(Hotspot.Tree);
            else if (Input.GetKeyDown(KeyCode.Alpha4)) OpenPanel(Hotspot.Bed);
            else if (Input.GetKeyDown(KeyCode.Alpha5)) ClosePanel();
            else if (Input.GetKeyDown(KeyCode.Escape)) ClosePanel();

            // 点场景物件：点一下高亮，再点同一个打开面板。〔2026-12-12 DSH 改〕
            if (Input.GetMouseButtonDown(0))
            {
                var point = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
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
            ClearHighlight();
        }

        private void ClosePanel()
        {
            _open = null;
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
            if (_open == Hotspot.Window && _windowView != null)
                DrawWindowView();

            if (showHud)
                DrawHud();

            if (_open.HasValue)
                DrawPanel(_open.Value);
            else if (showHud) DrawTicket();

            if (!string.IsNullOrEmpty(_message))
                GUI.Label(new Rect(24f, Screen.height - 46f, Screen.width - 48f, 30f), _message, _label);
        }

        // ---------- HUD ----------

        private void DrawHud()
        {
            GameState s = game.Session.State;

            // 简约版：右上角三行小字，无底框。〔2026-12-12 DSH 改：用户要求删掉深色底框、整体缩小〕
            float x = Screen.width - 300f;
            float y = 18f;
            string day = "第 " + s.Day + " 天    行动 " + s.ActionsRemaining + "/" + game.Session.Config.ActionsPerDay;
            string body = "体温 " + UiText.Body(s.BodyTemperature) + "    室温 " + s.RoomTemperature + "°    火 " + s.Fire;
            string crys = "冰晶 " + s.Crystals;
            GUI.Label(new Rect(x, y, 284f, 22f), day, _labelSmall);
            GUI.Label(new Rect(x, y + 22f, 284f, 22f), body, _labelSmall);
            GUI.Label(new Rect(x, y + 44f, 284f, 22f), crys, _labelSmall);

            // 背包：底部一行小字
            string bag = string.Empty;
            for (int i = 0; i < AllItems.Length; i++)
            {
                if (i > 0) bag += "   ";
                bag += UiText.Item(AllItems[i]) + " " + s.Inventory[AllItems[i]];
            }
            GUI.Label(new Rect(20f, Screen.height - 30f, Screen.width - 40f, 22f), bag, _labelSmall);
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
        private Texture2D _visitorBoard;
        private Texture2D _windowView;
        private Texture2D _windowForeground;
        private readonly Dictionary<GuestId, Texture2D> _portraits = new Dictionary<GuestId, Texture2D>();
        private int _guestIndex;
        private bool _confirmOpen;
        private Vector2 _tradeScroll;
        // 〔2026-12-12 DSH 改〕一笔成交几件：1 / 3 / 5，3 和 5 吃整批折扣。
        private int _tradeQuantity = 1;
        private static readonly Color Ink = new Color32(66, 39, 29, 255);
        private static readonly Color Rust = new Color32(143, 54, 37, 255);
        private static readonly Color Pine = new Color32(44, 89, 78, 255);

        private Rect TicketRect => new Rect(Screen.width - 94, 91, 76, 70);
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
            GUI.Label(r,text,style);
        }

        private void DrawTicket()
        {
            Rect r = TicketRect;
            if (r.Contains(Event.current.mousePosition)) r.y -= 2;
            Board(r);
            for (int i=0; i<3; i++)
            {
                Fill(new Rect(r.x+15,r.y+19+i*8,3,3),Ink);
                Fill(new Rect(r.x+22,r.y+19+i*8,30-i*4,2),Ink);
            }
            Write(new Rect(r.x,r.y+38,76,20),"来客",13,Rust,true,true);
            if (GUI.Button(TicketRect, GUIContent.none, GUIStyle.none)) OpenPanel(Hotspot.Window);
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
            if (!state.WindowOpened || state.TodayVisitors.Count == 0 || _windowForeground == null)
                return;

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
                GUI.DrawTexture(view, _windowForeground, ScaleMode.StretchToFill, true);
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
            float contentH = guest==null ? 210 : 164+44*(guest.Sells.Count+guest.Buys.Count);
            _tradeScroll = GUI.BeginScrollView(new Rect(x,top,w+14,height), _tradeScroll, new Rect(0,0,w,contentH));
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
                Write(new Rect(0,63,w,26),"需要 "+guest.RequiredTemperature+"°    取暖费 "+game.Session.HeatingFee(guest.Id,s.RoomTemperature)+" 冰晶",15,Ink);
                // 〔2026-12-12 DSH 改〕客人的钱包和首访标记：预算扣完就买不动了。
                Write(new Rect(0,86,w,22),"钱包 "+game.Session.GuestBudgetRemaining(guest.Id)+"/"+game.Session.GuestBudget(guest.Id)
                    +" 冰晶"+(game.Session.IsFirstVisit(guest.Id)?"    首访进价 −"+game.Session.Config.FirstVisitDiscount+"%":""),13,Ink);
                DrawQuantityRow(w,113);
                float y=150;
                DrawOffers(guest.Id,guest.Sells,true,w,ref y);
                DrawOffers(guest.Id,guest.Buys,false,w,ref y);
            }
            GUI.EndScrollView();
            GUI.EndGroup();
        }

        /// <summary>一笔几件：1 / 3 / 5。3 和 5 的按钮上直接写折扣。〔2026-12-12 DSH 新建〕</summary>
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
            int quantity=buy?1:_tradeQuantity;
            foreach (var offer in offers)
            {
                var cmd=new TradeCommand(id,offer.Item,buy,quantity);
                var check=game.Check(cmd);
                string name=UiText.Item(offer.Item);
                int bought;
                game.Session.State.Purchases.TryGetValue((id,offer.Item),out bought);
                int limit=buy?game.Session.Config.BuyLimitPerItem:game.Session.Config.SellLimitPerItem;
                int unit=game.Session.UnitCrystals(id,offer.Item,buy);
                string delta=check.Preview.CrystalChange.ToString("+0;-0;0");
                Write(new Rect(0,y,w-79,21),name+"  "+unit+" 冰晶  已 "+bought+"/"+limit,15,Ink,false,true);
                Write(new Rect(0,y+19,w-75,23),check.Ok?
                    "冰晶 "+delta+"  ·  "+(quantity>1?quantity+" 件整批  ·  不耗行动":"不耗行动"):
                    UiText.Reason(check.ReasonKey),13,check.Ok?Pine:Rust);
                string verb=buy?"买入":"卖出";
                if(PaperButton(new Rect(w-68,y+3,67,34),verb,check.Ok,buy?Rust:Pine))
                    ExecuteReceipt(cmd,verb+name);
                y+=44;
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
            GUI.Label(new Rect(x, y, w, 30f), "壁炉", _title);
            y += 36f;

            GUI.Label(new Rect(x, y, w, 26f), "火 " + s.Fire + "    室温 " + s.RoomTemperature + "°", _label);
            y += 32f;

            y = DrawCommandRow(x, y, w, "添木头", new DayCommand(DayAction.Fuel, ItemId.Wood));
            y = DrawCommandRow(x, y, w, "添木炭", new DayCommand(DayAction.Fuel, ItemId.Charcoal));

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
