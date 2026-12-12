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
                state.Cells = new int[Pack.Initial];
                if (!Pack.Sync(state)) return false;
            }
            else state.Cells = (int[])Cells.Clone();
            // 旧测试存档保留现有物资。超过九格时拒绝载入，防止静默丢失。
            if (state.Cells.Length == 13 || state.Cells.Length == 17 || state.Cells.Length == 21 || state.Cells.Length == 25)
            {
                var old = state.Cells;
                state.Cells = new int[Pack.Limit];
                for(int i=0;i<old.Length;i++)
                {
                    int value=old[i];
                    if(value==0)continue;
                    if(value/100>=15 && value/100<=19)value=901+value%100-1;
                    if(i<Pack.Quick)state.Cells[i]=value;
                    else if(!Pack.Add(state.Cells,value/100,value%100))return false;
                }
                if(Chest!=null)foreach(int value in Chest)
                    if(value!=0){
                        int k=value/100;
                        if(k<1 || k>19 || value%100<1 || value%100>10)return false;
                        if(!Pack.Add(state.Cells,k>14?9:k,value%100))return false;
                        if(k<=8)state.Inventory.Add((ItemId)(k-1),value%100);
                    }
            }
            if (!Pack.Valid(state)) return false;
            session = GameSession.Restore(state, config);
            reasonKey = null;
            return true;
        }
    }
}
