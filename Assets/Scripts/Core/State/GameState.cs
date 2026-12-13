using System;
using System.Collections.Generic;

namespace GameJam.Core
{
    // 〔2026-12-12 Codex 改〕
    public enum Ending { None, Spring, LongWinter }

    [Serializable]
    public sealed class GameState
    {
        internal GameState(GameConfig config, uint randomState)
        {
            Day = config.StartingDay;
            ActionsRemaining = config.ActionsPerDay;
            BodyTemperature = config.StartingBodyTemperature;
            RoomTemperature = config.StartingRoomTemperature;
            Fire = config.StartingFire;
            Crystals = config.StartingCrystals;
            Inventory = new Inventory(config.StartingInventory.Counts);
            RandomState = randomState;
            FacilityLevels = new Dictionary<FacilityId, int>();
            foreach (FacilityId facility in Enum.GetValues(typeof(FacilityId)))
                FacilityLevels.Add(facility, 1);

            Affinity = new Dictionary<GuestId, int>();
            foreach (GuestDef guest in config.Guests)
                Affinity.Add(guest.Id, 0);

            TodayVisitors = new List<GuestId>();
            BudgetSpent = new Dictionary<GuestId, int>();
            MetGuests = new HashSet<GuestId>();
        }

        // 〔2026-12-12 Codex 改〕Drop protection and RNG are part of the same save snapshot.
        public bool LastTreeShakeEmpty { get; internal set; }
        // 〔2026-12-12 Codex 改〕Keep the dawn roster independent of tree rolls.
        public uint GuestRandomState { get; internal set; }
        public List<GuestId> TodayOrdinaryGuests { get; private set; } = new List<GuestId>();
        public int MealsCookedToday { get; internal set; }
        public int TutorialStep { get; internal set; }
        public Ending Ending { get; internal set; }
        /// <summary>〔2026-12-13 Claude 新建〕春归后选了继续无尽挑战：不再有春归，过到长冬为止。</summary>
        public bool Endless { get; internal set; }
        /// <summary>〔2026-12-13 Claude 新建〕今天已经以物易物过的客人（每位每次来访 1 次，天亮清掉）。</summary>
        public HashSet<GuestId> ExchangedToday { get; private set; } = new HashSet<GuestId>();
        public int ColdWaveBonus { get; internal set; }
        public bool HelpUsed { get; internal set; }
        public bool EventResolved { get; internal set; }
        public bool LampOilUsed { get; internal set; }
        /// <summary>〔2026-12-13 Claude 新建〕今晚放了暖手炉 / 装了护窗板（睡前在床边用，天亮清掉）。</summary>
        public bool HandWarmerTonight { get; internal set; }
        public bool ShutterTonight { get; internal set; }
        public ItemId? Sapling { get; internal set; }
        /// <summary>〔2026-12-13 Claude 新建〕整局的寒潮夜（第几天的晚上），开局排好，按先后是第 1/2/3 次。</summary>
        public List<int> ColdWaveDays { get; private set; } = new List<int>();
        public int SaplingUses { get; internal set; }

        public GameState Snapshot()
        {
            var copy = (GameState)MemberwiseClone();
            copy.Cells = (int[])Cells.Clone();
            copy.Inventory = new Inventory(Inventory.Counts);
            copy.FacilityLevels = new Dictionary<FacilityId, int>(FacilityLevels);
            copy.Affinity = new Dictionary<GuestId, int>(Affinity);
            copy.TodayOrdinaryGuests = new List<GuestId>(TodayOrdinaryGuests);
            copy.TodayVisitors = new List<GuestId>(TodayVisitors);
            copy.Purchases = new Dictionary<(GuestId, ItemId), int>(Purchases);
            copy.BudgetSpent = new Dictionary<GuestId, int>(BudgetSpent);
            copy.MetGuests = new HashSet<GuestId>(MetGuests);
            copy.ExchangedToday = new HashSet<GuestId>(ExchangedToday); // 〔2026-12-13 Claude 新建〕
            copy.ColdWaveDays = new List<int>(ColdWaveDays); // 〔2026-12-13 Claude 新建〕
            return copy;
        }

        // 〔2026-12-12 DSH 改〕客人这一次来访已经花掉的钱，清晨清空。
        public Dictionary<GuestId, int> BudgetSpent { get; private set; }

        /// <summary>来过（或者已经接待过）的客人：黄牛价和首访折扣都看这个。</summary>
        public HashSet<GuestId> MetGuests { get; private set; }

        // 〔2026-12-12 Codex 改〕Per visitor and per item, cleared at dawn.
        public Dictionary<(GuestId, ItemId), int> Purchases { get; private set; } =
            new Dictionary<(GuestId, ItemId), int>();

        public int Day { get; internal set; }
        public int ActionsRemaining { get; internal set; }
        public int BodyTemperature { get; internal set; }
        public int RoomTemperature { get; internal set; }
        public int Fire { get; internal set; }
        public int Crystals { get; internal set; }
        public int[] Cells = new int[Pack.Initial]; // 〔2026-12-12 Codex 改〕
        public Inventory Inventory { get; private set; }
        public Dictionary<FacilityId, int> FacilityLevels { get; private set; }
        public Dictionary<GuestId, int> Affinity { get; private set; }
        public uint RandomState { get; internal set; }
        public List<GuestId> TodayVisitors { get; private set; }
        public bool WindowOpened { get; internal set; }
    }
}
