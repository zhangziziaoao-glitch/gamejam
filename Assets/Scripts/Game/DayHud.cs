using System.Collections.Generic;
using GameJam.Core;
using UnityEngine;

namespace GameJam.Game
{
    /// <summary>
    /// 〔2026-12-12 Claude 新建〕一天的循环看得见（docs/design/PLAY_FEEL.md 第 2 节）。原来 Main 里只有调试滑块，玩家不知道今天该干嘛、做了有什么用。
    ///   - 左上木牌：第几天 + 8 根火柴（= 8 次行动）。用掉一根，那根「呲」地烧一下变成黑的。
    ///   - 木牌下面：体温、炉火、冰晶。数字滚着变，变的时候冒「+3」（变暖橙色、变冷蓝色）。
    ///   - 左边竖着一支温度计：水银跟室温走；5 位特殊客人的头像钉在各自的温度线上，够了就亮起来、轻轻晃，鼠标停上去说还差几度。
    ///     红色小三角是外婆建议的睡前室温。
    ///   - 屋里右上角：外婆的便签，今天要做的 3–5 件事，做完划掉。
    ///   - 屋里底部：8 格物品栏（8 样东西一格一样），右键生吃。壁炉里的物品栏由 FireplaceView 画（能拖）。
    ///   - 天黑（睡下，或者最后一根火柴用完）：屏幕暗下去，翻开一页小屋日记——谁来过、收了多少取暖费、夜里冷了多少、体温怎么变、明天请谁。
    ///     点「翻开新的一天」在屋里醒来。结局也是一页日记，「再来一次」开新的一局。
    /// 规则全在 Core，这里只读状态和预览；白天行动、睡觉走 GreyboxController.Run。
    /// 〔2026-12-12 Claude 改：第二批手感〕冰晶变多时一颗颗从成交的地方飞进冰晶牌，叮、叮、叮越来越高（付钱反过来飞出去）；
    /// 体温低于 35° 屏幕四边起霜，越冷越厚；生吃不行时那一格左右晃两下。
    /// </summary>
    public sealed class DayHud : MonoBehaviour
    {
        public GreyboxController controller;
        public RoomHotspots hotspots;
        [Tooltip("客人立绘，按 GuestId 的顺序（温度计上的头像取上半截）")]
        public Sprite[] guestSprites = new Sprite[15];
        [Tooltip("物品图标，按 ItemId 的顺序；没图的格子画小木牌写名字")]
        public Sprite[] itemSprites = new Sprite[8];
        [Tooltip("温度计刻度的上限（°）")]
        public int thermoMax = 80;

        private GameSession _session;
        private int _lastDay, _lastRoom, _lastBody, _lastCrystals, _lastActions, _lastFire;
        private Ending _lastEnding;
        private bool _lastWindow;
        private readonly List<GuestId> _lastVisitors = new List<GuestId>();
        private readonly int[] _lastInv = new int[8];

        private float _shownRoom, _shownBody, _shownCrystals;
        private readonly float[] _matchFlare = new float[8];
        private readonly float[] _bounce = new float[8];
        private GuestDef _goal;
        private int _fuelsToday, _shakesToday;

        // 上一帧各块界面的位置（飘字从这里冒）
        private Rect _bodyRect, _fireRect, _crystalRect, _barRect;
        private Vector2 _mercuryTop;

        // 〔2026-12-12 Claude 新建〕飞的冰晶
        private sealed class Flyer
        {
            public Vector2 from, to;
            public float start;
            public bool toBadge;
            public int k;
            public bool landed;
        }

        private readonly List<Flyer> _flyers = new List<Flyer>();
        private const float FlySeconds = 0.55f;
        private float _crystalPulse;
        private int _refuseSlot = -1;
        private float _refuseAt = -10f;

        // 夜里日记
        private enum Phase { None, FadeOut, Page, FadeIn }
        private Phase _phase;
        private float _phaseT;
        private string _diaryTitle;
        private readonly List<KeyValuePair<string, Color>> _diaryLines = new List<KeyValuePair<string, Color>>();
        private bool _diaryEnding;

        // 〔2026-12-12 Claude 改：淡出 0.9 → 1.3 秒，先慢后快，让人看见猫跳上床蜷起来〕
        private const float FadeOutSeconds = 1.3f, FadeInSeconds = 0.9f;

        private GameSession Session
        {
            get { return controller != null ? controller.Session : null; }
        }

        private void OnEnable()
        {
            if (controller != null)
            {
                controller.Executed += OnExecuted;
                controller.SessionReplaced += Resubscribe;
            }
            Resubscribe();
        }

        private void OnDisable()
        {
            if (controller != null)
            {
                controller.Executed -= OnExecuted;
                controller.SessionReplaced -= Resubscribe;
            }
            if (_session != null)
                _session.StateChanged -= OnState;
            _session = null;
        }

        private void Start()
        {
            Resubscribe(); // 控制器的 Session 在它的 Awake 里建；OnEnable 时可能还没有
        }

        private void Resubscribe()
        {
            GameSession s = Session;
            if (s == _session && s != null)
                return;
            if (_session != null)
                _session.StateChanged -= OnState;
            _session = s;
            if (_session == null)
                return;
            _session.StateChanged += OnState;
            Remember(_session.State);
            _shownRoom = _session.State.RoomTemperature;
            _shownBody = _session.State.BodyTemperature;
            _shownCrystals = _session.State.Crystals;
            _goal = _session.NextSpecialAbove(_session.State.RoomTemperature);
            _fuelsToday = _shakesToday = 0;
        }

        private void Remember(GameState st)
        {
            _lastDay = st.Day;
            _lastRoom = st.RoomTemperature;
            _lastBody = st.BodyTemperature;
            _lastCrystals = st.Crystals;
            _lastActions = st.ActionsRemaining;
            _lastFire = st.Fire;
            _lastEnding = st.Ending;
            _lastWindow = st.WindowOpened;
            _lastVisitors.Clear();
            _lastVisitors.AddRange(st.TodayVisitors);
            for (int i = 0; i < _lastInv.Length; i++)
                _lastInv[i] = st.Inventory[(ItemId)i];
        }

