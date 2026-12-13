using System;
using System.Collections.Generic;
using static GameJam.Core.ItemId;

namespace GameJam.Core
{
    // Temperatures affecting the player are in tenths of a degree.
    public sealed class GameConfig
    {
        public int StartingDay { get; set; } = 1;
        public int ActionsPerDay { get; set; } = 8;
        public int StartingBodyTemperature { get; set; } = 550;
        public int StartingRoomTemperature { get; set; } = 40;
        public int StartingFire { get; set; } = 0;
        public int StartingCrystals { get; set; } = 10;
        public Inventory StartingInventory { get; } = new Inventory(new[] { 4, 1, 3, 1, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0 }); // 〔2026-12-13 Claude 改〕后 6 格是熟的，开局 0 个

        public int MaxBodyTemperature { get; set; } = 1000;
        public int LongWinterThreshold { get; set; } = 0;
        public int MinRoomTemperature { get; set; } = 0;
        public int MaxRoomTemperature { get; set; } = 100;
        public int MinFire { get; set; } = 0;
        public int MaxFire { get; set; } = 12;
        public int MinimumBurningFire { get; set; } = 2;
        public int WarmRoomThreshold { get; set; } = 40;
        public int MaxRoomTemperatureStep { get; set; } = 3;
        public int WoodFireGain { get; set; } = 4;
        public int CharcoalFireGain { get; set; } = 8;
        public int FirePerAction { get; set; } = 1;
        public int ExtraFireForCooking { get; set; } = 1;
        public int BaseNightTemperatureLoss { get; set; } = 4;
        public int BurningNightLossAdjustment { get; set; } = -3;
        public int ExtinguishedNightLossAdjustment { get; set; } = 3;
        // (minimum fire, target room temperature), descending.
        public (int Minimum, int Target)[] FireTargets { get; } =
            { (12, 80), (8, 65), (4, 50), (2, 30), (0, 0) };

        public int[] TreeBodyChangesByLevel { get; } = { -30, -20, -10 };
        public (ItemId? Item, int Weight)[] TreeDrops { get; } =
            { (Wood, 40), (Fruit, 30), (Tea, 20), (null, 10) };
        public int SaplingBodyCost { get; set; } = 10; // 〔2026-12-12 Codex 改〕
        public int SaplingCost { get; set; } = 20;
        public int SaplingUsesPerDay { get; set; } = 3;
        public int[] CookingFireCostByLevel { get; } = { 2, 1, 1 };
        // (minimum room temperature, body temperature change), descending.
        public (int Minimum, int Change)[] CookingBodyChanges { get; } =
            { (40, -10), (30, -20), (20, -30), (10, -40), (0, -50) };

        public int FireplaceLevelThreeBodyCostReduction { get; set; } = 10;
        public int MinimumCookingBodyCost { get; set; } = 0;
        public int FuelBodyGainWhenWarm { get; set; } = 10;
        public IDictionary<ItemId, int> RawBodyGains { get; } = new Dictionary<ItemId, int>
        {
            { Fruit, 10 }, { Nut, 5 }, { Mushroom, 5 }, { Fish, 10 }, { Meat, 10 }
        };
        public IDictionary<ItemId, int> CookedBodyGains { get; } = new Dictionary<ItemId, int>
        {
            { Fruit, 30 }, { Nut, 20 }, { Mushroom, 35 }, { Fish, 45 }, { Meat, 60 }
        };
        public int TeaBodyGain { get; set; } = 70; // 〔2026-12-12 Codex 改〕

