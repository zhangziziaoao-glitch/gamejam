// 〔2026-12-12 Codex 改〕
using NUnit.Framework;
using GameJam.Core;

public class WindowTests
{
    [Test]
    public void LockedUntilTutorialAndStablePreview()
    {
        var game = GameSession.NewGame(31);
        var open = new OpenWindowCommand();
        game.State.ActionsRemaining = 3;
        Assert.AreEqual("window.tutorial", game.Check(open).ReasonKey);
        game.State.ActionsRemaining--;
        var check = game.Check(open);
        Assert.IsFalse(check.CostsAction);
        Assert.IsFalse(check.Preview.RequiresConfirmation);
        Assert.IsNull(check.Preview.NextGuest);
        DayTests.Apply(game, open);
        CollectionAssert.AreEqual(check.Preview.Visitors, game.State.TodayVisitors);
        Assert.AreEqual(2, game.State.TodayVisitors.Count);
        CollectionAssert.AllItemsAreUnique(game.State.TodayVisitors);
        foreach (var guest in game.Config.Guests)
            if (guest.IsSpecial) CollectionAssert.DoesNotContain(game.State.TodayVisitors, guest.Id);
        Assert.IsFalse(game.Check(open).Ok);
    }

    // 〔2026-12-12 Codex 改〕
    [TestCase(false)]
    [TestCase(true)]
    public void CookingUnlocksRegardlessOfOrder(bool tea)
    {
        var game = GameSession.NewGame(11);
        DayTests.Apply(game, new DayCommand(DayAction.Fuel, ItemId.Charcoal));
        DayTests.Apply(game, new DayCommand(DayAction.Fuel));
        DayTests.Apply(game, new DayCommand(DayAction.Cook, ItemId.Nut));
        Assert.IsFalse(game.Check(new OpenWindowCommand()).Ok);
        if (tea) game.State.FacilityLevels[FacilityId.Fireplace] = 3;
        DayTests.Apply(game, new DayCommand(DayAction.Cook, tea ? ItemId.Tea : ItemId.Fruit));
        DayTests.Apply(game, new OpenWindowCommand());
    }

    [Test]
    public void SixShakesUnlockAndDoNotRerollVisitors()
    {
        var game = GameSession.NewGame(12);
        var other = GameSession.NewGame(12);
        var open = new OpenWindowCommand();
        var dawn = game.Check(open).Preview.Visitors;
        Assert.AreEqual(2, dawn.Count);
        for (int i = 0; i < 6; i++)
        {
            Assert.IsFalse(game.Check(open).Ok);
            DayTests.Apply(game, new DayCommand(DayAction.Shake));
            CollectionAssert.AreEqual(dawn, game.Check(open).Preview.Visitors);
        }
        game = GameSession.Restore(game.State);
        DayTests.Apply(game, open);
        CollectionAssert.AreEqual(other.State.TodayOrdinaryGuests, game.State.TodayVisitors);
        DayTests.Apply(game, new SleepCommand());
        DayTests.Apply(other, new SleepCommand());
        Assert.AreEqual(10, other.State.Crystals);
        Assert.AreEqual(2, game.State.TodayOrdinaryGuests.Count);
        CollectionAssert.AreEqual(other.State.TodayOrdinaryGuests, game.State.TodayOrdinaryGuests);
        Assert.IsEmpty(game.State.TodayVisitors);
    }

    // 〔2026-12-12 DSH 改〕首访进价 −25%、客人钱包封顶：卖了 2 件之后第 3 件就超预算了。
    [TestCase(0, 4)]
    [TestCase(6, 3)]
    public void BuyLimitSellBudgetAndRestore(int affinity, int price)
    {
        var game = GameSession.NewGame(3);
        game.State.WindowOpened = true;
        game.State.TodayVisitors.Add(GuestId.Tit);
        game.State.Affinity[GuestId.Tit] = affinity;
        var buy = new TradeCommand(GuestId.Tit, ItemId.Tea, true);
        Assert.AreEqual(-price, game.Check(buy).Preview.CrystalChange);
        DayTests.Apply(game, buy);
        game = GameSession.Restore(game.State);
        DayTests.Apply(game, buy);
        Assert.AreEqual("trade.limit", game.Check(buy).ReasonKey);
        Assert.AreEqual(3, game.State.Inventory[ItemId.Tea]);

        Assert.AreEqual(8, game.GuestBudget(GuestId.Tit));
        var sell = new TradeCommand(GuestId.Tit, ItemId.Fruit, false);
        DayTests.Apply(game, sell);
        DayTests.Apply(game, sell);
        Assert.AreEqual("trade.loose", game.Check(sell).ReasonKey); // 〔2026-12-12 Claude 改〕零卖最多 2 件
        game.State.Inventory.Add(ItemId.Fruit, 3);
        Assert.AreEqual("trade.budget", game.Check(new TradeCommand(GuestId.Tit, ItemId.Fruit, false, 3)).ReasonKey);
        Assert.AreEqual(16 - 2 * price, game.State.Crystals);
        Assert.AreEqual(8, game.State.ActionsRemaining);
        Assert.IsFalse(game.Check(new TradeCommand(GuestId.Bear, ItemId.Meat, true)).Ok);
    }

    [TestCase(-1,0)]
    [TestCase(0,1)]
    [TestCase(10,2)]
    [TestCase(29,3)]
    [TestCase(30,3)]
    public void Fee(int extra, int expected)
    {
        Assert.AreEqual(expected, GameSession.NewGame(2).HeatingFee(GuestId.Tit, 25 + extra));
    }
}