        // ---------- 状态变了：冒飘字、烧火柴、天黑放日记 ----------

        private void OnState(GameState st)
        {
            bool night = st.Day > _lastDay || (st.Ending != Ending.None && _lastEnding == Ending.None);
            if (night)
            {
                BeginDiary(st, null);
            }
            else
            {
                int dr = st.RoomTemperature - _lastRoom;
                if (dr != 0)
                    UiKit.Float(GameText.Signed(dr) + "°", _mercuryTop + new Vector2(34f * UiKit.Scale, 0f), dr > 0 ? UiKit.FireOrange : UiKit.FrostBlue, 30f);
                int db = st.BodyTemperature - _lastBody;
                if (db != 0)
                    UiKit.Float(GameText.SignedBody(db), new Vector2(_bodyRect.center.x, _bodyRect.yMax + 8f * UiKit.Scale), db > 0 ? UiKit.FireOrange : UiKit.FrostBlue, 28f);
                int dc = st.Crystals - _lastCrystals;
                if (dc != 0)
                {
                    UiKit.Float(GameText.Signed(dc), new Vector2(_crystalRect.center.x, _crystalRect.yMax + 8f * UiKit.Scale), dc > 0 ? UiKit.Warm : new Color(1f, 0.66f, 0.56f), 28f);
                    SpawnCrystals(dc);
                }
                for (int a = st.ActionsRemaining; a < _lastActions && a < _matchFlare.Length; a++)
                    _matchFlare[a] = 1f;
                bool barShown = hotspots == null || hotspots.Open == RoomHotspot.None;
                for (int i = 0; i < _lastInv.Length; i++)
                {
                    int d = st.Inventory[(ItemId)i] - _lastInv[i];
                    if (d > 0)
                    {
                        _bounce[i] = 1f;
                        if (barShown && _barRect.width > 0f)
                        {
                            Rect slot = UiKit.Slot8Rect(_barRect, i);
                            UiKit.Float("+" + d, new Vector2(slot.center.x, slot.y - 6f * UiKit.Scale), UiKit.Warm, 26f);
                        }
                    }
                }
            }
            Remember(st);
        }

        /// <summary>Run 做完一条命令：数今天添了几次柴、摇了几次树（外婆便签用）；天黑的那一条带着日志，日记按它写准确的数。</summary>
        private void OnExecuted(ExecResult r)
        {
            // ExecResult 不带命令本身：从日志认（day.Fuel、day.Shake）
            foreach (LogEntry e in r.Log)
            {
                if (e.Key == "day.Fuel")
                    _fuelsToday++;
                else if (e.Key == "day.Shake")
                    _shakesToday++;
            }
            // StateChanged 先到，日记已经按粗略的数开了；这里用日志（取暖费、炉火灭没灭）和夜里预览重写成准确的
            if (r.Check.Preview != null && r.Check.Preview.Night != null && _phase != Phase.None)
                BeginDiary(Session.State, r);
        }

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕冰晶一颗颗飞（PLAY_FEEL 3「交易」）：收钱从成交的地方飞进冰晶牌，付钱从冰晶牌飞过去。
        /// 最多 12 颗，每颗隔 0.07 秒；收钱时左上的数字等它们落进去才往上滚。
        /// </summary>
        private void SpawnCrystals(int dc)
        {
            Vector2 at = Time.time - UiKit.ActionPointTime < 1.5f ? UiKit.ActionPoint : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 badge = _crystalRect.width > 0f ? _crystalRect.center : new Vector2(200f * UiKit.Scale, 170f * UiKit.Scale);
            int n = Mathf.Clamp(Mathf.Abs(dc), 1, 12);
            for (int k = 0; k < n; k++)
            {
                Flyer f = new Flyer();
                f.toBadge = dc > 0;
                f.from = f.toBadge ? at : badge;
                f.to = f.toBadge ? badge : at;
                f.start = Time.time + k * 0.07f;
                f.k = k;
                _flyers.Add(f);
            }
        }

        private void StepFlyers()
        {
            for (int i = _flyers.Count - 1; i >= 0; i--)
            {
                Flyer f = _flyers[i];
                float t = (Time.time - f.start) / FlySeconds;
                if (t >= 1f && !f.landed)
                {
                    f.landed = true;
                    // 叮、叮、叮：收钱越来越高，付钱越来越低
                    UiKit.Play(UiKit.Sound.Coin, f.toBadge ? 0.45f : 0.3f, f.toBadge ? 1f + 0.06f * f.k : 1.05f - 0.04f * f.k);
                    if (f.toBadge)
                        _crystalPulse = 1f;
                }
                if (t >= 1.2f)
                    _flyers.RemoveAt(i);
            }
        }

        private void DrawFlyers(float s)
        {
            for (int i = 0; i < _flyers.Count; i++)
            {
                Flyer f = _flyers[i];
                float t = (Time.time - f.start) / FlySeconds;
                if (t < 0f || t > 1f)
                    continue;
                float e = t * t * (3f - 2f * t);
                Vector2 mid = (f.from + f.to) * 0.5f + new Vector2(0f, -160f * s);
                Vector2 p = (1f - e) * (1f - e) * f.from + 2f * (1f - e) * e * mid + e * e * f.to;
                float sz = (14f + 6f * Mathf.Sin(t * Mathf.PI)) * s;
                UiKit.Glow(new Rect(p.x - sz, p.y - sz, sz * 2f, sz * 2f), UiKit.FrostBlue, 0.7f);
                UiKit.Dot(new Rect(p.x - sz * 0.5f, p.y - sz * 0.5f, sz, sz), new Color(0.92f, 0.97f, 1f));
            }
        }

        // ---------- 夜里日记 ----------

