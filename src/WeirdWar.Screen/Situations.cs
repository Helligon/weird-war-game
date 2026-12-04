using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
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
                ["second-turn"] = new Func<GameState, ICommand>[] { End },
                // East sees one identified enemy now and remembers another at its last known hex.
                ["contact"] = new[]
                {
                    End,
                    Move(5, (14, 5), (13, 4), (12, 4), (11, 3), (10, 3), (9, 3), (8, 3), (8, 2)),
                    Move(7, (15, 3), (14, 3), (13, 3), (12, 4), (11, 4)),
                    Move(7, (10, 4)),
                    End,
                    Move(4, (3, 4), (4, 4), (5, 3), (5, 2), (6, 2)),
                    Move(1, (5, 5), (6, 5), (6, 4)),
                    Move(1, (7, 4), (7, 5), (7, 6)),
                    Move(1, (8, 6)),
                },
                // A west Brigade in sight of east's HQ only, so spotted and not identified.
                ["spotted"] = new[]
                {
                    Move(1, (4, 5), (4, 4), (5, 3), (5, 2), (6, 2)),
                    End,
                    Move(5, (14, 6), (13, 6), (12, 7), (11, 7), (10, 8), (9, 7), (8, 7), (7, 6), (6, 6), (5, 6), (5, 5)),
                    End,
                },
                // East's 2nd Brigade gives all its Sections away and is disbanded.
                ["brigade-lost"] = new[]
                {
                    Move(1, (4, 5), (3, 4), (2, 4)),
                    Transfer(2, 1),
                    Move(3, (2, 7), (2, 6)),
                    Transfer(2, 3),
                    Transfer(2, 3),
                },
            };

        private static ICommand End(GameState s) => new EndTurnCommand(s.ActiveFaction);

        private static Func<GameState, ICommand> Move(int brigade, params (int Column, int Row)[] path) =>
            s => new MoveBrigadeCommand(s.ActiveFaction, brigade, path.Select(p => HexCoord.FromOffset(p.Column, p.Row)));

        private static Func<GameState, ICommand> Transfer(int from, int to) =>
            s => new TransferSectionCommand(s.ActiveFaction, from, 0, to);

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
