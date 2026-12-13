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
        public Inventory StartingInventory { get; } = new Inventory(new[] { 4, 1, 3, 1, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }); // 〔2026-12-13 Claude 改〕后 6 格熟的、5 格特殊道具，开局 0 个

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
        public int BaseNightTemperatureLoss { get; set; } = 5; // 〔2026-12-13 Claude 改〕GDD 数值总表第 2 条：夜损基础 = 5 + 天数（原来 4）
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
        public int PremiumTeaBonus { get; set; } = 30; // 〔2026-12-13 Claude 改〕GDD 数值总表第 10 条：高级茶让下一壶茶额外 +3（喝的时候自动用掉 1 件）

        // 〔2026-12-13 Claude 新建〕GDD 数值总表第 10 条：五件特殊道具，谁卖、多少冰晶（就是最后的价，不加 BuyMarkup、不打折）。
        public IDictionary<ItemId, (GuestId Seller, int Crystals)> SpecialItems { get; } = new Dictionary<ItemId, (GuestId, int)>
        {
            { HandWarmer, (GuestId.Rabbit, 8) }, { LampOil, (GuestId.RedFox, 10) }, { WindChime, (GuestId.Owl, 10) },
            { Shutter, (GuestId.Wolf, 8) }, { PremiumTea, (GuestId.WhiteFox, 8) }
        };
        /// <summary>每次来访每样特殊道具最多买几件（风铃整局只能买 1 次）。</summary>
        public int SpecialBuyLimit { get; set; } = 1;
        /// <summary>暖手炉：当晚体温 +2。</summary>
        public int HandWarmerNightBody { get; set; } = 20;
        /// <summary>护窗板：当晚夜损 −4。</summary>
        public int ShutterNightLossReduction { get; set; } = 4;
        /// <summary>夜灯油：+2 根火柴、体温 −1，每天限用 1 次。</summary>
        public int LampOilActions { get; set; } = 2;
        public int LampOilBodyCost { get; set; } = 10;
        // 〔2026-12-13 Claude 改〕GDD 数值总表第 1 条：夜间体温按睡前室温分档（原来只有 暖 +1 / 凉 0 / 火灭 −2 三档）。
        // (最低室温, 体温变化)，从高到低：≥40 +1，30–39 0，20–29 −2，10–19 −4，0–9 −8。
        public (int Minimum, int Change)[] NightBodyChanges { get; } =
            { (40, 10), (30, 0), (20, -20), (10, -40), (0, -80) };
        /// <summary>火 ≤ 1（灭了）在对应档位上再扣这么多（火灭 + 冰窖 = −9）。</summary>
        public int ExtinguishedNightExtraBodyChange { get; set; } = -10;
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
        /// <summary>玩家卖东西给客人：报价再加这个百分比（四舍五入）。〔2026-12-13 Claude 改〕GDD 数值总表第 4 条：卖价就是基础价，15 → 0。</summary>
        public int SaleMarkupPercent { get; set; } = 0;

        /// <summary>〔2026-12-13 Claude 新建〕GDD 数值总表第 4 条：生的基础卖出价，按 ItemId 0~7（木头、木炭、水果、坚果、蘑菇、茶叶、鱼肉、肉类）。
        /// 客人表里每样东西的报价都从这里取；玩家买入 = 基础价 + BuyMarkup，3 心熟客 = 基础价。</summary>
        public static readonly int[] BaseSellPrices = { 2, 4, 3, 2, 3, 4, 4, 5 };
        /// <summary>〔2026-12-13 Claude 新建〕普通买入价比基础价贵多少。</summary>
        public int BuyMarkup { get; set; } = 2;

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

        /// <summary>首访进价便宜（%）：客人第一次来，从他手里买东西便宜这么多。〔2026-12-13 Claude 改〕数值总表没有首访折扣，25 → 0。</summary>
        public int FirstVisitDiscount { get; set; } = 0;
        /// <summary>好感 ≥ 这个数（3 心）买入按基础价，不加 BuyMarkup。〔2026-12-13 Claude 改〕原来是再便宜 1 冰晶（AffinityDiscountCrystals，删了）。</summary>
        public int AffinityDiscountThreshold { get; set; } = 6;

        /// <summary>客人钱包 = 基础 + floor((需求温度 − 20) ÷ 10) × 每档冰晶，一次来访封顶。</summary>
        public int GuestBudgetBase { get; set; } = 8;
        public int GuestBudgetBaseTemperature { get; set; } = 20;
        public int GuestBudgetStepTemperature { get; set; } = 10;
        public int GuestBudgetStepCrystals { get; set; } = 4;

        /// <summary>木炭越往后越贵：每 CharcoalStepDays 天涨 CharcoalStepCrystals。
        /// 〔2026-12-13 Claude 改〕数值总表第 4 条木炭固定（买 6），涨价默认关掉（1 → 0）；原 CharcoalBaseCrystals 删了，基础价读 BaseSellPrices。</summary>
        public int CharcoalStepDays { get; set; } = 3;
        public int CharcoalStepCrystals { get; set; } = 0;

        public int DaysToSurvive { get; set; } = 10;
        public int[] ReferenceNightLosses { get; } = { 6, 7, 8, 9, 10, 11, 12, 13, 14, 15 }; // 〔2026-12-13 Claude 改〕5 + 天数
        public int[] SuggestedSleepTemperatures { get; } = { 40, 42, 44, 46, 48, 50, 52, 54, 56, 60 };
        public int[] ReferenceMorningTemperatures { get; } = { 37, 38, 39, 40, 41, 42, 43, 44, 45, 48 }; // 〔2026-12-13 Claude 改〕夜损 +1 后跟着改
        public int[] ColdWaveLossBonuses { get; } = { 2, 3, 4 };
        // 〔2026-12-13 Claude 新建〕GDD 数值总表第 11 条寒潮：第 1/2/3 次寒潮夜体温 −2/−3/−4；第 3 天起每天 25%，
        // 不连续两晚，一局最多 3 次，连续 3 天没有就第 4 天必来。开局一次排好整局。
        public int[] ColdWaveBodyChanges { get; } = { -20, -30, -40 };
        public int ColdWaveFirstDay { get; set; } = 3;
        public int ColdWaveChance { get; set; } = 25;
        public int ColdWaveMaxCount { get; set; } = 3;
        public int ColdWavePityDays { get; set; } = 3;

        // 〔2026-12-13 Claude 新建〕GDD 数值总表第 8 条：特殊动物不再必来。室温达到需求时按这张表的概率（%），没达到 10%。
        public IDictionary<GuestId, int> SpecialChances { get; } = new Dictionary<GuestId, int>
        {
            { GuestId.Rabbit, 80 }, { GuestId.RedFox, 70 }, { GuestId.Owl, 70 }, { GuestId.Wolf, 65 }, { GuestId.WhiteFox, 60 }
        };
        public int SpecialChanceBelowTemperature { get; set; } = 10;

        /// <summary>〔2026-12-13 Claude 新建〕GDD 数值总表第 3 条：每次买或卖有这么大概率（%）冒一句随机剧情，不占行动。</summary>
        public int TradeStoryChance { get; set; } = 35;
        /// <summary>剧情里「多给 1 冰晶」「提示下一位客人」各占多少（%），其余只是说句话。</summary>
        public int TradeStoryGiftChance { get; set; } = 20;
        public int TradeStoryHintChance { get; set; } = 20;
        public int TradeStoryGiftCrystals { get; set; } = 1;
        /// <summary>每位客人有几句可以轮着说（界面 GameText.TradeStory 按这个编号取）。</summary>
        public int TradeStoryLines { get; set; } = 4;

        /// <summary>〔2026-12-13 Claude 新建〕GDD 数值总表第 9 条：特殊动物第一次来，剧情附带的冰晶。</summary>
        public int FirstStoryCrystals { get; set; } = 1;

        /// <summary>〔2026-12-13 Claude 新建〕GDD 数值总表第 6 条：第一天便签全做完，奖励 2 冰晶 + 1 木头。</summary>
        public int TutorialRewardCrystals { get; set; } = 2;
        public int TutorialRewardWood { get; set; } = 1;

        // 〔2026-12-13 Claude 改〕Prices(...) 里只剩物品，价钱见 BaseSellPrices。
        public IReadOnlyList<GuestDef> Guests { get; } = Array.AsReadOnly(new[]
        {
            Guest(GuestId.Rabbit, "兔子·阿团", 20, true, Fruit,
                Prices(Fruit, Mushroom), Prices(Nut, Tea)),
            Guest(GuestId.Tit, "山雀·啾啾", 25, false, Tea,
                Prices(Tea, Nut), Prices(Fruit)),
            Guest(GuestId.Squirrel, "松鼠·果果", 25, false, Nut,
                Prices(Nut, Mushroom, Wood), Prices(Fruit)),
            Guest(GuestId.Hedgehog, "刺猬·栗栗", 30, false, Mushroom,
                Prices(Charcoal, Mushroom), Prices(Fruit, Nut)),
            Guest(GuestId.Deer, "小鹿·铃角", 30, false, Fruit,
                Prices(Fruit, Tea, Wood), Prices(Mushroom, Nut)),
            Guest(GuestId.Marten, "貂·银铃", 35, false, Fish,
                Prices(Fish, Meat), Prices(Tea, Fruit)),
            Guest(GuestId.Goat, "山羊·卷卷", 35, false, Mushroom,
                Prices(Mushroom, Nut), Prices(Fruit, Fish)),
            Guest(GuestId.RedFox, "红狐·赤尾", 40, true, Fruit,
                Prices(Charcoal, Fish, Meat, Wood),
                Prices(Fruit, Nut, Mushroom)),
            Guest(GuestId.Raccoon, "浣熊·阿洗", 45, false, Fish,
                Prices(Fruit, Fish, Mushroom), Prices(Nut, Tea)),
            Guest(GuestId.Owl, "猫头鹰·咕咕", 50, true, Tea,
                Prices(Tea, Nut), Prices(Wood, Fish)),
            Guest(GuestId.Bear, "小熊·圆冬", 50, false, Fish,
                Prices(Fish, Meat), Prices(Fruit, Mushroom)),
            Guest(GuestId.Crow, "乌鸦·墨墨", 55, false, null,
                Prices(Meat, Charcoal, Nut), Prices(Fruit, Mushroom), 1),
            Guest(GuestId.Skunk, "臭鼬·小雾", 60, false, Mushroom,
                Prices(Mushroom, Nut, Tea), Prices(Fruit, Fish)),
            Guest(GuestId.Wolf, "灰狼·阿野", 60, true, Meat,
                Prices(Meat, Charcoal), Prices(Fruit, Fish)),
            Guest(GuestId.WhiteFox, "白狐·雪尾", 65, true, Tea,
                Prices(Tea, Fish), Prices(Nut, Mushroom))
        });

        private static GuestDef Guest(GuestId id, string name, int temperature, bool special,
            ItemId? favorite, TradePrice[] sells, TradePrice[] buys, int favoriteCrystals = 0)
        {
            return new GuestDef(id, name, temperature, special, favorite, favoriteCrystals, sells, buys);
        }

        /// <summary>〔2026-12-13 Claude 改〕客人表只写收 / 卖哪几样，价钱一律取 BaseSellPrices（数值总表第 4 条）。</summary>
        private static TradePrice[] Prices(params ItemId[] items)
        {
            return Array.ConvertAll(items, item => new TradePrice(item, BaseSellPrices[(int)item]));
        }
    }
}
