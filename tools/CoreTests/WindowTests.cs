// 〔2026-12-12 Codex 改〕
using System.Linq;
using NUnit.Framework;
using GameJam.Core;

public class WindowTests
{
    [Test]
    public void LockedUntilTutorialAndStablePreview()
    {
        var game = GameSession.NewGame(31, DayTests.Sure());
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
        var game = GameSession.NewGame(12, DayTests.Sure());
        var other = GameSession.NewGame(12, DayTests.Sure());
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
        game = GameSession.Restore(game.State, game.Config); // 〔2026-12-13 Claude 改〕带上同一套配置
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
        var game = GameSession.NewGame(3, DayTests.Calm()); // 〔2026-12-13 Claude 改〕关掉随机剧情
        game.State.WindowOpened = true;
        game.State.TodayVisitors.Add(GuestId.Tit);
        game.State.Affinity[GuestId.Tit] = affinity;
        game.State.Crystals = 20; // 〔2026-12-13 Claude 改〕买入涨到 6，开局 10 颗不够买两次
        var buy = new TradeCommand(GuestId.Tit, ItemId.Tea, true);
        Assert.AreEqual(-price, game.Check(buy).Preview.CrystalChange);
        DayTests.Apply(game, buy);
        game = GameSession.Restore(game.State, game.Config);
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
        var game = GameSession.NewGame(5, DayTests.Sure());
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

    // 〔2026-12-13 Claude 新建〕GDD 数值总表第 8 条：特殊动物按概率来，预览和真开窗一样；500 局里兔子达标约 80%、没达标约 10%。
    [Test]
    public void SpecialsComeByChanceAndPreviewMatches()
    {
        int reached = 0, below = 0;
        for (uint seed = 1; seed <= 500; seed++)
        {
            var game = GameSession.NewGame(seed);
            game.State.Day = 2;
            game.State.RoomTemperature = 25;
            var open = new OpenWindowCommand();
            var preview = game.Check(open).Preview.Visitors;
            DayTests.Apply(game, open);
            CollectionAssert.AreEqual(preview, game.State.TodayVisitors);
            Assert.LessOrEqual(game.State.TodayVisitors.Count(id => game.Config.Guests.First(g => g.Id == id).IsSpecial), 2);
            if (game.State.TodayVisitors.Contains(GuestId.Rabbit)) reached++;
            if (game.State.TodayVisitors.Contains(GuestId.WhiteFox)) below++;
        }
        Assert.That(reached, Is.InRange(360, 440));
        Assert.That(below, Is.InRange(25, 80));
    }

    // 〔2026-12-13 Claude 新建〕GDD 数值总表第 9 条：特殊动物第一次来写 story.first.<客人>、给 1 冰晶；来过以后不再有。
    [Test]
    public void FirstSpecialVisitTellsStoryOnce()
    {
        var game = GameSession.NewGame(9, DayTests.Sure());
        game.State.Day = 2;
        game.State.RoomTemperature = 20;
        int before = game.State.Crystals;
        var result = game.Execute(new OpenWindowCommand());
        Assert.IsTrue(result.Log.Any(e => e.Key == "story.first.Rabbit"));
        Assert.AreEqual(before + 1, game.State.Crystals);
        DayTests.Apply(game, new SleepCommand());
        game.State.RoomTemperature = 20;
        result = game.Execute(new OpenWindowCommand());
        Assert.IsTrue(result.Check.Ok);
        Assert.IsFalse(result.Log.Any(e => e.Key.StartsWith("story.first.")));
    }

    // 〔2026-12-13 Claude 新建〕GDD 数值总表第 7 条：窗户 Lv2 50% 多 1 位普通客人，Lv3 70% 多 1 位、再 40% 多 1 位。
    [Test]
    public void WindowLevelAddsOrdinaryGuests()
    {
        int[] two = new int[3], three = new int[3];
        for (uint seed = 1; seed <= 400; seed++)
        {
            foreach (int level in new[] { 2, 3 })
            {
                var game = GameSession.NewGame(seed, DayTests.Calm());
                game.State.Day = 2;
                game.State.FacilityLevels[FacilityId.Window] = level;
                var visitors = game.Check(new OpenWindowCommand()).Preview.Visitors;
                CollectionAssert.AllItemsAreUnique(visitors);
                (level == 2 ? two : three)[visitors.Count - 2]++;
            }
        }
        Assert.AreEqual(0, two[2]);
        Assert.That(two[1], Is.InRange(160, 240));
        Assert.That(three[0], Is.InRange(90, 150));
        Assert.That(three[2], Is.InRange(80, 145));
    }

    // 〔2026-12-13 Claude 新建〕GDD 数值总表第 7 条：升级 10 / 20 冰晶，最高 3 级，不用火柴。
    [Test]
    public void UpgradeCostsCrystalsAndCapsAtThree()
    {
        var game = GameSession.NewGame(1);
        game.State.Crystals = 30;
        var up = new UpgradeCommand(FacilityId.Bed);
        Assert.IsFalse(game.Check(up).CostsAction);
        DayTests.Apply(game, up);
        Assert.AreEqual((2, 20), (game.State.FacilityLevels[FacilityId.Bed], game.State.Crystals));
        DayTests.Apply(game, up);
        Assert.AreEqual((3, 0), (game.State.FacilityLevels[FacilityId.Bed], game.State.Crystals));
        Assert.AreEqual("upgrade.max", game.Check(up).ReasonKey);
        Assert.AreEqual("upgrade.funds", game.Check(new UpgradeCommand(FacilityId.Tree)).ReasonKey);
        Assert.AreEqual(8, game.State.ActionsRemaining);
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
