// 〔2026-12-12 DSH 新建〕单纯交易：毛利、整批折扣、客人钱包、首访、木炭涨价。
// 〔2026-12-12 Claude 改〕去掉四档难度：只有一套数（GDD 9.4），进价就是客人报价。
using System.Linq;
using GameJam.Core;
using NUnit.Framework;

public class TradeRuleTests
{
    private static GameSession Visit(GuestId id, bool firstVisit = true, int budgetBase = 0)
    {
        var config = new GameConfig { TradeStoryChance = 0 }; // 〔2026-12-13 Claude 改〕关掉随机剧情，冰晶数才固定
        if (budgetBase > 0) config.GuestBudgetBase = budgetBase;
        var game = GameSession.NewGame(7, config);
        game.State.WindowOpened = true;
        game.State.TodayVisitors.Add(id);
        if (!firstVisit) game.State.MetGuests.Add(id);
        return game;
    }

    // 〔2026-12-13 Claude 改〕GDD 数值总表第 4 条：卖价 = 基础价（不加毛利）。山雀收果子 3；灰狼收鱼 4。
    [Test]
    public void SalePriceIsTheBasePrice()
    {
        Assert.AreEqual(3, Visit(GuestId.Tit).UnitCrystals(GuestId.Tit, ItemId.Fruit, false));
        Assert.AreEqual(4, Visit(GuestId.Wolf).UnitCrystals(GuestId.Wolf, ItemId.Fish, false));
    }

    // 〔2026-12-13 Claude 改〕买入 = 基础价 + 2。小熊卖肉 5 + 2 = 7；首访不再打折。
    [Test]
    public void PurchasePriceIsBasePlusTwo()
    {
        Assert.AreEqual(7, Visit(GuestId.Bear, firstVisit: false).UnitCrystals(GuestId.Bear, ItemId.Meat, true));
        Assert.AreEqual(7, Visit(GuestId.Bear).UnitCrystals(GuestId.Bear, ItemId.Meat, true));
    }

    // 〔2026-12-13 Claude 改〕3 心熟客（好感 ≥ 6）买入 = 基础价。
    [Test]
    public void ThreeHeartsBuyAtBasePrice()
    {
        var game = Visit(GuestId.Bear);
        game.State.Affinity[GuestId.Bear] = 5;
        Assert.AreEqual(7, game.UnitCrystals(GuestId.Bear, ItemId.Meat, true));
        game.State.Affinity[GuestId.Bear] = 6;
        Assert.AreEqual(5, game.UnitCrystals(GuestId.Bear, ItemId.Meat, true));
    }

    // 〔2026-12-13 Claude 新建〕数值总表第 4 条整张表：基础卖出价 2/4/3/2/3/4/4/5，买入 +2。
    [Test]
    public void PriceTableMatchesDesign()
    {
        CollectionAssert.AreEqual(new[] { 2, 4, 3, 2, 3, 4, 4, 5 }, GameConfig.BaseSellPrices);
        foreach (var guest in new GameConfig().Guests)
        {
            foreach (var offer in guest.Sells) Assert.AreEqual(GameConfig.BaseSellPrices[(int)offer.Item], offer.Crystals);
            foreach (var offer in guest.Buys) Assert.AreEqual(GameConfig.BaseSellPrices[(int)offer.Item], offer.Crystals);
        }
    }

    // 整批价 = S − floor(S × d ÷ 100)。
    [Test]
    public void BatchDiscountFloorsTheCut()
    {
        var game = Visit(GuestId.Hedgehog);
        Assert.AreEqual(0, game.BatchDiscountPercent(1));
        Assert.AreEqual(10, game.BatchDiscountPercent(3));
        Assert.AreEqual(20, game.BatchDiscountPercent(5));
        Assert.AreEqual(14, game.BatchTotal(5, 3));
        Assert.AreEqual(20, game.BatchTotal(5, 5));
        Assert.AreEqual(86, TradeRules.ApplyBatch(101, 15));
        var priced = Visit(GuestId.Hedgehog, firstVisit: false);
        Assert.AreEqual(24, priced.TradeTotal(GuestId.Hedgehog, ItemId.Charcoal, true, 5)); // 〔2026-12-13 Claude 改〕木炭买 6 × 5 = 30，−20% = 24
    }

