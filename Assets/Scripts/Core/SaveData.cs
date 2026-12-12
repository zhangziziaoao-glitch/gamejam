// 〔2026-12-12 Codex 改〕
using System;
using System.Linq;

namespace GameJam.Core
{
    [Serializable]
    public sealed class SaveData
    {
        [Serializable] public struct Level { public FacilityId facility; public int value; }
        [Serializable] public struct GuestValue { public GuestId guest; public int value; }
        [Serializable] public struct Purchase { public GuestId guest; public ItemId item; public int count; }

        public int version = 1;
        // 〔2026-12-12 Codex 改〕旧存档缺少格子时由原始库存恢复。
        public int[] Cells, Chest;
        public int Exchanged;
        public bool Endless;
        public bool LastTreeShakeEmpty;
        public uint GuestRandomState;
        public int MealsCookedToday;
        public int TutorialStep;
        public Ending Ending;
        public int ColdWaveBonus;
        public bool HelpUsed;
        public bool EventResolved;
        public bool LampOilUsed;
        public int SaplingUses;
        public int Day;
        public int ActionsRemaining;
        public int BodyTemperature;
        public int RoomTemperature;
        public int Fire;
        public int Crystals;
        public uint RandomState;
        public bool WindowOpened;
        public bool hasSapling;
        public ItemId sapling;
        public int[] Inventory;
        public Level[] FacilityLevels;
        public GuestValue[] Affinity, BudgetSpent;
        public Purchase[] Purchases;
        public GuestId[] TodayVisitors, TodayOrdinaryGuests, MetGuests;

        public static SaveData From(GameState state) => new SaveData
        {
            LastTreeShakeEmpty = state.LastTreeShakeEmpty,
            GuestRandomState = state.GuestRandomState,
            MealsCookedToday = state.MealsCookedToday,
            TutorialStep = state.TutorialStep,
            Ending = state.Ending,
            ColdWaveBonus = state.ColdWaveBonus,
            HelpUsed = state.HelpUsed,
            EventResolved = state.EventResolved,
            LampOilUsed = state.LampOilUsed,
            SaplingUses = state.SaplingUses,
            Day = state.Day,
            ActionsRemaining = state.ActionsRemaining,
            BodyTemperature = state.BodyTemperature,
            RoomTemperature = state.RoomTemperature,
            Fire = state.Fire,
            Crystals = state.Crystals,
            RandomState = state.RandomState,
            WindowOpened = state.WindowOpened,
            Cells = (int[])state.Cells.Clone(), Exchanged = state.Exchanged, Endless = state.Endless,
            hasSapling = state.Sapling.HasValue,
            sapling = state.Sapling.GetValueOrDefault(),
            Inventory = (int[])state.Inventory.Counts.Clone(),
            FacilityLevels = state.FacilityLevels.Select(x => new Level { facility = x.Key, value = x.Value }).ToArray(),
            Affinity = state.Affinity.Select(x => new GuestValue { guest = x.Key, value = x.Value }).ToArray(),
            BudgetSpent = state.BudgetSpent.Select(x => new GuestValue { guest = x.Key, value = x.Value }).ToArray(),
            Purchases = state.Purchases.Select(x => new Purchase
                { guest = x.Key.Item1, item = x.Key.Item2, count = x.Value }).ToArray(),
            MetGuests = state.MetGuests.OrderBy(x => x).ToArray(),
            TodayVisitors = state.TodayVisitors.ToArray(),
            TodayOrdinaryGuests = state.TodayOrdinaryGuests.ToArray()
        };

