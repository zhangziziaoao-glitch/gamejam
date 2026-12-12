// 〔2026-12-12 Codex 改〕
using GameJam.Core;
using NUnit.Framework;
using UnityEngine;

namespace GameJam.Tests
{
    public class SaveJsonTests
    {
        [Test]
        public void UnityJsonPreservesRngAndTradeEntries()
        {
            var state = GameSession.NewGame(uint.MaxValue).State;
            state.MetGuests.Add(GuestId.Tit);
            state.BudgetSpent[GuestId.Tit] = 4;
            state.Purchases[(GuestId.Tit, ItemId.Tea)] = 2;
            var json = JsonUtility.ToJson(SaveData.From(state));
            var data = JsonUtility.FromJson<SaveData>(json);
            Assert.IsTrue(data.TryRestore(out var copy, out var reason), reason);
            Assert.AreEqual(json, JsonUtility.ToJson(SaveData.From(copy.State)));
            Assert.AreEqual(uint.MaxValue, copy.State.RandomState);
            Assert.AreEqual(2, copy.State.Purchases[(GuestId.Tit, ItemId.Tea)]);
        }
    }
}
