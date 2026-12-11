using System;
using System.Collections.Generic;

namespace GameJam.Core
{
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
        }

        public int Day { get; internal set; }
        public int ActionsRemaining { get; internal set; }
        public int BodyTemperature { get; internal set; }
        public int RoomTemperature { get; internal set; }
        public int Fire { get; internal set; }
        public int Crystals { get; internal set; }
        public Inventory Inventory { get; }
        public Dictionary<FacilityId, int> FacilityLevels { get; }
        public Dictionary<GuestId, int> Affinity { get; }
        public uint RandomState { get; internal set; }
        public List<GuestId> TodayVisitors { get; }
        public bool WindowOpened { get; internal set; }
    }
}