        private void BeginDiary(GameState morning, ExecResult r)
        {
            GameSession game = Session;
            GameConfig cfg = game.Config;
            NightPreview n = r != null ? r.Check.Preview.Night : null;

            int loss = n != null ? n.Loss : _lastRoom - morning.RoomTemperature;
            int bedRoom = morning.RoomTemperature + loss;
            int bodyChange = n != null ? n.BodyChange : morning.BodyTemperature - _lastBody;
            int bedBody = morning.BodyTemperature - bodyChange;
            int fees = 0;
            List<string> names = new List<string>();
            bool burning = _lastFire >= cfg.MinimumBurningFire;
            if (r != null)
            {
                foreach (LogEntry e in r.Log)
                {
                    // night.fee.<GuestId>.<冰晶>
                    if (e.Key.StartsWith("night.fee."))
                    {
                        string[] p = e.Key.Split('.');
                        GuestId id;
                        int fee;
                        if (p.Length >= 4 && System.Enum.TryParse(p[2], out id) && int.TryParse(p[3], out fee))
                        {
                            fees += fee;
                            names.Add(GameText.Short(Def(game, id)));
                        }
                    }
                    else if (e.Key == "night.body." + cfg.ExtinguishedNightBodyChange)
                        burning = false;
                    else if (e.Key.StartsWith("night.body."))
                        burning = true;
                }
            }
            else
            {
                fees = morning.Crystals - _lastCrystals;
                foreach (GuestId id in _lastVisitors)
                    names.Add(GameText.Short(Def(game, id)));
            }

            int day = morning.Ending != Ending.None ? morning.Day : morning.Day - 1;
            _diaryEnding = morning.Ending != Ending.None;
            _diaryLines.Clear();
            if (morning.Ending == Ending.Spring)
                _diaryTitle = "第 " + day + " 天 · 春天来了";
            else if (morning.Ending == Ending.LongWinter)
                _diaryTitle = "第 " + day + " 天 · 漫长的冬天";
            else
                _diaryTitle = "第 " + day + " 天 · 夜";

            AddLine("睡前屋里 " + bedRoom + "°，" + (burning ? "炉火还在烧。" : "炉火已经灭了。"), UiKit.Ink);
            if (names.Count == 0)
                AddLine("今天没有客人来过。", UiKit.InkSoft);
            else if (fees > 0)
                AddLine(string.Join("、", names.ToArray()) + "来过，夜里留下 " + fees + " 颗冰晶取暖费。", UiKit.Ink);
            else
                AddLine(string.Join("、", names.ToArray()) + "来过。屋里不够暖，没人留下取暖费。", UiKit.InkSoft);
            AddLine("夜里冷了 " + loss + "°，早上屋里 " + morning.RoomTemperature + "°。", loss > 0 ? UiKit.Ink : UiKit.InkSoft);
            string feel = bodyChange > 0 ? "，睡得很暖和。" : bodyChange < 0 ? "，冷得一夜没睡好。" : "。";
            AddLine("体温 " + GameText.Body(bedBody) + " → " + GameText.Body(morning.BodyTemperature) + feel, bodyChange < 0 ? UiKit.InkRed : UiKit.Ink);

            if (morning.Ending == Ending.Spring)
            {
                AddLine("雪开始化了。你撑过了这个冬天。", UiKit.Ink);
                AddLine("认识了 " + morning.MetGuests.Count + " 位客人，攒下 " + morning.Crystals + " 颗冰晶。", UiKit.Ink);
            }
            else if (morning.Ending == Ending.LongWinter)
            {
                AddLine("身子再也暖不过来了……这个冬天太长了。", UiKit.InkRed);
            }
            else
            {
                GuestDef next = game.NextSpecialAbove(morning.RoomTemperature);
                if (morning.Day >= cfg.DaysToSurvive)
                    AddLine("明天是最后一天了，再撑一下。", UiKit.Ink);
                if (next != null)
                    AddLine("明天把屋子烧到 " + next.RequiredTemperature + "°，" + GameText.Short(next) + "也会来。", UiKit.Ink);
                else
                    AddLine("屋子够暖，明天谁都请得来。", UiKit.Ink);
            }

            if (_phase == Phase.None)
            {
                _phase = Phase.FadeOut;
                _phaseT = 0f;
                UiKit.Modal = true;
                UiKit.Play(UiKit.Sound.Whoosh, 0.5f, 0.55f);
                // 〔2026-12-12 Claude 新建〕猫跳上床、蜷成一团，屏幕慢慢暗下去
                RoomHotspotDef bed = hotspots != null ? hotspots.Def(RoomHotspot.Bed) : null;
                if (bed != null && controller != null && controller.cat != null)
                    controller.cat.LieDown(controller.cat.BedPoint(bed));
            }
        }

        private void AddLine(string text, Color color)
        {
            _diaryLines.Add(new KeyValuePair<string, Color>(text, color));
        }

        private void StepDiary(float dt)
        {
            if (_phase == Phase.None)
                return;
            _phaseT += dt;
            if (_phase == Phase.FadeOut && _phaseT >= FadeOutSeconds)
            {
                // 黑屏的那一刻：回到屋里，猫睡在床上（没有正式猫精灵时站到床边）
                if (hotspots != null)
                {
                    hotspots.ForceClose();
                    RoomHotspotDef bed = hotspots.Def(RoomHotspot.Bed);
                    if (bed != null && controller != null && (controller.cat == null || !controller.cat.InBed))
                        controller.Teleport(bed.standPoint);
                }
                _phase = Phase.Page;
                _phaseT = 0f;
                UiKit.Play(UiKit.Sound.Tap, 0.7f, 0.8f); // 翻开日记
            }
            else if (_phase == Phase.FadeIn && _phaseT >= FadeInSeconds)
            {
                _phase = Phase.None;
                UiKit.Modal = false;
                // 〔2026-12-12 Claude 新建〕天亮了：猫伸个懒腰，跳下床
                RoomHotspotDef bed = hotspots != null ? hotspots.Def(RoomHotspot.Bed) : null;
                if (bed != null && controller != null && controller.cat != null)
                    controller.cat.GetUp(bed.standPoint);
            }
        }

        private void TurnPage()
        {
            if (_diaryEnding && controller != null)
                controller.NewGame();
            GameSession s = Session;
            if (s != null)
                _goal = s.NextSpecialAbove(s.State.RoomTemperature);
            _fuelsToday = _shakesToday = 0;
            _phase = Phase.FadeIn;
            _phaseT = 0f;
        }

