// 〔2026-12-12 Codex 改〕
using System;
using System.Linq;
using System.Text.Json;
using GameJam.Core;
using NUnit.Framework;
using static GameJam.Core.ItemId;

public class SaveTests
{
    // 〔2026-12-12 Codex 改〕#67
    [Test]
    public void PackMovesAndRestores()
    {
        var g=GameSession.NewGame(3);
        g.State.Crystals=24;
        Assert.AreEqual(8,g.State.Cells.Length);
        Assert.False(g.Check(new PackCommand(PackAction.Swap,5,8)).Ok);
        Assert.True(g.Execute(new PackCommand(PackAction.Expand)).Check.Ok);
        Assert.AreEqual(11,g.State.Cells.Length);
        Assert.AreEqual(12,g.State.Crystals);
        int index=Array.FindIndex(g.State.Cells,v=>v/100==(int)Wood+1);
        Assert.GreaterOrEqual(index,Pack.Quick);
        Assert.True(g.Execute(new PackCommand(PackAction.Swap,index,0)).Check.Ok);
        index=0;
        Assert.True(g.Execute(new PackCommand(PackAction.Swap,index,10)).Check.Ok);
        Assert.True(SaveData.From(g.State).TryRestore(out var loaded,out _));
        CollectionAssert.AreEqual(g.State.Cells,loaded.State.Cells);
        Assert.True(loaded.Execute(new PackCommand(PackAction.Discard,10)).Check.Ok);
        Assert.AreEqual(0,loaded.State.Cells[10]);
        Assert.True(Pack.Valid(loaded.State));
    }

    [Test]
    public void FixedPackReusesDiscardedCellAndPreservesCrystals()
    {
        var g=GameSession.NewGame(3);
        g.State.Crystals=24;
        Assert.True(g.Execute(new PackCommand(PackAction.Expand)).Check.Ok);
        Assert.True(g.Execute(new PackCommand(PackAction.Expand)).Check.Ok);
        Assert.AreEqual(0,g.State.Crystals);
        Assert.False(g.Execute(new PackCommand(PackAction.Expand)).Check.Ok);
        var s=g.State;
        int crystals=s.Crystals;
        Array.Clear(s.Inventory.Counts,0,s.Inventory.Counts.Length);
        s.Inventory.Add(Wood,140);
        Assert.True(Pack.Sync(s));
        Assert.True(s.Cells.All(c=>c%100==10));
        Assert.True(g.Execute(new PackCommand(PackAction.Discard,6)).Check.Ok);
        Assert.AreEqual(130,g.State.Inventory[Wood]);
        g.State.Inventory.Add(CookedFish,1);
        Assert.True(Pack.Sync(g.State));
        Assert.AreEqual(((int)CookedFish+1)*100+1,g.State.Cells[6]);
        Assert.AreEqual(crystals,g.State.Crystals);
        Assert.True(Pack.Valid(g.State));
    }

    [Test]
    public void PackUpgradeIsAtomicAndPersists()
    {
        var g=GameSession.NewGame(5);
        g.State.Crystals=11;
        var cmd=new PackCommand(PackAction.Expand);
        Assert.False(g.Execute(cmd).Check.Ok);
        Assert.AreEqual(11,g.State.Crystals);
        var d=SaveData.From(g.State);
        d.TieredPack=false;
        Array.Resize(ref d.Cells,14);
        Assert.True(d.TryRestore(out var old,out _));
        Assert.AreEqual(8,old.State.Cells.Length);
        old.State.Crystals=24;
        foreach(int count in new[]{11,14})
        {
            Assert.True(old.Execute(cmd).Check.Ok);
            Assert.True(SaveData.From(old.State).TryRestore(out old,out _));
            Assert.AreEqual(count,old.State.Cells.Length);
        }
        Assert.AreEqual(0,old.State.Crystals);
    }

    [TestCase(8)]
    [TestCase(11)]
    public void ShortPackKeepsPositions(int length)
    {
        var d=SaveData.From(GameSession.NewGame(3).State);
        d.Cells=new int[length];
        Array.Clear(d.Inventory,0,d.Inventory.Length);
        d.Inventory[(int)Wood]=3;
        d.Cells[length-1]=103;
        Assert.True(d.TryRestore(out var g,out _));
        Assert.AreEqual(length,g.State.Cells.Length);
        Assert.AreEqual(103,g.State.Cells[length-1]);
    }

    [Test]
    public void LegacyExtraStacksAndOverflow()
    {
        var d=SaveData.From(GameSession.NewGame(4).State);
        d.Cells=null;
        Array.Clear(d.Inventory,0,d.Inventory.Length);
        d.Inventory[0]=81;
        Assert.True(d.TryRestore(out var g,out _));
        Assert.AreEqual(11,g.State.Cells.Length);
        Assert.True(Pack.Valid(g.State));
        d.Inventory[0]=141;
        Assert.False(d.TryRestore(out _,out var error));
        Assert.AreEqual("pack.full",error);
    }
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
        var game = GameSession.NewGame(5, DayTests.Sure());
        game.State.Day = 2;
        game.State.RoomTemperature = 52;
        Assert.IsTrue(game.Execute(new OpenWindowCommand()).Check.Ok);
        var shake = new DayCommand(DayAction.Shake);
        game.Execute(shake);
        var loaded = Reload(game);
        Assert.Contains(GuestId.Owl, loaded.State.TodayVisitors);
        loaded.Execute(shake);
        loaded = Reload(loaded);
        Assert.AreEqual(46, loaded.State.RoomTemperature);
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

    // 〔2026-12-13 Claude 新建〕UI #28：改熟食之前的旧档只有 8 格背包，读进来后熟食格补 0。
    [Test]
    public void OldEightSlotInventoryLoads()
    {
        var game = GameSession.NewGame(3);
        game.State.Inventory.Add(CookedFish, 2);
        var data = SaveData.From(game.State);
        data.Inventory = data.Inventory.Take(ItemKinds.RawCount).ToArray();
        Assert.IsTrue(data.TryRestore(out var loaded, out var reason), reason);
        Assert.AreEqual(Enum.GetValues(typeof(ItemId)).Length, loaded.State.Inventory.Counts.Length);
        Assert.AreEqual(0, loaded.State.Inventory[CookedFish]);
        Assert.AreEqual(game.State.Inventory[Wood], loaded.State.Inventory[Wood]);
        // 〔2026-12-13 Claude 改〕14 格（加熟食后、加特殊道具前）的档也能读
        data.Inventory = new int[ItemKinds.RawCount + 6];
        Assert.IsTrue(data.TryRestore(out _, out _));
        data.Inventory = new int[ItemKinds.RawCount - 1];
        Assert.IsFalse(data.TryRestore(out _, out _));
        data.Inventory = new int[Enum.GetValues(typeof(ItemId)).Length + 1];
        Assert.IsFalse(data.TryRestore(out _, out _));
    }

    // 〔2026-12-13 Claude 新建〕寒潮日程跟着存档走；旧档没有就补排，同一份档每次读出来一样。
    [Test]
    public void ColdWaveScheduleSurvivesSave()
    {
        var game = GameSession.NewGame(21);
        var data = SaveData.From(game.State);
        Assert.IsTrue(data.TryRestore(out var loaded, out _));
        CollectionAssert.AreEqual(game.State.ColdWaveDays, loaded.State.ColdWaveDays);
        data.ColdWaveDays = null;
        Assert.IsTrue(data.TryRestore(out var a, out _));
        Assert.IsTrue(data.TryRestore(out var b, out _));
        CollectionAssert.AreEqual(a.State.ColdWaveDays, b.State.ColdWaveDays);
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
