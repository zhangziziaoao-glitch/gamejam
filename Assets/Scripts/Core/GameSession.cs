using System;
using System.Linq;
using System.Collections.Generic;

namespace GameJam.Core
{
    // 〔2026-12-12 Codex 改〕#67
    public enum PackAction { Swap, Discard, Expand }
    public sealed class PackCommand : IGameCommand
    {
        public readonly PackAction Action;
        public readonly int A, B;
        public PackCommand(PackAction action, int a = 0, int b = 0) { Action = action; A = a; B = b; }
    }

    // Each nonempty cell encodes (kind * 100 + count). Kinds kind = ItemId + 1.
    public static class Pack
    {
        public const int Quick = 5, Row = 3, Initial = Quick + Row, Limit = Quick + 3*Row, Cost = 12;
        public static bool Add(int[] cells, int kind, int amount, bool bagFirst = true)
        {
            for (int pass = 0; pass < 2 && amount > 0; pass++)
            for (int j = 0; j < cells.Length && amount > 0; j++)
            {
                int i = (j + (bagFirst ? Quick : 0)) % cells.Length;
                if (pass == 0 ? cells[i]/100 != kind : cells[i] != 0) continue;
                int n = cells[i]%100, put = Math.Min(10 - n, amount);
                cells[i] = kind * 100 + n + put;
                amount -= put;
            }
            return amount == 0;
        }

        public static bool Sync(GameState s)
        {
            var cells = s.Cells;
            for (int k = 1; k <= s.Inventory.Counts.Length; k++)
            {
                int keep = s.Inventory.Counts[k-1];
                for (int j = 0; j < cells.Length; j++)
                {
                    if (cells[j]/100 != k) continue;
                    int n = Math.Min(keep, cells[j]%100);
                    cells[j] = n == 0 ? 0 : k*100+n;
                    keep -= n;
                }
            }
            for (int k = 1; k <= s.Inventory.Counts.Length; k++)
            {
                int missing = s.Inventory.Counts[k-1] - cells.Where(x => x/100 == k).Sum(x => x%100);
                if (!Add(cells,k,missing,true)) return false;
            }
            return true;
        }

        public static bool Valid(GameState s)
        {
            if (s.Cells.Length < Initial || s.Cells.Length > Limit || (s.Cells.Length-Initial)%Row != 0 ||
                s.Cells.Any(x => x != 0 && (x/100 < 1 || x/100 > s.Inventory.Counts.Length || x%100 < 1 || x%100 > 10))) return false;
            for (int i=1;i<=s.Inventory.Counts.Length;i++)
                if (s.Cells.Where(x => x/100 == i).Sum(x=>x%100) != s.Inventory.Counts[i-1]) return false;
            return true;
        }
    }

    public interface IGameCommand { }

    // 〔2026-12-12 Codex 改〕
    public enum DayAction { Fuel, Shake, Cook, EatRaw, ShakeSapling, EatCooked } // 〔2026-12-13 Claude 改〕加 EatCooked（吃包里烤好的，不用火柴）

    public sealed class DayCommand : IGameCommand
    {
        public DayAction Action { get; }
        public ItemId Item { get; }

        public DayCommand(DayAction action, ItemId item = ItemId.Wood)
        {
            Action = action;
            Item = item;
        }
    }

    // 〔2026-12-12 Claude 改〕开窗：2 位普通客人 + 室温已达标的特殊客人（GDD 9.2）。
    public sealed class OpenWindowCommand : IGameCommand { }

    public sealed class TradeCommand : IGameCommand
    {
        public GuestId Guest { get; }
        public ItemId Item { get; }
        public bool Buying { get; }

        /// <summary>〔2026-12-12 DSH 改〕一次成交几件；≥3 / ≥5 吃整批折扣。默认 1，老调用不用改。</summary>
        public int Quantity { get; }

        public TradeCommand(GuestId guest, ItemId item, bool buying, int quantity = 1)
        {
            Guest = guest;
            Item = item;
            Buying = buying;
            Quantity = quantity < 1 ? 1 : quantity;
        }
    }

    // 〔2026-12-12 Codex 改〕
    public sealed class SleepCommand : IGameCommand { }

    /// <summary>〔2026-12-13 Claude 新建〕春归结局之后，玩家选「继续无尽挑战」：结局清掉，翻到第 11 天接着过，
    /// 不再有春归，一直过到长冬为止（用户 2026-12-13 定）。</summary>
    public sealed class ContinueEndlessCommand : IGameCommand { }

    /// <summary>〔2026-12-13 Claude 新建〕用一件特殊道具（GDD 数值总表第 10 条），不用火柴。
    /// 暖手炉、护窗板：今晚生效（床边睡前用）；夜灯油：+2 根火柴、体温 −1，每天 1 次；风铃、高级茶不用点（风铃买了就生效，高级茶喝茶时自动用）。</summary>
    public sealed class UseItemCommand : IGameCommand
    {
        public ItemId Item { get; }
        public UseItemCommand(ItemId item) { Item = item; }
    }

    /// <summary>〔2026-12-13 Claude 新建〕升级设施：扣冰晶（UpgradeCosts，10 / 20），等级 +1，最高 3 级，不用火柴（GDD 数值总表第 7 条）。</summary>
    public sealed class UpgradeCommand : IGameCommand
    {
        public FacilityId Facility { get; }
        public UpgradeCommand(FacilityId facility) { Facility = facility; }
    }

    /// <summary>〔2026-12-13 Claude 新建〕以物易物（UI #27，接 WinterUI 的以物易物）：拿 1 件 Give 换客人 1 件 Take，不用火柴、不动冰晶。
    /// 客人要收 Give（卖给他的那张表，熟食人人都收）、要卖 Take（他卖的那张表，特殊道具不换）；两样不能是同一种；
    /// 两边都按同一把尺子（基础价，熟食按熟食价）比，Give ≥ Take 才换，不能白赚（UI #27「按买入价算」，两边加价一样就是比基础价）；每位客人每次来访只换 1 次。</summary>
    public sealed class ExchangeCommand : IGameCommand
    {
        public GuestId Guest { get; }
        public ItemId Give { get; }
        public ItemId Take { get; }
        public ExchangeCommand(GuestId guest, ItemId give, ItemId take) { Guest = guest; Give = give; Take = take; }
    }

