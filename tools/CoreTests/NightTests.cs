// 〔2026-12-12 Codex 改〕
using NUnit.Framework;
using GameJam.Core;
using static GameJam.Core.DayAction;
using static GameJam.Core.ItemId;

public class NightTests
{
    // 〔2026-12-13 Claude 改〕GDD 数值总表第 2 条：夜损 5 + 天数，火 ≥ 2 再 −3 → 早上室温 = 睡前 − (天数 + 2)。
    [TestCase(1,40,37)]
    [TestCase(2,42,38)]
    [TestCase(3,44,39)]
    [TestCase(4,46,40)]
    [TestCase(5,48,41)]
    [TestCase(6,50,42)]
    [TestCase(7,52,43)]
    [TestCase(8,54,44)]
    [TestCase(9,56,45)]
    [TestCase(10,60,48)]
    public void Curve(int day, int room, int morning)
    {
        var game = GameSession.NewGame(1, DayTests.Calm());
        game.State.Day = day;
        game.State.Fire = 2;
        game.State.RoomTemperature = room;
        var sleep = new SleepCommand();
        Assert.AreEqual(room - morning, game.Check(sleep).Preview.NightLoss);
        DayTests.Apply(game, sleep);
        Assert.AreEqual(morning, game.State.RoomTemperature);
        Assert.AreEqual(day == 10 ? Ending.Spring : Ending.None, game.State.Ending);
        Assert.AreEqual(560, game.State.BodyTemperature);
    }

    [Test]
    public void TutorialThroughDawn()
    {
        var game = GameSession.NewGame(1, DayTests.Calm());
        foreach (var cmd in new IGameCommand[] { new DayCommand(Fuel), new DayCommand(Fuel, Charcoal),
            new DayCommand(Shake), new DayCommand(Shake), new DayCommand(Cook,Fruit), new DayCommand(Cook,Fruit),
            new DayCommand(EatCooked,CookedFruit), new DayCommand(EatCooked,CookedFruit), // 〔2026-12-13 Claude 改〕UI #28 烤好的要自己吃
            new OpenWindowCommand() }) DayTests.Apply(game, cmd);
        int fees = 0;
        foreach (var guest in game.State.TodayVisitors) fees += game.HeatingFee(guest, 52);
        DayTests.Apply(game, new SleepCommand());
        var state = game.State;
        Assert.AreEqual((2,8,6,49,560,12+fees), // 〔2026-12-13 Claude 改〕夜损 +1；教程奖励 +2 冰晶
            (state.Day,state.ActionsRemaining,state.Fire,state.RoomTemperature,state.BodyTemperature,state.Crystals));
        Assert.IsFalse(state.WindowOpened);
        Assert.IsEmpty(state.TodayVisitors);
    }

    // 〔2026-12-13 Claude 新建〕GDD 数值总表第 1 条：夜间体温按睡前室温分档，火灭再 −1；床 Lv2 +1、Lv3 +2。
    [TestCase(45, 2, 1, 10)]
    [TestCase(35, 2, 1, 0)]
    [TestCase(25, 2, 1, -20)]
    [TestCase(15, 2, 1, -40)]
    [TestCase(5, 2, 1, -80)]
    [TestCase(45, 1, 1, 0)]
    [TestCase(5, 0, 1, -90)]
    [TestCase(5, 0, 2, -80)]
    [TestCase(25, 4, 3, 0)]
    public void NightBodyByRoomBand(int room, int fire, int bed, int change)
    {
        var game = GameSession.NewGame(1);
        game.State.RoomTemperature = room;
        game.State.Fire = fire;
        game.State.FacilityLevels[FacilityId.Bed] = bed;
        Assert.AreEqual(change, game.Check(new SleepCommand()).Preview.NightBodyChange);
        DayTests.Apply(game, new SleepCommand());
        Assert.AreEqual(550 + change, game.State.BodyTemperature);
    }

    // 〔2026-12-13 Claude 新建〕设计目标：光睡觉不烧火，撑不到春天（表上写「约第 9 夜」；照表算是第 10 夜：
    // 室温 40→31→21→10→0，体温 55→55→54→51→46，之后每晚 −9：37、28、19、10、1、0）。
    [Test]
    public void SleepingWithoutFireReachesLongWinterAroundNightNine()
    {
        var game = GameSession.NewGame(1, DayTests.Calm());
        int nights = 0;
        while (game.State.Ending == Ending.None)
        {
            DayTests.Apply(game, new SleepCommand());
            nights++;
        }
        Assert.AreEqual(Ending.LongWinter, game.State.Ending);
        Assert.That(nights, Is.InRange(9, 10));
    }

