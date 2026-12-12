// 〔2026-12-12 DSH 新建〕单纯交易：毛利、进价、整批折扣、客人钱包、黄牛涨价。
using GameJam.Core;
using NUnit.Framework;

public class TradeRuleTests
{
    private static GameSession Visit(GameDifficulty difficulty, GuestId id, bool firstVisit = true,
        int budgetBase = 0)
    {
        var config = new GameConfig { Difficulty = difficulty };
        if (budgetBase > 0) config.GuestBudgetBase = budgetBase;
        var game = GameSession.NewGame(7, config);
        game.State.WindowOpened = true;
        game.State.TodayVisitors.Add(id);
        if (!firstVisit) game.State.MetGuests.Add(id);
        return game;
    }

    // 售价侧：售价 = 基础价 × (1 + 毛利)。山雀收果子 3 冰晶。
    [TestCase(GameDifficulty.Cozy, 4)]
    [TestCase(GameDifficulty.Normal, 3)]
    [TestCase(GameDifficulty.Hard, 3)]
    [TestCase(GameDifficulty.Challenge, 3)]
    public void SalePriceFollowsRetailMarkup(GameDifficulty difficulty, int expected)
    {
        Assert.AreEqual(expected, Visit(difficulty, GuestId.Tit).UnitCrystals(GuestId.Tit, ItemId.Fruit, false));
    }

    // 进价侧：发明家 + 退休供应商 − 商人折扣。小熊卖肉 6 冰晶；normal 算完正好是基础价。
    [TestCase(GameDifficulty.Cozy, 5)]
    [TestCase(GameDifficulty.Normal, 7)]
    [TestCase(GameDifficulty.Hard, 10)]
    [TestCase(GameDifficulty.Challenge, 13)]
    public void PurchasePriceFollowsDifficultyColumn(GameDifficulty difficulty, int expected)
    {
        Assert.AreEqual(expected,
            Visit(difficulty, GuestId.Bear, firstVisit: false).UnitCrystals(GuestId.Bear, ItemId.Meat, true));
    }

    [Test]
    public void FirstVisitPurchaseIsDiscounted()
    {
        var game = Visit(GameDifficulty.Normal, GuestId.Bear);
        Assert.IsTrue(game.IsFirstVisit(GuestId.Bear));
        Assert.AreEqual(5, game.UnitCrystals(GuestId.Bear, ItemId.Meat, true));
        game.State.MetGuests.Add(GuestId.Bear);
        Assert.IsFalse(game.IsFirstVisit(GuestId.Bear));
        Assert.AreEqual(7, game.UnitCrystals(GuestId.Bear, ItemId.Meat, true));
    }

    // 整批价 = S − floor(S × d ÷ 100)，和深空当铺的整数写法一致。
    [Test]
    public void BatchDiscountFloorsTheCut()
    {
        var game = Visit(GameDifficulty.Normal, GuestId.Hedgehog);
        Assert.AreEqual(0, game.BatchDiscountPercent(1));
        Assert.AreEqual(10, game.BatchDiscountPercent(3));
        Assert.AreEqual(20, game.BatchDiscountPercent(5));
        Assert.AreEqual(14, game.BatchTotal(5, 3));
        Assert.AreEqual(20, game.BatchTotal(5, 5));
        Assert.AreEqual(86, TradeRules.ApplyBatch(101, 15));
        var priced = Visit(GameDifficulty.Normal, GuestId.Hedgehog, firstVisit: false);
        Assert.AreEqual(20, priced.TradeTotal(GuestId.Hedgehog, ItemId.Charcoal, true, 5));
    }

    // 钱包 = 8 + floor((需求温度 − 20) ÷ 10) × 4。
    [Test]
    public void BudgetScalesWithRequiredTemperature()
    {
        var game = Visit(GameDifficulty.Normal, GuestId.Rabbit);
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
        var game = Visit(GameDifficulty.Normal, GuestId.Tit);
        var batch = new TradeCommand(GuestId.Tit, ItemId.Fruit, false, 3);
        Assert.AreEqual("trade.budget", game.Check(batch).ReasonKey);
        var single = new TradeCommand(GuestId.Tit, ItemId.Fruit, false);
        DayTests.Apply(game, single);
        Assert.AreEqual(5, game.GuestBudgetRemaining(GuestId.Tit));
        DayTests.Apply(game, single);
        Assert.AreEqual("trade.budget", game.Check(single).ReasonKey);
    }

    [Test]
    public void SellLimitIsFivePerItem()
    {
        var game = Visit(GameDifficulty.Normal, GuestId.Tit, budgetBase: 100);
        game.State.Inventory.Add(ItemId.Fruit, 10);
        DayTests.Apply(game, new TradeCommand(GuestId.Tit, ItemId.Fruit, false, 5));
        Assert.AreEqual(8, game.State.Inventory[ItemId.Fruit]);
        Assert.AreEqual("trade.sellLimit", game.Check(new TradeCommand(GuestId.Tit, ItemId.Fruit, false)).ReasonKey);
    }

    // 黄牛货：木炭基础 5 冰晶，每 3 天涨 1。
    [Test]
    public void CharcoalRisesEveryThreeDays()
    {
        var game = Visit(GameDifficulty.Normal, GuestId.Hedgehog, firstVisit: false);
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
        var game = Visit(GameDifficulty.Normal, GuestId.Rabbit);
        DayTests.Apply(game, new TradeCommand(GuestId.Rabbit, ItemId.Nut, false));
        Assert.AreNotEqual(0, game.GuestBudget(GuestId.Rabbit) - game.GuestBudgetRemaining(GuestId.Rabbit));
        DayTests.Apply(game, new SleepCommand());
        Assert.IsFalse(game.IsFirstVisit(GuestId.Rabbit));
        Assert.IsEmpty(game.State.TodayVisitors);
        Assert.AreEqual(game.GuestBudget(GuestId.Rabbit), game.GuestBudgetRemaining(GuestId.Rabbit));
    }

    [Test]
    public void UnlistedItemHasNoPrice()
    {
        var game = Visit(GameDifficulty.Normal, GuestId.Tit);
        Assert.AreEqual(-1, game.UnitCrystals(GuestId.Tit, ItemId.Meat, false));
        Assert.AreEqual(-1, game.TradeTotal(GuestId.Tit, ItemId.Meat, false, 1));
    }
}