    /// <summary>〔2026-12-13 Claude 新建〕扔掉（UI #20 垃圾桶）：扔 Count 个 Item，不用火柴。</summary>
    public sealed class DiscardCommand : IGameCommand
    {
        public ItemId Item { get; }
        public int Count { get; }
        public DiscardCommand(ItemId item, int count) { Item = item; Count = count; }
    }

    // 〔2026-12-12 Codex 改〕Shared by sleeping and the last paid action.
    public sealed class NightPreview
    {
        public int Loss { get; internal set; }
        public int MorningRoomTemperature { get; internal set; }
        public int MorningBodyTemperature { get; internal set; }
        public int BodyChange { get; internal set; }
        public Ending Ending { get; internal set; }
    }

    public sealed class Preview
    {
        public Preview(int fire, int roomTemperature, int bodyTemperature)
        {
            Fire = fire;
            RoomTemperature = roomTemperature;
            BodyTemperature = bodyTemperature;
        }

        public IReadOnlyList<GuestId> Visitors { get; internal set; } = Array.Empty<GuestId>();
        public NightPreview Night { get; internal set; }
        public bool EndsDay => Night != null;
        // 〔2026-12-12 Claude 改〕开窗预览：下一位还没达标的特殊客人、还差几度；来得及升到就要二次确认（GDD 9.2）。
        public GuestId? NextGuest { get; internal set; }
        public int? DegreesNeeded { get; internal set; }
        public bool RequiresConfirmation { get; internal set; }
        public int NightLoss { get; internal set; }
        public int NightBodyChange { get; internal set; }
        public Ending Ending { get; internal set; }
        public int CrystalChange { get; internal set; }
        /// <summary>〔2026-12-13 Claude 新建〕交易随机剧情多给的冰晶（不算进 CrystalChange，CrystalChange 只是这笔买卖的价）。</summary>
        public int StoryCrystals { get; internal set; }
        public int Fire { get; }
        public int RoomTemperature { get; }
        public int BodyTemperature { get; }
    }

    public sealed class CheckResult
    {
        internal CheckResult(bool ok, string reasonKey, Preview preview, bool costsAction = false)
        {
            CostsAction = costsAction;
            Ok = ok;
            ReasonKey = reasonKey;
            Preview = preview;
        }

        public bool CostsAction { get; }
        public bool Ok { get; }
        public string ReasonKey { get; }
        public Preview Preview { get; }
    }

    public sealed class ExecResult
    {
        internal ExecResult(CheckResult check, IReadOnlyList<LogEntry> log)
        {
            Check = check;
            Log = log;
        }

        public CheckResult Check { get; }
        public IReadOnlyList<LogEntry> Log { get; }
    }

    public sealed class LogEntry
    {
        public LogEntry(string key) { Key = key; }
        public string Key { get; }
    }

    public sealed class GameSession
    {
        public const string UnsupportedCommand = "command.unsupported";

        private GameSession(uint seed, GameConfig config)
        {
            Config = config;
            State = new GameState(config, new GameRandom(seed).State);
        }

        public GameConfig Config { get; }
        public GameState State { get; private set; }
        public event Action<GameState> StateChanged;

        public static GameSession NewGame(uint seed, GameConfig config = null)
        {
            var game = new GameSession(seed, config ?? new GameConfig());
            game.State.GuestRandomState = game.State.RandomState ^ 0x9E3779B9u;
            game.DrawOrdinaryGuests(game.State);
            game.State.ColdWaveDays.AddRange(game.ScheduleColdWaves(seed)); // 〔2026-12-13 Claude 新建〕
            Pack.Sync(game.State);
            return game;
        }

        /// <summary>
        /// 〔2026-12-13 Claude 新建〕GDD 数值总表第 11 条：开局排好整局寒潮。第 ColdWaveFirstDay 天起每天 ColdWaveChance%，
        /// 寒潮第二天不来，最多 ColdWaveMaxCount 次；连续 ColdWavePityDays 天没来，下一天必来。
        /// </summary>
        public List<int> ScheduleColdWaves(uint seed)
        {
            var random = new GameRandom(seed ^ 0xC01DC01Du);
            var days = new List<int>();
            int gap = 0;
            bool yesterday = false;
            for (int day = Config.ColdWaveFirstDay; day <= Config.DaysToSurvive && days.Count < Config.ColdWaveMaxCount; day++)
            {
                bool wave = !yesterday && (gap >= Config.ColdWavePityDays || random.NextInt(100) < Config.ColdWaveChance);
                if (wave) { days.Add(day); gap = 0; }
                else gap++;
                yesterday = wave;
            }
            return days;
        }

        /// <summary>〔2026-12-13 Claude 新建〕第 day 天晚上是第几次寒潮（0 起），不是寒潮夜返回 −1。界面的预报、「今晚寒潮」提示读这个。</summary>
        public int ColdWaveIndex(int day) => State.ColdWaveDays.IndexOf(day);

        // 〔2026-12-12 Codex 改〕Only Execute publishes the evaluated snapshot.
        public static GameSession Restore(GameState saved, GameConfig config = null)
        {
            if (saved == null) throw new ArgumentNullException(nameof(saved));
            var game = new GameSession(saved.RandomState, config ?? new GameConfig()) { State = saved.Snapshot() };
            if (game.State.TodayOrdinaryGuests.Count == 0 && game.State.Ending == Ending.None)
            {
                game.State.GuestRandomState = saved.RandomState ^ 0x9E3779B9u;
                game.DrawOrdinaryGuests(game.State);
            }
            Pack.Sync(game.State);
            return game;
        }

        public CheckResult Check(IGameCommand command) => Evaluate(command, false).Check;

        public ExecResult Execute(IGameCommand command) => Evaluate(command, true);

