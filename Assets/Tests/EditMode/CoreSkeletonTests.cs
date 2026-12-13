using System.Linq;
using NUnit.Framework;

namespace GameJam.Core.Tests
{
    public class CoreSkeletonTests
    {
        private sealed class Unsupported : IGameCommand { }

        [Test]
        public void NewGameMatchesDesignDefaults()
        {
            GameState state = GameSession.NewGame(4).State;
            Assert.That(state.Day, Is.EqualTo(1));
            Assert.That(state.ActionsRemaining, Is.EqualTo(8));
            Assert.That(state.BodyTemperature, Is.EqualTo(550));
            Assert.That(state.RoomTemperature, Is.EqualTo(40));
            Assert.That(state.Fire, Is.Zero);
            Assert.That(state.Crystals, Is.EqualTo(10));
            Assert.That(state.Inventory.Counts, Is.EqualTo(new[] { 4, 1, 3, 1, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 })); // 〔2026-12-13 Claude 改〕后 6 格熟食、5 格特殊道具
            Assert.That(state.FacilityLevels.Values, Is.All.EqualTo(1));
            Assert.That(state.Affinity.Count, Is.EqualTo(15));
            Assert.That(state.Affinity.Values, Is.All.EqualTo(0));
            Assert.That(state.TodayVisitors, Is.Empty);
            Assert.That(state.WindowOpened, Is.False);
        }

        [TestCase(0u)]
        [TestCase(17u)]
        [TestCase(uint.MaxValue)]
        public void RandomSequenceCanBeReplayedFromSeedOrSavedState(uint seed)
        {
            var first = new GameRandom(seed);
            var second = new GameRandom(seed);
            for (int i = 0; i < 100; i++)
                Assert.That(first.NextUInt(), Is.EqualTo(second.NextUInt()));

            var restored = new GameRandom(first.State);
            for (int i = 0; i < 100; i++)
            {
                int value = first.NextInt(17);
                Assert.That(value, Is.EqualTo(restored.NextInt(17)).And.InRange(0, 16));
            }
        }

        [Test]
        public void SessionsStartWithIndependentState()
        {
            var config = new GameConfig();
            GameState first = GameSession.NewGame(1, config).State;
            GameState second = GameSession.NewGame(1, config).State;
            first.Inventory.Counts[(int)ItemId.Wood] = 3;
            first.Affinity[GuestId.Rabbit] = 1;

            Assert.That(second.Inventory[ItemId.Wood], Is.EqualTo(4));
            Assert.That(config.StartingInventory[ItemId.Wood], Is.EqualTo(4));
            Assert.That(second.Affinity[GuestId.Rabbit], Is.Zero);
        }

        [Test]
        public void GuestTableContainsFifteenUniqueGuestsAndFiveSpecials()
        {
            var guests = new GameConfig().Guests;
            Assert.That(guests.Select(guest => guest.Id).Distinct().Count(), Is.EqualTo(15));
            Assert.That(guests.Where(guest => guest.IsSpecial).Select(guest => guest.Id),
                Is.EqualTo(new[] { GuestId.Rabbit, GuestId.RedFox, GuestId.Owl, GuestId.Wolf, GuestId.WhiteFox }));
            Assert.That(guests.Single(guest => guest.Id == GuestId.Crow).FavoriteCrystals, Is.EqualTo(1));
        }

        [Test]
        public void UnsupportedCommandLeavesStateAndRandomSequenceUntouched()
        {
            var session = GameSession.NewGame(10);
            var command = new Unsupported();
            uint initialRandomState = session.State.RandomState;
            int eventsRaised = 0;
            session.StateChanged += state => eventsRaised++;

            CheckResult check = session.Check(command);
            ExecResult execution = session.Execute(command);
            Assert.That(check.Ok, Is.False);
            Assert.That(check.ReasonKey, Is.EqualTo(GameSession.UnsupportedCommand));
            Assert.That(execution.Check.ReasonKey, Is.EqualTo(check.ReasonKey));
            Assert.That(check.Preview.Fire, Is.EqualTo(session.State.Fire));
            Assert.That(check.Preview.RoomTemperature, Is.EqualTo(session.State.RoomTemperature));
            Assert.That(check.Preview.BodyTemperature, Is.EqualTo(session.State.BodyTemperature));
            Assert.That(session.State.RandomState, Is.EqualTo(initialRandomState));
            Assert.That(execution.Log, Is.Empty);
            Assert.That(eventsRaised, Is.Zero);
        }
    }
}
