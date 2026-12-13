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
        public bool TieredPack;
        public int[] Cells; // 〔2026-12-12 Codex 改〕
        public int[] Inventory;
        public Level[] FacilityLevels;
        public GuestValue[] Affinity, BudgetSpent;
        public Purchase[] Purchases;
        public GuestId[] TodayVisitors, TodayOrdinaryGuests, MetGuests;
        public int[] ColdWaveDays; // 〔2026-12-13 Claude 新建〕旧档没有：读的时候按随机数重排一次
        public bool HandWarmerTonight, ShutterTonight; // 〔2026-12-13 Claude 新建〕
        public bool Endless; // 〔2026-12-13 Claude 新建〕无尽挑战（旧档没有 = false）
        public GuestId[] ExchangedToday; // 〔2026-12-13 Claude 新建〕今天以物易物过的客人（旧档没有 = 空）

        static int[] SavedCells(GameState state)
        {
            var copy = state.Snapshot();
            return FitLegacy(copy) ? copy.Cells : null;
        }

        static bool FitLegacy(GameState s)
        {
            while (!Pack.Sync(s))
            {
                if (s.Cells.Length >= Pack.Limit) return false;
                Array.Resize(ref s.Cells,s.Cells.Length+Pack.Row);
            }
            return true;
        }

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
            HandWarmerTonight = state.HandWarmerTonight,
            ShutterTonight = state.ShutterTonight,
            Endless = state.Endless,
            SaplingUses = state.SaplingUses,
            Day = state.Day,
            ActionsRemaining = state.ActionsRemaining,
            BodyTemperature = state.BodyTemperature,
            RoomTemperature = state.RoomTemperature,
            Fire = state.Fire,
            Crystals = state.Crystals,
            RandomState = state.RandomState,
            WindowOpened = state.WindowOpened,
            hasSapling = state.Sapling.HasValue,
            sapling = state.Sapling.GetValueOrDefault(),
            TieredPack = true, Cells = SavedCells(state),
            Inventory = (int[])state.Inventory.Counts.Clone(),
            FacilityLevels = state.FacilityLevels.Select(x => new Level { facility = x.Key, value = x.Value }).ToArray(),
            Affinity = state.Affinity.Select(x => new GuestValue { guest = x.Key, value = x.Value }).ToArray(),
            BudgetSpent = state.BudgetSpent.Select(x => new GuestValue { guest = x.Key, value = x.Value }).ToArray(),
            Purchases = state.Purchases.Select(x => new Purchase
                { guest = x.Key.Item1, item = x.Key.Item2, count = x.Value }).ToArray(),
            MetGuests = state.MetGuests.OrderBy(x => x).ToArray(),
            TodayVisitors = state.TodayVisitors.ToArray(),
            ColdWaveDays = state.ColdWaveDays.ToArray(),
            ExchangedToday = state.ExchangedToday.OrderBy(x => x).ToArray(),
            TodayOrdinaryGuests = state.TodayOrdinaryGuests.ToArray()
        };

        public bool TryRestore(out GameSession session, out string reasonKey, GameConfig config = null)
        {
            session = null;
            reasonKey = version > 1 ? "save.version" : "save.corrupt";
            config ??= new GameConfig();
            if (version != 1 || Day < 1 || ActionsRemaining < 0 || ActionsRemaining > config.ActionsPerDay + config.LampOilActions || // 〔2026-12-13 Claude 改〕夜灯油能多 2 根
               
                RandomState == 0 || GuestRandomState == 0 || !Enum.IsDefined(typeof(Ending), Ending) ||
                (hasSapling && !Enum.IsDefined(typeof(ItemId), sapling)) ||
                // 〔2026-12-13 Claude 改〕旧档只有 8 格（没有熟食），后面补 0；比现在长的才算坏档。
                Inventory == null || Inventory.Length < ItemKinds.RawCount || Inventory.Length > config.StartingInventory.Counts.Length ||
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
                HandWarmerTonight = this.HandWarmerTonight,
                ShutterTonight = this.ShutterTonight,
                Endless = this.Endless,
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
                FacilityLevels.Any(x => !state.FacilityLevels.ContainsKey(x.facility) || x.value < 1) ||
                Affinity.Any(x => Unknown(x.guest)) || BudgetSpent.Any(x => Unknown(x.guest) || x.value < 0) ||
                Purchases.Any(x => Unknown(x.guest) || !Enum.IsDefined(typeof(ItemId), x.item) || x.count < 0) ||
                TodayVisitors.Any(Unknown) || TodayOrdinaryGuests.Any(Unknown) || MetGuests.Any(Unknown) ||
                TodayOrdinaryGuests[0] == TodayOrdinaryGuests[1] ||
                TodayVisitors.Distinct().Count() != TodayVisitors.Length)
                return false;

            Array.Clear(state.Inventory.Counts, 0, state.Inventory.Counts.Length); // 〔2026-12-13 Claude 改〕旧档没有的熟食格 = 0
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
            if (ExchangedToday != null) // 〔2026-12-13 Claude 新建〕
                foreach (var guest in ExchangedToday)
                    if (Unknown(guest) || !state.ExchangedToday.Add(guest)) return false;
            state.TodayOrdinaryGuests.AddRange(TodayOrdinaryGuests);
            if (Inventory.Length == state.Inventory.Counts.Length && Cells != null && Cells.Length > 0)
            {
                if (Cells.Length != 8 && Cells.Length != 11 && Cells.Length != Pack.Limit) return false;
                state.Cells=(int[])Cells.Clone();
                if (!Pack.Valid(state)) return false;
                // 旧固定九格版没有购买记录。保留快捷栏，溢出物资按需补行。
                if (!TieredPack && Cells.Length==Pack.Limit)
                {
                    Array.Resize(ref state.Cells,Pack.Initial);
                    if (!FitLegacy(state)) return false;
                }
            }
            else if (!FitLegacy(state)) { reasonKey="pack.full"; return false; }
            session = GameSession.Restore(state, config);
            if (!Pack.Valid(session.State)) { session=null; reasonKey="pack.full"; return false; }
            // 〔2026-12-13 Claude 新建〕寒潮日程：旧档没有就补排一次（排法固定，同一份档每次读出来一样）
            if (ColdWaveDays != null) session.State.ColdWaveDays.AddRange(ColdWaveDays);
            else session.State.ColdWaveDays.AddRange(session.ScheduleColdWaves(RandomState));
            reasonKey = null;
            return true;
        }
    }
}
