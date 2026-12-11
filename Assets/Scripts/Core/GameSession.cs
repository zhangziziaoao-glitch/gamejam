using System;
using System.Collections.Generic;

namespace GameJam.Core
{
    public interface IGameCommand { }

    public sealed class Preview
    {
        public Preview(int fire, int roomTemperature, int bodyTemperature)
        {
            Fire = fire;
            RoomTemperature = roomTemperature;
            BodyTemperature = bodyTemperature;
        }

        public int Fire { get; }
        public int RoomTemperature { get; }
        public int BodyTemperature { get; }
    }

    public sealed class CheckResult
    {
        internal CheckResult(bool ok, string reasonKey, Preview preview)
        {
            Ok = ok;
            ReasonKey = reasonKey;
            Preview = preview;
        }

        public bool Ok { get; }
        public string ReasonKey { get; }
        public Preview Preview { get; }
    }

    public sealed class ExecResult
    {
        internal ExecResult(CheckResult check, IReadOnlyList<LogEntry> log)
        {
            Check = check;
            Log = log;
        }

        public CheckResult Check { get; }
        public IReadOnlyList<LogEntry> Log { get; }
    }

    public sealed class LogEntry
    {
        public LogEntry(string key) { Key = key; }
        public string Key { get; }
    }

    public sealed class GameSession
    {
        public const string UnsupportedCommand = "command.unsupported";

        private GameSession(uint seed, GameConfig config)
        {
            Config = config;
            State = new GameState(config, new GameRandom(seed).State);
        }

        public GameConfig Config { get; }
        public GameState State { get; private set; }
        public event Action<GameState> StateChanged;

        public static GameSession NewGame(uint seed, GameConfig config = null)
        {
            return new GameSession(seed, config ?? new GameConfig());
        }

        public CheckResult Check(IGameCommand command)
        {
            if (command == null)
                throw new ArgumentNullException(nameof(command));

            // Rules are introduced by T02 onward. Unknown commands are always inert.
            return new CheckResult(false, UnsupportedCommand,
                new Preview(State.Fire, State.RoomTemperature, State.BodyTemperature));
        }

        public ExecResult Execute(IGameCommand command)
        {
            return new ExecResult(Check(command), Array.Empty<LogEntry>());
        }

        internal void PublishState(GameState state)
        {
            State = state;
            StateChanged?.Invoke(State);
        }
    }
}