        // 〔2026-12-13 Claude 新建〕UI #28 / GDD「数值总表」第 4 条：熟食卖价 = 生的基础价 +2，卖给喜欢它的客人再 +1。
        // 熟食每位客人都收；这里是最后的价钱，不再加 SaleMarkupPercent。
        public IDictionary<ItemId, int> CookedSalePrices { get; } = new Dictionary<ItemId, int>
        {
            { CookedFruit, 5 }, { CookedNut, 4 }, { CookedMushroom, 5 },
            { CookedFish, 6 }, { CookedMeat, 7 }, { CookedTea, 6 }
        };
        public int CookedLikedBonus { get; set; } = 1;
        public IDictionary<ItemId, GuestId[]> CookedLikers { get; } = new Dictionary<ItemId, GuestId[]>
        {
            { CookedFruit, new[] { GuestId.Deer, GuestId.Rabbit } },
            { CookedNut, new[] { GuestId.Squirrel, GuestId.Crow } },
            { CookedMushroom, new[] { GuestId.Goat } },
            { CookedFish, new[] { GuestId.Bear } },
            { CookedMeat, new[] { GuestId.Wolf } },
            { CookedTea, new[] { GuestId.WhiteFox, GuestId.RedFox } }
        };
        public int DriedFruitBodyGain { get; set; } = 40;
        public int PremiumTeaBonus { get; set; } = 30;
        public int WarmNightBodyChange { get; set; } = 10;
        public int CoolNightBodyChange { get; set; } = 0;
        public int ExtinguishedNightBodyChange { get; set; } = -20;
        public int[] BedBodyBonusByLevel { get; } = { 0, 10, 20 };
        public int[] BedRoomLossAdjustmentByLevel { get; } = { 0, 0, 0 };
        public int[] UpgradeCosts { get; } = { 10, 20 };
        public int TotalUpgradeCost => Enum.GetValues(typeof(FacilityId)).Length * (UpgradeCosts[0] + UpgradeCosts[1]);
        public IDictionary<ItemId, (int Level, int Quantity)> Recipes { get; } =
            new Dictionary<ItemId, (int Level, int Quantity)>
        {
            { Fruit, (1, 1) }, { Nut, (1, 1) }, { Mushroom, (2, 1) },
            { Fish, (2, 1) }, { Meat, (2, 1) }, { Tea, (3, 1) }
        };
        public int CancelExtraCookingFireLevel { get; set; } = 2;
        public int WindowLevelTwoChance { get; set; } = 50;
        public int WindowLevelThreeFirstChance { get; set; } = 70;
        public int WindowLevelThreeSecondChance { get; set; } = 40;

        // 〔2026-12-12 DSH 改〕交易：毛利、限购、整批折扣、客人钱包、木炭涨价。
        // 〔2026-12-12 Claude 改〕去掉四档难度：只有一套数，进价就是客人报价（GDD 9.1 已含 +1），卖货多赚 15%。
        /// <summary>玩家卖东西给客人：报价再加这个百分比（四舍五入）。</summary>
        public int SaleMarkupPercent { get; set; } = 15;

        /// <summary>玩家从客人手里买，每样每次来访最多 2 份（GDD 14、UI_CORE 4）。</summary>
        public int BuyLimitPerItem { get; set; } = 2;
        /// <summary>玩家卖给客人，每样每次来访最多 5 份——整批折扣要留出凑整的空间。</summary>
        public int SellLimitPerItem { get; set; } = 5;
        /// <summary>〔2026-12-12 Claude 新建〕零卖（一次 1 件）每样每次来访最多几件；再多要整批卖，吃整批折扣。</summary>
        public int SellLooseLimit { get; set; } = 2;

        /// <summary>整批折扣：3 份 −10%，5 份 −20%（整批价 = S − floor(S×d÷100)）。</summary>
        public int BatchSmallQuantity { get; set; } = 3;
        public int BatchSmallDiscount { get; set; } = 10;
        public int BatchLargeQuantity { get; set; } = 5;
        public int BatchLargeDiscount { get; set; } = 20;

        /// <summary>首访进价便宜（%）：客人第一次来，从他手里买东西便宜这么多。</summary>
        public int FirstVisitDiscount { get; set; } = 25;
        /// <summary>好感 ≥ 这个数，每件进价再便宜 1 冰晶。</summary>
        public int AffinityDiscountThreshold { get; set; } = 6;
        public int AffinityDiscountCrystals { get; set; } = 1;

        /// <summary>客人钱包 = 基础 + floor((需求温度 − 20) ÷ 10) × 每档冰晶，一次来访封顶。</summary>
        public int GuestBudgetBase { get; set; } = 8;
        public int GuestBudgetBaseTemperature { get; set; } = 20;
        public int GuestBudgetStepTemperature { get; set; } = 10;
        public int GuestBudgetStepCrystals { get; set; } = 4;

        /// <summary>木炭越往后越贵：基础 5 冰晶，每 3 天涨 1 冰晶（逼玩家早囤）。</summary>
        public int CharcoalBaseCrystals { get; set; } = 5;
        public int CharcoalStepDays { get; set; } = 3;
        public int CharcoalStepCrystals { get; set; } = 1;

