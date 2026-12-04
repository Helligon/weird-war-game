using System;
using System.Collections.Generic;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>
    /// Named positions for screenshots: the demo game plus real commands only (DLV-013).
    /// To add one, add an entry whose steps each make the next command from the state so far.
    /// </summary>
    public static class Situations
    {
        public const string Start = "start";

        private static readonly Dictionary<string, Func<GameState, ICommand>[]> All =
            new Dictionary<string, Func<GameState, ICommand>[]>(StringComparer.Ordinal)
            {
                [Start] = Array.Empty<Func<GameState, ICommand>>(),
                ["second-turn"] = new Func<GameState, ICommand>[] { s => new EndTurnCommand(s.ActiveFaction) },
            };

        public static GameState Build(string name)
        {
            if (!All.TryGetValue(name, out var steps))
                throw new ArgumentException("Unknown situation: " + name);
            var state = DemoGame.Start();
            foreach (var step in steps)
            {
                var result = state.ApplyCommand(step(state));
                if (!result.Accepted)
                    throw new InvalidOperationException("Situation " + name + ": " + result.Reason);
            }
            return state;
        }
    }
}
