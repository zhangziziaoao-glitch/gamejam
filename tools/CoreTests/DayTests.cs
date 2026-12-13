// 〔2026-12-12 Codex 改〕
using GameJam.Core;
using NUnit.Framework;
using static GameJam.Core.DayAction;
using static GameJam.Core.ItemId;

public class DayTests
{
    // 〔2026-12-13 Claude 新建〕数值总表加了随机（特殊动物概率、寒潮日程）。老测试要的是固定结果：
    // Sure = 达标的特殊动物一定来、没达标的一定不来、没有寒潮；Calm = 特殊动物都不来、没有寒潮。
    public static GameConfig Sure()
    {
        var c = new GameConfig { SpecialChanceBelowTemperature = 0, ColdWaveMaxCount = 0, TradeStoryChance = 0 };
        foreach (var id in new System.Collections.Generic.List<GuestId>(c.SpecialChances.Keys)) c.SpecialChances[id] = 100;
        return c;
    }

    public static GameConfig Calm()
    {
        var c = Sure();
        foreach (var id in new System.Collections.Generic.List<GuestId>(c.SpecialChances.Keys)) c.SpecialChances[id] = 0;
        return c;
    }

    public static void Apply(GameSession game, IGameCommand command)
    {
        var before = game.State;
        var rng = before.RandomState;
        var check = game.Check(command);
        Assert.IsTrue(check.Ok, check.ReasonKey);
        Assert.AreSame(before, game.State);
        Assert.AreEqual(rng, before.RandomState);
        Assert.IsTrue(game.Execute(command).Check.Ok);
        Assert.AreEqual(check.Preview.Fire, game.State.Fire);
        Assert.AreEqual(check.Preview.RoomTemperature, game.State.RoomTemperature);
        Assert.AreEqual(check.Preview.BodyTemperature, game.State.BodyTemperature);
    }

    [Test]
    public void Tutorial()
    {
        var game = GameSession.NewGame(1);
        var commands = new[] { new DayCommand(Fuel), new DayCommand(Fuel, Charcoal),
            new DayCommand(Shake), new DayCommand(Shake), new DayCommand(Cook, Fruit), new DayCommand(Cook, Fruit) };
        // 〔2026-12-13 Claude 改〕UI #28：烤完不当场加体温，只扣力气（500、490）；最后吃掉两个烤果子才回到 550。
        var expected = new[] { (4,43,560), (12,46,570), (11,49,540), (10,52,510), (8,55,500), (6,52,490) };
        for (int i = 0; i < commands.Length; i++)
        {
            Apply(game, commands[i]);
            Assert.AreEqual(expected[i], (game.State.Fire, game.State.RoomTemperature, game.State.BodyTemperature));
            Assert.AreEqual(7-i, game.State.ActionsRemaining);
        }
        Assert.AreEqual(6, game.State.TutorialStep);
        Assert.AreEqual(2, game.State.Inventory[CookedFruit]);
        Apply(game, new DayCommand(EatCooked, CookedFruit));
        Apply(game, new DayCommand(EatCooked, CookedFruit));
        Assert.AreEqual(550, game.State.BodyTemperature);
        Assert.AreEqual(2, game.State.ActionsRemaining);
    }

    [Test]
    public void EmptyThenSaveAndResume()
    {
        int misses = 0;
        for (uint seed = 1; seed <= 500; seed++)
        {
            var game = GameSession.NewGame(seed);
            var shake = new DayCommand(Shake);
            Apply(game, shake);
            if (!game.State.LastTreeShakeEmpty) continue;
            misses++;
            var saved = game.State.Snapshot();
            saved.Day++;
            var resumed = GameSession.Restore(saved);
            Apply(game, shake);
            Apply(resumed, shake);
            Assert.IsFalse(resumed.State.LastTreeShakeEmpty);
            CollectionAssert.AreEqual(game.State.Inventory.Counts, resumed.State.Inventory.Counts);
            Assert.AreEqual(game.State.RandomState, resumed.State.RandomState);
            Assert.IsTrue(saved.LastTreeShakeEmpty);
        }
        Assert.Greater(misses, 0);
    }