        private ExecResult Evaluate(IGameCommand command, bool commit)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            var next = State.Snapshot();
            var log = new List<LogEntry>();
            bool costs = command is DayCommand action && action.Action != DayAction.EatRaw && action.Action != DayAction.EatCooked; // 〔2026-12-13 Claude 改〕
            string reason;
            int loss = 0;
            int bodyChange = 0;
            // 〔2026-12-13 Claude 改〕春归后可以继续无尽挑战；别的结局照旧不能再操作。
            if (command is ContinueEndlessCommand) reason = ContinueEndless(next, log);
            else if (next.Ending != Ending.None) reason = "game.finished";
            else if (command is SleepCommand) reason = null;
            else if (command is DayCommand day) reason = ApplyDay(next, day, log);
            else if (command is OpenWindowCommand) reason = OpenWindow(next, log);
            else if (command is TradeCommand trade) reason = Trade(next, trade, log);
            else if (command is UpgradeCommand upgrade) reason = Upgrade(next, upgrade, log); // 〔2026-12-13 Claude 新建〕
            else if (command is UseItemCommand use) reason = UseItem(next, use, log); // 〔2026-12-13 Claude 新建〕
            else if (command is ExchangeCommand swap) reason = Exchange(next, swap, log); // 〔2026-12-13 Claude 新建〕
            else if (command is DiscardCommand drop) reason = Discard(next, drop, log); // 〔2026-12-13 Claude 新建〕
            else if (command is PackCommand p)
            {
                var cells = next.Cells;
                if (p.Action == PackAction.Expand)
                {
                    reason = cells.Length >= Pack.Limit ? "upgrade.max" : next.Crystals < Pack.Cost ? "pack.cost" : null;
                    if (reason == null)
                    {
                        Array.Resize(ref next.Cells, cells.Length + Pack.Row);
                        next.Crystals -= Pack.Cost;
                    }
                }
                else if ((uint)p.A >= cells.Length || cells[p.A]==0) reason="inventory.missing";
                else if (p.Action == PackAction.Discard)
                {
                    reason=Discard(next,new DiscardCommand((ItemId)(cells[p.A]/100-1),cells[p.A]%100),log);
                    cells[p.A]=0;
                }
                else if (p.Action == PackAction.Swap && (uint)p.B < cells.Length)
                {
                    (cells[p.A],cells[p.B])=(cells[p.B],cells[p.A]);
                    reason=null;
                }
                else reason=UnsupportedCommand;
            }
            else reason = UnsupportedCommand;
            if (reason==null && !Pack.Sync(next)) reason="pack.full";
            // 〔2026-12-12 Codex 改〕Freeze the action values before settlement.
            bool ok = reason == null;
            var result = ok ? next : State;
            bool settle = ok && (command is SleepCommand || costs && next.ActionsRemaining == 0);
            var preview = new Preview(result.Fire, result.RoomTemperature, result.BodyTemperature);
            if (settle)
            {
                SettleNight(next, log, out loss, out bodyChange);
                if (command is SleepCommand)
                    preview = new Preview(next.Fire, next.RoomTemperature, next.BodyTemperature);
                preview.Night = new NightPreview
                {
                    Loss = loss, BodyChange = bodyChange, Ending = next.Ending,
                    MorningRoomTemperature = next.RoomTemperature,
                    MorningBodyTemperature = next.BodyTemperature
                };
            }
            preview.NightLoss = loss;
            preview.NightBodyChange = bodyChange;
            preview.Ending = result.Ending;
            // 〔2026-12-12 Claude 改〕开窗的预览：开得了就是开窗后的来客；开不了（第一天还锁着）也照样告诉玩家「现在开窗会来谁」。
            if (command is OpenWindowCommand)
            {
                preview.Visitors = ok || State.WindowOpened ? result.TodayVisitors.AsReadOnly() : VisitorsIfOpened(State);
                var upcoming = State.WindowOpened ? null : NextSpecialAbove(State.RoomTemperature);
                if (upcoming != null)
                {
                    int degrees = upcoming.RequiredTemperature - State.RoomTemperature;
                    preview.NextGuest = upcoming.Id;
                    preview.DegreesNeeded = degrees;
                    preview.RequiresConfirmation = ok && degrees <= State.ActionsRemaining * Config.MaxRoomTemperatureStep;
                }
            }
            else preview.Visitors = result.TodayVisitors.AsReadOnly();
            preview.CrystalChange = result.Crystals - State.Crystals;
            if (ok && command is TradeCommand) // 〔2026-12-13 Claude 新建〕剧情多给的冰晶单独报，价钱显示不受影响
            {
                foreach (var entry in log)
                    if (entry.Key.StartsWith("story.trade.") && entry.Key.Contains(".gift."))
                        preview.StoryCrystals += Config.TradeStoryGiftCrystals;
                preview.CrystalChange -= preview.StoryCrystals;
            }
            if (settle && !Pack.Sync(next)) return new ExecResult(new CheckResult(false,"pack.full",preview,false),Array.Empty<LogEntry>());
            var check = new CheckResult(ok, reason, preview, costs);
            if (!ok || !commit) return new ExecResult(check, Array.Empty<LogEntry>());
            PublishState(next);
            return new ExecResult(check, log.AsReadOnly());
        }

        // 〔2026-12-12 Codex 改〕Draw once per morning, even when the tutorial is locked.
        private void DrawOrdinaryGuests(GameState state)
        {
            var pool = new List<GuestId>();
            foreach (var guest in Config.Guests)
                if (!guest.IsSpecial) pool.Add(guest.Id);
            var random = new GameRandom(state.GuestRandomState);
            state.TodayOrdinaryGuests.Clear();
            for (int i = 0; i < 2; i++)
            {
                int index = random.NextInt(pool.Count);
                state.TodayOrdinaryGuests.Add(pool[index]);
                pool.RemoveAt(index);
            }
            state.GuestRandomState = random.State;
        }

        private string OpenWindow(GameState state, List<LogEntry> log, bool automatic = false)
        {
            if (state.WindowOpened) return "window.open";
            if (!automatic && state.Day == 1 && state.MealsCookedToday < 2 &&
                Config.ActionsPerDay - state.ActionsRemaining < 6) return "window.tutorial";
            state.TodayVisitors.AddRange(VisitorsIfOpened(state)); // 〔2026-12-12 Claude 改〕加上达标的特殊客人
            // 〔2026-12-13 Claude 新建〕GDD 数值总表第 9 条：特殊动物第一次来，讲一段话（界面按 story.first.<客人> 弹对话框），附带冰晶。
            foreach (var id in state.TodayVisitors)
            {
                if (!FindGuest(id).IsSpecial || state.MetGuests.Contains(id)) continue;
                state.Crystals = checked(state.Crystals + Config.FirstStoryCrystals);
                log.Add(new LogEntry("story.first." + id));
            }
            state.WindowOpened = true;
            log.Add(new LogEntry(automatic ? "window.auto" : "window.opened"));
            return null;
        }