        // ---------- 每帧 ----------

        private void Update()
        {
            if (Session != _session)
                Resubscribe();
            if (_session == null)
                return;
            float dt = Time.deltaTime;
            GameState st = _session.State;
            _shownRoom = Mathf.MoveTowards(_shownRoom, st.RoomTemperature, dt * Mathf.Max(8f, Mathf.Abs(st.RoomTemperature - _shownRoom) * 4f));
            _shownBody = Mathf.MoveTowards(_shownBody, st.BodyTemperature, dt * Mathf.Max(60f, Mathf.Abs(st.BodyTemperature - _shownBody) * 4f));
            bool holding = _flyers.Exists(f => f.toBadge && !f.landed);
            if (!holding) // 收钱：等冰晶落进牌子再往上滚
                _shownCrystals = Mathf.MoveTowards(_shownCrystals, st.Crystals, dt * Mathf.Max(6f, Mathf.Abs(st.Crystals - _shownCrystals) * 4f));
            _crystalPulse = Mathf.MoveTowards(_crystalPulse, 0f, dt / 0.25f);
            StepFlyers();
            for (int i = 0; i < _matchFlare.Length; i++)
                _matchFlare[i] = Mathf.MoveTowards(_matchFlare[i], 0f, dt / 0.9f);
            for (int i = 0; i < _bounce.Length; i++)
                _bounce[i] = Mathf.MoveTowards(_bounce[i], 0f, dt / 0.45f);
            StepDiary(dt);

            // 屋里右键物品栏：生吃（不花火柴）
            bool room = hotspots == null || hotspots.Open == RoomHotspot.None;
            if (room && _phase == Phase.None && !UiKit.Modal && Input.GetMouseButtonDown(1) && _barRect.width > 0f)
            {
                Vector2 gui = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                for (int i = 0; i < UiKit.Bar8Slots; i++)
                {
                    if (UiKit.Slot8Rect(_barRect, i).Contains(gui))
                    {
                        if (!EatRaw(controller, (ItemId)i, gui))
                        {
                            _refuseSlot = i;
                            _refuseAt = Time.time;
                        }
                        break;
                    }
                }
            }
        }

        /// <summary>生吃一样东西（屋里、壁炉里的物品栏右键）。不行就在那格上方说为什么，返回 false（那一格摇头）。</summary>
        public static bool EatRaw(GreyboxController controller, ItemId item, Vector2 gui)
        {
            if (controller == null || controller.Session == null)
                return false;
            ExecResult r = controller.Run(new DayCommand(DayAction.EatRaw, item));
            if (r.Check.Ok)
            {
                UiKit.Play(UiKit.Sound.Pick, 0.8f, 1.25f);
                return true;
            }
            UiKit.Play(UiKit.Sound.Refuse, 0.9f);
            string why = r.Check.ReasonKey == "food.invalid" ? GameText.Item(item) + "不能直接吃" : GameText.Reason(r.Check.ReasonKey);
            UiKit.Float(why, gui + new Vector2(0f, -50f * UiKit.Scale), new Color(1f, 0.66f, 0.56f), 22f);
            return false;
        }

        private void OnGUI()
        {
            GUI.depth = -20; // 最上面：日记要盖住一切
            GameSession game = _session;
            if (game == null)
                return;
            float s = UiKit.Scale;
            GameState st = game.State;
            bool room = hotspots == null || hotspots.Open == RoomHotspot.None;
            bool diaryCovering = _phase == Phase.Page || (_phase == Phase.FadeOut && _phaseT > FadeOutSeconds * 0.8f) || (_phase == Phase.FadeIn && _phaseT < FadeInSeconds * 0.2f);

            if (!diaryCovering)
            {
                // 〔2026-12-12 Claude 新建〕体温低于 35° 屏幕四边起霜，越冷越厚、轻轻起伏（体温看画面，不只看数字）
                float cold = Mathf.Clamp01((350f - st.BodyTemperature) / 250f);
                if (cold > 0f)
                    UiKit.Vignette(new Color(0.80f, 0.90f, 1f), cold * (0.55f + 0.08f * Mathf.Sin(Time.time * 1.7f)));
                DrawPlaque(game, st, s);
                DrawThermometer(game, st, s);
                if (room)
                {
                    DrawNote(game, st, s);
                    _barRect = UiKit.Bar8Rect();
                    UiKit.Bar8(_barRect);
                    DrawItems(_barRect, st, itemSprites, -1, _bounce, _refuseSlot, UiKit.Shake(_refuseAt) * s);
                    DrawBarTip(game, st, s, false);
                }
            }

            DrawDiary(s);
            if (_phase == Phase.None)
            {
                DrawFlyers(s);
                UiKit.DrawFloats(); // 日记盖着时不冒字（最后一根火柴的「+4 火」不要浮在黑屏上）
            }
        }

        // ---------- 左上木牌：第几天 + 火柴 ----------

