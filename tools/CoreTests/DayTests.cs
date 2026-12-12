// 〔2026-12-12 Codex 改〕
using GameJam.Core;
using NUnit.Framework;
using static GameJam.Core.DayAction;
using static GameJam.Core.ItemId;

public class DayTests
{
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
        var expected = new[] { (4,43,560), (12,46,570), (11,48,550), (10,50,530), (8,53,520), (6,50,510) };
        for (int i = 0; i < commands.Length; i++)
        {
            Apply(game, commands[i]);
            Assert.AreEqual(expected[i], (game.State.Fire, game.State.RoomTemperature, game.State.BodyTemperature));
            Assert.AreEqual(7-i, game.State.ActionsRemaining);
        }
        Assert.AreEqual(6, game.State.TutorialStep);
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

    [TestCase(39,20)]
    [TestCase(40,30)]
    public void CookingAtTwoFire(int room, int expected)
    {
        var game = GameSession.NewGame(1);
        game.State.BodyTemperature = 40;
        game.State.Fire = 1;
        var cmd = new DayCommand(Cook, Fruit);
        Assert.AreEqual("fire.out", game.Check(cmd).ReasonKey);
        game.State.RoomTemperature = room;
        game.State.Fire = 2;
        Apply(game, cmd);
        Assert.AreEqual(expected, game.State.BodyTemperature);
        int slot = System.Array.FindIndex(game.State.Cells,x=>x/100==Pack.Cooked(Fruit));
        Assert.GreaterOrEqual(slot,5);
        Apply(game,new PackCommand(PackAction.Eat,slot));
        Assert.AreEqual(expected+30,game.State.BodyTemperature);
        Assert.AreEqual(0, game.State.Fire);
    }

    [Test]
    public void DenialsAndFreeFood()
    {
        var game = GameSession.NewGame(4);
        var state = game.State;
        state.Fire = 12;
        state.BodyTemperature = 20;
        Assert.AreEqual("fire.full", game.Check(new DayCommand(Fuel)).ReasonKey);
        Assert.AreEqual("body.tooCold", game.Execute(new DayCommand(Shake)).Check.ReasonKey);
        Assert.AreSame(state, game.State);
        var raw = new DayCommand(EatRaw, Nut);
        Assert.IsFalse(game.Check(raw).CostsAction);
        Apply(game, raw);
        Assert.AreEqual(25, game.State.BodyTemperature);
        Assert.AreEqual(8, game.State.ActionsRemaining);
        Assert.IsFalse(game.Check(raw).Ok);
    }

    [Test]
    public void LastActionQueuesWindowBeforeNight()
    {
        var game = GameSession.NewGame(1);
        game.State.ActionsRemaining = 1;
        // 〔2026-12-12 Codex 改〕
        var command = new DayCommand(Fuel);
        var preview = game.Check(command).Preview;
        Assert.IsTrue(preview.EndsDay);
        Assert.AreEqual((4,43,560), (preview.Fire,preview.RoomTemperature,preview.BodyTemperature));
        Assert.AreEqual((2,41,10), (preview.Night.Loss,preview.Night.MorningRoomTemperature,preview.Night.BodyChange));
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
        Assert.AreEqual(550,game.State.BodyTemperature);
        Apply(game,new PackCommand(PackAction.Eat,System.Array.FindIndex(game.State.Cells,x=>x/100==Pack.Cooked(Tea))));
        Assert.AreEqual(620, game.State.BodyTemperature);
        Assert.AreEqual(3, game.State.Fire);
        game.State.Sapling = Wood;
        var shake = new DayCommand(ShakeSapling);
        for (int i = 0; i < 3; i++) Apply(game, shake);
        Assert.IsFalse(game.Check(shake).Ok);
        Assert.AreEqual(1, game.State.Fire);
    }
}