        // 〔2026-12-12 Claude 新建〕GDD 9.2：2 位普通客人，再加室温 ≥ 需求的特殊客人，按需求从高到低，最多 2 位。
        // 〔2026-12-13 Claude 改〕GDD 数值总表第 7、8 条：窗户 Lv2 50% 多 1 位普通客人，Lv3 70% 多 1 位、成了再 40% 多 1 位；
        // 特殊动物按概率来。概率每天清早定好（用当天的 GuestRandomState），所以开窗前的预览和真开窗一样。
        public IReadOnlyList<GuestId> VisitorsIfOpened(GameState state)
        {
            var list = new List<GuestId>(state.TodayOrdinaryGuests);
            list.AddRange(ExtraOrdinaryGuests(state));
            foreach (var guest in SpecialsIfOpened(state, state.RoomTemperature)) list.Add(guest.Id);
            return list.AsReadOnly();
        }

        /// <summary>〔2026-12-13 Claude 新建〕今天的第 salt 个随机数（0~99），整天不变。</summary>
        private static int DayRoll(GameState state, int salt)
        {
            var random = new GameRandom(state.GuestRandomState ^ ((uint)(salt + 1) * 0x9E3779B1u));
            random.NextUInt();
            return random.NextInt(100);
        }

        private List<GuestId> ExtraOrdinaryGuests(GameState state)
        {
            var extra = new List<GuestId>();
            int level = state.FacilityLevels[FacilityId.Window];
            int want = 0;
            if (level == 2 && DayRoll(state, 100) < Config.WindowLevelTwoChance) want = 1;
            if (level >= 3 && DayRoll(state, 100) < Config.WindowLevelThreeFirstChance)
                want = DayRoll(state, 101) < Config.WindowLevelThreeSecondChance ? 2 : 1;
            var pool = new List<GuestId>();
            foreach (var guest in Config.Guests)
                if (!guest.IsSpecial && !state.TodayOrdinaryGuests.Contains(guest.Id)) pool.Add(guest.Id);
            for (int i = 0; i < want && pool.Count > 0; i++)
            {
                int index = DayRoll(state, 110 + i) % pool.Count;
                extra.Add(pool[index]);
                pool.RemoveAt(index);
            }
            return extra;
        }

        /// <summary>〔2026-12-13 Claude 新建〕室温是 roomTemperature 时开窗，今天会来的特殊动物（需求从高到低，最多 2 位）。</summary>
        private List<GuestDef> SpecialsIfOpened(GameState state, int roomTemperature)
        {
            var list = new List<GuestDef>();
            foreach (var guest in Config.Guests)
            {
                if (!guest.IsSpecial) continue;
                int chance = roomTemperature >= guest.RequiredTemperature
                    ? (Config.SpecialChances.TryGetValue(guest.Id, out int c) ? c : 100)
                    : Config.SpecialChanceBelowTemperature;
                if (DayRoll(state, (int)guest.Id) < chance) list.Add(guest);
            }
            list.Sort((a, b) => b.RequiredTemperature.CompareTo(a.RequiredTemperature));
            if (list.Count > MaxSpecialVisitors) list.RemoveRange(MaxSpecialVisitors, list.Count - MaxSpecialVisitors);
            return list;
        }

        // 〔2026-12-12 Claude 新建〕室温已达标的特殊客人，需求从高到低，最多 MaxSpecialVisitors 位。
        // 〔2026-12-13 Claude 改〕改成「室温是这么多时开窗，今天会来的特殊动物」（含概率），温度计上的小纸片读这个。
        public List<GuestDef> SpecialsAtOrBelow(int roomTemperature)
        {
            return SpecialsIfOpened(State, roomTemperature);
        }

        // 〔2026-12-12 Claude 新建〕需求比当前室温高、最低的那位特殊客人；都够了返回 null。
        public GuestDef NextSpecialAbove(int roomTemperature)
        {
            GuestDef best = null;
            foreach (var guest in Config.Guests)
                if (guest.IsSpecial && guest.RequiredTemperature > roomTemperature &&
                    (best == null || guest.RequiredTemperature < best.RequiredTemperature)) best = guest;
            return best;
        }

        public const int MaxSpecialVisitors = 2;  // 〔2026-12-12 Claude 新建〕GDD 9.2
        public const int SpecialLeaveMargin = 2;  // 〔2026-12-12 Claude 新建〕GDD 9.2：室温跌破「需求 − 2」特殊客人离开

        // 〔2026-12-12 Claude 新建〕开窗后室温往下掉，特殊客人冷得受不了就走了（普通客人保底不走）。
        private void SpecialsLeave(GameState state, List<LogEntry> log)
        {
            if (!state.WindowOpened) return;
            for (int i = state.TodayVisitors.Count - 1; i >= 0; i--)
            {
                var guest = FindGuest(state.TodayVisitors[i]);
                if (!guest.IsSpecial || state.RoomTemperature >= guest.RequiredTemperature - SpecialLeaveMargin) continue;
                state.TodayVisitors.RemoveAt(i);
                log.Add(new LogEntry("guest.left." + guest.Id));
            }
        }

        private string Trade(GameState state, TradeCommand command, List<LogEntry> log)
        {
            if (!state.WindowOpened || !state.TodayVisitors.Contains(command.Guest)) return "trade.absent";
            var guest = FindGuest(command.Guest);
            int quantity = command.Quantity < 1 ? 1 : command.Quantity;
            foreach (var offer in Offers(guest, command.Buying, command.Item)) // 〔2026-12-13 Claude 改〕熟食每位客人都收
            {
                if (offer.Item != command.Item) continue;
                var key = (command.Guest, command.Item);
                state.Purchases.TryGetValue(key, out int count);
                int limit = command.Buying ? Config.BuyLimitPerItem : Config.SellLimitPerItem;
                if (ItemKinds.IsSpecial(command.Item)) // 〔2026-12-13 Claude 新建〕特殊道具每次来访 1 件；风铃整局 1 次
                {
                    limit = Config.SpecialBuyLimit;
                    if (command.Item == ItemId.WindChime && state.Inventory[ItemId.WindChime] > 0) return "trade.owned";
                }
                if (count + quantity > limit)
                    return command.Buying ? (count > 0 ? "trade.limit" : "trade.cap") : "trade.sellLimit";
                // 〔2026-12-12 Claude 改〕零卖每样最多 SellLooseLimit 件，再多只能整批（3 件 / 5 件，打折）——
                // 不然整批比一件件卖少拿钱，没人会选。
                if (!command.Buying && quantity < Config.BatchSmallQuantity && count + quantity > Config.SellLooseLimit)
                    return "trade.loose";
                int unit = command.Buying
                    ? PurchaseCrystals(state, guest, offer, command.Item)
                    : SaleCrystals(guest, offer);
                int total = BatchTotal(unit, quantity);
                if (command.Buying)
                {
                    if (state.Crystals < total) return "trade.funds";
                    state.Crystals = checked(state.Crystals - total);
                    state.Inventory.Add(command.Item, quantity);
                }
                else
                {
                    // 卖东西：先看自己有没有这么多货，再看客人的钱包还够不够。
                    if (state.Inventory[command.Item] < quantity) return "inventory.missing";
                    if (total > GuestBudgetRemaining(state, command.Guest)) return "trade.budget";
                    state.Inventory.TryRemove(command.Item, quantity);
                    state.Crystals = checked(state.Crystals + total);
                    state.BudgetSpent[command.Guest] = GuestSpent(state, command.Guest) + total;
                }
                state.Purchases[key] = count + quantity;
                log.Add(new LogEntry(command.Buying ? "trade.bought" : "trade.sold"));
                TradeStory(state, guest, log); // 〔2026-12-13 Claude 新建〕
                return null;
            }
            return "trade.unavailable";
        }