        public int DaysToSurvive { get; set; } = 10;
        public int[] ReferenceNightLosses { get; } = { 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 };
        public int[] SuggestedSleepTemperatures { get; } = { 40, 42, 44, 46, 48, 50, 52, 54, 56, 60 };
        public int[] ReferenceMorningTemperatures { get; } = { 38, 39, 40, 41, 42, 43, 44, 45, 46, 49 };
        public int[] ColdWaveLossBonuses { get; } = { 2, 3, 4 };

        public IReadOnlyList<GuestDef> Guests { get; } = Array.AsReadOnly(new[]
        {
            Guest(GuestId.Rabbit, "兔子·阿团", 20, true, Fruit,
                Prices((Fruit, 4), (Mushroom, 4)), Prices((Nut, 2), (Tea, 4))),
            Guest(GuestId.Tit, "山雀·啾啾", 25, false, Tea,
                Prices((Tea, 5), (Nut, 3)), Prices((Fruit, 3))),
            Guest(GuestId.Squirrel, "松鼠·果果", 25, false, Nut,
                Prices((Nut, 3), (Mushroom, 4), (Wood, 3)), Prices((Fruit, 3))),
            Guest(GuestId.Hedgehog, "刺猬·栗栗", 30, false, Mushroom,
                Prices((Charcoal, 5), (Mushroom, 4)), Prices((Fruit, 3), (Nut, 2))),
            Guest(GuestId.Deer, "小鹿·铃角", 30, false, Fruit,
                Prices((Fruit, 4), (Tea, 5), (Wood, 3)), Prices((Mushroom, 3), (Nut, 2))),
            Guest(GuestId.Marten, "貂·银铃", 35, false, Fish,
                Prices((Fish, 5), (Meat, 6)), Prices((Tea, 4), (Fruit, 3))),
            Guest(GuestId.Goat, "山羊·卷卷", 35, false, Mushroom,
                Prices((Mushroom, 4), (Nut, 3)), Prices((Fruit, 3), (Fish, 4))),
            Guest(GuestId.RedFox, "红狐·赤尾", 40, true, Fruit,
                Prices((Charcoal, 5), (Fish, 5), (Meat, 6), (Wood, 3)),
                Prices((Fruit, 3), (Nut, 2), (Mushroom, 3))),
            Guest(GuestId.Raccoon, "浣熊·阿洗", 45, false, Fish,
                Prices((Fruit, 4), (Fish, 5), (Mushroom, 4)), Prices((Nut, 2), (Tea, 4))),
            Guest(GuestId.Owl, "猫头鹰·咕咕", 50, true, Tea,
                Prices((Tea, 5), (Nut, 3)), Prices((Wood, 2), (Fish, 4))),
            Guest(GuestId.Bear, "小熊·圆冬", 50, false, Fish,
                Prices((Fish, 5), (Meat, 6)), Prices((Fruit, 3), (Mushroom, 3))),
            Guest(GuestId.Crow, "乌鸦·墨墨", 55, false, null,
                Prices((Meat, 6), (Charcoal, 5), (Nut, 3)), Prices((Fruit, 3), (Mushroom, 3)), 1),
            Guest(GuestId.Skunk, "臭鼬·小雾", 60, false, Mushroom,
                Prices((Mushroom, 4), (Nut, 3), (Tea, 5)), Prices((Fruit, 3), (Fish, 4))),
            Guest(GuestId.Wolf, "灰狼·阿野", 60, true, Meat,
                Prices((Meat, 6), (Charcoal, 5)), Prices((Fruit, 3), (Fish, 4))),
            Guest(GuestId.WhiteFox, "白狐·雪尾", 65, true, Tea,
                Prices((Tea, 5), (Fish, 5)), Prices((Nut, 2), (Mushroom, 3)))
        });

        private static GuestDef Guest(GuestId id, string name, int temperature, bool special,
            ItemId? favorite, TradePrice[] sells, TradePrice[] buys, int favoriteCrystals = 0)
        {
            return new GuestDef(id, name, temperature, special, favorite, favoriteCrystals, sells, buys);
        }

        private static TradePrice[] Prices(params (ItemId Item, int Crystals)[] values)
        {
            return Array.ConvertAll(values, value => new TradePrice(value.Item, value.Crystals));
        }
    }
}
