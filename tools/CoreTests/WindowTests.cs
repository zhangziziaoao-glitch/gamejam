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
        game.State.TutorialStep = 5;
        Assert.AreEqual("window.tutorial", game.Check(open).ReasonKey);
        game.State.TutorialStep++;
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

    [TestCase(0, 5)]
    [TestCase(6, 4)]
    public void BuyLimitSellAndRestore(int affinity, int price)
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
        var sell = new TradeCommand(GuestId.Tit, ItemId.Fruit, false);
        for (int i = 0; i < 3; i++) DayTests.Apply(game, sell);
        Assert.AreEqual(19 - 2 * price, game.State.Crystals);
        Assert.AreEqual(8, game.State.ActionsRemaining);
        Assert.IsFalse(game.Check(sell).Ok);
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