        private void DrawPlaque(GameSession game, GameState st, float s)
        {
            GameConfig cfg = game.Config;
            Rect box = new Rect(14f * s, 10f * s, 352f * s, 128f * s);
            Rect paper = UiKit.Board(box, 0.5f * s);
            GUI.Label(new Rect(paper.x + 8f * s, paper.y, 200f * s, 40f * s), "第 " + st.Day + " 天",
                UiKit.Text(Mathf.RoundToInt(30f * s), UiKit.Ink, TextAnchor.MiddleLeft, true));
            int left = Mathf.Max(0, cfg.DaysToSurvive - st.Day);
            GUI.Label(new Rect(paper.x, paper.y + 4f * s, paper.width - 6f * s, 36f * s), left > 0 ? "再撑 " + left + " 天开春" : "最后一天",
                UiKit.Text(Mathf.RoundToInt(17f * s), UiKit.InkSoft, TextAnchor.MiddleRight));

            // 8 根火柴：还没用的立着（红头），用掉的烧黑了；刚用掉的那根呲地亮一下、冒一缕烟
            int total = cfg.ActionsPerDay;
            float slotW = paper.width / Mathf.Max(1, total);
            float baseY = paper.yMax - 4f * s;
            Rect row = new Rect(paper.x, baseY - 50f * s, paper.width, 52f * s);
            for (int i = 0; i < total; i++)
            {
                float cx = paper.x + slotW * (i + 0.5f);
                bool alive = i < st.ActionsRemaining;
                float stickH = 34f * s, stickW = 5f * s;
                if (alive)
                {
                    UiKit.Fill(new Rect(cx - stickW * 0.5f, baseY - stickH, stickW, stickH), new Color(0.86f, 0.68f, 0.44f));
                    UiKit.Fill(new Rect(cx + stickW * 0.1f, baseY - stickH, stickW * 0.4f, stickH), new Color(0.70f, 0.52f, 0.32f));
                    UiKit.Dot(new Rect(cx - 6.5f * s, baseY - stickH - 9f * s, 13f * s, 15f * s), new Color(0.76f, 0.20f, 0.13f));
                }
                else
                {
                    float burnt = stickH * 0.55f;
                    UiKit.Fill(new Rect(cx - stickW * 0.5f, baseY - burnt, stickW, burnt), new Color(0.80f, 0.64f, 0.42f));
                    UiKit.Fill(new Rect(cx - stickW * 0.5f, baseY - burnt - 6f * s, stickW, 8f * s), new Color(0.16f, 0.11f, 0.08f));
                    UiKit.Dot(new Rect(cx - 4f * s, baseY - burnt - 10f * s, 8f * s, 8f * s), new Color(0.35f, 0.33f, 0.32f));
                }
                float f = i < _matchFlare.Length ? _matchFlare[i] : 0f;
                if (f > 0.001f)
                {
                    float burntTop = baseY - stickH * 0.55f - 8f * s;
                    UiKit.Glow(new Rect(cx - 22f * s, burntTop - 30f * s, 44f * s, 44f * s), UiKit.FireOrange, 0.9f * f);
                    UiKit.Dot(new Rect(cx - 7f * s * f, burntTop - 16f * s * f, 14f * s * f, 18f * s * f), new Color(1f, 0.85f, 0.45f, f));
                    // 一缕烟
                    for (int k = 0; k < 3; k++)
                    {
                        float t = 1f - f;
                        float py = burntTop - (14f + 40f * t + k * 9f) * s;
                        float px = cx + Mathf.Sin((t * 3f + k) * 2.4f) * 5f * s;
                        UiKit.Dot(new Rect(px - 5f * s, py - 5f * s, 10f * s, 10f * s), new Color(0.75f, 0.73f, 0.72f, 0.45f * f));
                    }
                }
            }
            if (row.Contains(Event.current.mousePosition))
                Tip("火柴 = 今天还能做几件事。添柴、摇树、烤东西各用 1 根；生吃、交易、开窗不用。用完就天黑了。", s);

            // 体温、炉火、冰晶
            float y = box.yMax + 2f * s;
            _bodyRect = new Rect(box.x, y, 142f * s, 58f * s);
            _fireRect = new Rect(_bodyRect.xMax + 4f * s, y, 100f * s, 58f * s);
            _crystalRect = new Rect(_fireRect.xMax + 4f * s, y, 102f * s, 58f * s);

            bool cold = st.BodyTemperature < 300;
            float shiver = cold ? Mathf.Sin(Time.time * 40f) * 1.5f * s : 0f;
            Rect bp = UiKit.Board(_bodyRect, 0.36f * s);
            GUI.Label(new Rect(bp.x + shiver, bp.y, bp.width, bp.height), "体温 " + GameText.Body(Mathf.RoundToInt(_shownBody)),
                UiKit.Text(Mathf.RoundToInt(20f * s), cold ? new Color(0.25f, 0.42f, 0.66f) : UiKit.Ink, TextAnchor.MiddleCenter, true));
            Rect fp = UiKit.Board(_fireRect, 0.36f * s);
            bool burning = st.Fire >= game.Config.MinimumBurningFire;
            GUI.Label(fp, "火 " + st.Fire, UiKit.Text(Mathf.RoundToInt(20f * s), burning ? UiKit.Ink : UiKit.InkRed, TextAnchor.MiddleCenter, true));
            float cpk = 1f + 0.14f * _crystalPulse; // 冰晶落进去时牌子鼓一下
            Rect cpr = new Rect(_crystalRect.center.x - _crystalRect.width * cpk * 0.5f, _crystalRect.center.y - _crystalRect.height * cpk * 0.5f, _crystalRect.width * cpk, _crystalRect.height * cpk);
            Rect cp = UiKit.Board(cpr, 0.36f * s);
            GUI.Label(cp, "冰晶 " + Mathf.RoundToInt(_shownCrystals), UiKit.Text(Mathf.RoundToInt(20f * s), UiKit.Ink, TextAnchor.MiddleCenter, true));

            Vector2 m = Event.current.mousePosition;
            if (_bodyRect.Contains(m))
                Tip("体温降到 0 就熬不过冬天。吃东西、在暖屋里睡觉会回升；摇树、烤东西要花力气。", s);
            else if (_fireRect.Contains(m))
                Tip("炉火 " + st.Fire + " / " + game.Config.MaxFire + "：每做一件事少 1。火越旺，屋里越往高处暖（每次最多 3°）。", s);
            else if (_crystalRect.Contains(m))
                Tip("冰晶是客人付的钱。屋里比客人要的更暖，夜里他们还会留下取暖费。", s);
        }

        // ---------- 温度计 + 特殊客人 ----------