    // 钱包 = 8 + floor((需求温度 − 20) ÷ 10) × 4。
    [Test]
    public void BudgetScalesWithRequiredTemperature()
    {
        var game = Visit(GuestId.Rabbit);
        Assert.AreEqual(8, game.GuestBudget(GuestId.Rabbit));
        Assert.AreEqual(8, game.GuestBudget(GuestId.Tit));
        Assert.AreEqual(12, game.GuestBudget(GuestId.Deer));
        Assert.AreEqual(20, game.GuestBudget(GuestId.Owl));
        Assert.AreEqual(24, game.GuestBudget(GuestId.WhiteFox));
        Assert.AreEqual(8, game.GuestBudgetRemaining(GuestId.Tit));
    }

    [Test]
    public void BudgetStopsSalesAndIsSpentPerVisit()
    {
        var game = Visit(GuestId.Tit);
        var batch = new TradeCommand(GuestId.Tit, ItemId.Fruit, false, 3);
        Assert.AreEqual("trade.budget", game.Check(batch).ReasonKey);
        var single = new TradeCommand(GuestId.Tit, ItemId.Fruit, false);
        DayTests.Apply(game, single);
        Assert.AreEqual(5, game.GuestBudgetRemaining(GuestId.Tit));
        DayTests.Apply(game, single);
        Assert.AreEqual("trade.loose", game.Check(single).ReasonKey);
        game.State.Inventory.Add(ItemId.Fruit, 3);
        Assert.AreEqual("trade.budget", game.Check(batch).ReasonKey);
    }

    // 〔2026-12-12 Claude 新建〕零卖最多 2 件，再多只能整批；整批比零卖便宜但能多卖。
    [Test]
    public void LooseSalesStopAtTwoThenOnlyBatches()
    {
        var game = Visit(GuestId.Tit, budgetBase: 100);
        game.State.Inventory.Add(ItemId.Fruit, 10);
        var single = new TradeCommand(GuestId.Tit, ItemId.Fruit, false);
        DayTests.Apply(game, single);
        DayTests.Apply(game, single);
        Assert.AreEqual("trade.loose", game.Check(single).ReasonKey);
        DayTests.Apply(game, new TradeCommand(GuestId.Tit, ItemId.Fruit, false, 3));
        Assert.AreEqual("trade.sellLimit", game.Check(single).ReasonKey);
    }

    [Test]
    public void SellLimitIsFivePerItem()
    {
        var game = Visit(GuestId.Tit, budgetBase: 100);
        game.State.Inventory.Add(ItemId.Fruit, 10);
        DayTests.Apply(game, new TradeCommand(GuestId.Tit, ItemId.Fruit, false, 5));
        Assert.AreEqual(8, game.State.Inventory[ItemId.Fruit]);
        Assert.AreEqual("trade.sellLimit", game.Check(new TradeCommand(GuestId.Tit, ItemId.Fruit, false)).ReasonKey);
    }

    // 〔2026-12-13 Claude 改〕数值总表：木炭买入固定 6（基础 4 + 2），不再按天涨；涨价开关还在。
    [Test]
    public void CharcoalIsFlatUnlessStepTurnedOn()
    {
        var game = Visit(GuestId.Hedgehog, firstVisit: false);
        Assert.AreEqual(6, game.UnitCrystals(GuestId.Hedgehog, ItemId.Charcoal, true));
        game.State.Day = 10;
        Assert.AreEqual(6, game.UnitCrystals(GuestId.Hedgehog, ItemId.Charcoal, true));
        game.Config.CharcoalStepCrystals = 1;
        Assert.AreEqual(9, game.UnitCrystals(GuestId.Hedgehog, ItemId.Charcoal, true));
    }

    // 睡一觉之后：今天接待过的人算「来过」，钱包清空，首访折扣失效。
    [Test]
    public void NightMarksVisitorsAsMetAndClearsWallets()
    {
        var game = Visit(GuestId.Rabbit);
        DayTests.Apply(game, new TradeCommand(GuestId.Rabbit, ItemId.Nut, false));
        Assert.AreNotEqual(0, game.GuestBudget(GuestId.Rabbit) - game.GuestBudgetRemaining(GuestId.Rabbit));
        DayTests.Apply(game, new SleepCommand());
        Assert.IsFalse(game.IsFirstVisit(GuestId.Rabbit));
        Assert.IsEmpty(game.State.TodayVisitors);
        Assert.AreEqual(game.GuestBudget(GuestId.Rabbit), game.GuestBudgetRemaining(GuestId.Rabbit));
    }