        // 〔2026-12-13 Claude 新建〕以物易物，规则见 ExchangeCommand。
        private string Exchange(GameState state, ExchangeCommand command, List<LogEntry> log)
        {
            if (!state.WindowOpened || !state.TodayVisitors.Contains(command.Guest)) return "trade.absent";
            if (command.Give == command.Take) return "exchange.same";
            if (ItemKinds.IsSpecial(command.Give) || ItemKinds.IsSpecial(command.Take)) return "exchange.unavailable";
            if (state.ExchangedToday.Contains(command.Guest)) return "exchange.once";
            int give = ExchangeUnit(command.Guest, command.Give, false, state);
            int take = ExchangeUnit(command.Guest, command.Take, true, state);
            if (give < 0 || take < 0) return "exchange.unavailable";
            if (give < take) return "exchange.value";
            if (!state.Inventory.TryRemove(command.Give, 1)) return "inventory.missing";
            state.Inventory.Add(command.Take, 1);
            state.ExchangedToday.Add(command.Guest);
            log.Add(new LogEntry($"trade.exchanged.{command.Give}.{command.Take}"));
            TradeStory(state, FindGuest(command.Guest), log);
            return null;
        }

        // 这位客人收（buying = false）/ 卖（buying = true）这样东西就返回它的基础价，不做就 −1。
        private int ExchangeUnit(GuestId guest, ItemId item, bool buying, GameState state)
        {
            foreach (var offer in Offers(FindGuest(guest), buying, item))
                if (offer.Item == item)
                    return ItemKinds.IsCooked(item) ? Config.CookedSalePrices[item] : GameConfig.BaseSellPrices[(int)item];
            return -1;
        }

        /// <summary>〔2026-12-13 Claude 新建〕界面列以物易物选项用：这位客人这一笔换得成吗（不看包里有没有、今天换过没有）。</summary>
        public bool ExchangeAllowed(GuestId guest, ItemId give, ItemId take)
        {
            if (give == take || ItemKinds.IsSpecial(give) || ItemKinds.IsSpecial(take)) return false;
            int g = ExchangeUnit(guest, give, false, State), t = ExchangeUnit(guest, take, true, State);
            return g >= 0 && t >= 0 && g >= t;
        }

        // 〔2026-12-13 Claude 新建〕垃圾桶
        private string Discard(GameState state, DiscardCommand command, List<LogEntry> log)
        {
            if (command.Count < 1 || !state.Inventory.TryRemove(command.Item, command.Count)) return "inventory.missing";
            log.Add(new LogEntry($"item.discarded.{command.Item}.{command.Count}"));
            return null;
        }

        /// <summary>
        /// 〔2026-12-13 Claude 新建〕GDD 数值总表第 3 条：成交后 TradeStoryChance% 冒一句随机剧情（不占行动、不动好感）。
        /// 日志 story.trade.&lt;客人&gt;.&lt;talk|gift|hint&gt;.&lt;第几句&gt;；gift 多给 TradeStoryGiftCrystals 冰晶，hint 由界面说出下一位可能来的客人。
        /// 用存档里的 RandomState 掷，Check 和 Execute 掷出来一样。
        /// </summary>
        private void TradeStory(GameState state, GuestDef guest, List<LogEntry> log)
        {
            if (Config.TradeStoryChance <= 0) return;
            var random = new GameRandom(state.RandomState);
            bool story = random.NextInt(100) < Config.TradeStoryChance;
            int kindRoll = random.NextInt(100);
            int line = random.NextInt(Math.Max(1, Config.TradeStoryLines));
            state.RandomState = random.State;
            if (!story) return;
            string kind = kindRoll < Config.TradeStoryGiftChance ? "gift"
                : kindRoll < Config.TradeStoryGiftChance + Config.TradeStoryHintChance ? "hint" : "talk";
            if (kind == "gift") state.Crystals = checked(state.Crystals + Config.TradeStoryGiftCrystals);
            log.Add(new LogEntry($"story.trade.{guest.Id}.{kind}.{line}"));
        }

        // ---------- 定价 / 钱包（界面也只从这里取数，不自己算）〔2026-12-12 DSH 新建〕 ----------

        /// <summary>玩家卖给客人一件的实际价格：报价 × (1 + 毛利)。〔2026-12-12 Claude 改：毛利读 SaleMarkupPercent〕
        /// 〔2026-12-13 Claude 改〕熟食按 CookedSalePrices 原价，不加毛利；客人喜欢这样熟食再 +CookedLikedBonus（GDD 数值总表第 4 条）。</summary>
        private int SaleCrystals(GuestDef guest, TradePrice offer)
        {
            if (ItemKinds.IsCooked(offer.Item))
            {
                bool likes = Config.CookedLikers.TryGetValue(offer.Item, out var likers) && Array.IndexOf(likers, guest.Id) >= 0;
                return offer.Crystals + (likes ? Config.CookedLikedBonus : 0);
            }
            return TradeRules.ApplyPercent(offer.Crystals, 100 + Config.SaleMarkupPercent);
        }

        /// <summary>〔2026-12-13 Claude 新建〕这位客人这一笔能做的报价：客人表上的，再加上「每位客人都收熟食」。</summary>
        private IEnumerable<TradePrice> Offers(GuestDef guest, bool buying, ItemId item)
        {
            foreach (var offer in buying ? guest.Sells : guest.Buys)
                yield return offer;
            // 〔2026-12-13 Claude 新建〕GDD 数值总表第 10 条：特殊动物卖自己那件道具
            if (buying && Config.SpecialItems.TryGetValue(item, out var special) && special.Seller == guest.Id)
                yield return new TradePrice(item, special.Crystals);
            if (!buying && Config.CookedSalePrices.TryGetValue(item, out int cooked))
                yield return new TradePrice(item, cooked);
        }