    // 〔2026-12-13 Claude 改〕UI #28：烤只扣力气（室温 39 扣 2 度、40 扣 1 度），烤好的进背包。
    [TestCase(39,80)]
    [TestCase(40,90)]
    public void CookingAtTwoFire(int room, int expected)
    {
        var game = GameSession.NewGame(1);
        game.State.BodyTemperature = 100;
        game.State.Fire = 1;
        var cmd = new DayCommand(Cook, Fruit);
        Assert.AreEqual("fire.out", game.Check(cmd).ReasonKey);
        game.State.RoomTemperature = room;
        game.State.Fire = 2;
        Apply(game, cmd);
        Assert.AreEqual(expected, game.State.BodyTemperature);
        Assert.AreEqual(0, game.State.Fire);
        Assert.AreEqual(1, game.State.Inventory[CookedFruit]);
    }

    // 〔2026-12-13 Claude 新建〕UI #28：吃烤好的不用火柴，体温加 CookedBodyGains；生的、没有的不能吃；扣不到 0 的冷也照样能烤。
    [Test]
    public void EatCookedIsFreeAndWarms()
    {
        var game = GameSession.NewGame(2);
        var eat = new DayCommand(EatCooked, CookedMeat);
        Assert.AreEqual("inventory.missing", game.Check(eat).ReasonKey);
        Assert.AreEqual("food.invalid", game.Check(new DayCommand(EatCooked, Meat)).ReasonKey);
        game.State.Inventory.Add(CookedMeat, 1);
        Assert.IsFalse(game.Check(eat).CostsAction);
        Apply(game, eat);
        Assert.AreEqual(550 + 60, game.State.BodyTemperature);
        Assert.AreEqual(8, game.State.ActionsRemaining);
        Assert.AreEqual(0, game.State.Inventory[CookedMeat]);
        game.State.BodyTemperature = 990;
        game.State.Inventory.Add(CookedTea, 1);
        Apply(game, new DayCommand(EatCooked, CookedTea));
        Assert.AreEqual(1000, game.State.BodyTemperature);
    }

    // 〔2026-12-13 Claude 新建〕GDD 数值总表第 10 条：五件特殊道具。
    [Test]
    public void SpecialItemsWork()
    {
        var game = GameSession.NewGame(1, Calm());
        var s = game.State;
        Assert.AreEqual("inventory.missing", game.Check(new UseItemCommand(LampOil)).ReasonKey);
        Assert.AreEqual("special.passive", game.Check(new UseItemCommand(WindChime)).ReasonKey);
        Assert.AreEqual("special.invalid", game.Check(new UseItemCommand(Fruit)).ReasonKey);
        s.Inventory.Add(LampOil, 2);
        var oil = new UseItemCommand(LampOil);
        Assert.IsFalse(game.Check(oil).CostsAction);
        Apply(game, oil);
        Assert.AreEqual((10, 540, 1), (game.State.ActionsRemaining, game.State.BodyTemperature, game.State.Inventory[LampOil]));
        Assert.AreEqual("special.today", game.Check(oil).ReasonKey);
        // 高级茶：喝茶时自动用掉，额外 +3
        game.State.Inventory.Add(PremiumTea, 1);
        game.State.Inventory.Add(CookedTea, 2);
        Apply(game, new DayCommand(EatCooked, CookedTea));
        Assert.AreEqual(540 + 70 + 30, game.State.BodyTemperature);
        Apply(game, new DayCommand(EatCooked, CookedTea));
        Assert.AreEqual(540 + 70 + 30 + 70, game.State.BodyTemperature);
        Assert.AreEqual(0, game.State.Inventory[PremiumTea]);
    }

    [Test]
    public void HandWarmerAndShutterHelpTonightOnly()
    {
        var plain = GameSession.NewGame(1, Calm());
        var warm = GameSession.NewGame(1, Calm());
        foreach (var g in new[] { plain, warm }) { g.State.Day = 5; g.State.Fire = 2; g.State.RoomTemperature = 25; } // 第 5 天夜损 7，减 4 不会被 0 截住
        warm.State.Inventory.Add(HandWarmer, 2);
        warm.State.Inventory.Add(Shutter, 1);
        Apply(warm, new UseItemCommand(HandWarmer));
        Assert.AreEqual("special.tonight", warm.Check(new UseItemCommand(HandWarmer)).ReasonKey);
        Apply(warm, new UseItemCommand(Shutter));
        var preview = warm.Check(new SleepCommand()).Preview.Night;
        Apply(plain, new SleepCommand());
        Apply(warm, new SleepCommand());
        Assert.AreEqual(warm.State.BodyTemperature, preview.MorningBodyTemperature);
        Assert.AreEqual(plain.State.BodyTemperature + 20, warm.State.BodyTemperature);
        Assert.AreEqual(plain.State.RoomTemperature + 4, warm.State.RoomTemperature);
        Assert.IsFalse(warm.State.HandWarmerTonight || warm.State.ShutterTonight);
        Assert.AreEqual(1, warm.State.Inventory[HandWarmer]);
    }

