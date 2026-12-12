using System;
using System.Collections.Generic;

namespace GameJam.Core
{
    public interface IGameCommand { }

    // 〔2026-12-12 Codex 改〕
    public enum DayAction { Fuel, Shake, Cook, EatRaw, ShakeSapling }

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

    // 〔2026-12-12 Codex 改〕P0 has ordinary visitors only.
    public sealed class OpenWindowCommand : IGameCommand { }

    public sealed class TradeCommand : IGameCommand
    {
        public GuestId Guest { get; }
        public ItemId Item { get; }
        public bool Buying { get; }

        public TradeCommand(GuestId guest, ItemId item, bool buying)
        {
            Guest = guest;
            Item = item;
            Buying = buying;
        }
    }

    // 〔2026-12-12 Codex 改〕
    public sealed class SleepCommand : IGameCommand { }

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
        // T07 supplies special guests and the confirmation prompt.
        public GuestId? NextGuest { get; internal set; }
        public int? DegreesNeeded { get; internal set; }
        public bool RequiresConfirmation { get; internal set; }
        public int NightLoss { get; internal set; }
        public int NightBodyChange { get; internal set; }
        public Ending Ending { get; internal set; }
        public int CrystalChange { get; internal set; }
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
            return game;
        }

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
            return game;
        }

        public CheckResult Check(IGameCommand command) => Evaluate(command, false).Check;

        public ExecResult Execute(IGameCommand command) => Evaluate(command, true);

        private ExecResult Evaluate(IGameCommand command, bool commit)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            var next = State.Snapshot();
            var log = new List<LogEntry>();
            bool costs = command is DayCommand action && action.Action != DayAction.EatRaw;
            string reason;
            int loss = 0;
            int bodyChange = 0;
            if (next.Ending != Ending.None) reason = "game.finished";
            else if (command is SleepCommand) reason = null;
            else if (command is DayCommand day) reason = ApplyDay(next, day, log);
            else if (command is OpenWindowCommand) reason = OpenWindow(next, log);
            else if (command is TradeCommand trade) reason = Trade(next, trade, log);
            else reason = UnsupportedCommand;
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
            preview.Visitors = command is OpenWindowCommand
                ? result.TodayOrdinaryGuests.AsReadOnly() : result.TodayVisitors.AsReadOnly();
            preview.CrystalChange = result.Crystals - State.Crystals;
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
            state.TodayVisitors.AddRange(state.TodayOrdinaryGuests);
            state.WindowOpened = true;
            log.Add(new LogEntry(automatic ? "window.auto" : "window.opened"));
            return null;
        }

        private string Trade(GameState state, TradeCommand command, List<LogEntry> log)
        {
            if (!state.WindowOpened || !state.TodayVisitors.Contains(command.Guest)) return "trade.absent";
            var guest = FindGuest(command.Guest);
            var offers = command.Buying ? guest.Sells : guest.Buys;
            foreach (var offer in offers)
            {
                if (offer.Item != command.Item) continue;
                if (command.Buying)
                {
                    var key = (command.Guest, command.Item);
                    state.Purchases.TryGetValue(key, out int count);
                    if (count >= 2) return "trade.limit";
                    int price = offer.Crystals - (state.Affinity[guest.Id] >= 6 ? 1 : 0);
                    if (state.Crystals < price) return "trade.funds";
                    state.Crystals -= price;
                    state.Inventory.Add(command.Item, 1);
                    state.Purchases[key] = count + 1;
                }
                else
                {
                    if (!state.Inventory.TryRemove(command.Item, 1)) return "inventory.missing";
                    state.Crystals = checked(state.Crystals + offer.Crystals);
                }
                log.Add(new LogEntry(command.Buying ? "trade.bought" : "trade.sold"));
                return null;
            }
            return "trade.unavailable";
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
            int requested = Math.Max(0, Config.BaseNightTemperatureLoss + state.Day + state.ColdWaveBonus + adjustment);
            state.RoomTemperature = Math.Clamp(room - requested, Config.MinRoomTemperature, Config.MaxRoomTemperature);
            loss = room - state.RoomTemperature;
            log.Add(new LogEntry($"night.loss.{loss}"));

            int delta = !burning ? Config.ExtinguishedNightBodyChange :
                room >= Config.WarmRoomThreshold ? Config.WarmNightBodyChange : Config.CoolNightBodyChange;
            log.Add(new LogEntry($"night.body.{delta}"));
            int bonus = Config.BedBodyBonusByLevel[state.FacilityLevels[FacilityId.Bed] - 1];
            log.Add(new LogEntry($"night.bed.{bonus}"));
            state.BodyTemperature = Math.Clamp(body + delta + bonus, Config.LongWinterThreshold, Config.MaxBodyTemperature);
            bodyChange = state.BodyTemperature - body;
            if (state.BodyTemperature <= Config.LongWinterThreshold) state.Ending = Ending.LongWinter;
            else if (state.Day >= Config.DaysToSurvive) state.Ending = Ending.Spring;
            state.TodayVisitors.Clear();
            state.Purchases.Clear();
            state.WindowOpened = false;
            state.SaplingUses = 0;
            state.HelpUsed = false;
            state.EventResolved = false;
            state.LampOilUsed = false;
            state.ColdWaveBonus = 0;
            if (state.Ending != Ending.None)
            {
                state.ActionsRemaining = 0;
                log.Add(new LogEntry("ending." + state.Ending));
                return;
            }
            state.Day++;
            state.MealsCookedToday = 0;
            DrawOrdinaryGuests(state);
            state.ActionsRemaining = Config.ActionsPerDay;
            log.Add(new LogEntry($"day.start.{state.Day}"));
            log.Add(new LogEntry("forecast.request"));
            log.Add(new LogEntry("save.request"));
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
                    body += (item == ItemId.Tea ? Config.TeaBodyGain : Config.CookedBodyGains[item]) - cost;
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
            AdvanceTutorial(state, command);
            log.Add(new LogEntry("day." + command.Action));
            if (state.ActionsRemaining == 0)
            {
                if (!state.WindowOpened) OpenWindow(state, log, true);
            }
            return null;
        }

        private static void AdvanceTutorial(GameState state, DayCommand command)
        {
            if (state.Day != 1 || state.TutorialStep >= 6) return;
            int step = state.TutorialStep;
            bool matches = step < 2
                ? command.Action == DayAction.Fuel && command.Item == (step == 0 ? ItemId.Wood : ItemId.Charcoal)
                : step < 4 ? command.Action == DayAction.Shake
                : command.Action == DayAction.Cook && command.Item == ItemId.Fruit;
            if (matches) state.TutorialStep++;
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