        private void DrawThermometer(GameSession game, GameState st, float s)
        {
            Rect box = new Rect(14f * s, 206f * s, 170f * s, 600f * s); // 〔2026-12-12 Codex 改〕留出头像边距
            Rect paper = UiKit.Board(box, 0.45f * s);
            float tubeX = paper.x + 34f * s, tubeW = 14f * s;
            float top = paper.y + 22f * s, bottom = paper.yMax - 70f * s;
            float H = bottom - top;
            System.Func<float, float> Y = v => bottom - Mathf.Clamp01(v / Mathf.Max(1, thermoMax)) * H;

            // 刻度
            GUIStyle num = UiKit.Text(Mathf.RoundToInt(13f * s), UiKit.InkSoft, TextAnchor.MiddleRight);
            for (int v = 0; v <= thermoMax; v += 10)
            {
                float y = Y(v);
                UiKit.Fill(new Rect(tubeX - 7f * s, y - 0.75f * s, 6f * s, 1.5f * s), UiKit.InkSoft);
                GUI.Label(new Rect(paper.x - 6f * s, y - 9f * s, tubeX - paper.x - 2f * s, 18f * s), v.ToString(), num);
            }
            // 玻璃管 + 水银：冷的时候霜蓝，暖起来琥珀，热了炉火橙
            UiKit.Fill(new Rect(tubeX - 1.5f * s, top - 4f * s, tubeW + 3f * s, H + 8f * s), new Color(0.24f, 0.15f, 0.09f, 0.55f));
            UiKit.Fill(new Rect(tubeX, top - 2f * s, tubeW, H + 4f * s), new Color(0.93f, 0.90f, 0.84f, 0.9f));
            Color merc = _shownRoom < 30f ? Color.Lerp(UiKit.FrostBlue, new Color(0.95f, 0.70f, 0.35f), Mathf.InverseLerp(15f, 30f, _shownRoom))
                : Color.Lerp(new Color(0.95f, 0.70f, 0.35f), new Color(0.88f, 0.30f, 0.16f), Mathf.InverseLerp(30f, 60f, _shownRoom));
            float my = Y(_shownRoom);
            UiKit.Fill(new Rect(tubeX + 2f * s, my, tubeW - 4f * s, bottom - my + 6f * s), merc);
            UiKit.Dot(new Rect(tubeX + tubeW * 0.5f - 17f * s, bottom + 2f * s, 34f * s, 34f * s), new Color(0.24f, 0.15f, 0.09f, 0.6f));
            UiKit.Dot(new Rect(tubeX + tubeW * 0.5f - 14f * s, bottom + 5f * s, 28f * s, 28f * s), merc);
            _mercuryTop = new Vector2(tubeX + tubeW, my);
            GUI.Label(new Rect(paper.x, paper.yMax - 30f * s, paper.width, 26f * s), Mathf.RoundToInt(_shownRoom) + "°",
                UiKit.Text(Mathf.RoundToInt(22f * s), UiKit.Ink, TextAnchor.MiddleCenter, true));

            // 外婆建议的睡前室温：管子左边一个红色小三角
            int want = RoomActions.SuggestedSleep(game.Config, st.Day);
            float wy = Y(want);
            Rect tri = new Rect(tubeX - 15f * s, wy - 6f * s, 10f * s, 12f * s);
            UiKit.Dot(tri, UiKit.InkRed);
            UiKit.Fill(new Rect(tubeX, wy - 1f * s, tubeW, 2f * s), new Color(UiKit.InkRed.r, UiKit.InkRed.g, UiKit.InkRed.b, 0.8f));

            // 特殊客人头像：钉在各自要的温度上；两列错开免得挤在一起
            Vector2 m = Event.current.mousePosition;
            string tip = null;
            if (new Rect(tri.x - 4f * s, tri.y - 4f * s, tubeW + 24f * s, tri.height + 8f * s).Contains(m))
                tip = "外婆说：第 " + st.Day + " 天睡前，屋里最好有 " + want + "°。";
            List<GuestDef> specials = new List<GuestDef>();
            foreach (GuestDef g in game.Config.Guests)
                if (g.IsSpecial)
                    specials.Add(g);
            specials.Sort((a, b) => a.RequiredTemperature.CompareTo(b.RequiredTemperature));
            List<GuestDef> joining = game.SpecialsAtOrBelow(st.RoomTemperature);
            for (int i = 0; i < specials.Count; i++)
            {
                GuestDef g = specials[i];
                bool reached = st.RoomTemperature >= g.RequiredTemperature;
                bool here = st.WindowOpened && st.TodayVisitors.Contains(g.Id);
                float size = 40f * s;
                float cx = tubeX + tubeW + 26f * s + (i % 2) * 40f * s;
                float cy = Y(g.RequiredTemperature) + (reached ? Mathf.Sin(Time.time * 3f + i) * 2f * s : 0f);
                Rect head = new Rect(cx - size * 0.5f, cy - size * 0.5f, size, size);
                UiKit.Fill(new Rect(tubeX + tubeW, Y(g.RequiredTemperature) - 0.5f * s, cx - size * 0.5f - tubeX - tubeW, 1f * s), new Color(0.42f, 0.29f, 0.19f, 0.5f));
                if (reached || here)
                    UiKit.Glow(head, UiKit.Warm, 0.55f + 0.15f * Mathf.Sin(Time.time * 3f + i));
                UiKit.Badge(head, string.Empty, UiKit.Ink, 10);
                Sprite sp = (int)g.Id < guestSprites.Length ? guestSprites[(int)g.Id] : null;
                Color tint = reached || here ? Color.white : new Color(0.38f, 0.36f, 0.40f, 0.8f);
                if (sp != null)
                    UiKit.DrawSpritePart(new Rect(head.x + 4f * s, head.y + 3f * s, head.width * 0.78f, head.height * 0.78f), sp, new Rect(0.12f, 0.52f, 0.76f, 0.48f), tint);
                else
                    GUI.Label(head, GameText.Short(g).Substring(0, 1), UiKit.Text(Mathf.RoundToInt(16f * s), UiKit.Ink, TextAnchor.MiddleCenter, true));
                if (head.Contains(m))
                {
                    string name = GameText.Short(g) + " · 要 " + g.RequiredTemperature + "°";
                    if (here)
                        tip = name + "：在窗外了。屋里别冷到 " + (g.RequiredTemperature - GameSession.SpecialLeaveMargin) + "° 以下，不然会走。";
                    else if (st.WindowOpened)
                        tip = name + "：今天的窗已经开过了，明天再请。";
                    else if (reached && joining.Contains(g))
                        tip = name + "：现在开窗就会来。";
                    else if (reached)
                        tip = name + "：够暖了，但窗口一次最多来 2 位特殊客人，更挑剔的先来。";
                    else
                        tip = name + "：还差 " + (g.RequiredTemperature - st.RoomTemperature) + "°。";
                }
            }
            if (tip != null)
                Tip(tip, s);
        }