    // 〔2026-12-13 Claude 新建〕UI #28 / GDD 数值总表第 4 条：熟食每位客人都收，生的基础价 +2，喜欢它的客人再 +1，不加毛利。
    [TestCase(GuestId.Tit, ItemId.CookedFruit, 5)]
    [TestCase(GuestId.Deer, ItemId.CookedFruit, 6)]
    [TestCase(GuestId.Rabbit, ItemId.CookedFruit, 6)]
    [TestCase(GuestId.Crow, ItemId.CookedNut, 5)]
    [TestCase(GuestId.Bear, ItemId.CookedFish, 7)]
    [TestCase(GuestId.Wolf, ItemId.CookedMeat, 8)]
    [TestCase(GuestId.Owl, ItemId.CookedTea, 6)]
    [TestCase(GuestId.RedFox, ItemId.CookedTea, 7)]
    public void CookedFoodSellsToEveryone(GuestId guest, ItemId item, int price)
    {
        var game = Visit(guest, budgetBase: 40);
        Assert.AreEqual(price, game.UnitCrystals(guest, item, false));
        Assert.AreEqual(-1, game.UnitCrystals(guest, item, true));
        Assert.AreEqual("inventory.missing", game.Check(new TradeCommand(guest, item, false)).ReasonKey);
        game.State.Inventory.Add(item, 1);
        int before = game.State.Crystals;
        DayTests.Apply(game, new TradeCommand(guest, item, false));
        Assert.AreEqual(before + price, game.State.Crystals);
        Assert.AreEqual(0, game.State.Inventory[item]);
    }

    // 〔2026-12-13 Claude 新建〕GDD 数值总表第 3 条：约 35% 的成交冒剧情；gift 多给 1 冰晶但不算进价钱；预览和真成交一样。
    [Test]
    public void TradeStoriesAreFreeAndHonest()
    {
        int stories = 0, gifts = 0, trades = 0;
        for (uint seed = 1; seed <= 300; seed++)
        {
            var config = new GameConfig { GuestBudgetBase = 100 };
            var game = GameSession.NewGame(seed, config);
            game.State.WindowOpened = true;
            game.State.TodayVisitors.Add(GuestId.Tit);
            game.State.Inventory.Add(ItemId.Fruit, 2);
            for (int i = 0; i < 2; i++)
            {
                var sell = new TradeCommand(GuestId.Tit, ItemId.Fruit, false);
                var check = game.Check(sell);
                int before = game.State.Crystals;
                var result = game.Execute(sell);
                trades++;
                Assert.AreEqual(3, result.Check.Preview.CrystalChange);
                Assert.AreEqual(check.Preview.StoryCrystals, result.Check.Preview.StoryCrystals);
                Assert.AreEqual(before + 3 + result.Check.Preview.StoryCrystals, game.State.Crystals);
                if (result.Log.Any(e => e.Key.StartsWith("story.trade.Tit."))) stories++;
                if (result.Check.Preview.StoryCrystals > 0) gifts++;
            }
            Assert.AreEqual(8, game.State.ActionsRemaining);
        }
        Assert.That(stories * 100 / trades, Is.InRange(28, 42));
        Assert.That(gifts, Is.GreaterThan(0));
    }

    // 〔2026-12-13 Claude 新建〕GDD 数值总表第 10 条：特殊动物卖自己那件，按表价（不加 2），每次来访 1 件；风铃整局 1 次。
    [TestCase(GuestId.Rabbit, ItemId.HandWarmer, 8)]
    [TestCase(GuestId.RedFox, ItemId.LampOil, 10)]
    [TestCase(GuestId.Owl, ItemId.WindChime, 10)]
    [TestCase(GuestId.Wolf, ItemId.Shutter, 8)]
    [TestCase(GuestId.WhiteFox, ItemId.PremiumTea, 8)]
    public void SpecialsSellTheirItem(GuestId guest, ItemId item, int price)
    {
        var game = Visit(guest);
        game.State.Crystals = 40;
        Assert.AreEqual(price, game.UnitCrystals(guest, item, true));
        Assert.AreEqual(-1, game.UnitCrystals(GuestId.Tit, item, true));
        Assert.AreEqual(-1, game.UnitCrystals(guest, item, false));
        DayTests.Apply(game, new TradeCommand(guest, item, true));
        Assert.AreEqual(40 - price, game.State.Crystals);
        Assert.AreEqual(1, game.State.Inventory[item]);
        Assert.IsFalse(game.Check(new TradeCommand(guest, item, true)).Ok);
        if (item == ItemId.WindChime)
        {
            Assert.IsTrue(game.HasWindChime);
            game.State.Purchases.Clear();
            Assert.AreEqual("trade.owned", game.Check(new TradeCommand(guest, item, true)).ReasonKey);
        }
    }

