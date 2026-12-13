// 〔2026-12-12 DSH 新建〕单纯交易：毛利、整批折扣、客人钱包、首访、木炭涨价。
// 〔2026-12-12 Claude 改〕去掉四档难度：只有一套数（GDD 9.4），进价就是客人报价。
using GameJam.Core;
using NUnit.Framework;

public class TradeRuleTests
{
    private static GameSession Visit(GuestId id, bool firstVisit = true, int budgetBase = 0)
    {
        var config = new GameConfig();
        if (budgetBase > 0) config.GuestBudgetBase = budgetBase;
        var game = GameSession.NewGame(7, config);
        game.State.WindowOpened = true;
        game.State.TodayVisitors.Add(id);
        if (!firstVisit) game.State.MetGuests.Add(id);
        return game;
    }

    // 卖给客人：报价 × 115%，四舍五入。山雀收果子 3 → 3；灰狼收鱼 4 → 5。
    [Test]
    public void SalePriceAddsMarkup()
    {
        Assert.AreEqual(3, Visit(GuestId.Tit).UnitCrystals(GuestId.Tit, ItemId.Fruit, false));
        Assert.AreEqual(5, Visit(GuestId.Wolf).UnitCrystals(GuestId.Wolf, ItemId.Fish, false));
    }

    // 从客人手里买：就是报价。小熊卖肉 6。
    [Test]
    public void PurchasePriceIsTheOffer()
    {
        Assert.AreEqual(6, Visit(GuestId.Bear, firstVisit: false).UnitCrystals(GuestId.Bear, ItemId.Meat, true));
    }

    [Test]
    public void FirstVisitPurchaseIsDiscounted()
    {
        var game = Visit(GuestId.Bear);
        Assert.IsTrue(game.IsFirstVisit(GuestId.Bear));
        Assert.AreEqual(5, game.UnitCrystals(GuestId.Bear, ItemId.Meat, true));
        game.State.MetGuests.Add(GuestId.Bear);
        Assert.IsFalse(game.IsFirstVisit(GuestId.Bear));
        Assert.AreEqual(6, game.UnitCrystals(GuestId.Bear, ItemId.Meat, true));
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
        Assert.AreEqual(20, priced.TradeTotal(GuestId.Hedgehog, ItemId.Charcoal, true, 5));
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

    // 黄牛货：木炭基础 5 冰晶，每 3 天涨 1。
    [Test]
    public void CharcoalRisesEveryThreeDays()
    {
        var game = Visit(GuestId.Hedgehog, firstVisit: false);
        Assert.AreEqual(5, game.UnitCrystals(GuestId.Hedgehog, ItemId.Charcoal, true));
        game.State.Day = 4;
        Assert.AreEqual(6, game.UnitCrystals(GuestId.Hedgehog, ItemId.Charcoal, true));
        game.State.Day = 10;
        Assert.AreEqual(8, game.UnitCrystals(GuestId.Hedgehog, ItemId.Charcoal, true));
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

    [Test]
    public void UnlistedItemHasNoPrice()
    {
        var game = Visit(GuestId.Tit);
        Assert.AreEqual(-1, game.UnitCrystals(GuestId.Tit, ItemId.Meat, false));
        Assert.AreEqual(-1, game.TradeTotal(GuestId.Tit, ItemId.Meat, false, 1));
    }
}