        // ---------- 外婆的便签 ----------

        private void DrawNote(GameSession game, GameState st, float s)
        {
            List<KeyValuePair<string, int>> tasks = new List<KeyValuePair<string, int>>(); // 0 没做、1 做完划掉、2 现在满足（会变）
            int want = RoomActions.SuggestedSleep(game.Config, st.Day);
            if (st.Day == 1)
            {
                tasks.Add(Task("添一根木头、一块木炭", _fuelsToday >= 2 || st.TutorialStep >= 2 ? 1 : 0));
                tasks.Add(Task("摇两下小茶树", _shakesToday >= 2 || st.TutorialStep >= 4 ? 1 : 0));
                tasks.Add(Task("在壁炉里烤两次果子", st.MealsCookedToday >= 2 ? 1 : 0));
                tasks.Add(Task("走到窗口，开窗迎客", st.WindowOpened ? 1 : 0));
            }
            else
            {
                GuestDef g = _goal;
                if (g != null)
                {
                    bool met = st.RoomTemperature >= g.RequiredTemperature || (st.WindowOpened && st.TodayVisitors.Contains(g.Id));
                    tasks.Add(Task("把屋子烧到 " + g.RequiredTemperature + "°，" + GameText.Short(g) + "会来", met ? 1 : 0));
                }
                tasks.Add(Task(st.WindowOpened ? "开窗迎客（来了 " + st.TodayVisitors.Count + " 位）" : "开窗迎客", st.WindowOpened ? 1 : 0));
            }
            tasks.Add(Task("睡前屋里保持 " + want + "° 以上，再上床", st.RoomTemperature >= want ? 2 : 0));

            float s2 = s;
            float lineH = 34f * s2;
            float w = 390f * s2;
            float h = 100f * s2 + lineH * tasks.Count; // 〔2026-12-12 Codex 改〕末行避开边框
            Rect box = new Rect(Screen.width - w - 14f * s2, 10f * s2, w, h);
            Rect paper = UiKit.Board(box, 0.55f * s2);
            GUI.Label(new Rect(paper.x + 6f * s2, paper.y, paper.width, 30f * s2), "外婆的便签",
                UiKit.Text(Mathf.RoundToInt(18f * s2), UiKit.InkSoft, TextAnchor.MiddleLeft, true));
            float y = paper.y + 32f * s2;
            for (int i = 0; i < tasks.Count; i++)
            {
                int state = tasks[i].Value;
                Rect cb = new Rect(paper.x + 8f * s2, y + lineH * 0.5f - 9f * s2, 18f * s2, 18f * s2);
                Color ink = state == 1 ? UiKit.InkSoft : UiKit.Ink;
                UiKit.Fill(new Rect(cb.x, cb.y, cb.width, 2f * s2), ink);
                UiKit.Fill(new Rect(cb.x, cb.yMax - 2f * s2, cb.width, 2f * s2), ink);
                UiKit.Fill(new Rect(cb.x, cb.y, 2f * s2, cb.height), ink);
                UiKit.Fill(new Rect(cb.xMax - 2f * s2, cb.y, 2f * s2, cb.height), ink);
                if (state > 0)
                    GUI.Label(new Rect(cb.x - 2f * s2, cb.y - 10f * s2, 30f * s2, 30f * s2), "√",
                        UiKit.Text(Mathf.RoundToInt(24f * s2), state == 1 ? UiKit.InkSoft : new Color(0.30f, 0.50f, 0.22f), TextAnchor.MiddleCenter, true));
                GUIStyle st2 = UiKit.Text(Mathf.RoundToInt(19f * s2), ink, TextAnchor.MiddleLeft);
                Rect tr = new Rect(cb.xMax + 10f * s2, y, paper.width - 44f * s2, lineH);
                GUI.Label(tr, tasks[i].Key, st2);
                if (state == 1)
                {
                    float tw = Mathf.Min(st2.CalcSize(new GUIContent(tasks[i].Key)).x, tr.width);
                    UiKit.Fill(new Rect(tr.x - 2f * s2, tr.center.y - 1f * s2, tw + 4f * s2, 2f * s2), new Color(0.42f, 0.29f, 0.19f, 0.85f));
                }
                y += lineH;
            }
        }

        private static KeyValuePair<string, int> Task(string text, int state)
        {
            return new KeyValuePair<string, int>(text, state);
        }

        // ---------- 物品栏（屋里和壁炉里共用的画法） ----------

        /// <summary>
        /// 8 格物品栏里画东西。lifted = 正被拖着的那一格（画成空的），bounce = 刚多了东西的格子弹一下，
        /// shakeSlot / shakeX = 刚被拒绝的那一格左右晃（〔2026-12-12 Claude 新建〕「不行」要摇头）。
        /// </summary>
        public static void DrawItems(Rect bar, GameState st, Sprite[] sprites, int lifted, float[] bounce, int shakeSlot = -1, float shakeX = 0f)
        {
            for (int i = 0; i < UiKit.Bar8Slots; i++)
            {
                Rect slot = UiKit.Slot8Rect(bar, i);
                if (i == shakeSlot)
                    slot.x += shakeX;
                float b = bounce != null && i < bounce.Length ? bounce[i] : 0f;
                if (b > 0f)
                {
                    float k = 1f + 0.22f * Mathf.Sin(b * Mathf.PI);
                    slot = new Rect(slot.center.x - slot.width * k * 0.5f, slot.center.y - slot.height * k * 0.5f, slot.width * k, slot.height * k);
                    UiKit.Glow(slot, UiKit.Warm, 0.5f * b);
                }
                int count = st.Inventory[(ItemId)i];
                Sprite sp = sprites != null && i < sprites.Length ? sprites[i] : null;
                UiKit.Item(slot, sp, GameText.Item((ItemId)i), i == lifted ? Mathf.Max(0, count - 1) : count, i == lifted ? 0.5f : 1f);
            }
        }