    [Test]
    public void UnlistedItemHasNoPrice()
    {
        var game = Visit(GuestId.Tit);
        Assert.AreEqual(-1, game.UnitCrystals(GuestId.Tit, ItemId.Meat, false));
        Assert.AreEqual(-1, game.TradeTotal(GuestId.Tit, ItemId.Meat, false, 1));
    }

    // 〔2026-12-13 Claude 新建〕UI #27 以物易物：不能同种换同种、不能白赚（给出去的卖价 ≥ 换来的买价）、每位客人每次来访 1 次；
    // 兔子收坚果（基础价 2）/ 茶叶（4），卖果子（3）/ 蘑菇（3）；两边都按基础价比。
    [Test]
    public void ExchangeIsFairAndOncePerVisit()
    {
        var game = Visit(GuestId.Rabbit);
        Assert.AreEqual("exchange.same", game.Check(new ExchangeCommand(GuestId.Rabbit, ItemId.Fruit, ItemId.Fruit)).ReasonKey);
        Assert.AreEqual("exchange.unavailable", game.Check(new ExchangeCommand(GuestId.Rabbit, ItemId.Wood, ItemId.Fruit)).ReasonKey);
        Assert.AreEqual("exchange.value", game.Check(new ExchangeCommand(GuestId.Rabbit, ItemId.Nut, ItemId.Fruit)).ReasonKey);
        Assert.AreEqual("exchange.unavailable", game.Check(new ExchangeCommand(GuestId.Rabbit, ItemId.Tea, ItemId.HandWarmer)).ReasonKey);
        Assert.IsTrue(game.ExchangeAllowed(GuestId.Rabbit, ItemId.Tea, ItemId.Fruit));
        Assert.IsTrue(game.ExchangeAllowed(GuestId.Rabbit, ItemId.Tea, ItemId.Mushroom));
        Assert.IsFalse(game.ExchangeAllowed(GuestId.Rabbit, ItemId.Fruit, ItemId.Mushroom)); // 兔子不收果子
        Assert.IsTrue(game.ExchangeAllowed(GuestId.Rabbit, ItemId.CookedTea, ItemId.Mushroom)); // 熟食人人都收

        int tea = game.State.Inventory[ItemId.Tea], fruit = game.State.Inventory[ItemId.Fruit], crystals = game.State.Crystals;
        int actions = game.State.ActionsRemaining;
        DayTests.Apply(game, new ExchangeCommand(GuestId.Rabbit, ItemId.Tea, ItemId.Fruit));
        Assert.AreEqual((tea - 1, fruit + 1, crystals, actions),
            (game.State.Inventory[ItemId.Tea], game.State.Inventory[ItemId.Fruit], game.State.Crystals, game.State.ActionsRemaining));
        game.State.Inventory.Add(ItemId.Tea, 1);
        Assert.AreEqual("exchange.once", game.Check(new ExchangeCommand(GuestId.Rabbit, ItemId.Tea, ItemId.Fruit)).ReasonKey);

        DayTests.Apply(game, new SleepCommand());
        Assert.IsEmpty(game.State.ExchangedToday);
    }

    // 〔2026-12-13 Claude 新建〕UI #20 垃圾桶：扔掉不用火柴，没有那么多就不让扔。
    [Test]
    public void DiscardRemovesWithoutAction()
    {
        var game = Visit(GuestId.Rabbit);
        int wood = game.State.Inventory[ItemId.Wood], actions = game.State.ActionsRemaining;
        Assert.AreEqual("inventory.missing", game.Check(new DiscardCommand(ItemId.Wood, wood + 1)).ReasonKey);
        DayTests.Apply(game, new DiscardCommand(ItemId.Wood, 2));
        Assert.AreEqual((wood - 2, actions), (game.State.Inventory[ItemId.Wood], game.State.ActionsRemaining));
    }
}