        public bool TryRestore(out GameSession session, out string reasonKey, GameConfig config = null)
        {
            session = null;
            reasonKey = version > 1 ? "save.version" : "save.corrupt";
            config ??= new GameConfig();
            if (version != 1 || Day < 1 || ActionsRemaining < 0 || ActionsRemaining > config.ActionsPerDay ||
                RandomState == 0 || GuestRandomState == 0 || !Enum.IsDefined(typeof(Ending), Ending) ||
                (hasSapling && !Enum.IsDefined(typeof(ItemId), sapling)) ||
                Inventory == null || Inventory.Length != config.StartingInventory.Counts.Length ||
                Inventory.Any(x => x < 0) || FacilityLevels == null || Affinity == null ||
                BudgetSpent == null || Purchases == null || MetGuests == null || TodayVisitors == null ||
                TodayOrdinaryGuests == null || TodayOrdinaryGuests.Length != 2)
                return false;

            var state = new GameState(config, RandomState)
            {
                LastTreeShakeEmpty = this.LastTreeShakeEmpty,
                GuestRandomState = this.GuestRandomState,
                MealsCookedToday = this.MealsCookedToday,
                TutorialStep = this.TutorialStep,
                Ending = this.Ending,
                ColdWaveBonus = this.ColdWaveBonus,
                HelpUsed = this.HelpUsed,
                EventResolved = this.EventResolved,
                LampOilUsed = this.LampOilUsed,
                SaplingUses = this.SaplingUses,
                Day = this.Day,
                ActionsRemaining = this.ActionsRemaining,
                BodyTemperature = this.BodyTemperature,
                RoomTemperature = this.RoomTemperature,
                Fire = this.Fire,
                Crystals = this.Crystals,
                RandomState = this.RandomState,
                WindowOpened = this.WindowOpened,
                Sapling = hasSapling ? sapling : (ItemId?)null
            };
            bool Unknown(GuestId id) => !state.Affinity.ContainsKey(id);
            if (FacilityLevels.Length != state.FacilityLevels.Count || Affinity.Length != state.Affinity.Count ||
                FacilityLevels.Any(x => !state.FacilityLevels.ContainsKey(x.facility) || x.value < 1 || x.value > 3) ||
                Affinity.Any(x => Unknown(x.guest)) || BudgetSpent.Any(x => Unknown(x.guest) || x.value < 0) ||
                Purchases.Any(x => Unknown(x.guest) || !Enum.IsDefined(typeof(ItemId), x.item) || x.count < 0) ||
                TodayVisitors.Any(Unknown) || TodayOrdinaryGuests.Any(Unknown) || MetGuests.Any(Unknown) ||
                TodayOrdinaryGuests[0] == TodayOrdinaryGuests[1] ||
                TodayVisitors.Distinct().Count() != TodayVisitors.Length)
                return false;

            Array.Copy(Inventory, state.Inventory.Counts, Inventory.Length);
            state.FacilityLevels.Clear();
            foreach (var x in FacilityLevels)
                if (!state.FacilityLevels.TryAdd(x.facility, x.value)) return false;
            state.Affinity.Clear();
            foreach (var x in Affinity)
                if (!state.Affinity.TryAdd(x.guest, x.value)) return false;
            foreach (var x in BudgetSpent)
                if (!state.BudgetSpent.TryAdd(x.guest, x.value)) return false;
            foreach (var x in Purchases)
                if (!state.Purchases.TryAdd((x.guest, x.item), x.count)) return false;
            foreach (var guest in MetGuests)
                if (!state.MetGuests.Add(guest)) return false;
            state.TodayVisitors.AddRange(TodayVisitors);
            state.TodayOrdinaryGuests.AddRange(TodayOrdinaryGuests);
            state.Exchanged = Exchanged;
            state.Endless = Endless;
            if (Cells == null || Cells.Length == 0)
            {
                // 〔2026-12-12 沃克巴蒂 改〕旧档没有格子：按库存需要挑最小的背包，从 8 格起逐级试 8 / 11 / 14。
                // 原来固定给 8 格，库存多（比如 34 个木头要占 4 格）时直接装不下、TryRestore 返回 false，旧档读不进来。
                // 每次都重建一份干净数组重试；14 格还装不下就是真的满了，返回 pack.full，不动原档。
                bool fitted = false;
                for (int size = Pack.Initial; size <= Pack.Limit; size += 3)
                {
                    state.Cells = new int[size];
                    if (Pack.Sync(state)) { fitted = true; break; }
                }
                if (!fitted)
                {
                    reasonKey = "pack.full";
                    return false;
                }
            }
            else state.Cells = (int[])Cells.Clone();
            // 〔2026-12-12 沃克巴蒂 改〕旧格数（5 快捷 + 8/12/16/20 背包）迁移到新规格（5 快捷 + 3/6/9 背包）。
            // 原来一律扩到 Pack.Limit（14 格），没买过扩容的旧档也被撑成满级；现在按实际装得下的最小格数重建。
            // 先验旧格和箱子的种类、每堆数量，再从 8 格起逐级试 8 / 11 / 14，每次用干净数组，装不下返回 pack.full、不动原档。
            if (state.Cells.Length == 13 || state.Cells.Length == 17 || state.Cells.Length == 21 || state.Cells.Length == 25)
            {
                var old = state.Cells;
                foreach (int value in old)
                {
                    if (value == 0) continue;
                    int kind = value / 100, count = value % 100;
                    if (kind < 1 || kind > 19 || count < 1 || count > 10) return false;
                }
                if (Chest != null)
                    foreach (int value in Chest)
                    {
                        if (value == 0) continue;
                        int k = value / 100, c = value % 100;
                        if (k < 1 || k > 19 || c < 1 || c > 10) return false;
                    }

                bool fitted = false;
                for (int size = Pack.Initial; size <= Pack.Limit && !fitted; size += 3)
                {
                    var trial = new int[size];
                    bool ok = true;
                    for (int i = 0; i < old.Length && ok; i++)
                    {
                        int value = old[i];
                        if (value == 0) continue;
                        if (value / 100 >= 15 && value / 100 <= 19) value = 901 + value % 100 - 1;
                        if (i < Pack.Quick) trial[i] = value;
                        else if (!Pack.Add(trial, value / 100, value % 100)) ok = false;
                    }
                    if (ok && Chest != null)
                        foreach (int value in Chest)
                        {
                            if (value == 0) continue;
                            int k = value / 100;
                            if (!Pack.Add(trial, k > 14 ? 9 : k, value % 100)) { ok = false; break; }
                        }
                    if (ok) { state.Cells = trial; fitted = true; }
                }
                if (!fitted)
                {
                    reasonKey = "pack.full";
                    return false;
                }
                // 箱子只合一次：生食并进库存，熟食已经在格子里了。
                if (Chest != null)
                    foreach (int value in Chest)
                    {
                        if (value == 0) continue;
                        int k = value / 100;
                        if (k <= 8) state.Inventory.Add((ItemId)(k - 1), value % 100);
                    }
            }
            if (!Pack.Valid(state)) return false;
            session = GameSession.Restore(state, config);
            reasonKey = null;
            return true;
        }
    }
}
