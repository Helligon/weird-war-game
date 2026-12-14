using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WeirdWar.Core;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>A Unit or an Officer to draw, in metres on the battlefield plane. Own is the player's side.</summary>
    public readonly struct SkirmishFigure
    {
        public SkirmishFigure(float x, float y, bool own, bool officer)
        {
            X = x;
            Y = y;
            Own = own;
            Officer = officer;
        }

        public float X { get; }
        public float Y { get; }
        public bool Own { get; }
        public bool Officer { get; }
    }

    /// <summary>
    /// The name label of a Section or an Officer (CMD-027). The key stays the same as it moves. A Section's is anchored
    /// at its farthest Unit, so it doesn't cover the others.
    /// </summary>
    public readonly struct SkirmishLabel
    {
        public SkirmishLabel(string key, string text, float x, float y, bool own, bool officer)
        {
            Officer = officer;
            Key = key;
            Text = text;
            X = x;
            Y = y;
            Own = own;
        }

        public string Key { get; }
        public string Text { get; }
        public float X { get; }
        public float Y { get; }
        public bool Own { get; }
        public bool Officer { get; }
    }

    /// <summary>One Officer the player may choose: its name on the map and its Brigade's Sections (PCH-002).</summary>
    public readonly struct OfficerChoice
    {
        public OfficerChoice(int officerId, string name, string sections)
        {
            OfficerId = officerId;
            Name = name;
            Sections = sections;
        }

        public int OfficerId { get; }
        public string Name { get; }
        public string Sections { get; }
    }

    /// <summary>
    /// What the battle scene shows of a skirmish, read from the core (DLV-012). Real-time battles have no fog of war, so
    /// both sides are always shown (FOW-011).
    /// </summary>
    public sealed class SkirmishSession
    {
        /// <summary>The battle as it is set up.</summary>
        public const string Start = "start";

        /// <summary>A screenshot position some way into the battle, with both sides still in it.</summary>
        public const string Advance = "advance";

        /// <summary>A screenshot position with the battle decided: the player's side has charged and lost.</summary>
        public const string Over = "over";

        /// <summary>A screenshot position the step a shot has struck a Unit or an Officer, with its tracer and marker to show (CMD-028).</summary>
        public const string Shooting = "shooting";

        private const int AdvanceSeconds = 20;
        private const int ShootingLimitSeconds = 300;
        private const int OverLimitSeconds = 600;
        private const int OverOrderSeconds = 4;

        private readonly List<(BattleSection Section, string Name, bool Own)> _sections =
            new List<(BattleSection, string, bool)>();
        private readonly List<(BattleOfficer Officer, string Name, bool Own)> _officers =
            new List<(BattleOfficer, string, bool)>();

        public SkirmishSession(BattleRunner runner, int ownSide, string? backdrop = null)
        {
            Backdrop = backdrop;
            Runner = runner ?? throw new ArgumentNullException(nameof(runner));
            OwnSide = ownSide;
            NameNewcomers();
        }

        private readonly Dictionary<(int Side, string Type), int> _numbers = new Dictionary<(int, string), int>();

        // Each is numbered once, so a loss does not rename those left; a reinforcement is numbered when it arrives (DEP-004).
        private void NameNewcomers()
        {
            for (var side = 0; side < State.Sides.Count; side++)
            {
                var brigades = State.Sides[side].Brigades;
                for (var brigade = 0; brigade < brigades.Count; brigade++)
                {
                    if (_officers.Any(o => o.Officer == brigades[brigade].Officer)) continue;
                    _officers.Add((brigades[brigade].Officer, "Officer " + Number(brigade + 1), side == OwnSide));
                    foreach (var section in brigades[brigade].Sections)
                    {
                        _numbers.TryGetValue((side, section.TypeId), out var number);
                        _numbers[(side, section.TypeId)] = ++number;
                        _sections.Add((section, TypeName(section.TypeId) + " " + Number(number), side == OwnSide));
                    }
                }
            }
        }

        /// <summary>The name of what stands just off the battlefield, or null (BMP-007).</summary>
        public string? Backdrop { get; }

        public BattleRunner Runner { get; }
        public BattleState State => Runner.State;

        /// <summary>The player's side, as an index into the battle's sides.</summary>
        public int OwnSide { get; }

        /// <summary>P-CMD-12 in metres.</summary>
        public float UnitRadius => Metres(State.Settings.TargetRadius);

        /// <summary>The shipped skirmish, with its seed, run on to the named position by the clock and real commands.</summary>
        public static SkirmishSession Load(string situation)
        {
            if (situation != Start && situation != Advance && situation != Over && situation != Shooting)
                throw new ArgumentException("No skirmish situation called " + situation);
            var parameters = ParameterTable.LoadShipped();
            var types = SectionTypeTable.LoadShipped();
            var skirmish = Skirmish.LoadShipped(types);
            var session = new SkirmishSession(
                skirmish.Start(BattleSettings.LoadShipped(), types, new HitRules(parameters), new BattleRules(parameters)),
                1 - skirmish.AiSide);
            // The screenshot positions further on are played as the first Officer.
            if (situation != Start && session.State.AwaitsOfficerChoice)
                session.Choose(session.State.Sides[session.OwnSide].Brigades[0].Officer.Id);
            if (situation == Advance)
                for (var i = 0; i < AdvanceSeconds; i++) session.Runner.Elapse(1_000_000);
            if (situation == Over) session.Charge();
            if (situation == Shooting) session.PlayToAHit();
            return session;
        }

        // One step at a time, so that no step's shots are missed, until one has struck a Unit or an Officer.
        private void PlayToAHit()
        {
            var step = 1_000_000 / State.Settings.StepsPerSecond;
            for (var i = 0; i < ShootingLimitSeconds * State.Settings.StepsPerSecond; i++)
            {
                Elapse(step / 1_000_000.0);
                if (State.Shots.Any(s => s.Kind == ShotHitKind.Unit || s.Kind == ShotHitKind.Officer)) return;
            }
            throw new InvalidOperationException("No shot struck anything.");
        }

        /// <summary>
        /// Screenshot scripts and tests only. Left alone a battle may stall, so the player's side is ordered at the enemy
        /// until it is decided (DLV-013). An Officer must have been chosen.
        /// </summary>
        public void Charge()
        {
            var own = State.Sides[OwnSide].Brigades;
            var enemy = State.Sides[1 - OwnSide].Brigades;
            var edge = State.Map.SideEdges[OwnSide];
            var ahead = FixedAngle.FromDegrees(
                edge == BattleEdge.West ? 0 : edge == BattleEdge.South ? 90 : edge == BattleEdge.East ? 180 : 270);
            foreach (var brigade in own) State.ApplyCommand(new OfficerMoveCommand(brigade.Officer.Id, ahead, false));
            for (var second = 0; second < OverLimitSeconds && State.Report == null; second++)
            {
                if (second % OverOrderSeconds == 0)
                {
                    var foes = enemy.SelectMany(b => b.Sections)
                        .Where(s => !s.IsDestroyed && !s.HasEscaped && !s.IsRouting).Select(s => s.Position)
                        .Concat(enemy.Where(b => !b.Officer.IsDead).Select(b => b.Officer.Position)).ToList();
                    foreach (var section in own.SelectMany(b => b.Sections).Where(s => s.Waypoints.Count == 0))
                        if (foes.Count > 0)
                            State.ApplyCommand(new MoveCommand(section.Id,
                                foes.OrderBy(f => (f - section.Position).Length).First()));
                }
                Runner.Elapse(1_000_000);
            }
            if (State.Report == null) throw new InvalidOperationException("The skirmish did not end.");
        }

        /// <summary>The Officers to choose from, or none once there is nothing to choose (PCH-002).</summary>
        public IReadOnlyList<OfficerChoice> Choices => !State.Sides[OwnSide].AwaitsOfficerChoice
            ? Array.Empty<OfficerChoice>()
            : State.Sides[OwnSide].Brigades.Where(b => !b.Officer.IsDead).Select(b => new OfficerChoice(b.Officer.Id,
                    _officers.First(o => o.Officer == b.Officer).Name,
                    string.Join(", ", b.Sections.Select(s => _sections.First(n => n.Section == s).Name))))
                .ToList();

        /// <summary>Chooses the Officer to play, by command (DLV-013). False if the battle refuses it.</summary>
        public bool Choose(int officerId) => State.ApplyCommand(new ChooseOfficerCommand(officerId)).Accepted;

        /// <summary>Every living Unit and Officer on the map, of both sides (FOW-011).</summary>
        public IReadOnlyList<SkirmishFigure> Figures
        {
            get
            {
                NameNewcomers();
                return _sections.SelectMany(s => s.Section.UnitPositions.Select(p =>
                    new SkirmishFigure(Metres(p.X), Metres(p.Y), s.Own, false)))
                .Concat(_officers.Where(o => !o.Officer.IsDead).Select(o =>
                    new SkirmishFigure(Metres(o.Officer.Position.X), Metres(o.Officer.Position.Y), o.Own, true)))
                .ToList();
            }
        }

        /// <summary>One label for each Section still in the battle and each living Officer (CMD-027).</summary>
        public IReadOnlyList<SkirmishLabel> Labels
        {
            get
            {
                NameNewcomers();
                return _sections.Where(s => !s.Section.IsDestroyed && !s.Section.HasEscaped).Select(s => new SkirmishLabel(
                    "section-" + Number(s.Section.Id), s.Name, Metres(s.Section.Position.X),
                    s.Section.UnitPositions.Max(p => Metres(p.Y)), s.Own, false))
                .Concat(_officers.Where(o => !o.Officer.IsDead).Select(o => new SkirmishLabel(
                    "officer-" + Number(o.Officer.Id), o.Name, Metres(o.Officer.Position.X), Metres(o.Officer.Position.Y), o.Own, true)))
                .ToList();
            }
        }

        /// <summary>How the battle ended for the player, or null while it goes on (VIC-001, VIC-007).</summary>
        public string? Result => State.Report is BattleReport report
            ? report.Winner == BattleWinner.Draw ? "DRAW"
                : (report.Winner == BattleWinner.First ? 0 : 1) == OwnSide ? "VICTORY" : "DEFEAT"
            : null;

        /// <summary>Passes real time to the battle. Once it has a result it takes no more steps (VIC-006).</summary>
        public void Elapse(double seconds)
        {
            // As the runner did: time cannot go backwards, and NaN is no time at all.
            if (!(seconds >= 0)) throw new ArgumentOutOfRangeException(nameof(seconds));
            // In pieces of at most one step, so that each step's shots are seen before the next clears them (CMD-028).
            var piece = Math.Max(1, 1_000_000 / State.Settings.StepsPerSecond);
            Tracers.Observe(State);
            for (var left = (long)(seconds * 1_000_000); left > 0; left -= piece)
            {
                Runner.Elapse(Math.Min(left, piece));
                Tracers.Observe(State);
            }
        }

        /// <summary>The shots to draw (CMD-028).</summary>
        public ShotTracers Tracers { get; } = new ShotTracers();

        public static float Metres(Fixed value) => (float)value.Raw / Fixed.One.Raw;

        private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

        // "heavy-infantry" is "Heavy Infantry".
        private static string TypeName(string typeId) => string.Join(" ",
            typeId.Split('-').Select(word => char.ToUpperInvariant(word[0]) + word.Substring(1)));
    }
}