    [Test]
    public void CookedPairsRoundTrip()
    {
        foreach (ItemId raw in new[] { Fruit, Nut, Mushroom, Fish, Meat, Tea })
        {
            var cooked = ItemKinds.CookedOf(raw).Value;
            Assert.IsTrue(ItemKinds.IsCooked(cooked));
            Assert.IsFalse(ItemKinds.IsCooked(raw));
            Assert.AreEqual(raw, ItemKinds.RawOf(cooked));
        }
        Assert.IsNull(ItemKinds.CookedOf(Wood));
        Assert.IsNull(ItemKinds.CookedOf(CookedFruit));
    }

    [Test]
    public void DenialsAndFreeFood()
    {
        var game = GameSession.NewGame(4);
        var state = game.State;
        state.Fire = 12;
        state.BodyTemperature = 30;
        Assert.AreEqual("fire.full", game.Check(new DayCommand(Fuel)).ReasonKey);
        Assert.AreEqual("body.tooCold", game.Execute(new DayCommand(Shake)).Check.ReasonKey);
        Assert.AreSame(state, game.State);
        var raw = new DayCommand(EatRaw, Nut);
        Assert.IsFalse(game.Check(raw).CostsAction);
        Apply(game, raw);
        Assert.AreEqual(35, game.State.BodyTemperature);
        Assert.AreEqual(8, game.State.ActionsRemaining);
        Assert.IsFalse(game.Check(raw).Ok);
    }

    [Test]
    public void LastActionQueuesWindowBeforeNight()
    {
        var game = GameSession.NewGame(1, DayTests.Calm());
        game.State.ActionsRemaining = 1;
        // 〔2026-12-12 Codex 改〕
        var command = new DayCommand(Fuel);
        var preview = game.Check(command).Preview;
        Assert.IsTrue(preview.EndsDay);
        Assert.AreEqual((4,43,560), (preview.Fire,preview.RoomTemperature,preview.BodyTemperature));
        Assert.AreEqual((3,40,10), (preview.Night.Loss,preview.Night.MorningRoomTemperature,preview.Night.BodyChange)); // 〔2026-12-13 Claude 改〕夜损 5 + 天数
        Assert.AreEqual(1, game.State.Day);
        var result = game.Execute(command);
        Assert.AreEqual(preview.Night.MorningRoomTemperature, game.State.RoomTemperature);
        Assert.AreEqual(preview.Night.MorningBodyTemperature, game.State.BodyTemperature);
        Assert.AreEqual(preview.Night.Ending, game.State.Ending);
        Assert.AreEqual(2, game.State.Day);
        Assert.AreEqual("window.auto", result.Log[1].Key);
        StringAssert.StartsWith("night.fee.", result.Log[2].Key);
    }

    [Test]
    public void TeaAndSapling()
    {
        var game = GameSession.NewGame(4);
        game.State.Fire = 4;
        var tea = new DayCommand(Cook, Tea);
        Assert.IsFalse(game.Check(tea).Ok);
        game.State.FacilityLevels[FacilityId.Fireplace] = 3;
        Apply(game, tea);
        Assert.AreEqual(550, game.State.BodyTemperature); // 〔2026-12-13 Claude 改〕壁炉 3 级煮茶不扣力气，茶先进背包
        Apply(game, new DayCommand(EatCooked, CookedTea));
        Assert.AreEqual(620, game.State.BodyTemperature);
        Assert.AreEqual(3, game.State.Fire);
        game.State.Sapling = Wood;
        var shake = new DayCommand(ShakeSapling);
        for (int i = 0; i < 3; i++) Apply(game, shake);
        Assert.IsFalse(game.Check(shake).Ok);
        Assert.AreEqual(1, game.State.Fire);
    }
}