        /// <summary>
        /// 玩家从客人手里买一件的实际价格。
        /// 〔2026-12-13 Claude 改〕GDD 数值总表第 4 条：买入 = 基础价 + BuyMarkup，3 心熟客（好感 ≥ AffinityDiscountThreshold）= 基础价。
        /// 木炭涨价、首访折扣的开关还留着，默认都是 0。
        /// </summary>
        private int PurchaseCrystals(GameState state, GuestDef guest, TradePrice offer, ItemId item)
        {
            if (ItemKinds.IsSpecial(item)) return offer.Crystals; // 〔2026-12-13 Claude 新建〕特殊道具按表上的价，不加价不打折
            int price = offer.Crystals;
            if (item == ItemId.Charcoal)
                price += (state.Day - 1) / Math.Max(1, Config.CharcoalStepDays) * Config.CharcoalStepCrystals;
            if (!state.MetGuests.Contains(guest.Id))
                price = TradeRules.ApplyPercent(price, 100 - Config.FirstVisitDiscount);
            if (state.Affinity[guest.Id] < Config.AffinityDiscountThreshold)
                price += Config.BuyMarkup;
            return Math.Max(1, price);
        }

        private int GuestSpent(GameState state, GuestId guest)
        {
            state.BudgetSpent.TryGetValue(guest, out int spent);
            return spent;
        }

        /// <summary>客人这一次来访能花的冰晶上限（需求温度越高，带的钱越多）。</summary>
        public int GuestBudget(GuestId guest)
        {
            int steps = (FindGuest(guest).RequiredTemperature - Config.GuestBudgetBaseTemperature) /
                Math.Max(1, Config.GuestBudgetStepTemperature);
            if (steps < 0) steps = 0;
            return Config.GuestBudgetBase + steps * Config.GuestBudgetStepCrystals;
        }

        /// <summary>客人钱包还剩多少；花完就买不动了，交易自然结束。</summary>
        public int GuestBudgetRemaining(GuestId guest)
        {
            return GuestBudgetRemaining(State, guest);
        }

        private int GuestBudgetRemaining(GameState state, GuestId guest)
        {
            return GuestBudget(guest) - GuestSpent(state, guest);
        }

        /// <summary>一件的价格：买为进价，卖为售价；这位客人不做这样东西时返回 −1。</summary>
        public int UnitCrystals(GuestId guest, ItemId item, bool buying)
        {
            var def = FindGuest(guest);
            foreach (var offer in Offers(def, buying, item)) // 〔2026-12-13 Claude 改〕
            {
                if (offer.Item != item) continue;
                return buying ? PurchaseCrystals(State, def, offer, item) : SaleCrystals(def, offer);
            }
            return -1;
        }

        /// <summary>整批折扣百分比：3 份 −10%、5 份 −20%，其余 0。</summary>
        public int BatchDiscountPercent(int quantity)
        {
            if (quantity >= Config.BatchLargeQuantity) return Config.BatchLargeDiscount;
            if (quantity >= Config.BatchSmallQuantity) return Config.BatchSmallDiscount;
            return 0;
        }

        /// <summary>整批价 = 报价合计 S − floor(S × 折扣 ÷ 100)。</summary>
        public int BatchTotal(int unitCrystals, int quantity)
        {
            if (unitCrystals <= 0 || quantity <= 0) return 0;
            return TradeRules.ApplyBatch(unitCrystals * quantity, BatchDiscountPercent(quantity));
        }

        /// <summary>一笔交易一共多少钱（含整批折扣）；界面显示用，和 Execute 的结果一致。</summary>
        public int TradeTotal(GuestId guest, ItemId item, bool buying, int quantity)
        {
            int unit = UnitCrystals(guest, item, buying);
            return unit < 0 ? -1 : BatchTotal(unit, quantity < 1 ? 1 : quantity);
        }

        /// <summary>这位客人是不是第一次来（首访折扣只在第一次有效）。</summary>
        public bool IsFirstVisit(GuestId guest)
        {
            return !State.MetGuests.Contains(guest);
        }

        private GuestDef FindGuest(GuestId id)
        {
            foreach (var guest in Config.Guests)
                if (guest.Id == id) return guest;
            throw new ArgumentOutOfRangeException(nameof(id));
        }

        public int HeatingFee(GuestId guest, int roomTemperature)
        {
            int surplus = roomTemperature - FindGuest(guest).RequiredTemperature;
            return surplus < 0 ? 0 : Math.Min(3, 1 + surplus / 10);
        }

