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

        private static readonly Dictionary<string, Func<GameState, ICommand?>[]> All =
            new Dictionary<string, Func<GameState, ICommand?>[]>(StringComparer.Ordinal)
            {
                [Start] = Array.Empty<Func<GameState, ICommand?>>(),
                ["second-turn"] = new Func<GameState, ICommand?>[] { End },
                // East sees one identified enemy now and remembers another at its last known hex.
                ["contact"] = new Func<GameState, ICommand?>[]
                {
                    End,
                    Move(5, (14, 5), (13, 4), (12, 4), (11, 3), (10, 3), (9, 3)),
                    Move(7, (15, 3), (14, 3), (13, 3), (12, 4), (11, 4)),
                    Move(7, (10, 4)),
                    End, DiscardIfOver, End, DiscardIfOver,
                    // A turn on: the demo limits a Brigade's hexes a turn (DEM-008).
                    Move(5, (8, 3), (8, 2)),
                    End, DiscardIfOver,
                    Move(4, (3, 4), (4, 4), (5, 3), (5, 2), (6, 2)),
                    Move(1, (5, 5), (6, 5), (6, 4)),
                    Move(1, (7, 4), (7, 5), (7, 6)),
                    End, DiscardIfOver, End, DiscardIfOver,
                    Move(1, (8, 6)),
                },
                // A west Brigade in sight of east's HQ only, so spotted and not identified.
                ["spotted"] = new Func<GameState, ICommand?>[]
                {
                    Move(1, (4, 5), (4, 4), (5, 3), (5, 2), (6, 2)),
                    End,
                    Move(5, (14, 6), (13, 6), (12, 7), (11, 7), (10, 8), (9, 7)),
                    End, DiscardIfOver, End, DiscardIfOver,
                    Move(5, (8, 7), (7, 6), (6, 6), (5, 6), (5, 5)),
                    End, DiscardIfOver,
                },
                // A west Brigade in range and sight of east's gun Brigade (2ND), which has not moved.
                ["gun-target"] = new Func<GameState, ICommand?>[]
                {
                    Move(1, (4, 5), (4, 4), (5, 3), (5, 2), (6, 2)),
                    End,
                    Move(5, (14, 6), (13, 6), (12, 7), (11, 7), (10, 8), (9, 7)),
                    End, DiscardIfOver, End, DiscardIfOver,
                    Move(5, (8, 7), (7, 6), (6, 6), (5, 6), (5, 5)),
                    End, DiscardIfOver,
                },
                // Three turns each, with moves and discards: east is to move with a log and a hand over the limit.
                ["few-turns"] = new Func<GameState, ICommand?>[]
                {
                    Move(1, (4, 5), (4, 4), (5, 3), (5, 2), (6, 2)),
                    End, DiscardIfOver, End, DiscardIfOver,
                    Move(3, (3, 6)),
                    End, DiscardIfOver, End, DiscardIfOver,
                    Move(3, (3, 7)),
                    End, DiscardIfOver, End,
                },
                // East's gun Brigade (2ND), with the 1ST as its eyes, has shelled west's HQ until it fell.
                ["won"] = new Func<GameState, ICommand?>[]
                {
                    Move(1, (5, 5), (6, 5), (7, 4), (8, 4), (9, 3), (10, 3)),
                    Move(2, (3, 4), (4, 4), (5, 3), (6, 3), (7, 2), (8, 2)),
                    End, DiscardIfOver, End, DiscardIfOver,
                    Move(1, (11, 3), (12, 4), (13, 4), (14, 4)),
                    Move(2, (8, 3), (9, 3), (10, 4), (11, 4), (12, 4), (13, 3)),
                    End, DiscardIfOver, End, DiscardIfOver,
                    ShellWestHq,
                    End, DiscardIfOver, End, DiscardIfOver,
                    ShellWestHq,
                    End, DiscardIfOver, End, DiscardIfOver,
                    ShellWestHq,
                },
                // A west Brigade at the gates of east's HQ, which has not attacked yet.
                ["base-attack"] = new Func<GameState, ICommand?>[]
                {
                    Move(1, (4, 5), (4, 4), (5, 3), (5, 2), (6, 2)),
                    End,
                    Move(5, (14, 6), (13, 6), (12, 7), (11, 7), (10, 8), (9, 7)),
                    End, DiscardIfOver, End, DiscardIfOver,
                    Move(5, (8, 7), (7, 6), (6, 6), (5, 6), (5, 5)),
                    End, DiscardIfOver, End, DiscardIfOver,
                    Move(5, (4, 6), (3, 6)),
                    End, DiscardIfOver,
                },
                // East's Brigades have marched to within sight of west's HQ.
                ["enemy-hq"] = new Func<GameState, ICommand?>[]
                {
                    Move(1, (5, 5), (6, 5), (7, 4), (8, 4), (9, 3), (10, 3)),
                    Move(2, (3, 4), (4, 4), (5, 3), (6, 3), (7, 2), (8, 2)),
                    End, DiscardIfOver, End, DiscardIfOver,
                    Move(1, (11, 3), (12, 4), (13, 4), (14, 4)),
                    Move(2, (8, 3), (9, 3), (10, 4), (11, 4), (12, 4), (13, 3)),
                    End, DiscardIfOver, End, DiscardIfOver,
                },
                // West is to move holding Call In The Big Guns, with the SP for it.
                ["big-guns"] = Turns(10).Concat(new Func<GameState, ICommand?>[] { End, DiscardIfOver }).ToArray(),
                // East is to move holding Random small Brigade.
                ["random-brigade"] = Turns(14),
                // East's gun Brigade (2ND), beside the HQ, is short of SP after marching out and back.
                ["resupply"] = new Func<GameState, ICommand?>[]
                {
                    Move(2, (3, 4), (2, 5)),
                    End, DiscardIfOver, End, DiscardIfOver,
                },
                // Ten turns on: east is to move with the SP to form a Brigade.
                ["saved"] = Turns(10),
                // East holds a Forced march, and a west Brigade it cannot see stands two hexes from its gun Brigade (2ND).
                ["march"] = Turns(10).Concat(new Func<GameState, ICommand?>[]
                {
                    Move(2, (3, 4), (4, 4), (5, 3), (6, 3), (7, 2), (8, 2)),
                    End, DiscardIfOver,
                    Move(5, (14, 5), (13, 4), (12, 4), (11, 3), (10, 3)),
                    End, DiscardIfOver,
                }).ToArray(),
                // West has dug in under its Brigade beside the HQ.
                ["dug-in"] = DugIn(),
                // The same, and the Brigade has since moved off the trenches.
                ["dug-in-left"] = DugIn().Append(Move(5, (14, 5))).ToArray(),
                // East's 1st Brigade has marched far outside its territory and back and forth until its SP is spent.
                ["desertion"] = Marched(),
                // East's 2nd Brigade gives all its Sections away and is disbanded.
                ["brigade-lost"] = new Func<GameState, ICommand?>[]
                {
                    Move(1, (4, 5), (3, 4), (2, 4)),
                    Transfer(2, 1),
                    Move(3, (2, 7), (2, 6)),
                    Transfer(2, 3),
                    Transfer(2, 3),
                },
            };

        private static ICommand End(GameState s) => new EndTurnCommand(s.ActiveFaction);

        private static ICommand ShellWestHq(GameState s) =>
            new BombardCommand(s.ActiveFaction, null, HexCoord.FromOffset(17, 5), 2);

        private static ICommand DiscardFirst(GameState s) => new DiscardCommand(
            s.ActiveFaction, s.FogOfWar!.ViewFor(s, s.ActiveFaction!).Hand[0].Id);

        // Null, so skipped, when the hand is within the limit.
        private static ICommand? DiscardIfOver(GameState s)
        {
            var command = new DiscardCommand(s.ActiveFaction, s.FogOfWar!.ViewFor(s, s.ActiveFaction!).Hand[0].Id);
            return command.Validate(s) == null ? command : null;
        }

        // Both sides pass this many turns.
        private static Func<GameState, ICommand?>[] Turns(int turns) => Enumerable.Range(0, turns)
            .SelectMany(_ => new Func<GameState, ICommand?>[] { End, DiscardIfOver, End, DiscardIfOver }).ToArray();

        private static Func<GameState, ICommand?>[] DugIn() => Turns(7).Concat(new Func<GameState, ICommand?>[]
        {
            End, DiscardIfOver, s => new PlayCardCommand(s.ActiveFaction, "digIn", "15,5"),
        }).ToArray();

        private static Func<GameState, ICommand?>[] Marched()
        {
            var steps = new List<Func<GameState, ICommand?>>
            {
                // Three turns' march, as the demo limits a Brigade's hexes a turn (DEM-008).
                Move(1, (5, 5), (6, 5), (7, 4), (8, 4), (9, 3), (10, 4)),
                End, DiscardIfOver, End, DiscardIfOver,
                Move(1, (11, 4), (12, 4), (13, 3), (14, 3), (15, 2), (16, 2)),
                End, DiscardIfOver, End, DiscardIfOver,
                Move(1, (17, 1), (18, 1), (19, 0)),
            };
            for (var turn = 0; turn < 5; turn++)
            {
                steps.AddRange(new Func<GameState, ICommand?>[] { End, DiscardIfOver, End, DiscardIfOver });
                steps.Add(Move(1, (19, turn % 2 == 0 ? 1 : 0)));
            }
            // Two more turns of upkeep leave it with only what this turn will take.
            steps.AddRange(new Func<GameState, ICommand?>[] { End, DiscardIfOver, End, DiscardIfOver, End, DiscardIfOver, End, DiscardIfOver });
            return steps.ToArray();
        }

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
                if (!(step(state) is ICommand command)) continue;
                var result = state.ApplyCommand(command);
                if (!result.Accepted)
                    throw new InvalidOperationException("Situation " + name + ": " + result.Reason);
            }
            return state;
        }
    }
}
