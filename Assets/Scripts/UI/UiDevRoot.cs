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
            _open = hotspot;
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

            if (showHud)
                DrawHud();

            if (_open.HasValue)
                DrawPanel(_open.Value);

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
                    DrawWindowPanel(x, y, w);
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

        private void DrawWindowPanel(float x, float y, float w)
        {
            GameState s = game.Session.State;
            GUI.Label(new Rect(x, y, w, 30f), "窗口", _title);
            y += 38f;

            // 开窗按钮：一直显示「现在开窗会来……」，第一天锁着也能预览。
            CheckResult openCheck = game.Check(new OpenWindowCommand());
            string who = GuestNames(openCheck.Preview.Visitors);
            GUI.Label(new Rect(x, y, w, 26f), "现在开窗会来：" + (who.Length > 0 ? who : "（还没有）"), _label);
            y += 32f;

            DrawCommandButton(new Rect(x, y, w, 54f), "开窗", new OpenWindowCommand(), openCheck);
            y += 66f;

            if (!s.WindowOpened)
            {
                GUI.Label(new Rect(x, y, w, 26f), "窗还关着。开了窗才能交易。", _label);
                return;
            }

            if (s.TodayVisitors.Count == 0)
            {
                GUI.Label(new Rect(x, y, w, 26f), "今天没有客人进门。", _label);
                return;
            }

            for (int i = 0; i < s.TodayVisitors.Count; i++)
            {
                GuestId id = s.TodayVisitors[i];
                GuestDef def = FindGuest(id);
                if (def == null)
                    continue;

                GUI.Label(new Rect(x, y, w, 28f), def.Name + "  " + UiText.Hearts(s.Affinity[id]) +
                    "    要 " + def.RequiredTemperature + "°", _title);
                y += 32f;

                int fee = game.Session.HeatingFee(id, s.RoomTemperature);
                GUI.Label(new Rect(x, y, w, 26f), "取暖费（按现在的室温）" + fee + " 冰晶", _label);
                y += 32f;

                y = DrawTradeRow(x, y, w, id, def.Sells, true);
                y = DrawTradeRow(x, y, w, id, def.Buys, false);
                y += 12f;
            }
        }

        private float DrawTradeRow(float x, float y, float w, GuestId id, IReadOnlyList<TradePrice> offers, bool buying)
        {
            GameState s = game.Session.State;
            GUI.Label(new Rect(x, y, w, 26f), buying ? "他卖（点一下买）：" : "他收（点一下卖）：", _label);
            y += 30f;

            if (offers.Count == 0)
            {
                GUI.Label(new Rect(x, y, w, 26f), buying ? "（这位不卖东西）" : "（这位不收东西）", _label);
                return y + 32f;
            }

            int count = offers.Count;
            float gap = 8f;
            float buttonWidth = (w - gap * (count - 1)) / count;
            float cx = x;

            for (int i = 0; i < count; i++)
            {
                ItemId item = offers[i].Item;
                TradeCommand command = new TradeCommand(id, item, buying);
                CheckResult check = game.Check(command);

                int bought;
                s.Purchases.TryGetValue((id, item), out bought);

                string label = (buying ? "买 " : "卖 ") + UiText.Item(item) + " " + check.Preview.CrystalChange;
                if (buying)
                    label += "（" + bought + "/2）";

                DrawCommandButton(new Rect(cx, y, buttonWidth, 54f), label, command, check, compact: true);
                cx += buttonWidth + gap;
            }

            return y + 62f;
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
