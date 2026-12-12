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

    public sealed class Preview
    {
        public Preview(int fire, int roomTemperature, int bodyTemperature)
        {
            Fire = fire;
            RoomTemperature = roomTemperature;
            BodyTemperature = bodyTemperature;
        }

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
            return new GameSession(seed, config ?? new GameConfig());
        }

        // 〔2026-12-12 Codex 改〕Only Execute publishes the evaluated snapshot.
        public static GameSession Restore(GameState saved, GameConfig config = null)
        {
            if (saved == null) throw new ArgumentNullException(nameof(saved));
            return new GameSession(saved.RandomState, config ?? new GameConfig()) { State = saved.Snapshot() };
        }

        public CheckResult Check(IGameCommand command) => Evaluate(command, false).Check;

        public ExecResult Execute(IGameCommand command) => Evaluate(command, true);

        private ExecResult Evaluate(IGameCommand command, bool commit)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            var next = State.Snapshot();
            var log = new List<LogEntry>();
            bool costs = command is DayCommand action && action.Action != DayAction.EatRaw;
            string reason = command is DayCommand day ? ApplyDay(next, day, log) : UnsupportedCommand;
            bool ok = reason == null;
            var result = ok ? next : State;
            var preview = new Preview(result.Fire, result.RoomTemperature, result.BodyTemperature);
            var check = new CheckResult(ok, reason, preview, costs);
            if (!ok || !commit) return new ExecResult(check, Array.Empty<LogEntry>());
            PublishState(next);
            return new ExecResult(check, log.AsReadOnly());
        }

        private string ApplyDay(GameState state, DayCommand command, List<LogEntry> log)
        {
            if (state.NightPending || state.ActionsRemaining <= 0) return "day.finished";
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
                    int tea = stove >= 3 ? Config.UpgradedTeaBodyGain : Config.TeaBodyGain;
                    body += (item == ItemId.Tea ? tea : Config.CookedBodyGains[item]) - cost;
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
                state.NightPending = true;
                if (!state.WindowOpened) log.Add(new LogEntry("window.auto"));
                log.Add(new LogEntry("night.pending"));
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
