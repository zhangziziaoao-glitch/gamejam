// 〔2026-12-12 Codex 改〕
using System;
using System.Linq;
using NUnit.Framework;
using GameJam.Core;

public class WinterTests
{
    static void Ok(GameSession g, IGameCommand cmd)
    {
        var r=g.Execute(cmd);
        Assert.True(r.Check.Ok,r.Check.ReasonKey);
        Assert.True(Pack.Valid(g.State));
    }

    [Test]
    public void NewPackLimitsAndPrices()
    {
        var g=GameSession.NewGame(1);
        g.State.Crystals=24;
        Ok(g,new PackCommand(PackAction.Expand));
        Ok(g,new PackCommand(PackAction.Expand));
        Assert.AreEqual(14,g.State.Cells.Length);
        Assert.AreEqual(0,g.State.Crystals);
        Assert.False(g.Check(new PackCommand(PackAction.Expand)).Ok);
        for(int k=1;k<=8;k++){
            Assert.AreNotEqual(k,Pack.Gift(k));
            Assert.That(Pack.Gift(k),Is.InRange(1,8));
        }
        Assert.AreEqual(4,GameSession.CookedPrice(3));
        Assert.AreEqual(6,GameSession.CookedPrice(4));
        Assert.AreEqual(8,GameSession.CookedPrice(6));
    }

    [Test]
    public void SplitSwapTrashUpgradeAndReload()
    {
        var g=GameSession.NewGame(4);
        Assert.AreEqual(8,g.State.Cells.Length);
        g.State.Crystals=100;
        g.State.Inventory.Add(ItemId.Wood,8);
        Assert.True(Pack.Sync(g.State));
        Assert.AreEqual(2,g.State.Cells.Count(x=>x/100==1));
        Ok(g,new PackCommand(PackAction.Swap,0,7));
        var count=g.State.Cells[7]%100;
        Ok(g,new PackCommand(PackAction.Discard,7));
        Assert.AreEqual(12-count,g.State.Inventory[ItemId.Wood]);
        Ok(g,new PackCommand(PackAction.Expand));
        Assert.AreEqual(11,g.State.Cells.Length);
        foreach(FacilityId f in Enum.GetValues(typeof(FacilityId)))
        {
            Ok(g,new PackCommand(PackAction.Upgrade,(int)f));
            Assert.AreEqual(2,g.State.FacilityLevels[f]);
        }
        Assert.True(SaveData.From(g.State).TryRestore(out var copy,out _));
        CollectionAssert.AreEqual(g.State.Cells,copy.State.Cells);
        Assert.AreEqual(8,copy.State.ActionsRemaining);
    }

    [Test]
    public void FullBagCannotSpendMoneyOrCook()
    {
        var g=GameSession.NewGame(2);
        g.State.WindowOpened=true;
        g.State.TodayVisitors.Add(GuestId.Tit);
        g.State.Fire=8;
        g.State.Inventory.Add(ItemId.Tea,9);
        Assert.True(Pack.Sync(g.State));
        for(int i=0;i<g.State.Cells.Length;i++)if(g.State.Cells[i]==0)g.State.Cells[i]=1410;
        var before=g.State;
        Assert.AreEqual("pack.full",g.Execute(new TradeCommand(GuestId.Tit,ItemId.Tea,true)).Check.ReasonKey);
        Assert.AreEqual("pack.full",g.Execute(new DayCommand(DayAction.Cook,ItemId.Fruit)).Check.ReasonKey);
        Assert.AreSame(before,g.State);
    }

    [Test]
    public void TradeOncePerVisitorSurvivesReload()
    {
        var g=GameSession.NewGame(8);
        g.State.Day=2;
        Ok(g,new OpenWindowCommand());
        int index=g.State.TodayVisitors.IndexOf(GuestId.RedFox);
        int fruit=Array.FindIndex(g.State.Cells,x=>x/100==3);
        var trade=new PackCommand(PackAction.Exchange,fruit,index);
        Ok(g,trade);
        Assert.AreEqual(3,g.State.Inventory[ItemId.Mushroom]);
        Assert.True(SaveData.From(g.State).TryRestore(out var copy,out _));
        Assert.AreEqual("pack.once",copy.Check(trade).ReasonKey);
        Assert.AreEqual(10,copy.State.Crystals);
    }

    [Test]
    public void SkippingEveryDayLosesBeforeSpring()
    {
        var g=GameSession.NewGame(9);
        for(int i=0;i<10 && g.State.Ending==Ending.None;i++)Ok(g,new SleepCommand());
        Assert.AreEqual(Ending.LongWinter,g.State.Ending);
        Assert.Less(g.State.Day,10);
    }

    [Test]
    public void SpringContinuesWithStockAndIncreasingCold()
    {
        var g=GameSession.NewGame(4);
        g.State.Day=10;
        g.State.Fire=9;
        g.State.RoomTemperature=80;
        g.State.ActionsRemaining=3;
        Ok(g,new SleepCommand());
        Assert.AreEqual(Ending.Spring,g.State.Ending);
        var stock=g.State.Inventory.Counts;
        Ok(g,new PackCommand(PackAction.Continue));
        Assert.AreEqual(11,g.State.Day);
        CollectionAssert.AreEqual(stock,g.State.Inventory.Counts);
        Assert.True(SaveData.From(g.State).TryRestore(out var copy,out _));
        Assert.True(copy.State.Endless);
        int loss=copy.Check(new SleepCommand()).Preview.NightLoss;
        Ok(copy,new SleepCommand());
        Assert.AreEqual(Ending.None,copy.State.Ending);
        Assert.Greater(copy.Check(new SleepCommand()).Preview.NightLoss,loss);
    }

    [Test]
    public void TenRegularGuestsHaveEqualDrawPool()
    {
        var g=GameSession.NewGame(9);
        var counts=g.Config.Guests.Where(x=>!x.IsSpecial).ToDictionary(x=>x.Id,x=>0);
        Assert.AreEqual(10,counts.Count);
        for(uint i=1;i<=3000;i++)
        {
            var pair=GameSession.NewGame(i).State.TodayOrdinaryGuests;
            Assert.AreNotEqual(pair[0],pair[1]);
            foreach(var id in pair)counts[id]++;
        }
        foreach(int n in counts.Values)Assert.That(n,Is.InRange(480,720));
    }
}