        /// <summary>鼠标停在物品栏某一格上：写它是什么、怎么用。fireplace = 在壁炉里（说「拖进炉膛」）。</summary>
        public static void DrawBarTipFor(GameSession game, Rect bar, Sprite[] sprites, bool fireplace, float s)
        {
            Vector2 m = Event.current.mousePosition;
            for (int i = 0; i < UiKit.Bar8Slots; i++)
            {
                if (!UiKit.Slot8Rect(bar, i).Contains(m))
                    continue;
                ItemId item = (ItemId)i;
                GameConfig cfg = game.Config;
                int n = game.State.Inventory[item];
                string t = GameText.Item(item) + " ×" + n;
                int raw;
                if (GameText.IsFuel(item))
                    t += fireplace ? "：拖进炉膛（或点一下）烧" : "：去壁炉添进火里";
                else
                {
                    (int Level, int Quantity) recipe;
                    if (cfg.Recipes.TryGetValue(item, out recipe))
                    {
                        if (game.State.FacilityLevels[FacilityId.Fireplace] >= recipe.Level)
                            t += fireplace ? "：拖进炉膛（或点一下）烤" : "：去壁炉烤着吃更暖";
                        else
                            t += "：壁炉升级后才能做";
                    }
                    if (cfg.RawBodyGains.TryGetValue(item, out raw))
                        t += "；右键生吃（体温 +" + (raw / 10f).ToString("0.0") + "，不用火柴）";
                }
                Tip(t, s);
                return;
            }
        }

        private void DrawBarTip(GameSession game, GameState st, float s, bool fireplace)
        {
            DrawBarTipFor(game, _barRect, itemSprites, fireplace, s);
        }

        /// <summary>鼠标旁边一块小木牌写说明（自动换行，不出屏幕）。</summary>
        public static void Tip(string text, float s)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            Vector2 m = Event.current.mousePosition;
            GUIStyle st = UiKit.Text(Mathf.RoundToInt(18f * s), UiKit.Ink, TextAnchor.UpperLeft);
            st.wordWrap = true;
            float w = 380f * s;
            float textH = st.CalcHeight(new GUIContent(text), w - 70f * s);
            float h = textH + 70f * s;
            float x = Mathf.Min(m.x + 18f * s, Screen.width - w - 6f * s);
            float y = m.y + 22f * s;
            if (y + h > Screen.height - 6f * s)
                y = m.y - h - 10f * s;
            Rect paper = UiKit.Board(new Rect(x, y, w, h), 0.36f * s);
            GUI.Label(new Rect(paper.x + 4f * s, paper.y + 2f * s, paper.width - 8f * s, paper.height), text, st);
        }

        // ---------- 日记的画法 ----------

        private void DrawDiary(float s)
        {
            if (_phase == Phase.None)
                return;
            float dark;
            if (_phase == Phase.FadeOut)
            {
                float k = Mathf.Clamp01(_phaseT / FadeOutSeconds);
                dark = k * k; // 〔2026-12-12 Claude 改〕先慢后快：前半段还看得见猫蜷起来
            }
            else if (_phase == Phase.Page)
                dark = 1f;
            else
                dark = 1f - Mathf.Clamp01(_phaseT / FadeInSeconds);
            Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
            UiKit.Block(screen);
            UiKit.Fill(screen, new Color(0.03f, 0.025f, 0.05f, 0.94f * dark * dark * (3f - 2f * dark)));

            float pageA = _phase == Phase.Page ? Mathf.Clamp01(_phaseT / 0.35f) : _phase == Phase.FadeIn ? 1f - Mathf.Clamp01(_phaseT / 0.25f) : 0f;
            if (pageA <= 0.001f)
                return;
            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, pageA);
            float w = 800f * s, h = 560f * s;
            Rect box = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f + (1f - pageA) * 24f * s, w, h);
            Rect paper = UiKit.Board(box, 0.8f * s);
            float x = paper.x + 24f * s, lw = paper.width - 48f * s, y = paper.y + 8f * s;
            GUI.Label(new Rect(x, y, lw, 50f * s), "小屋日记", UiKit.Text(Mathf.RoundToInt(18f * s), UiKit.InkSoft, TextAnchor.MiddleLeft));
            GUI.Label(new Rect(x, y, lw, 50f * s), _diaryTitle, UiKit.Text(Mathf.RoundToInt(32f * s), UiKit.Ink, TextAnchor.MiddleRight, true));
            y += 58f * s;
            UiKit.Fill(new Rect(x, y - 6f * s, lw, 1.5f * s), new Color(0.42f, 0.29f, 0.19f, 0.5f));
            GUIStyle body = UiKit.Text(Mathf.RoundToInt(23f * s), UiKit.Ink, TextAnchor.UpperLeft);
            body.wordWrap = true;
            for (int i = 0; i < _diaryLines.Count; i++)
            {
                // 一行一行写出来（翻开后每 0.18 秒多一行）
                float lineA = _phase == Phase.Page ? Mathf.Clamp01((_phaseT - 0.3f - i * 0.18f) / 0.25f) : 1f;
                body.normal.textColor = new Color(_diaryLines[i].Value.r, _diaryLines[i].Value.g, _diaryLines[i].Value.b, lineA);
                float lh = body.CalcHeight(new GUIContent(_diaryLines[i].Key), lw) + 8f * s;
                GUI.Label(new Rect(x, y, lw, lh), _diaryLines[i].Key, body);
                y += lh;
            }
            float bw = 280f * s, bh = 66f * s;
            Rect btn = new Rect(paper.center.x - bw * 0.5f, paper.yMax - bh - 2f * s, bw, bh);
            bool ready = _phase == Phase.Page && _phaseT > 0.3f + _diaryLines.Count * 0.18f;
            if (UiKit.Button(btn, _diaryEnding ? "再来一次" : "翻开新的一天", null, Mathf.RoundToInt(24f * s), ready) && ready)
                TurnPage();
            GUI.color = prev;
        }

        private static GuestDef Def(GameSession game, GuestId id)
        {
            foreach (GuestDef g in game.Config.Guests)
                if (g.Id == id)
                    return g;
            return null;
        }
    }
}
