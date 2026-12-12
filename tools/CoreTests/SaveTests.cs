// 〔2026-12-12 Codex 改〕
using System;
using System.Linq;
using System.Text.Json;
using GameJam.Core;
using NUnit.Framework;

public class SaveTests
{
    private static readonly JsonSerializerOptions Fields = new JsonSerializerOptions { IncludeFields = true };
    private static string Save(GameSession game) => JsonSerializer.Serialize(SaveData.From(game.State), Fields);

    private static GameSession Reload(GameSession game)
    {
        var data = JsonSerializer.Deserialize<SaveData>(Save(game), Fields);
        Assert.IsTrue(data.TryRestore(out var copy, out var reason), reason);
        Assert.AreEqual(Save(game), Save(copy));
        return copy;
    }

    [Test]
    public void RoundTripAllFieldsAndIsolateCollections()
    {
        var game = GameSession.NewGame(uint.MaxValue);
        var s = game.State;
        s.Day = 7;
        s.ActionsRemaining = 3;
        s.BodyTemperature = 490;
        s.RoomTemperature = 25;
        s.Fire = 4;
        s.Crystals = 17;
        s.Inventory.Add(ItemId.Wood, 4);
        Assert.True(Pack.Sync(s));
        s.FacilityLevels[FacilityId.Fireplace] = 3;
        s.Affinity[GuestId.Tit] = 5;
        s.Purchases[(GuestId.Tit, ItemId.Tea)] = 2;
        s.BudgetSpent[GuestId.Tit] = 6;
        s.MetGuests.Add(GuestId.Tit);
        s.TodayVisitors.AddRange(s.TodayOrdinaryGuests);
        s.WindowOpened = s.LastTreeShakeEmpty = s.HelpUsed = s.EventResolved = s.LampOilUsed = true;
        s.MealsCookedToday = 2;
        s.TutorialStep = 5;
        s.ColdWaveBonus = 1;
        s.Ending = Ending.Spring;
        s.Sapling = ItemId.Fruit;
        s.SaplingUses = 2;
        var copy = Reload(game).State;
        foreach (var p in typeof(GameState).GetProperties())
        {
            if (p.Name == nameof(GameState.Inventory)) CollectionAssert.AreEqual(s.Inventory.Counts, copy.Inventory.Counts);
            else Assert.AreEqual(p.GetValue(s), p.GetValue(copy), p.Name);
        }
        copy.Inventory.Add(ItemId.Wood, 1);
        Assert.AreNotEqual(s.Inventory[ItemId.Wood], copy.Inventory[ItemId.Wood]);
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(7)]
    public void ReplayFromDawnShakeOrWindow(int checkpoint)
    {
        var game = GameSession.NewGame(12);
        GameSession loaded = null;
        for (int step = 0; step < 10; step++)
        {
            if (step == checkpoint) loaded = Reload(game);
            IGameCommand command = step switch
            {
                6 => new OpenWindowCommand(),
                7 => (from guest in game.State.TodayVisitors
                      from ItemId item in Enum.GetValues(typeof(ItemId))
                      let buy = new TradeCommand(guest, item, true)
                      where game.Check(buy).Ok select buy).First(),
                8 => new SleepCommand(),
                _ => new DayCommand(DayAction.Shake)
            };
            var result = game.Execute(command);
            Assert.IsTrue(result.Check.Ok, result.Check.ReasonKey);
            if (loaded == null) continue;
            Assert.IsTrue(loaded.Execute(command).Check.Ok);
            Assert.AreEqual(Save(game), Save(loaded), "step " + step);
            if (step == 7) loaded = Reload(loaded);
        }
    }

    [Test]
    public void ReloadKeepsVisitorsUntilTheyActuallyLeave()
    {
        var game = GameSession.NewGame(5);
        game.State.Day = 2;
        game.State.RoomTemperature = 52;
        Assert.IsTrue(game.Execute(new OpenWindowCommand()).Check.Ok);
        var shake = new DayCommand(DayAction.Shake);
        game.Execute(shake);
        var loaded = Reload(game);
        Assert.Contains(GuestId.Owl, loaded.State.TodayVisitors);
        loaded.Execute(shake);
        loaded = Reload(loaded);
        Assert.AreEqual(48, loaded.State.RoomTemperature);
        Assert.Contains(GuestId.Owl,loaded.State.TodayVisitors);
        loaded.Execute(shake);
        loaded = Reload(loaded);
        CollectionAssert.DoesNotContain(loaded.State.TodayVisitors, GuestId.Owl);
        Assert.Contains(GuestId.RedFox, loaded.State.TodayVisitors);
    }

    [Test]
    public void EmptyShakeStillGuaranteesDrop()
    {
        var shake = new DayCommand(DayAction.Shake);
        for (uint seed = 1; seed <= 1000; seed++)
        {
            var game = GameSession.NewGame(seed);
            game.Execute(shake);
            if (!game.State.LastTreeShakeEmpty) continue;
            var loaded = Reload(game);
            int before = loaded.State.Inventory.Counts.Sum();
            Assert.IsTrue(loaded.Execute(shake).Check.Ok);
            Assert.Greater(loaded.State.Inventory.Counts.Sum(), before);
            return;
        }
        Assert.Fail("No empty shake found");
    }

    [Test]
    public void RejectNewVersionAndBrokenEntries()
    {
        var data = SaveData.From(GameSession.NewGame(1).State);
        data.version = 2;
        Assert.IsFalse(data.TryRestore(out var session, out var reason));
        Assert.IsNull(session);
        Assert.AreEqual("save.version", reason);
        data.version = 1;
        data.Affinity[0] = data.Affinity[1];
        Assert.IsFalse(data.TryRestore(out session, out reason));
        Assert.IsNull(session);
        Assert.AreEqual("save.corrupt", reason);
    }
}
