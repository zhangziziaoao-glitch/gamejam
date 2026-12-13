namespace GameJam.Core
{
    // 〔2026-12-13 Claude 改〕UI #28：烤好的东西先进背包，想吃再吃，也能卖。熟的只能加在最后——前 8 个编号不能动，旧存档才读得出来。
    public enum ItemId
    {
        Wood, Charcoal, Fruit, Nut, Mushroom, Tea, Fish, Meat,
        CookedFruit, CookedNut, CookedMushroom, CookedFish, CookedMeat, CookedTea,
        // 〔2026-12-13 Claude 新建〕GDD 数值总表第 10 条：五位特殊动物各卖一件道具（暖手炉、夜灯油、风铃、护窗板、高级茶）。只能加在最后。
        HandWarmer, LampOil, WindChime, Shutter, PremiumTea
    }

    /// <summary>〔2026-12-13 Claude 新建〕生的和烤好的互相对照（UI #28）。</summary>
    public static class ItemKinds
    {
        /// <summary>改熟食之前的物品数（旧存档的背包长度）。</summary>
        public const int RawCount = 8;

        public static bool IsCooked(ItemId item) => item >= ItemId.CookedFruit && item <= ItemId.CookedTea; // 〔2026-12-13 Claude 改〕后面加了特殊道具

        /// <summary>〔2026-12-13 Claude 新建〕五件特殊道具（不进物品栏两排，放背包「特殊」页）。</summary>
        public static bool IsSpecial(ItemId item) => item >= ItemId.HandWarmer;

        /// <summary>生的 → 烤好的；不能烤的（木头、木炭、已经熟的）返回 null。</summary>
        public static ItemId? CookedOf(ItemId raw)
        {
            switch (raw)
            {
                case ItemId.Fruit: return ItemId.CookedFruit;
                case ItemId.Nut: return ItemId.CookedNut;
                case ItemId.Mushroom: return ItemId.CookedMushroom;
                case ItemId.Fish: return ItemId.CookedFish;
                case ItemId.Meat: return ItemId.CookedMeat;
                case ItemId.Tea: return ItemId.CookedTea;
                default: return null;
            }
        }

        /// <summary>烤好的 → 生的；不是熟的原样返回。</summary>
        public static ItemId RawOf(ItemId item)
        {
            switch (item)
            {
                case ItemId.CookedFruit: return ItemId.Fruit;
                case ItemId.CookedNut: return ItemId.Nut;
                case ItemId.CookedMushroom: return ItemId.Mushroom;
                case ItemId.CookedFish: return ItemId.Fish;
                case ItemId.CookedMeat: return ItemId.Meat;
                case ItemId.CookedTea: return ItemId.Tea;
                default: return item;
            }
        }
    }
    public enum FacilityId { Fireplace, Bed, Tree, Window }
    public enum GuestId
    {
        Rabbit, Tit, Squirrel, Hedgehog, Deer, Marten, Goat, RedFox,
        Raccoon, Owl, Bear, Crow, Skunk, Wolf, WhiteFox
    }
}