        // 〔2026-12-12 Codex 改〕Use bedtime temperatures throughout GDD 10.1–10.2.
        private void SettleNight(GameState state, List<LogEntry> log, out int loss, out int bodyChange)
        {
            int room = state.RoomTemperature;
            int body = state.BodyTemperature;
            foreach (var guest in state.TodayVisitors)
            {
                int fee = HeatingFee(guest, room);
                state.Crystals = checked(state.Crystals + fee);
                log.Add(new LogEntry($"night.fee.{guest}.{fee}"));
            }
            bool burning = state.Fire >= Config.MinimumBurningFire;
            int adjustment = burning ? Config.BurningNightLossAdjustment : Config.ExtinguishedNightLossAdjustment;
            // 〔2026-12-13 Claude 改〕排好的寒潮夜：夜损再 +2/+3/+4，体温再 −2/−3/−4（GDD 数值总表第 2、11 条）。
            int wave = state.ColdWaveDays.IndexOf(state.Day);
            int waveLoss = wave >= 0 && wave < Config.ColdWaveLossBonuses.Length ? Config.ColdWaveLossBonuses[wave] : 0;
            if (wave >= 0) log.Add(new LogEntry($"night.coldwave.{wave + 1}"));
            int shutter = state.ShutterTonight ? Config.ShutterNightLossReduction : 0; // 〔2026-12-13 Claude 新建〕护窗板
            int requested = Math.Max(0, Config.BaseNightTemperatureLoss + state.Day + state.ColdWaveBonus + waveLoss + adjustment - shutter);
            state.RoomTemperature = Math.Clamp(room - requested, Config.MinRoomTemperature, Config.MaxRoomTemperature);
            loss = room - state.RoomTemperature;
            log.Add(new LogEntry($"night.loss.{loss}"));

            // 〔2026-12-13 Claude 改〕GDD 数值总表第 1 条：按睡前室温分档，火灭再 −1。
            int delta = Array.Find(Config.NightBodyChanges, band => room >= band.Minimum).Change;
            if (!burning)
            {
                delta += Config.ExtinguishedNightExtraBodyChange;
                log.Add(new LogEntry("night.fire.out"));
            }
            if (wave >= 0 && wave < Config.ColdWaveBodyChanges.Length) delta += Config.ColdWaveBodyChanges[wave];
            if (state.HandWarmerTonight) delta += Config.HandWarmerNightBody; // 〔2026-12-13 Claude 新建〕暖手炉
            log.Add(new LogEntry($"night.body.{delta}"));
            int bonus = Config.BedBodyBonusByLevel[state.FacilityLevels[FacilityId.Bed] - 1];
            log.Add(new LogEntry($"night.bed.{bonus}"));
            state.BodyTemperature = Math.Clamp(body + delta + bonus, Config.LongWinterThreshold, Config.MaxBodyTemperature);
            bodyChange = state.BodyTemperature - body;
            if (state.BodyTemperature <= Config.LongWinterThreshold) state.Ending = Ending.LongWinter;
            else if (!state.Endless && state.Day >= Config.DaysToSurvive) state.Ending = Ending.Spring; // 〔2026-12-13 Claude 改〕无尽挑战里没有春归
            // 〔2026-12-12 DSH 改〕今天接待过的客人算「来过」：明天起就没有首访折扣了。
            foreach (var visitor in state.TodayVisitors)
                state.MetGuests.Add(visitor);
            state.TodayVisitors.Clear();
            state.Purchases.Clear();
            state.ExchangedToday.Clear(); // 〔2026-12-13 Claude 新建〕
            state.BudgetSpent.Clear();
            state.WindowOpened = false;
            state.SaplingUses = 0;
            state.HelpUsed = false;
            state.EventResolved = false;
            state.LampOilUsed = false;
            state.HandWarmerTonight = false; // 〔2026-12-13 Claude 新建〕
            state.ShutterTonight = false;
            state.ColdWaveBonus = 0;
            if (state.Ending != Ending.None)
            {
                state.ActionsRemaining = 0;
                log.Add(new LogEntry("ending." + state.Ending));
                return;
            }
            StartDay(state, log);
        }

        // 〔2026-12-13 Claude 新建〕翻到新的一天（夜里结算完、或春归后选继续无尽挑战）。
        private void StartDay(GameState state, List<LogEntry> log)
        {
            state.Day++;
            state.MealsCookedToday = 0;
            DrawOrdinaryGuests(state);
            state.ActionsRemaining = Config.ActionsPerDay;
            log.Add(new LogEntry($"day.start.{state.Day}"));
            if (state.ColdWaveDays.Contains(state.Day)) log.Add(new LogEntry("coldwave.tonight")); // 〔2026-12-13 Claude 新建〕
            log.Add(new LogEntry("forecast.request"));
            log.Add(new LogEntry("save.request"));
        }

        // 〔2026-12-13 Claude 新建〕春归之后选继续：只有春归、且还没进无尽挑战时能用。
        private string ContinueEndless(GameState state, List<LogEntry> log)
        {
            if (state.Ending != Ending.Spring || state.Endless) return "endless.invalid";
            state.Ending = Ending.None;
            state.Endless = true;
            log.Add(new LogEntry("endless.start"));
            StartDay(state, log);
            return null;
        }

        // 〔2026-12-13 Claude 新建〕GDD 数值总表第 10 条：用特殊道具。
        private string UseItem(GameState state, UseItemCommand command, List<LogEntry> log)
        {
            var item = command.Item;
            if (!ItemKinds.IsSpecial(item)) return "special.invalid";
            if (item == ItemId.WindChime || item == ItemId.PremiumTea) return "special.passive";
            if (state.Inventory[item] <= 0) return "inventory.missing";
            switch (item)
            {
                case ItemId.HandWarmer:
                    if (state.HandWarmerTonight) return "special.tonight";
                    state.HandWarmerTonight = true;
                    break;
                case ItemId.Shutter:
                    if (state.ShutterTonight) return "special.tonight";
                    state.ShutterTonight = true;
                    break;
                case ItemId.LampOil:
                    if (state.LampOilUsed) return "special.today";
                    if (state.BodyTemperature - Config.LampOilBodyCost <= Config.LongWinterThreshold) return "body.tooCold";
                    state.LampOilUsed = true;
                    state.ActionsRemaining += Config.LampOilActions;
                    state.BodyTemperature -= Config.LampOilBodyCost;
                    break;
            }
            state.Inventory.TryRemove(item, 1);
            log.Add(new LogEntry("special.used." + item));
            return null;
        }

        /// <summary>〔2026-12-13 Claude 新建〕有风铃：寒潮预报永远精确，还能预告明天的特殊动物（界面读这个）。</summary>
        public bool HasWindChime => State.Inventory[ItemId.WindChime] > 0;

        // 〔2026-12-13 Claude 新建〕GDD 数值总表第 7 条升级：10 冰晶到 2 级、20 冰晶到 3 级。窗户升级从明天的客人起生效。
        private string Upgrade(GameState state, UpgradeCommand command, List<LogEntry> log)
        {
            if (!state.FacilityLevels.TryGetValue(command.Facility, out int level)) return "upgrade.invalid";
            if (level > Config.UpgradeCosts.Length) return "upgrade.max";
            int cost = Config.UpgradeCosts[level - 1];
            if (state.Crystals < cost) return "upgrade.funds";
            state.Crystals -= cost;
            state.FacilityLevels[command.Facility] = level + 1;
            log.Add(new LogEntry($"upgrade.{command.Facility}.{level + 1}"));
            return null;
        }

