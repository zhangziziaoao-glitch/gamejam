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
    /// 〔2026-12-12 Claude 改：界面融进场景，ART_BIBLE 8.1〕温度计换成用户给的木框温度计（钉在墙上，水银像弹簧一样慢慢爬，冷了玻璃起霜，
    /// 开窗那阵风让它在钉子上晃）；物品栏顶上压着雪，跟室温走，化的时候往下滴水，左头挂着挎包，进了东西挎包颠一下；
    /// 便签上做完的事一笔划掉（看得见笔画过去），开过窗回到屋里纸角还在翻。
    /// 〔2026-12-12 Claude 改：用户「左边的背包替换现在的 UI」「转盘等比例缩小放到屏幕中上方」〕物品栏平时收在左下角的挎包里，
    /// 点挎包或按 B 才从包里滑出来，再点收回去；屏幕正上方挂一个日夜转盘（ui_kit_v1.jpg 原样），鼠标放上去说今天还能做几件事。
    /// </summary>
    public sealed class DayHud : MonoBehaviour
    {
        public GreyboxController controller;
        public RoomHotspots hotspots;
        [Tooltip("客人立绘，按 GuestId 的顺序（温度计上的头像取上半截）")]
        public Sprite[] guestSprites = new Sprite[15];
        [Tooltip("物品图标，按 ItemId 的顺序；没图的格子画小木牌写名字")]
        public Sprite[] itemSprites = new Sprite[UiKit.BagSlots]; // 〔2026-12-13 Claude 改〕8 → 14（后 6 张是 cooked_*.png）
        [Tooltip("温度计刻度的上限（°）")]
        public int thermoMax = 80;

        private GameSession _session;
        private int _lastDay, _lastRoom, _lastBody, _lastCrystals, _lastActions, _lastFire;
        private Ending _lastEnding;
        private bool _lastWindow;
        private readonly List<GuestId> _lastVisitors = new List<GuestId>();
        private readonly int[] _lastInv = new int[UiKit.BagSlots]; // 〔2026-12-13 Claude 改〕

        private float _shownRoom, _shownBody, _shownCrystals;

        // 〔2026-12-12 Claude 新建〕界面融进场景（ART_BIBLE 8.1）
        // 〔2026-12-12 Claude 新建〕日夜转盘指针：转轴、杆长是 ui_daydial.png 里的像素（tools/art/cut_ui.py 的 DIAL_PIVOT / DIAL_KNOB 减去 DIAL_BOX 左上角）
        // 〔2026-12-13 Claude 改〕换成用户新给的长条转盘（tools/art/cut_daydial.py，数照 ui_daydial.json 填）：太阳在左、月亮在右
        private static readonly Vector2 DialPivot = new Vector2(860f, 61f);
        private const float DialHandLen = 186.5f, DialTopPad = 10f;   // TopPad：最上面那点雪贴屏幕顶
        private const float DialStartDeg = 50f, DialEndDeg = -55f;     // 一早指太阳（左），用完指月亮（右）
        private const float DialWidth = 760f;                          // 屏幕上多宽（1080 高的屏幕上）
        private float _dialAng, _dialVel;
        private bool _dialInit;
        private float _mercury, _mercuryVel;          // 温度计水银：弹簧跟着室温，慢慢爬上去、冲过一点再落回
        private float _snow = -1f;                    // 物品栏上的积雪 0–1
        private float _gustSeen = -10f;               // 已经反应过的那阵风（UiKit.GustAt）
        private float _draftAt = -10f;                // 开过窗回到屋里：便签纸角翻
        private bool _wasRoom = true;
        private float _dripWait;
        private readonly List<Vector2> _drips = new List<Vector2>(); // x = 物品栏宽度上的位置 0–1，y = 出现的时刻
        private float _bagBounce;
        private bool _bagOpen;                        // 〔2026-12-12 Claude 新建〕物品栏从挎包里拿出来了没有
        private Rect _bagRect;

        // 〔2026-12-13 沃克巴蒂 新建〕屋里右键点设施：升级面板。WinterUI 原来有「右键设施升级」，搬到 main 时按裁定改成发 UpgradeCommand
        private bool _upgradeOpen;
        private FacilityId _upgradeFacility;
        private static readonly string[] UpgradePlaces = { "壁炉", "床铺", "茶树", "窗口" };
        // 每一级升上去能多什么（按 main 的 Core：GameConfig 的 Recipes / CookingFireCostByLevel / BedBodyBonusByLevel / TreeBodyChangesByLevel / Window*Chance）
        private static readonly string[][] UpgradeBenefits =
        {
            new[] { "烤东西耗火 2 → 1 根，解锁蘑菇、鱼和肉", "解锁煮茶；烤东西少耗 1.0° 体温" },
            new[] { "夜里醒来体温 +1.0°", "夜里醒来体温再 +1.0°（共 +2.0°）" },
            new[] { "摇树体温消耗 3.0° → 2.0°", "摇树体温消耗 2.0° → 1.0°" },
            new[] { "每天多来 1 位普通客人（一半的机会）", "多来 1 位的机会 70%，其中 40% 再多 1 位" },
        };
        private int _noteDay = -1;
        private readonly bool[] _noteDone = new bool[8];
        private readonly float[] _strikeAt = new float[8];
        private readonly float[] _matchFlare = new float[8];
        private readonly float[] _bounce = new float[UiKit.BagSlots]; // 〔2026-12-13 Claude 改〕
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
            if (_leather) { Destroy(_leather); _leather=null; }
            if (_bagOpen) { _bagOpen=false; UiKit.Modal=false; _held=_trash=-1; }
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
            _mercury = _shownRoom; // 〔2026-12-12 Claude 新建〕
            _mercuryVel = 0f;
            _snow = -1f;
            _noteDay = -1;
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
            bool night = (st.Day > _lastDay && _lastEnding != Ending.Spring) || (st.Ending != Ending.None && _lastEnding == Ending.None);
            if (night)
            {
                BeginDiary(st, null);
            }
            else
            {
                int dr = st.RoomTemperature - _lastRoom;
                if (dr != 0 && ShowRoomThermometer)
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
                        _bagBounce = 1f; // 〔2026-12-12 Claude 新建〕挎包颠一下
                        if (barShown && !_bagOpen && _bagRect.width > 0f) // 〔2026-12-12 Claude 新建〕包收着：数字冒在挎包上
                            UiKit.Float("+" + d + " " + GameText.Item((ItemId)i), new Vector2(_bagRect.center.x, _bagRect.y), UiKit.Warm, 24f);
                        else if (barShown && _barRect.width > 0f)
                        {
                            Rect slot = UiKit.BagSlotRect(_barRect, i); // 〔2026-12-13 Claude 改〕两排背包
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
                // 〔2026-12-12 Codex 改〕只在实际寒潮结算播放，预览、预报和日记重绘均不触发。
                else if (e.Key.StartsWith("night.coldwave."))
                    UiKit.Play(UiKit.Sound.ColdWave, 0.8f);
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
                Texture2D ic = UiKit.Current != null ? UiKit.Current.iconCrystal : null;
                if (ic != null) // 〔2026-12-13 Claude 改〕飞的冰晶用用户给的冰晶图，边飞边转
                {
                    Matrix4x4 keep = GUI.matrix;
                    GUIUtility.RotateAroundPivot(t * 240f + i * 37f, p);
                    GUI.DrawTexture(new Rect(p.x - sz * 0.75f, p.y - sz * 0.75f, sz * 1.5f, sz * 1.5f), ic, ScaleMode.ScaleToFit);
                    GUI.matrix = keep;
                }
                else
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
            bool fireOut = false; // 〔2026-12-13 Claude 新建〕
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
                    else if (e.Key == "night.fire.out") // 〔2026-12-13 Claude 改〕夜里体温分档后，火灭单独记一条（在 night.body 前面）
                    {
                        burning = false;
                        fireOut = true;
                    }
                    else if (e.Key.StartsWith("night.body.") && !fireOut)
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
            if (r != null) // 〔2026-12-13 Claude 新建〕GDD 数值总表第 11 条
                foreach (LogEntry e in r.Log)
                    if (e.Key.StartsWith("night.coldwave."))
                        AddLine("昨夜寒潮，屋里冷得格外快。", UiKit.InkRed);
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
                if (!morning.Endless && morning.Day >= cfg.DaysToSurvive)
                    AddLine("明天是最后一天了，再撑一下。", UiKit.Ink);
                // 〔2026-12-13 Claude 新建〕GDD 数值总表第 11 条：寒潮当天提示（预报按好感 / 风铃分精度，等 WinterUI 的来客板做）
                int wave = game.ColdWaveIndex(morning.Day);
                if (wave >= 0 && wave < cfg.ColdWaveLossBonuses.Length)
                    AddLine("今晚寒潮，室温会额外多流失 " + cfg.ColdWaveLossBonuses[wave] + " 度。", UiKit.InkRed);
                if (next != null) // 〔2026-12-13 Claude 改〕特殊动物按概率来，不再说「一定会来」
                    AddLine("明天把屋子烧到 " + next.RequiredTemperature + "°，" + GameText.Short(next) + "也许会来。", UiKit.Ink);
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
            {
                _endingAt=Time.unscaledTime;
                return;
            }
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
            StepScene(st, dt);
            StepDiary(dt);

            // 屋里右键物品栏：生吃（不花火柴）
            bool room = hotspots == null || hotspots.Open == RoomHotspot.None;
            if ((room || hotspots.Settled) && _phase == Phase.None && (_bagOpen || !UiKit.Modal) && (Input.GetKeyDown(KeyCode.B) || Input.GetKeyDown(KeyCode.Tab) || (_bagOpen && Input.GetKeyDown(KeyCode.Escape)))) ToggleBag();

            // 〔2026-12-13 沃克巴蒂 新建〕屋里右键点设施：升级面板（WinterUI 的「右键设施升级」，按裁定改发 main 的 UpgradeCommand）
            if (_upgradeOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                    CloseUpgrade();
            }
            else if (_phase == Phase.None && room && !UiKit.Modal && !_bagOpen && Input.GetMouseButtonDown(1)
                && controller != null && controller.cam != null && hotspots != null
                && !UiKit.OverUiScreen(Input.mousePosition))
            {
                Vector2 gui = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                if (!(_barRect.width > 0f && _barRect.Contains(gui)))
                {
                    Vector2 world = controller.cam.ScreenToWorldPoint(Input.mousePosition);
                    for (int i = 0; i < hotspots.spots.Count; i++)
                    {
                        RoomHotspotDef def = hotspots.spots[i];
                        if (def == null || def.clickArea == null || !def.clickArea.OverlapPoint(world))
                            continue;
                        if (TryFacility(def.id, out FacilityId facility))
                        {
                            _upgradeFacility = facility;
                            _upgradeOpen = true;
                            UiKit.Modal = true;
                            UiKit.Play(UiKit.Sound.Select, 0.8f);
                        }
                        break;
                    }
                }
            }
        }

        /// <summary>〔2026-12-13 沃克巴蒂 新建〕房间里能升级的四个交互点 → Core 的 FacilityId。</summary>
        private static bool TryFacility(RoomHotspot id, out FacilityId facility)
        {
            switch (id)
            {
                case RoomHotspot.Fireplace: facility = FacilityId.Fireplace; return true;
                case RoomHotspot.Bed: facility = FacilityId.Bed; return true;
                case RoomHotspot.Tree: facility = FacilityId.Tree; return true;
                case RoomHotspot.Window: facility = FacilityId.Window; return true;
                default: facility = FacilityId.Fireplace; return false;
            }
        }

        private void CloseUpgrade()
        {
            _upgradeOpen = false;
            UiKit.Modal = false;
            UiKit.Play(UiKit.Sound.Drop, 0.7f);
        }

        /// <summary>〔2026-12-13 Claude 新建〕吃背包里一样东西：熟的发 EatCooked，生的发 EatRaw。都不用火柴。</summary>
        public static bool Eat(GreyboxController controller, ItemId item, Vector2 gui)
        {
            if (!ItemKinds.IsCooked(item))
                return EatRaw(controller, item, gui);
            if (controller == null || controller.Session == null)
                return false;
            ExecResult r = controller.Run(new DayCommand(DayAction.EatCooked, item));
            if (r.Check.Ok)
            {
                UiKit.Play(UiKit.Sound.Pick, 0.8f, 1.1f);
                return true;
            }
            UiKit.Play(UiKit.Sound.Refuse, 0.9f);
            UiKit.Float(GameText.Item(item) + GameText.Reason(r.Check.ReasonKey), gui + new Vector2(0f, -50f * UiKit.Scale), new Color(1f, 0.66f, 0.56f), 22f);
            return false;
        }

        /// <summary>
        /// 〔2026-12-13 Claude 新建〕GDD 数值总表第 10 条：包里有夜灯油，挎包打开时上排左边出一个小按钮「点夜灯油」：+2 根火柴、体温 −1，每天 1 次。
        /// 正式的背包「特殊」页（每件道具一个「使用」按钮）在 WinterUI 里做。
        /// </summary>
        private void DrawLampOil(GameState st, float s)
        {
            int n = st.Inventory[ItemId.LampOil];
            if (n <= 0 || _barRect.width <= 0f)
                return;
            Rect row = UiKit.CookedRowRect(_barRect);
            Rect r = new Rect(_barRect.x, row.y + row.height * 0.2f, row.x - _barRect.x - 8f * s, row.height * 0.6f);
            if (r.width < 120f * s)
                r = new Rect(row.x - 220f * s, r.y, 212f * s, r.height);
            string label = st.LampOilUsed ? "今天已点过灯" : "点夜灯油 ×" + n;
            if (UiKit.Button(r, label, "", Mathf.RoundToInt(18f * s), !st.LampOilUsed) && !st.LampOilUsed)
            {
                ExecResult res = controller.Run(new UseItemCommand(ItemId.LampOil));
                UiKit.Play(res.Check.Ok ? UiKit.Sound.Pick : UiKit.Sound.Refuse, 0.8f);
                UiKit.Float(res.Check.Ok ? "+2 根火柴，体温 −1" : GameText.Reason(res.Check.ReasonKey), r.center,
                    res.Check.Ok ? UiKit.Warm : new Color(1f, 0.66f, 0.56f), 24f);
            }
            if (r.Contains(Event.current.mousePosition))
                Tip("夜灯油：多 2 根火柴（多做 2 件事），体温 −1。每天只能点一次。", s);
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

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕屋里的东西跟着屋里的事走（ART_BIBLE 8.1）：
        /// 水银是一根弹簧（约 2 秒到位，冲过一点点再落回）；物品栏上的雪 12° 以下最厚、45° 以上化光，开窗那阵风再压一层；
        /// 雪在化的时候，物品栏前沿隔一会儿滴一滴水。
        /// </summary>
        private void StepScene(GameState st, float dt)
        {
            float h = Mathf.Min(dt, 0.05f);
            _mercuryVel += ((st.RoomTemperature - _mercury) * 12f - _mercuryVel * 3.8f) * h;
            _mercury += _mercuryVel * h;

            float target = Mathf.InverseLerp(45f, 12f, st.RoomTemperature);
            if (_snow < 0f)
                _snow = target;
            if (UiKit.GustAt > _gustSeen)
            {
                _gustSeen = UiKit.GustAt;
                if (Time.time - UiKit.GustAt < 1f)
                    _snow = Mathf.Min(1f, _snow + 0.35f);
            }
            bool melting = _snow > target + 0.01f;
            _snow = Mathf.MoveTowards(_snow, target, dt * (melting ? 0.04f : 0.15f)); // 化得慢（半分钟左右），积得快

            bool room = hotspots == null || hotspots.Open == RoomHotspot.None;
            if (room && !_wasRoom && Time.time - UiKit.GustAt < 20f)
                _draftAt = Time.time; // 刚从开着窗的窗口回来：屋里还有风
            _wasRoom = room;

            for (int i = _drips.Count - 1; i >= 0; i--)
                if (Time.time - _drips[i].y > 1.1f)
                    _drips.RemoveAt(i);
            _dripWait -= dt;
            if (melting && _snow > 0.03f && _dripWait <= 0f)
            {
                _drips.Add(new Vector2(Random.Range(0.04f, 0.96f), Time.time));
                _dripWait = Random.Range(0.35f, 0.9f);
            }
            _bagBounce = Mathf.MoveTowards(_bagBounce, 0f, dt / 0.5f);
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
                if (ShowRoomThermometer) DrawThermometer(game, st, s);
                if (room)
                {
                    DrawDayDial(game, st, s); // 〔2026-12-12 Claude 新建〕
                    DrawNote(game, st, s);
                }
                if (_phase==Phase.None && (room || hotspots.Settled)) DrawBag(s);
                if (_bagOpen) PackPage(st);
                if (_upgradeOpen && _phase == Phase.None) UpgradePage(game, st); // 〔2026-12-13 沃克巴蒂 新建〕右键设施升级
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
            if (UiKit.Current != null && UiKit.Current.hudPanel != null)
            {
                DrawHudPanel(game, st, s, UiKit.Current.hudPanel);   // 〔2026-12-13 Claude 新建〕用户给的整块状态栏图
                return;
            }
            _plaqueBottom = 198f * s;   // 〔2026-12-13 Claude 新建〕温度计挂在它下面
            Rect box = new Rect(14f * s, 10f * s, 352f * s, 128f * s);
            Rect paper = UiKit.Board(box, 0.5f * s);
            GUI.Label(new Rect(paper.x + 8f * s, paper.y, 200f * s, 40f * s), "第 " + st.Day + " 天",
                UiKit.Text(Mathf.RoundToInt(30f * s), UiKit.Ink, TextAnchor.MiddleLeft, true));
            int left = Mathf.Max(0, cfg.DaysToSurvive - st.Day);
            GUI.Label(new Rect(paper.x, paper.y + 4f * s, paper.width - 6f * s, 36f * s), st.Endless ? "无尽挑战 · 第 " + st.Day + " 天" : left > 0 ? "再撑 " + left + " 天开春" : "最后一天",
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
            // 〔2026-12-13 Claude 改〕字换成用户给的小图标（心 = 体温、火苗 = 炉火、冰晶），没图时还写字
            UiKit kit = UiKit.Current;
            Rect bp = UiKit.Board(_bodyRect, 0.36f * s);
            StatLabel(new Rect(bp.x + shiver, bp.y, bp.width, bp.height), kit != null ? kit.iconHeart : null, "体温 ",
                GameText.Body(Mathf.RoundToInt(_shownBody)), cold ? new Color(0.25f, 0.42f, 0.66f) : UiKit.Ink, s);
            Rect fp = UiKit.Board(_fireRect, 0.36f * s);
            bool burning = st.Fire >= game.Config.MinimumBurningFire;
            StatLabel(fp, kit != null ? kit.iconFlame : null, "火 ", st.Fire.ToString(), burning ? UiKit.Ink : UiKit.InkRed, s);
            float cpk = 1f + 0.14f * _crystalPulse; // 冰晶落进去时牌子鼓一下
            Rect cpr = new Rect(_crystalRect.center.x - _crystalRect.width * cpk * 0.5f, _crystalRect.center.y - _crystalRect.height * cpk * 0.5f, _crystalRect.width * cpk, _crystalRect.height * cpk);
            Rect cp = UiKit.Board(cpr, 0.36f * s);
            StatLabel(cp, kit != null ? kit.iconCrystal : null, "冰晶 ", Mathf.RoundToInt(_shownCrystals).ToString(), UiKit.Ink, s);

            Vector2 m = Event.current.mousePosition;
            if (_bodyRect.Contains(m))
                Tip("体温降到 0 就熬不过冬天。吃东西、在暖屋里睡觉会回升；摇树、烤东西要花力气。", s);
            else if (_fireRect.Contains(m))
                Tip("炉火 " + st.Fire + " / " + game.Config.MaxFire + "：每做一件事少 1。火越旺，屋里越往高处暖（每次最多 3°）。", s);
            else if (_crystalRect.Contains(m))
                Tip("冰晶是客人付的钱。屋里比客人要的更暖，夜里他们还会留下取暖费。", s);
        }

        // ---------- 〔2026-12-13 Claude 新建〕左上状态栏（用户给的图：「擦掉火柴字样，用这一版」「ui小图标替换」「写代码录入随时间的游戏天数」）----------
        // ui_hud_panel.png 里的位置（图的像素，原点左上），和 ui_hud_panel.json 一致（tools/art/cut_hud_panel.py 量的）
        private const float HudW = 714f, HudH = 428f;
        private const float HudShowW = 540f;                                   // 1080 高的屏幕上画多宽
        private static readonly Vector2 HudCalDay = new Vector2(208.2f, 151.2f), HudCalTian = new Vector2(246f, 162f), HudCalSub = new Vector2(216.6f, 193.2f);
        private static readonly Rect HudCalRect = new Rect(152.4f, 70.8f, 128.4f, 135.6f);
        private static readonly Vector2 HudLabel = new Vector2(374.4f, 157.2f);   // 火柴盒红标签：写「剩几根 / 一共几根」
        private const float HudMatchX0 = 426f, HudMatchX1 = 552f, HudMatchH = 11.52f;
        private static readonly float[] HudMatchY = { 124.8f, 136.2f, 147.6f, 159.6f, 171f, 182.4f, 193.8f, 205.8f };   // 8 根火柴各自中线，从上往下
        private const int HudAliveRow = 0, HudBurntRow = 6;                   // 新火柴、烧过的火柴各拿哪一行的样子盖上去
        private const float HudBurntHeadX = 492f;                              // 烧过的火柴头（刚划的那根在这里呲地亮）
        private static readonly Vector3[] HudDiscs = { new Vector3(205.2f, 318f, 48f), new Vector3(328.2f, 319.2f, 48f), new Vector3(446.4f, 319.2f, 48f) };   // 体温、炉火、冰晶：圆心 x、y、半径
        private static readonly Vector2[] HudIcons = { new Vector2(202.8f, 301.8f), new Vector2(328.2f, 305.4f), new Vector2(447.6f, 304.8f) };
        private const float HudDiscNumY = 337.2f;
        private float _plaqueBottom = 198f;

        private void DrawHudPanel(GameSession game, GameState st, float s, Texture2D tex)
        {
            GameConfig cfg = game.Config;
            float k = HudShowW * s / HudW;
            Rect box = new Rect(6f * s, 2f * s, HudW * k, HudH * k);
            _plaqueBottom = box.yMax - 14f * s;
            GUI.DrawTexture(box, tex, ScaleMode.StretchToFill);
            System.Func<float, float, Vector2> P = (x, y) => new Vector2(box.x + x * k, box.y + y * k);
            Color ink = new Color(0.24f, 0.14f, 0.09f), inkSoft = new Color(0.36f, 0.25f, 0.17f);

            // 挂历：冬至后第几天 + 再撑几天开春（天数跟 st.Day 走，睡一觉翻一页）
            int left = Mathf.Max(0, cfg.DaysToSurvive - st.Day);
            Vector2 d = P(HudCalDay.x, HudCalDay.y);
            GUI.Label(new Rect(d.x - 40f * k, d.y - 34f * k, 80f * k, 68f * k), st.Day.ToString(), UiKit.Text(Mathf.RoundToInt(54f * k), ink, TextAnchor.MiddleCenter, true));
            Vector2 t = P(HudCalTian.x, HudCalTian.y);
            GUI.Label(new Rect(t.x - 16f * k, t.y - 16f * k, 32f * k, 32f * k), "天", UiKit.Text(Mathf.RoundToInt(24f * k), ink, TextAnchor.MiddleCenter, true));
            string sub = st.Endless ? "无尽挑战 · 第 " + st.Day + " 天" : left > 0 ? "再撑 " + left + " 天开春" : "最后一天";
            GUIStyle subSt = UiKit.Text(Mathf.RoundToInt(16f * k), inkSoft, TextAnchor.MiddleCenter);
            float maxW = HudCalRect.width * k * 0.92f;
            while (subSt.fontSize > 8 && subSt.CalcSize(new GUIContent(sub)).x > maxW)   // 「再撑 10 天开春」放不下就缩一号
                subSt.fontSize--;
            Vector2 sp = P(HudCalSub.x, HudCalSub.y);
            GUI.Label(new Rect(sp.x - maxW * 0.5f, sp.y - 12f * k, maxW, 24f * k), sub, subSt);
            Rect cal = new Rect(box.x + HudCalRect.x * k, box.y + HudCalRect.y * k, HudCalRect.width * k, HudCalRect.height * k);

            // 火柴盒：8 行，没用的盖「新火柴」那一行，用掉的盖「烧过的」那一行；标签写 5 / 8
            int total = cfg.ActionsPerDay;
            Vector2 lb = P(HudLabel.x, HudLabel.y);
            GUI.Label(new Rect(lb.x - 50f * k, lb.y - 30f * k, 100f * k, 60f * k), st.ActionsRemaining + "/" + total,
                UiKit.Text(Mathf.RoundToInt(34f * k), new Color(0.98f, 0.93f, 0.82f), TextAnchor.MiddleCenter, true));
            float rowW = HudMatchX1 - HudMatchX0;
            for (int i = 0; i < HudMatchY.Length; i++)
            {
                bool alive = i < st.ActionsRemaining;
                if (i >= total)
                    alive = false;   // 一天不到 8 件事时，多出来的那几根当烧过的
                float srcY = HudMatchY[alive ? HudAliveRow : HudBurntRow] - HudMatchH * 0.5f;
                Rect uv = new Rect(HudMatchX0 / HudW, 1f - (srcY + HudMatchH) / HudH, rowW / HudW, HudMatchH / HudH);
                Vector2 o = P(HudMatchX0, HudMatchY[i] - HudMatchH * 0.5f);
                GUI.DrawTextureWithTexCoords(new Rect(o.x, o.y, rowW * k, HudMatchH * k), tex, uv);
                float f = i < _matchFlare.Length ? _matchFlare[i] : 0f;
                if (f > 0.001f)   // 刚划掉的那根：火柴头呲地亮一下、冒一缕烟
                {
                    Vector2 head = P(HudBurntHeadX, HudMatchY[i]);
                    UiKit.Glow(new Rect(head.x - 22f * s, head.y - 22f * s, 44f * s, 44f * s), UiKit.FireOrange, 0.9f * f);
                    UiKit.Dot(new Rect(head.x - 6f * s * f, head.y - 8f * s * f, 12f * s * f, 16f * s * f), new Color(1f, 0.85f, 0.45f, f));
                    for (int q = 0; q < 3; q++)
                    {
                        float tt = 1f - f;
                        float py = head.y - (10f + 40f * tt + q * 9f) * s;
                        float px = head.x + Mathf.Sin((tt * 3f + q) * 2.4f) * 5f * s;
                        UiKit.Dot(new Rect(px - 5f * s, py - 5f * s, 10f * s, 10f * s), new Color(0.75f, 0.73f, 0.72f, 0.45f * f));
                    }
                }
            }
            Rect matches = new Rect(box.x + 330f * k, box.y + 112f * k, (HudMatchX1 - 330f) * k, 108f * k);

            // 三块原木切片：小图标 + 数字
            UiKit kit = UiKit.Current;
            Rect DiscRect(int i) { Vector2 c = P(HudDiscs[i].x, HudDiscs[i].y); float r = HudDiscs[i].z * k; return new Rect(c.x - r, c.y - r, r * 2f, r * 2f); }
            _bodyRect = DiscRect(0);
            _fireRect = DiscRect(1);
            _crystalRect = DiscRect(2);
            bool cold = st.BodyTemperature < 300;
            bool burning = st.Fire >= cfg.MinimumBurningFire;
            float shiver = cold ? Mathf.Sin(Time.time * 40f) * 1.5f * s : 0f;
            float pulse = 1f + 0.14f * _crystalPulse;   // 冰晶落进去时图标鼓一下
            Texture2D[] icons = { kit.iconHeart, kit.iconFlame, kit.iconCrystal };
            string[] names = { "体温", "火", "冰晶" };
            string[] values = { GameText.Body(Mathf.RoundToInt(_shownBody)), st.Fire.ToString(), Mathf.RoundToInt(_shownCrystals).ToString() };
            Color[] colors = { cold ? new Color(0.25f, 0.42f, 0.66f) : ink, burning ? ink : UiKit.InkRed, ink };
            for (int i = 0; i < 3; i++)
            {
                float dx = i == 0 ? shiver : 0f;
                float ih = 40f * k * (i == 2 ? pulse : 1f);
                Vector2 ic = P(HudIcons[i].x, HudIcons[i].y);
                if (icons[i] != null)
                {
                    float iw = ih * icons[i].width / Mathf.Max(1f, icons[i].height);
                    GUI.DrawTexture(new Rect(ic.x + dx - iw * 0.5f, ic.y - ih * 0.5f, iw, ih), icons[i], ScaleMode.ScaleToFit);
                }
                else
                    GUI.Label(new Rect(ic.x - 40f * k, ic.y - 14f * k, 80f * k, 28f * k), names[i], UiKit.Text(Mathf.RoundToInt(18f * k), ink, TextAnchor.MiddleCenter, true));
                Vector2 nc = P(HudDiscs[i].x, HudDiscNumY);
                GUI.Label(new Rect(nc.x + dx - 50f * k, nc.y - 16f * k, 100f * k, 32f * k), values[i], UiKit.Text(Mathf.RoundToInt(24f * k), colors[i], TextAnchor.MiddleCenter, true));
            }

            Vector2 m = Event.current.mousePosition;
            if (cal.Contains(m))
                Tip("冬至后第 " + st.Day + " 天。" + (st.Endless ? "无尽挑战 · 第 " + st.Day + " 天" : left > 0 ? "再撑 " + left + " 天就开春了。" : "熬过今晚就开春了。"), s);
            else if (matches.Contains(m))
                Tip("火柴 = 今天还能做几件事。添柴、摇树、烤东西各用 1 根；生吃、交易、开窗不用。用完就天黑了。", s);
            else if (_bodyRect.Contains(m))
                Tip("体温降到 0 就熬不过冬天。吃东西、在暖屋里睡觉会回升；摇树、烤东西要花力气。", s);
            else if (_fireRect.Contains(m))
                Tip("炉火 " + st.Fire + " / " + cfg.MaxFire + "：每做一件事少 1。火越旺，屋里越往高处暖（每次最多 3°）。", s);
            else if (_crystalRect.Contains(m))
                Tip("冰晶是客人付的钱。屋里比客人要的更暖，夜里他们还会留下取暖费。", s);
        }

        /// <summary>〔2026-12-13 Claude 新建〕状态牌里一行：左边小图标、右边数字；没图标时写「名字 数字」。</summary>
        internal static void StatLabel(Rect paper, Texture2D icon, string name, string value, Color color, float s)
        {
            GUIStyle st = UiKit.Text(Mathf.RoundToInt(22f * s), color, TextAnchor.MiddleCenter, true);
            if (icon == null)
            {
                GUI.Label(paper, name + value, st);
                return;
            }
            float ih = Mathf.Min(paper.height * 0.82f, 34f * s);
            float iw = ih * icon.width / Mathf.Max(1f, icon.height);
            float tw = st.CalcSize(new GUIContent(value)).x;
            float gap = 6f * s;
            float x = paper.center.x - (iw + gap + tw) * 0.5f;
            GUI.DrawTexture(new Rect(x, paper.center.y - ih * 0.5f, iw, ih), icon, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(x + iw + gap, paper.y, tw + 4f * s, paper.height), value, UiKit.Text(st.fontSize, color, TextAnchor.MiddleLeft, true));
        }

        // ---------- 温度计 + 特殊客人 ----------

        // 〔2026-12-12 Claude 新建〕ui_thermometer.png 里的位置（都是图的像素，原点左上），和 ui_thermometer.json 一致（tools/art/cut_thermometer.py 量的）
        private const float ThermoW = 430f, ThermoH = 1040f;
        private const float ThermoTubeX = 177f, ThermoTubeW = 20f, ThermoTubeTop = 242f;
        private const float ThermoY0 = 814.9f, ThermoPxPerDeg = 7.46f;   // d 度那一行 = y0 − pxPerDeg × d
        private const float ThermoBulbY = 815.5f, ThermoHeadX = 257f;
        private const float ThermoNailX = 182f, ThermoNailY = 99f;        // 顶上那颗钉子（晃的时候绕着它转）
        private const float ThermoNumberY = 884f;                         // 红泡下面那块空白，写现在几度
        private const float ThermoSmallH = 240f, ThermoBigH = 620f;       // 〔2026-12-13 Claude 新建〕缩小、放大时的高（1080 高的屏幕上）
        private bool _thermoBig;
        private float _thermoOpenT;
        private static readonly Color MercuryRed = new Color(0.86f, 0.12f, 0.09f, 1f);   // 和图里画好的红泡一个颜色
        private static readonly Color MercuryLight = new Color(1f, 0.55f, 0.45f, 0.8f);
        private static Vector3[] _frostSpots;

        /// <summary>
        /// 〔2026-12-12 Claude 改〕温度计换成用户给的木框温度计（ART_BIBLE 8.1 第 1 条），钉在左边墙上：
        /// 水银由这里画，跟室温像弹簧一样爬；室温低于 30° 玻璃上起霜，越冷越多；开窗那阵风让它在钉子上晃几下、霜也厚一下；
        /// 特殊客人是钉在刻度右边的小圆纸片（挤在一起的钉到木框上），够暖了就亮；红线系在外婆建议的睡前室温上。
        /// 图没挂上（没跑搭场景）时还用原来的告示板画法。
        /// </summary>
        // 〔2026-12-12 Codex 改〕#52 窗台整段不绘制温度计，也不注册点击区、风摆和客人提示。
        private bool ShowRoomThermometer => hotspots == null || hotspots.Open != RoomHotspot.Window;

        private void DrawThermometer(GameSession game, GameState st, float s)
        {
            UiKit kit = UiKit.Current;
            if (kit == null || kit.thermometer == null)
            {
                DrawThermometerBoard(game, st, s);
                return;
            }
            // 〔2026-12-13 Claude 改〕用户：「室温温度计常驻缩小状态，点击后放大，再次点击缩小，在左上角（体温下面）」。
            // 平时缩成 240 高挂在体温牌下面，点一下 0.25 秒长到 620，再点缩回去；字号跟着一起缩放
            _thermoOpenT = Mathf.MoveTowards(_thermoOpenT, _thermoBig ? 1f : 0f, Time.unscaledDeltaTime / 0.25f);
            float te = _thermoOpenT * _thermoOpenT * (3f - 2f * _thermoOpenT);
            float k = Mathf.Lerp(ThermoSmallH, ThermoBigH, te) * s / ThermoH;
            float fk = k / (ThermoBigH * s / ThermoH);   // 字号比例：放大时 1
            Rect img = new Rect(14f * s, _plaqueBottom, ThermoW * k, ThermoH * k);   // 〔2026-12-13 Claude 改〕挂在状态栏下面（换了大状态栏以后不再是固定 198）
            Event ev = Event.current;
            if (ev.type == EventType.MouseDown && ev.button == 0 && img.Contains(ev.mousePosition))
            {
                _thermoBig = !_thermoBig;
                UiKit.Play(UiKit.Sound.Tap, 0.5f, _thermoBig ? 1.15f : 0.95f);
                ev.Use();
            }
            if (!_thermoBig && _thermoOpenT < 0.01f && img.Contains(ev.mousePosition))
                UiKit.Glow(new Rect(img.x - 10f * s, img.y - 10f * s, img.width + 20f * s, img.height + 20f * s), UiKit.Warm, 0.35f);   // 鼠标放上去微微发亮：能点
            Vector2 nail = new Vector2(img.x + ThermoNailX * k, img.y + ThermoNailY * k);
            float since = Time.time - UiKit.GustAt;
            float swing = since >= 0f && since < 3f ? 5f * Mathf.Exp(-since * 1.5f) * Mathf.Sin(since * 8f) : 0f;
            Matrix4x4 prevMatrix = GUI.matrix;
            if (Mathf.Abs(swing) > 0.01f)
                GUIUtility.RotateAroundPivot(swing, nail);

            UiKit.Block(img);
            GUI.DrawTexture(img, kit.thermometer, ScaleMode.StretchToFill);
            System.Func<float, float> Y = v => img.y + (ThermoY0 - ThermoPxPerDeg * Mathf.Max(0f, v)) * k;
            float tx = img.x + ThermoTubeX * k, tw = ThermoTubeW * k;
            float bulbY = img.y + ThermoBulbY * k;

            // 水银：从红泡往上，到现在的室温（超过 77° 就顶满）
            float my = Mathf.Clamp(Y(_mercury), img.y + (ThermoTubeTop + 4f) * k, bulbY - 2f * k);
            Rect col = new Rect(tx + 5f * k, my, tw - 11f * k, bulbY - my);
            UiKit.Fill(col, MercuryRed);
            UiKit.Fill(new Rect(col.x + col.width * 0.2f, my + col.width * 0.4f, col.width * 0.22f, Mathf.Max(0f, col.height - col.width)), MercuryLight);
            UiKit.Dot(new Rect(col.x - 0.5f * k, my - col.width * 0.5f, col.width + 1f * k, col.width), MercuryRed);
            _mercuryTop = new Vector2(tx + tw, my);

            // 霜：室温低于 30° 开始起，越冷越多；开窗那阵风再加一层，4 秒退回
            float frost = Mathf.InverseLerp(30f, 8f, _shownRoom) + (since >= 0f && since < 4f ? 0.5f * (1f - since / 4f) : 0f);
            if (frost > 0.01f)
                DrawThermoFrost(img, k, Mathf.Clamp01(frost));

            GUI.Label(new Rect(img.x + 100f * k, img.y + (ThermoNumberY - 26f) * k, 172f * k, 52f * k), Mathf.RoundToInt(_shownRoom) + "°",
                UiKit.Text(Mathf.RoundToInt(Mathf.Max(12f, 24f * s * fk)), UiKit.Ink, TextAnchor.MiddleCenter, true));

            // 外婆建议的睡前室温：一根红线系在玻璃管上，结头垂两根线头
            int want = RoomActions.SuggestedSleep(game.Config, st.Day);
            float wy = Y(want);
            Color thread = new Color(0.70f, 0.14f, 0.10f, 0.95f);
            UiKit.Fill(new Rect(tx - 4f * k, wy - 2f * k, tw + 8f * k, 4f * k), thread);
            UiKit.Dot(new Rect(tx - 9f * k, wy - 4f * k, 8f * k, 8f * k), thread);
            UiKit.Fill(new Rect(tx - 8f * k, wy, 2.5f * k, 16f * k), thread);
            UiKit.Fill(new Rect(tx - 4.5f * k, wy, 2.5f * k, 11f * k), thread);

            Vector2 m = Event.current.mousePosition;
            string tip = null;
            if (new Rect(tx - 14f * k, wy - 10f * k, tw + 26f * k, 30f * k).Contains(m))
                tip = "外婆说：第 " + st.Day + " 天睡前，屋里最好有 " + want + "°。";
            else if (new Rect(tx - 6f * k, img.y + ThermoTubeTop * k, tw + 12f * k, bulbY - img.y - ThermoTubeTop * k).Contains(m))
                tip = "屋里现在 " + st.RoomTemperature + "°。添柴、添木炭火就旺，屋里一点点暖起来。";

            // 特殊客人：小圆纸片钉在刻度右边；和上一个挤在一起就钉到木框上，一根细线连回刻度
            List<GuestDef> specials = new List<GuestDef>();
            foreach (GuestDef g in game.Config.Guests)
                if (g.IsSpecial)
                    specials.Add(g);
            specials.Sort((a, b) => a.RequiredTemperature.CompareTo(b.RequiredTemperature));
            List<GuestDef> joining = game.SpecialsAtOrBelow(st.RoomTemperature);
            float size = 64f * k;
            float lastA = float.MaxValue, lastB = float.MaxValue;
            for (int i = 0; i < specials.Count; i++)
            {
                GuestDef g = specials[i];
                bool reached = st.RoomTemperature >= g.RequiredTemperature;
                bool here = st.WindowOpened && st.TodayVisitors.Contains(g.Id);
                float gy = Y(g.RequiredTemperature);
                float cx = img.x + ThermoHeadX * k;
                if (lastA - gy < size * 0.95f && lastB - gy >= size * 0.95f)
                {
                    cx = img.x + 345f * k;
                    lastB = gy;
                }
                else
                    lastA = gy;
                float cy = gy + (reached ? Mathf.Sin(Time.time * 3f + i) * 1.5f * k : 0f);
                Rect head = new Rect(cx - size * 0.5f, cy - size * 0.5f, size, size);
                UiKit.Fill(new Rect(tx + tw, gy - 0.6f * k, Mathf.Max(0f, head.x - tx - tw + 4f * k), 1.4f * k), new Color(0.30f, 0.20f, 0.13f, 0.55f));
                if (reached || here)
                    UiKit.Glow(head, UiKit.Warm, 0.55f + 0.15f * Mathf.Sin(Time.time * 3f + i));
                UiKit.Badge(head, string.Empty, UiKit.Ink, 10);
                Sprite sp = (int)g.Id < guestSprites.Length ? guestSprites[(int)g.Id] : null;
                Color tint = reached || here ? Color.white : new Color(0.38f, 0.36f, 0.40f, 0.8f);
                if (sp != null)
                    UiKit.DrawSpritePart(new Rect(head.x + head.width * 0.11f, head.y + head.height * 0.08f, head.width * 0.78f, head.height * 0.78f), sp, new Rect(0.12f, 0.52f, 0.76f, 0.48f), tint);
                else
                    GUI.Label(head, GameText.Short(g).Substring(0, 1), UiKit.Text(Mathf.RoundToInt(Mathf.Max(9f, 16f * s * fk)), UiKit.Ink, TextAnchor.MiddleCenter, true));
                UiKit.Dot(new Rect(head.center.x - 4f * k, head.y - 1f * k, 8f * k, 8f * k), new Color(0.35f, 0.33f, 0.32f, 1f)); // 钉子
                if (head.Contains(m))
                    tip = GuestTip(g, st, here, reached, joining);
            }
            GUI.matrix = prevMatrix;
            if (tip != null)
                Tip(tip, s);
        }

        /// <summary>〔2026-12-12 Claude 新建〕温度计上客人头像的说明（两种温度计画法共用）。</summary>
        private static string GuestTip(GuestDef g, GameState st, bool here, bool reached, List<GuestDef> joining)
        {
            string name = GameText.Short(g) + " · 要 " + g.RequiredTemperature + "°";
            if (here)
                return name + "：在窗外了。屋里别冷到 " + (g.RequiredTemperature - GameSession.SpecialLeaveMargin) + "° 以下，不然会走。";
            if (st.WindowOpened)
                return name + "：今天的窗已经开过了，明天再请。";
            if (reached && joining.Contains(g))
                return name + "：现在开窗就会来。";
            if (reached)
                return name + "：够暖了，但窗口一次最多来 2 位特殊客人，更挑剔的先来。";
            return name + "：还差 " + (g.RequiredTemperature - st.RoomTemperature) + "°。";
        }

        /// <summary>〔2026-12-12 Claude 新建〕玻璃管和面板边上的霜：一层白雾 + 一粒粒冰花，越冷冰花越多（固定的位置，不会闪）。</summary>
        private static void DrawThermoFrost(Rect img, float k, float frost)
        {
            if (_frostSpots == null)
            {
                System.Random rnd = new System.Random(7);
                _frostSpots = new Vector3[46];
                for (int i = 0; i < _frostSpots.Length; i++)
                {
                    float x, y;
                    if (i % 3 != 2) // 三分之二贴着玻璃管
                    {
                        x = ThermoTubeX - 8f + (float)rnd.NextDouble() * (ThermoTubeW + 16f);
                        y = ThermoTubeTop + (float)rnd.NextDouble() * (ThermoBulbY - 40f - ThermoTubeTop);
                    }
                    else // 其余在面板四个角
                    {
                        bool top = rnd.NextDouble() < 0.5;
                        bool left = rnd.NextDouble() < 0.5;
                        x = (left ? 112f : 236f) + (float)rnd.NextDouble() * 40f;
                        y = top ? 215f + (float)rnd.NextDouble() * 50f : 850f + (float)rnd.NextDouble() * 50f;
                    }
                    _frostSpots[i] = new Vector3(x, y, 5f + (float)rnd.NextDouble() * 9f);
                }
            }
            float tx = img.x + ThermoTubeX * k, top0 = img.y + ThermoTubeTop * k;
            UiKit.Fill(new Rect(tx, top0, ThermoTubeW * k, (ThermoBulbY - 30f - ThermoTubeTop) * k), new Color(0.92f, 0.96f, 1f, 0.38f * frost));
            for (int i = 0; i < _frostSpots.Length; i++)
            {
                float show = Mathf.Clamp01(frost * 1.4f - (float)i / _frostSpots.Length);
                if (show <= 0f)
                    continue;
                Vector3 f = _frostSpots[i];
                float r = f.z * k;
                UiKit.Dot(new Rect(img.x + f.x * k - r * 0.5f, img.y + f.y * k - r * 0.5f, r, r), new Color(0.94f, 0.97f, 1f, 0.75f * show));
            }
        }

        /// <summary>没有温度计图时的老画法：木框告示板上画刻度和玻璃管。</summary>
        private void DrawThermometerBoard(GameSession game, GameState st, float s)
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
                    tip = GuestTip(g, st, here, reached, joining); // 〔2026-12-12 Claude 改〕两种画法共用
            }
            if (tip != null)
                Tip(tip, s);
        }

        // ---------- 外婆的便签 ----------

        /// <summary>〔2026-12-13 Claude 新建〕UI #59：第一天在窗口被挡回来过（便签没做完），回屋后便签一闪一闪地亮，直到开窗。</summary>
        public static bool NoteHint;

        /// <summary>〔2026-12-13 Claude 新建〕UI #59：第一天便签上还没做完的第一件事（窗口那块提示用）；都做完了返回 null。</summary>
        public static string FirstUnfinishedTutorialTask(GameState st)
        {
            if (st.Day != 1)
                return null;
            if (st.TutorialStep < 2)
                return "添一根木头、一块木炭";
            if (st.TutorialStep < 4)
                return "摇两下小茶树";
            if (st.MealsCookedToday < 2)
                return "在壁炉里烤两次果子";
            return null;
        }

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

            // 〔2026-12-12 Claude 新建〕刚做完的那一项：笔从左到右划过去（沙沙一声）。新的一天、刚读档时已经做完的直接画成划掉的
            bool fresh = _noteDay != st.Day;
            _noteDay = st.Day;
            for (int i = 0; i < tasks.Count && i < _noteDone.Length; i++)
            {
                bool done = tasks[i].Value == 1;
                if (fresh)
                    _strikeAt[i] = -10f;
                else if (done && !_noteDone[i])
                {
                    _strikeAt[i] = Time.time;
                    UiKit.Play(UiKit.Sound.Wipe, 0.35f, 1.7f);
                }
                _noteDone[i] = done;
            }

            float s2 = s;
            float lineH = 34f * s2;
            float w = 390f * s2;
            float h = 100f * s2 + lineH * tasks.Count; // 〔2026-12-12 Codex 改〕末行避开边框
            // 〔2026-12-13 Claude 改〕有 ui_note.png（用户给的木框羊皮纸）就用它：宽按原图比例不拉，只按行数拉高中间那段纸
            UiKit kit = UiKit.Current;
            Texture2D noteTex = kit != null ? kit.note : null;
            float k = 0f;
            if (noteTex != null)
            {
                w = 540f * s2;
                k = w / noteTex.width;
                h = Mathf.Max((NotePad.y + NotePad.w) * k + 32f * s2 + lineH * tasks.Count, (NoteBorder.y + NoteBorder.w) * k + 8f * s2);
            }
            Rect box = new Rect(Screen.width - w - 14f * s2, 10f * s2, w, h);
            // 〔2026-12-12 Claude 新建〕开过窗回到屋里：屋里还有风，便签绕着顶上的钉子翻几下
            float since = Time.time - _draftAt;
            float flutter = since >= 0f && since < 3f ? 2.5f * Mathf.Exp(-since * 1.2f) * Mathf.Sin(since * 10f) : 0f;
            Matrix4x4 prevMatrix = GUI.matrix;
            if (Mathf.Abs(flutter) > 0.01f)
                GUIUtility.RotateAroundPivot(flutter, new Vector2(box.center.x, box.y + 6f * s2));
            Rect paper;
            if (st.WindowOpened || st.Day != 1)
                NoteHint = false;
            if (NoteHint && noteTex != null) // 〔2026-12-13 Claude 新建〕UI #59：被窗口挡回来，便签沿外框一闪一闪
                UiKit.OutlineTexture(box, noteTex, UiKit.Warm, 0.45f + 0.35f * Mathf.Sin(Time.time * 4f), 5f * s2);
            else if (NoteHint)
                UiKit.Glow(box, UiKit.Warm, 0.35f + 0.25f * Mathf.Sin(Time.time * 4f));
            if (noteTex != null)
            {
                UiKit.Block(box);
                UiKit.Nine(box, noteTex, NoteBorder, k);
                paper = new Rect(box.x + NotePad.x * k, box.y + NotePad.y * k, w - (NotePad.x + NotePad.z) * k, h - (NotePad.y + NotePad.w) * k);
            }
            else
                paper = UiKit.Board(box, 0.55f * s2);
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
                    // 〔2026-12-12 Claude 改〕一笔划过去：0.45 秒从左画到右，两道线错开一点像手画的
                    float tw = Mathf.Min(st2.CalcSize(new GUIContent(tasks[i].Key)).x, tr.width);
                    float p = i < _strikeAt.Length ? Mathf.Clamp01((Time.time - _strikeAt[i]) / 0.45f) : 1f;
                    p = 1f - (1f - p) * (1f - p);
                    float len = (tw + 4f * s2) * p;
                    UiKit.Fill(new Rect(tr.x - 2f * s2, tr.center.y - 1f * s2, len, 2f * s2), new Color(0.42f, 0.29f, 0.19f, 0.85f));
                    UiKit.Fill(new Rect(tr.x + 4f * s2, tr.center.y + 1.5f * s2, Mathf.Max(0f, len - 10f * s2), 1.2f * s2), new Color(0.42f, 0.29f, 0.19f, 0.45f));
                }
                y += lineH;
            }
            GUI.matrix = prevMatrix;
        }

        // 〔2026-12-13 Claude 新建〕ui_note.png 的九宫格边框和写字区域（贴图像素：左、上、右、下），tools/art/cut_note.py 出图时量的。
        // 上边 = 雪 + 木梁 + 纸的豁口；下边 = 叶子、卷角、底梁（都不拉伸）；中间那段素纸按行数拉高。
        private static readonly Vector4 NoteBorder = new Vector4(140f, 110f, 140f, 216f);
        private static readonly Vector4 NotePad = new Vector4(140f, 92f, 148f, 196f); // 〔2026-12-13 Claude 改〕下边留到卷轴顶上，末行不压卷轴

        private static KeyValuePair<string, int> Task(string text, int state)
        {
            return new KeyValuePair<string, int>(text, state);
        }

        // ---------- 物品栏（屋里和壁炉里共用的画法） ----------

        /// <summary>
        /// 〔2026-12-12 Claude 改〕挎包放在左下角，代替一直摆在屏幕底下的物品栏（用户：「左边的背包替换的是现在的 UI」）。
        /// 点一下（或按 B）物品栏从包里滑出来，再点收回去；进了东西挎包颠一下。没有挎包图时物品栏一直开着。
        /// </summary>
        private void DrawBag(float s)
        {
            UiKit kit = UiKit.Current;
            if (kit == null || kit.bag == null)
            {
                _bagOpen = true;
                _bagRect = new Rect(0f, 0f, 0f, 0f);
                return;
            }
            float w = 172f * s;
            float h = w * kit.bag.height / kit.bag.width;
            _bagRect = new Rect(24f * s, Screen.height - h - 14f * s, w, h);
            Vector2 m = Event.current.mousePosition;
            bool hover = _bagRect.Contains(m) && !UiKit.Modal;
            float b = Mathf.Sin(_bagBounce * Mathf.PI);
            float kx = 1f + 0.06f * b + (hover ? 0.04f : 0f), ky = 1f - 0.08f * b + 0.12f * b * b + (hover ? 0.04f : 0f);
            Rect d = new Rect(_bagRect.center.x - w * kx * 0.5f, _bagRect.yMax - h * ky, w * kx, h * ky);
            UiKit.Block(_bagRect);
            if (hover || _bagOpen)   // 〔2026-12-13 Claude 改〕用户：挎包高亮也描边，淡淡的，不要方块光
                UiKit.OutlineTexture(d, kit.bag, UiKit.Warm, _bagOpen ? 0.7f : 0.55f, 4f * s);
            GUI.DrawTexture(d, kit.bag, ScaleMode.StretchToFill);
            if (hover && Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                ToggleBag();
                Event.current.Use();
            }
            if (hover)
                Tip(_bagOpen ? "挎包（B）：点一下收起来" : "挎包（B）：点开看包里的东西。能生吃的右键吃；要烤、要烧的拿去壁炉。", s);
        }

        // 〔2026-12-12 Codex 改〕#67
        static Texture2D PrepareLeather(Texture2D original)
        {
            if(!original)return null;
            int w=original.width,h=original.height;
            var tmp=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var prev=RenderTexture.active;
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,true);
            try{
                Graphics.Blit(original,tmp);RenderTexture.active=tmp;
                tex.ReadPixels(new Rect(0,0,w,h),0,0,false);
            }finally{RenderTexture.active=prev;RenderTexture.ReleaseTemporary(tmp);}
            var pixels=tex.GetPixels32();
            // 〔2026-12-12 Codex 改〕纸边有一根细墨线，先按邻域区分皮革和纸张，再回填轮廓。
            var outside=new bool[pixels.Length];
            var queue=new System.Collections.Generic.Queue<int>();
            bool Paper(int i){
                var c=pixels[i];
                return c.a<32 || (c.r>143 && c.g>119 && c.b>86 && c.g*100>c.r*74);
            }
            bool Border(int i){
                if(Paper(i))return true;
                int x=i%w,y=i/w;
                if(y<h*.021f)return true;
                if(x<5||x>=w-5||y<5||y>=h-5)return false;
                return (Paper(i-4)&&Paper(i+4)) || (Paper(i-4*w)&&Paper(i+4*w));
            }
            void Push(int i){

                if(outside[i])return;
                if(!Border(i))return;
                outside[i]=true;queue.Enqueue(i);
            }
            for(int i=0;i<w;i++){Push(i);Push(i+w*(h-1));}
            for(int i=0;i<h;i++){Push(i*w);Push(i*w+w-1);}
            while(queue.Count>0){
                int i=queue.Dequeue();
                if(i%w>0)Push(i-1);
                if(i%w<w-1)Push(i+1);
                if(i>=w)Push(i-w);
                if(i+w<pixels.Length)Push(i+w);
            }
            for(int i=0;i<pixels.Length;i++){
                if(!outside[i])continue;
                pixels[i]=new Color32(52,31,22,0);
            }
            {
                for(int y=1;y<h-1;y++)for(int x=1;x<w-1;x++){
                    int i=y*w+x;
                    if(!outside[i] && (outside[i-1]||outside[i+1]||outside[i-w]||outside[i+w]))
                        pixels[i]=new Color32(47,26,20,200);
                }
            }
            tex.wrapMode=TextureWrapMode.Clamp;
            tex.SetPixels32(pixels);tex.Apply(true,true);return tex;
        }
        Texture2D _leather;
        int _held = -1, _trash = -1;
        // 〔2026-12-12 Codex 改〕#54/#67 共用 WinterUI 的设计坐标和 main 的物品编号。
        Texture2D _emptySlot;
        int _selected=-1;
        bool _moving;
        void PackPage(GameState st)
        {
            float u=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            Rect R(float x,float y,float w,float h)=>new Rect(Screen.width*.5f+(x-640)*u,Screen.height*.5f+(y-360)*u,w*u,h*u);
            int F(int n)=>Mathf.Max(10,Mathf.RoundToInt(n*u));
            void Label(Rect r,string str,int n,Color tint,bool bold=true)=>
                GUI.Label(r,str,UiKit.Text(F(n),tint,TextAnchor.MiddleCenter,bold));
            var ev=Event.current;
            var m=ev.mousePosition;
            var all=new Rect(0,0,Screen.width,Screen.height);
            UiKit.Block(all);
            UiKit.Fill(all,new Color(.07f,.04f,.03f,.65f));
            if(!_leather)_leather=PrepareLeather(Resources.Load<Texture2D>("Winter/ui_bag_grid"));
            if(!_emptySlot)_emptySlot=Resources.Load<Texture2D>("Winter/EmptySlot");
            var bag=R(213,25,435.5f,524.5f);
            if(_leather)GUI.DrawTexture(bag,_leather);
            else UiKit.Board(bag,u);
            Label(R(365,74,137,44),"背  包",27,UiKit.Warm);
            var bar=R(232,553,400,93);
            UiKit.Bar(bar);
            UiKit.Board(R(683,61,381,570),u);
            if(UiKit.Current && UiKit.Current.iconCrystal)
                GUI.DrawTexture(R(780,108,53,53),UiKit.Current.iconCrystal,ScaleMode.ScaleToFit);
            Label(R(839,110,129,45),"冰晶    "+st.Crystals,23,UiKit.Ink);
            Label(R(210,654,440,34),"拖动或点两格交换     /     右键食用",17,UiKit.Warm,false);

            void Icon(Rect r,int v,bool hot)
            {
                int k=v/100-1;
                var sprite=k<itemSprites.Length?itemSprites[k]:null;
                float line=Mathf.Min(22*u,r.height*.32f);
                var pic=new Rect(r.x+5*u,r.y+3*u,r.width-10*u,r.height-line-5*u);
                if(sprite)
                {
                    if(hot)UiKit.OutlineSprite(pic,sprite,UiKit.Warm,.55f,3*u);
                    UiKit.DrawSprite(pic,sprite,Color.white);
                }
                else Label(pic,GameText.Item((ItemId)k),13,UiKit.Ink);
                Label(new Rect(r.x,r.yMax-line-2*u,r.width,line),"×"+v%100,15,UiKit.Ink);
            }
            if(_selected>=st.Cells.Length || (_selected>=0 && st.Cells[_selected]==0))
                _selected=_trash=_held=-1;
            if(ev.type==EventType.MouseDrag && _held>=0)_moving=true;
            int hover=-1;
            for(int i=0;i<Pack.Limit;i++)
            {
                int j=i-Pack.Quick,col=j%3,row=j/3;
                var r=i<Pack.Quick?UiKit.SlotRect(bar,i):
                    R(213+(col==0?84:col==1?174:275),25+(row==0?135:row==1?255:374),col==0?74:81,row==2?96:100);
                if(i>=st.Cells.Length)
                {
                    UiKit.Fill(r,new Color(.15f,.09f,.1f,.77f));
                    Label(r,"+",22,UiKit.Warm);
                    continue;
                }
                if(i<Pack.Quick && _emptySlot)GUI.DrawTexture(r,_emptySlot);
                if(r.Contains(m))hover=i;
                if(i==_selected)UiKit.Fill(r,new Color(1,.65f,.18f,.26f));
                if(st.Cells[i]!=0 && (!_moving || i!=_held))Icon(r,st.Cells[i],hover==i || i==_selected);
            }
            int info=_trash>=0?_trash:_selected;
            int value=info>=0?st.Cells[info]:0;
            var id=(ItemId)(value/100-1);
            Label(R(724,181,299,43),value==0?"背包    "+(st.Cells.Length-Pack.Quick)+" / 9":GameText.Item(id)+"    "+value%100+" / 10",23,UiKit.Ink);
            Label(R(722,231,303,40),value==0?"每格最多存放 10 份":info<Pack.Quick?"随身携带":"存放在背包",18,UiKit.Ink,false);
            bool Button(float y,string label,bool enabled)=>UiKit.Button(R(749,y,248,56),label,null,F(20),enabled);
            bool oil=id==ItemId.LampOil;
            bool edible=value!=0 && (oil || Session.Check(new DayCommand(ItemKinds.IsCooked(id)?DayAction.EatCooked:DayAction.EatRaw,id)).Ok);
            if(Button(292,oil?"使用灯油":"食用一份",edible && _trash<0))
            {
                if(oil)controller.Run(new UseItemCommand(id));else Eat(controller,id,m);
                _selected=-1;
            }
            var bin=R(749,359,248,56);
            if(Button(359,_trash>=0?"确认遗弃整格？":"垃圾桶 · 拖入丢弃",value!=0))
            {
                if(_trash>=0){controller.Run(new PackCommand(PackAction.Discard,_trash));_selected=_trash=-1;}
                else _trash=info;
            }
            bool max=st.Cells.Length==Pack.Limit;
            if(_trash>=0){if(Button(439,"取消",true))_trash=-1;}
            else if(Button(439,max?"背包已满级":"扩充 3 格 · 12 冰晶",!max && st.Crystals>=Pack.Cost))
                controller.Run(new PackCommand(PackAction.Expand));
            if(Button(507,"收起背包    B",true)){ToggleBag();return;}
            if(ev.type==EventType.MouseDown && hover>=0)
            {
                _trash=-1;
                if(ev.button==1 && st.Cells[hover]!=0)
                {
                    var item=(ItemId)(st.Cells[hover]/100-1);
                    if(item==ItemId.LampOil)controller.Run(new UseItemCommand(item));else Eat(controller,item,m);
                    _selected=-1;
                }
                else if(ev.button==0)
                {
                    if(_selected>=0 && _selected!=hover)
                    {
                        controller.Run(new PackCommand(PackAction.Swap,_selected,hover));
                        _selected=-1;
                    }
                    else if(st.Cells[hover]!=0){_held=_selected=hover;_moving=false;}
                }
                ev.Use();
            }
            if(_held<0)return;
            if(_moving)Icon(new Rect(m.x-40*u,m.y-40*u,80*u,80*u),st.Cells[_held],false);
            if(ev.rawType==EventType.MouseUp)
            {
                if(bin.Contains(m))_trash=_held;
                else if(hover>=0 && hover!=_held)
                {
                    controller.Run(new PackCommand(PackAction.Swap,_held,hover));
                    _selected=-1;
                }
                _held=-1;
                _moving=false;
            }
        }

        private void ToggleBag()
        {
            _bagOpen = !_bagOpen;
            UiKit.Modal = _bagOpen; _held = _trash = _selected = -1; _moving=false;
            UiKit.Play(_bagOpen ? UiKit.Sound.Pick : UiKit.Sound.Drop, 0.7f);
        }

        /// <summary>
        /// 〔2026-12-13 沃克巴蒂 新建〕右键设施弹出来的升级面板。Core 是 main 的 UpgradeCommand（10 / 20 冰晶，最高 3 级，不用火柴）。
        /// 效果文案照 main 的 GameConfig 写：壁炉看 Recipes / CookingFireCostByLevel，床看 BedBodyBonusByLevel，
        /// 茶树看 TreeBodyChangesByLevel，窗口看 Window*Chance。
        /// </summary>
        void UpgradePage(GameSession game, GameState st)
        {
            float u = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            Rect R(float x, float y, float w, float h) => new Rect(Screen.width * .5f + (x - 640) * u, Screen.height * .5f + (y - 360) * u, w * u, h * u);
            int F(int n) => Mathf.Max(10, Mathf.RoundToInt(n * u));
            void Label(Rect r, string str, int n, Color tint, bool bold = true) =>
                GUI.Label(r, str, UiKit.Text(F(n), tint, TextAnchor.MiddleCenter, bold));

            Rect all = new Rect(0, 0, Screen.width, Screen.height);
            UiKit.Block(all);
            UiKit.Fill(all, new Color(.07f, .04f, .03f, .65f));
            UiKit.Board(R(317, 180, 646, 360), u);

            GameConfig cfg = game.Config;
            int idx = (int)_upgradeFacility;
            int level = st.FacilityLevels.TryGetValue(_upgradeFacility, out int lv) ? lv : 1;
            int max = cfg.UpgradeCosts.Length + 1; // 3 级
            bool can = level < max;
            int price = can ? cfg.UpgradeCosts[level - 1] : 0;
            string place = idx < UpgradePlaces.Length ? UpgradePlaces[idx] : _upgradeFacility.ToString();

            Label(R(360, 232, 560, 42), place + "    Lv." + level + "    ·    冰晶 " + st.Crystals, 26, UiKit.Ink);
            Label(R(350, 300, 580, 55), can && idx < UpgradeBenefits.Length ? UpgradeBenefits[idx][level - 1] : "已达最高等级", 22, UiKit.Ink);

            if (UiKit.Button(R(382, 403, 250, 56), can ? "升级  ·  " + price + " 冰晶" : "已满级", null, F(20), can))
            {
                ExecResult r = controller.Run(new UpgradeCommand(_upgradeFacility));
                UiKit.Play(r.Check.Ok ? UiKit.Sound.Pick : UiKit.Sound.Refuse, 0.8f);
                if (r.Check.Ok)
                {
                    UiKit.Float("❄  " + place + "  Lv." + (level + 1) + "     −" + price + " 冰晶", R(640, 180, 0, 0).center, UiKit.Warm, 24f);
                    CloseUpgrade();
                    return;
                }
                UiKit.Float(GameText.Reason(r.Check.ReasonKey), R(640, 360, 0, 0).center, new Color(1f, 0.66f, 0.56f), 24f);
            }
            if (UiKit.Button(R(653, 403, 233, 56), "返回", null, F(20), true))
                CloseUpgrade();
        }

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕屏幕正上方的日夜转盘（ui_daydial.png，ui_kit_v1.jpg 整张等比例缩小，上沿贴着屏幕顶）。鼠标放上去：第几天、今天还能做几件事。
        /// 〔2026-12-12 Claude 改〕指针跟实际进度转：原图画死的指针已擦掉，这里画木杆 + 圆头（ui_daydial_knob），铜扣（ui_daydial_cap）盖在最上面。
        /// 一早指着右边太阳，火柴用完转到左边月亮；每用一件事，指针弹一下再停（弹簧）。
        /// </summary>
        private void DrawDayDial(GameSession game, GameState st, float s)
        {
            UiKit kit = UiKit.Current;
            if (kit == null || kit.daydial == null)
                return;
            float w = Mathf.Max(360f * s, Mathf.Min(DialWidth * s, Screen.width - 2f * 570f * s)); // 〔2026-12-13 Claude 改〕窄屏（16:10）时收窄，别压右上的便签
            float k = w / kit.daydial.width;
            float h = kit.daydial.height * k;
            // 图最上面 16 像素是透明边，往上挪掉，木框上沿正好贴屏幕顶（用户：「转盘上部贴着屏幕上顶」）
            Rect r = new Rect((Screen.width - w) * 0.5f, -DialTopPad * k, w, h);
            UiKit.Block(new Rect(r.x, 0f, w, r.yMax));
            GUI.DrawTexture(r, kit.daydial, ScaleMode.StretchToFill);

            if (kit.daydialCap != null)
            {
                int total = Mathf.Max(1, game.Config.ActionsPerDay);
                float used = Mathf.Clamp01((total - st.ActionsRemaining) / (float)total);
                float target = Mathf.Lerp(DialStartDeg, DialEndDeg, used);
                if (!_dialInit)
                {
                    _dialAng = target;
                    _dialInit = true;
                }
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                if (Event.current.type == EventType.Repaint)
                {
                    _dialVel += ((target - _dialAng) * 30f - _dialVel * 5.5f) * dt;
                    _dialAng += _dialVel * dt;
                }

                Vector2 pivot = new Vector2(r.x + DialPivot.x * k, r.y + DialPivot.y * k);
                float len = DialHandLen * k;
                Matrix4x4 keep = GUI.matrix;
                GUIUtility.RotateAroundPivot(_dialAng, pivot); // 正角度 = 杆尖往左（往太阳）
                // 〔2026-12-13 Claude 改〕新图的木杆：深棕墨线描边、里面一道浅木色，比旧图粗
                float sw = 18f * k;
                UiKit.Dot(new Rect(pivot.x - sw * 0.5f, pivot.y, sw, len), new Color(0.16f, 0.10f, 0.06f, 1f));
                UiKit.Dot(new Rect(pivot.x - sw * 0.2f, pivot.y, sw * 0.4f, len), new Color(0.80f, 0.70f, 0.55f, 1f));
                if (kit.daydialKnob != null)
                {
                    float kw = kit.daydialKnob.width * k;
                    GUI.DrawTexture(new Rect(pivot.x - kw * 0.5f, pivot.y + len - kw * 0.5f, kw, kw), kit.daydialKnob);
                }
                GUI.matrix = keep;
                float cw = kit.daydialCap.width * k;
                GUI.DrawTexture(new Rect(pivot.x - cw * 0.5f, pivot.y - cw * 0.5f, cw, cw), kit.daydialCap);
            }

            if (r.Contains(Event.current.mousePosition))
                Tip("第 " + st.Day + " 天：今天还能做 " + st.ActionsRemaining + " 件事（指针从太阳转到月亮就天黑）。", s);
        }

        /// <summary>〔2026-12-12 Claude 新建〕雪在化：一滴水在物品栏前沿凝出来，再顺着木框滑下去。</summary>
        private void DrawDrips(Rect bar, float s)
        {
            float top = UiKit.BarTop(bar) + 3f * s;
            foreach (Vector2 d in _drips)
            {
                float t = (Time.time - d.y) / 1.1f;
                if (t < 0f || t > 1f)
                    continue;
                float x = bar.x + d.x * bar.width * 0.98f;
                float grow = Mathf.Clamp01(t / 0.35f);
                float fall = Mathf.Clamp01((t - 0.35f) / 0.65f);
                float y = top + fall * fall * bar.height * 0.8f;
                float a = 0.85f * (1f - Mathf.Clamp01((fall - 0.6f) / 0.4f));
                float w = 5f * s * grow, h = (6f + 4f * fall) * s * grow;
                UiKit.Dot(new Rect(x - w * 0.5f, y, w, h), new Color(0.78f, 0.88f, 1f, a));
                UiKit.Dot(new Rect(x - w * 0.2f, y + h * 0.2f, w * 0.35f, h * 0.35f), new Color(1f, 1f, 1f, a));
            }
        }

        /// <summary>
        /// 8 格物品栏里画东西。lifted = 正被拖着的那一格（画成空的），bounce = 刚多了东西的格子弹一下，
        /// shakeSlot / shakeX = 刚被拒绝的那一格左右晃（〔2026-12-12 Claude 新建〕「不行」要摇头）。
        /// </summary>
        public static void DrawItems(Rect bar, GameState st, Sprite[] sprites, int lifted, float[] bounce, int shakeSlot = -1, float shakeX = 0f)
        {
            for (int i = 0; i < UiKit.BagSlots; i++) // 〔2026-12-13 Claude 改〕UI #60：两排 14 格，格子 = ItemId
            {
                Rect slot = UiKit.BagSlotRect(bar, i);
                if (i == shakeSlot)
                    slot.x += shakeX;
                float b = bounce != null && i < bounce.Length ? bounce[i] : 0f;
                if (b > 0f)
                {
                    float k = 1f + 0.22f * Mathf.Sin(b * Mathf.PI);
                    slot = new Rect(slot.center.x - slot.width * k * 0.5f, slot.center.y - slot.height * k * 0.5f, slot.width * k, slot.height * k);
                }
                int count = st.Inventory[(ItemId)i];
                Sprite sp = sprites != null && i < sprites.Length ? sprites[i] : null;
                if (b > 0f)   // 〔2026-12-13 Claude 改〕进包时沿物品外轮廓亮一下（原来是方块光）
                {
                    if (sp != null)
                        UiKit.OutlineSprite(UiKit.ItemInner(slot), sp, UiKit.Warm, 0.8f * b, 3f * UiKit.Scale);
                    else
                        UiKit.Glow(slot, UiKit.Warm, 0.5f * b);
                }
                UiKit.Item(slot, sp, GameText.Item((ItemId)i), i == lifted ? Mathf.Max(0, count - 1) : count, i == lifted ? 0.5f : 1f);
            }
        }

        /// <summary>鼠标停在物品栏某一格上：写它是什么、怎么用。fireplace = 在壁炉里（说「拖进炉膛」）。</summary>
        public static void DrawBarTipFor(GameSession game, Rect bar, Sprite[] sprites, bool fireplace, float s)
        {
            Vector2 m = Event.current.mousePosition;
            for (int i = 0; i < UiKit.BagSlots; i++) // 〔2026-12-13 Claude 改〕两排
            {
                if (!UiKit.BagSlotRect(bar, i).Contains(m))
                    continue;
                ItemId item = (ItemId)i;
                GameConfig cfg = game.Config;
                int n = game.State.Inventory[item];
                string t = GameText.Item(item) + " ×" + n;
                int raw;
                if (ItemKinds.IsCooked(item)) // 〔2026-12-13 Claude 新建〕UI #28
                {
                    ItemId r = ItemKinds.RawOf(item);
                    int gain = r == ItemId.Tea ? cfg.TeaBodyGain : cfg.CookedBodyGains[r];
                    int price;
                    cfg.CookedSalePrices.TryGetValue(item, out price);
                    t += "：点一下吃（体温 +" + (gain / 10f).ToString("0.0") + "，不用火柴）；开窗能卖给客人，" + price + " 冰晶起";
                }
                else if (GameText.IsFuel(item))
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

        // 〔2026-12-12 Codex 改〕#64 日记后进入分层结局。
        float _endingAt=-1;
        private void DrawEnding()
        {
            float t=Time.unscaledTime-_endingAt;
            var st=Session.State;
            bool spring=st.Ending==Ending.Spring;
            RoomActions.PaintScreen(spring?"end_good":"end_bad",t);
            if(t<2.2f)return;
            float u=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            Rect R(float x,float y,float w,float h)=>new Rect(Screen.width/2+x*u,Screen.height-y*u,w*u,h*u);
            var color=GUI.color;
            GUI.color=new Color(1,1,1,Mathf.Clamp01((t-2.2f)*2));
            int font=Mathf.RoundToInt(23*u);
            UiKit.Outlined(R(-420,160,840,54),$"第 {st.Day} 天    ·    认识 {st.MetGuests.Count} 位客人    ·    冰晶 {st.Crystals}",UiKit.Text(font,Color.white,TextAnchor.MiddleCenter,true),UiKit.Ink);
            if(spring && UiKit.Button(R(-268,99,258,66),"继续无尽挑战","",font))
            {
                if(controller.Run(new ContinueEndlessCommand()).Check.Ok)
                {
                    _endingAt=-1;
                    _diaryEnding=false;
                    TurnPage();
                }
            }
            else if(UiKit.Button(R(spring?10:-129,99,258,66),"再来一次","",font))
            {
                _endingAt=-1;
                _diaryEnding=false;
                _phase=Phase.None;
                controller.NewGame();
                FindFirstObjectByType<RoomActions>().ShowTitle();
            }
            GUI.color=color;
        }

        private void DrawDiary(float s)
        {
            if (_phase == Phase.None)
                return;
            if(_endingAt>=0){ DrawEnding(); return; }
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
            if (UiKit.Button(btn, _diaryEnding ? "继续" : "翻开新的一天", null, Mathf.RoundToInt(24f * s), ready) && ready)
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