    // 〔2026-12-13 Claude 新建〕GDD 数值总表第 11 条：寒潮第 3 天起、不连续、最多 3 次、连续 3 天没来第 4 天必来；寒潮夜多扣。
    [Test]
    public void ColdWaveScheduleFollowsRules()
    {
        int total = 0;
        for (uint seed = 1; seed <= 1000; seed++)
        {
            var days = GameSession.NewGame(seed).State.ColdWaveDays;
            Assert.LessOrEqual(days.Count, 3);
            total += days.Count;
            int last = 2, prev = -10;
            foreach (int d in days)
            {
                Assert.GreaterOrEqual(d, 3);
                Assert.Greater(d - prev, 1);
                Assert.LessOrEqual(d - last - 1, 3);
                prev = last = d;
            }
            if (days.Count < 3) Assert.LessOrEqual(10 - last, 3);
        }
        Assert.Greater(total, 2000);
    }

    [Test]
    public void ColdWaveNightCostsMore()
    {
        var calm = GameSession.NewGame(1, DayTests.Calm());
        var cold = GameSession.NewGame(1, DayTests.Calm());
        foreach (var g in new[] { calm, cold }) { g.State.Day = 4; g.State.Fire = 2; g.State.RoomTemperature = 45; }
        cold.State.ColdWaveDays.Clear();
        cold.State.ColdWaveDays.AddRange(new[] { 4, 8 });
        DayTests.Apply(calm, new SleepCommand());
        DayTests.Apply(cold, new SleepCommand());
        Assert.AreEqual(calm.State.RoomTemperature - 2, cold.State.RoomTemperature);
        Assert.AreEqual(calm.State.BodyTemperature - 20, cold.State.BodyTemperature);
        Assert.AreEqual(1, cold.ColdWaveIndex(8));
        Assert.AreEqual(-1, cold.ColdWaveIndex(5));
    }

    [Test]
    public void FinalNightDeathWinsAndCannotRepeat()
    {
        var game = GameSession.NewGame(1);
        game.State.Day = 10;
        game.State.Fire = 1;
        game.State.BodyTemperature = 20;
        game.State.RoomTemperature = 5; // 〔2026-12-13 Claude 改〕新分档：室温 40 火灭只 ±0，冷屋才冻死
        game.State.ColdWaveBonus = 4;
        DayTests.Apply(game, new SleepCommand());
        Assert.AreEqual(Ending.LongWinter, game.State.Ending);
        Assert.AreEqual(0, game.State.RoomTemperature);
        Assert.IsFalse(game.Check(new SleepCommand()).Ok);
    }

    [Test]
    public void BedAndProtectionSurviveNight()
    {
        var game = GameSession.NewGame(1);
        game.State.LastTreeShakeEmpty = true;
        game.State.FacilityLevels[FacilityId.Bed] = 3;
        game.State.BodyTemperature = 10;
        game.State.RoomTemperature = 40; // 〔2026-12-13 Claude 改〕新分档：暖屋 +1、火灭 −1、床 Lv3 +2 → +2 度
        DayTests.Apply(game, new SleepCommand());
        Assert.AreEqual(30, game.State.BodyTemperature);
        Assert.AreEqual(31, game.State.RoomTemperature);
        Assert.IsTrue(game.State.LastTreeShakeEmpty);
        game.State.BodyTemperature = 100;
        DayTests.Apply(game, new DayCommand(Shake));
        Assert.IsFalse(game.State.LastTreeShakeEmpty);
    }

    // 〔2026-12-13 Claude 新建〕用户 2026-12-13 定：活过第 10 夜，第 11 天早上春归；可以选继续无尽挑战，之后没有春归，过到长冬为止。
    [Test]
    public void SpringThenEndlessGoesOnUntilLongWinter()
    {
        var game = GameSession.NewGame(1, DayTests.Calm());
        Assert.IsFalse(game.Check(new ContinueEndlessCommand()).Ok);
        game.State.Day = game.Config.DaysToSurvive;
        game.State.BodyTemperature = game.Config.MaxBodyTemperature;
        DayTests.Apply(game, new SleepCommand());
        Assert.AreEqual(Ending.Spring, game.State.Ending);
        Assert.AreEqual("game.finished", game.Check(new SleepCommand()).ReasonKey);

        DayTests.Apply(game, new ContinueEndlessCommand());
        Assert.AreEqual((Ending.None, true, 11, game.Config.ActionsPerDay),
            (game.State.Ending, game.State.Endless, game.State.Day, game.State.ActionsRemaining));
        Assert.AreEqual("endless.invalid", game.Check(new ContinueEndlessCommand()).ReasonKey);

        while (game.State.Ending == Ending.None && game.State.Day < 60)
            DayTests.Apply(game, new SleepCommand());
        Assert.AreEqual(Ending.LongWinter, game.State.Ending);

        var data = SaveData.From(game.State);
        Assert.IsTrue(data.Endless);
    }
}