        private string ApplyDay(GameState state, DayCommand command, List<LogEntry> log)
        {
            if (state.ActionsRemaining <= 0) return "day.finished";
            var item = command.Item;
            int stove = state.FacilityLevels[FacilityId.Fireplace];
            bool burning = state.Fire >= Config.MinimumBurningFire;
            int fireCost = burning ? Config.FirePerAction : 0;
            int body = state.BodyTemperature;
            switch (command.Action)
            {
                case DayAction.EatRaw:
                    if (!Config.RawBodyGains.TryGetValue(item, out int raw)) return "food.invalid";
                    if (!state.Inventory.TryRemove(item, 1)) return "inventory.missing";
                    state.BodyTemperature = Math.Min(Config.MaxBodyTemperature, body + raw);
                    log.Add(new LogEntry("raw." + item));
                    return null;
                case DayAction.EatCooked: // 〔2026-12-13 Claude 新建〕UI #28：吃包里烤好的，和生吃一样不用火柴
                    if (!ItemKinds.IsCooked(item)) return "food.invalid";
                    if (!state.Inventory.TryRemove(item, 1)) return "inventory.missing";
                    var rawItem = ItemKinds.RawOf(item);
                    int gain = rawItem == ItemId.Tea ? Config.TeaBodyGain : Config.CookedBodyGains[rawItem];
                    // 〔2026-12-13 Claude 新建〕GDD 数值总表第 10 条：包里有高级茶，喝这壶茶时自动用掉 1 件，额外 +3
                    if (rawItem == ItemId.Tea && state.Inventory.TryRemove(ItemId.PremiumTea, 1))
                    {
                        gain += Config.PremiumTeaBonus;
                        log.Add(new LogEntry("special.used." + ItemId.PremiumTea));
                    }
                    state.BodyTemperature = Math.Min(Config.MaxBodyTemperature, body + gain);
                    log.Add(new LogEntry("cooked." + rawItem));
                    return null;
                case DayAction.Fuel:
                    if (item != ItemId.Wood && item != ItemId.Charcoal) return "fuel.invalid";
                    if (state.Fire >= Config.MaxFire) return "fire.full";
                    if (!state.Inventory.TryRemove(item, 1)) return "inventory.missing";
                    fireCost = item == ItemId.Wood ? -Config.WoodFireGain : -Config.CharcoalFireGain;
                    if (state.RoomTemperature >= Config.MaxRoomTemperature) log.Add(new LogEntry("room.hot"));
                    break;
                case DayAction.Cook:
                    if (!burning) return "fire.out";
                    if (!Config.Recipes.TryGetValue(item, out var recipe)) return "recipe.invalid";
                    if (stove < recipe.Level) return "fireplace.level";
                    if (!state.Inventory.TryRemove(item, recipe.Quantity)) return "inventory.missing";
                    fireCost = Config.CookingFireCostByLevel[stove - 1];
                    int cost = -Array.Find(Config.CookingBodyChanges, band => state.RoomTemperature >= band.Minimum).Change;
                    if (stove >= 3) cost = Math.Max(Config.MinimumCookingBodyCost, cost - Config.FireplaceLevelThreeBodyCostReduction);
                    state.MealsCookedToday++;
                    // 〔2026-12-13 Claude 改〕UI #28：烤好的先进背包（想吃再发 EatCooked），这里只扣烤东西花的力气。
                    body -= cost;
                    state.Inventory.Add(ItemKinds.CookedOf(item).Value, 1);
                    break;
                case DayAction.Shake:
                    body += Config.TreeBodyChangesByLevel[state.FacilityLevels[FacilityId.Tree] - 1];
                    Shake(state, log);
                    break;
                case DayAction.ShakeSapling:
                    if (state.Sapling != ItemId.Fruit && state.Sapling != ItemId.Wood) return "sapling.missing";
                    if (state.SaplingUses >= Config.SaplingUsesPerDay) return "sapling.exhausted";
                    state.SaplingUses++;
                    body -= Config.SaplingBodyCost;
                    state.Inventory.Add(state.Sapling.Value, 1);
                    break;
                default: return UnsupportedCommand;
            }

            state.ActionsRemaining--;
            state.Fire = Math.Clamp(state.Fire - fireCost, Config.MinFire, Config.MaxFire);
            int target = Array.Find(Config.FireTargets, band => state.Fire >= band.Minimum).Target;
            int step = Config.MaxRoomTemperatureStep;
            state.RoomTemperature = Math.Clamp(state.RoomTemperature + Math.Clamp(target - state.RoomTemperature, -step, step),
                Config.MinRoomTemperature, Config.MaxRoomTemperature);
            if (command.Action == DayAction.Fuel && state.RoomTemperature >= Config.WarmRoomThreshold)
                body += Config.FuelBodyGainWhenWarm;
            if (body <= Config.LongWinterThreshold) return "body.tooCold";
            state.BodyTemperature = Math.Min(body, Config.MaxBodyTemperature);
            SpecialsLeave(state, log); // 〔2026-12-12 Claude 改〕
            AdvanceTutorial(state, command, log);
            log.Add(new LogEntry("day." + command.Action));
            if (state.ActionsRemaining == 0)
            {
                if (!state.WindowOpened) OpenWindow(state, log, true);
            }
            return null;
        }

        private void AdvanceTutorial(GameState state, DayCommand command, List<LogEntry> log)
        {
            if (state.Day != 1 || state.TutorialStep >= 6) return;
            int step = state.TutorialStep;
            bool matches = step < 2
                ? command.Action == DayAction.Fuel && command.Item == (step == 0 ? ItemId.Wood : ItemId.Charcoal)
                : step < 4 ? command.Action == DayAction.Shake
                : command.Action == DayAction.Cook && command.Item == ItemId.Fruit;
            if (matches) state.TutorialStep++;
            // 〔2026-12-13 Claude 新建〕GDD 数值总表第 6 条：便签全做完奖励 2 冰晶 + 1 木头。
            if (matches && state.TutorialStep == 6)
            {
                state.Crystals = checked(state.Crystals + Config.TutorialRewardCrystals);
                state.Inventory.Add(ItemId.Wood, Config.TutorialRewardWood);
                log.Add(new LogEntry("tutorial.reward"));
            }
        }

        private void Shake(GameState state, List<LogEntry> log)
        {
            int total = 0;
            foreach (var drop in Config.TreeDrops)
                if (!state.LastTreeShakeEmpty || drop.Item.HasValue) total += drop.Weight;
            var random = new GameRandom(state.RandomState);
            int roll = random.NextInt(total);
            state.RandomState = random.State;
            foreach (var drop in Config.TreeDrops)
            {
                if (state.LastTreeShakeEmpty && !drop.Item.HasValue) continue;
                roll -= drop.Weight;
                if (roll >= 0) continue;
                state.LastTreeShakeEmpty = !drop.Item.HasValue;
                if (drop.Item.HasValue) state.Inventory.Add(drop.Item.Value, 1);
                log.Add(new LogEntry("tree." + (drop.Item?.ToString() ?? "empty")));
                return;
            }
        }

        internal void PublishState(GameState state)
        {
            State = state;
            StateChanged?.Invoke(State);
        }
    }
}
