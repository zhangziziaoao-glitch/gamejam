// 〔2026-12-12 Codex 改〕
using NUnit.Framework;
using GameJam.Core;
using static GameJam.Core.DayAction;
using static GameJam.Core.ItemId;

public class NightTests
{
    [TestCase(1,40,38)]
    [TestCase(2,42,39)]
    [TestCase(3,44,40)]
    [TestCase(4,46,41)]
    [TestCase(5,48,42)]
    [TestCase(6,50,43)]
    [TestCase(7,52,44)]
    [TestCase(8,54,45)]
    [TestCase(9,56,46)]
    [TestCase(10,60,49)]
    public void Curve(int day, int room, int morning)
    {
        var game = GameSession.NewGame(1);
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
        var game = GameSession.NewGame(1);
        foreach (var cmd in new IGameCommand[] { new DayCommand(Fuel), new DayCommand(Fuel, Charcoal),
            new DayCommand(Shake), new DayCommand(Shake), new DayCommand(Cook,Fruit), new DayCommand(Cook,Fruit),
            new DayCommand(EatCooked,CookedFruit), new DayCommand(EatCooked,CookedFruit), // 〔2026-12-13 Claude 改〕UI #28 烤好的要自己吃
            new OpenWindowCommand() }) DayTests.Apply(game, cmd);
        int fees = 0;
        foreach (var guest in game.State.TodayVisitors) fees += game.HeatingFee(guest, 52);
        DayTests.Apply(game, new SleepCommand());
        var state = game.State;
        Assert.AreEqual((2,8,6,50,560,10+fees),
            (state.Day,state.ActionsRemaining,state.Fire,state.RoomTemperature,state.BodyTemperature,state.Crystals));
        Assert.IsFalse(state.WindowOpened);
        Assert.IsEmpty(state.TodayVisitors);
    }

    [Test]
    public void FinalNightDeathWinsAndCannotRepeat()
    {
        var game = GameSession.NewGame(1);
        game.State.Day = 10;
        game.State.Fire = 1;
        game.State.BodyTemperature = 20;
        game.State.ColdWaveBonus = 4;
        DayTests.Apply(game, new SleepCommand());
        Assert.AreEqual(Ending.LongWinter, game.State.Ending);
        Assert.AreEqual(19, game.State.RoomTemperature);
        Assert.IsFalse(game.Check(new SleepCommand()).Ok);
    }

    [Test]
    public void BedAndProtectionSurviveNight()
    {
        var game = GameSession.NewGame(1);
        game.State.LastTreeShakeEmpty = true;
        game.State.FacilityLevels[FacilityId.Bed] = 3;
        game.State.BodyTemperature = 10;
        game.State.RoomTemperature = 1;
        DayTests.Apply(game, new SleepCommand());
        Assert.AreEqual(10, game.State.BodyTemperature);
        Assert.AreEqual(0, game.State.RoomTemperature);
        Assert.IsTrue(game.State.LastTreeShakeEmpty);
        game.State.BodyTemperature = 100;
        DayTests.Apply(game, new DayCommand(Shake));
        Assert.IsFalse(game.State.LastTreeShakeEmpty);
    }
}
