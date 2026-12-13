// 〔2026-12-12 Codex 改〕
using System.Linq;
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
        // 〔2026-12-12 Claude 改〕开局室温 40：红狐（40）和兔子（20）达标跟着来；下一位猫头鹰差 10°，只剩 2 次行动来不及，不弹确认。
        Assert.IsFalse(check.Preview.RequiresConfirmation);
        Assert.AreEqual(GuestId.Owl, check.Preview.NextGuest);
        Assert.AreEqual(10, check.Preview.DegreesNeeded);
        DayTests.Apply(game, open);
        CollectionAssert.AreEqual(check.Preview.Visitors, game.State.TodayVisitors);
        Assert.AreEqual(4, game.State.TodayVisitors.Count);
        CollectionAssert.AllItemsAreUnique(game.State.TodayVisitors);
        CollectionAssert.AreEqual(game.State.TodayOrdinaryGuests, game.State.TodayVisitors.GetRange(0, 2));
        CollectionAssert.AreEqual(new[] { GuestId.RedFox, GuestId.Rabbit }, game.State.TodayVisitors.GetRange(2, 2));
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
        // 〔2026-12-12 Claude 改〕预览里前 2 位是普通客人，摇树不会换人；后面的特殊客人随室温变（火是 0，室温一路往下掉）。
        var dawn = game.State.TodayOrdinaryGuests.ToArray();
        Assert.AreEqual(4, game.Check(open).Preview.Visitors.Count);
        for (int i = 0; i < 6; i++)
        {
            Assert.IsFalse(game.Check(open).Ok);
            DayTests.Apply(game, new DayCommand(DayAction.Shake));
            var preview = game.Check(open).Preview.Visitors;
            CollectionAssert.AreEqual(dawn, new[] { preview[0], preview[1] });
        }
        Assert.AreEqual(22, game.State.RoomTemperature);
        CollectionAssert.AreEqual(dawn, game.State.TodayOrdinaryGuests);
        game = GameSession.Restore(game.State);
        DayTests.Apply(game, open);
        CollectionAssert.AreEqual(new[] { dawn[0], dawn[1], GuestId.Rabbit }, game.State.TodayVisitors);
        DayTests.Apply(game, new SleepCommand());
        DayTests.Apply(other, new SleepCommand());
        Assert.AreEqual(10, other.State.Crystals);
        Assert.AreEqual(2, game.State.TodayOrdinaryGuests.Count);
        CollectionAssert.AreEqual(other.State.TodayOrdinaryGuests, game.State.TodayOrdinaryGuests);
        Assert.IsEmpty(game.State.TodayVisitors);
    }

    // 〔2026-12-12 DSH 改〕首访进价 −25%、客人钱包封顶：卖了 2 件之后第 3 件就超预算了。
    [TestCase(0, 6)] // 〔2026-12-13 Claude 改〕山雀卖茶：基础 4 + 2；3 心按基础价 4
    [TestCase(6, 4)]
    public void BuyLimitSellBudgetAndRestore(int affinity, int price)
    {
        var game = GameSession.NewGame(3);
        game.State.WindowOpened = true;
        game.State.TodayVisitors.Add(GuestId.Tit);
        game.State.Affinity[GuestId.Tit] = affinity;
        game.State.Crystals = 20; // 〔2026-12-13 Claude 改〕买入涨到 6，开局 10 颗不够买两次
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
        Assert.AreEqual(26 - 2 * price, game.State.Crystals); // 〔2026-12-13 Claude 改〕20 − 2 次买 + 2 个果子 × 3
        Assert.AreEqual(8, game.State.ActionsRemaining);
        Assert.IsFalse(game.Check(new TradeCommand(GuestId.Bear, ItemId.Meat, true)).Ok);
    }

    // 〔2026-12-12 Claude 新建〕GDD 4.4 第 5 步：室温 52 开窗 → 猫头鹰（50）+ 红狐（40），兔子挤不进（最多 2 位特殊）。
    [Test]
    public void SpecialsJoinByRoomTemperatureAndLeaveWhenCold()
    {
        var game = GameSession.NewGame(5);
        game.State.Day = 2;
        game.State.RoomTemperature = 52;
        var open = new OpenWindowCommand();
        var check = game.Check(open);
        Assert.AreEqual(GuestId.Wolf, check.Preview.NextGuest);
        Assert.AreEqual(8, check.Preview.DegreesNeeded);
        Assert.IsTrue(check.Preview.RequiresConfirmation); // 8 次行动、每次 +3，来得及
        game.State.ActionsRemaining = 2;
        Assert.IsFalse(game.Check(open).Preview.RequiresConfirmation);
        DayTests.Apply(game, open);
        CollectionAssert.AreEqual(new[] { GuestId.Owl, GuestId.RedFox }, game.State.TodayVisitors.GetRange(2, 2));
        // 火是 0，摇一次树室温 52 → 49：还在猫头鹰的 50 − 2 之上；再摇一次 46，猫头鹰走了，红狐留下。
        DayTests.Apply(game, new DayCommand(DayAction.Shake));
        Assert.Contains(GuestId.Owl, game.State.TodayVisitors);
        game.State.ActionsRemaining = 2;
        DayTests.Apply(game, new DayCommand(DayAction.Shake));
        Assert.AreEqual(46, game.State.RoomTemperature);
        CollectionAssert.DoesNotContain(game.State.TodayVisitors, GuestId.Owl);
        Assert.Contains(GuestId.RedFox, game.State.TodayVisitors);
        Assert.AreEqual("trade.absent", game.Check(new TradeCommand(GuestId.Owl, ItemId.Tea, true)).ReasonKey);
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
