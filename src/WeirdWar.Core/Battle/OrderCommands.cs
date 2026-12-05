using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Battle
{
    /// <summary>An order to one Section, never to a Unit in it or to a group (CMD-016, HIE-007).</summary>
    public abstract class SectionCommand : IBattleCommand
    {
        private protected SectionCommand(int sectionId) { SectionId = sectionId; }

        public int SectionId { get; }

        public abstract string Canonical { get; }

        public string? Validate(BattleState state)
        {
            var section = state.Sections.FirstOrDefault(s => s.Id == SectionId);
            if (section == null) return "There is no Section " + SectionId.ToString(CultureInfo.InvariantCulture) + ".";
            if (section.IsDestroyed) return "That Section has been destroyed.";
            if (section.HasEscaped) return "That Section has left the battle.";
            if (section.IsRouting) return "A routing Section takes no orders.";
            return Validate(state, section);
        }

        public void Apply(BattleState state) => Apply(state, state.Sections.First(s => s.Id == SectionId));

        private protected virtual string? Validate(BattleState state, BattleSection section) => null;

        private protected virtual void Apply(BattleState state, BattleSection section) => Apply(section);

        private protected virtual void Apply(BattleSection section) { }

        private protected string Name(string order) => order + " " + SectionId.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Places a Section in its side's deployment zone before the first step (DEP-001, DEP-009). An Overextended Brigade
    /// does not choose, so its Sections stay where the setup put them.
    /// </summary>
    public sealed class PlaceSectionCommand : SectionCommand
    {
        public PlaceSectionCommand(int sectionId, FixedVector2 position) : base(sectionId) { Position = position; }

        public FixedVector2 Position { get; }

        public override string Canonical => Name("place") + MoveCommand.Points(new[] { Position });

        private protected override string? Validate(BattleState state, BattleSection section)
        {
            if (state.Step != 0) return "The battle has started.";
            var side = state.SideOf(section);
            if (side.HasDeployed) return "That side has finished deploying.";
            if (side.Brigades.First(b => b.Sections.Contains(section)).Supply == SupplyState.Overextended)
                return "An Overextended Brigade does not choose where it deploys.";
            var zone = state.Map.DeploymentZone(side == state.Sides[0] ? 0 : 1);
            if (zone == null) return "This map has no deployment zones.";
            return zone.Contains(Position) ? null : "That is outside the deployment zone.";
        }

        private protected override void Apply(BattleSection section) => section.Position = Position;
    }

    /// <summary>
    /// Declares that one side has finished deploying, on a map with zones. The battle takes no step until both have (DEP-001).
    /// </summary>
    public sealed class FinishDeployingCommand : IBattleCommand
    {
        public FinishDeployingCommand(int side) { Side = side; }

        /// <summary>An index into <see cref="BattleState.Sides"/>.</summary>
        public int Side { get; }

        public string Canonical => "deployed " + Side.ToString(CultureInfo.InvariantCulture);

        public string? Validate(BattleState state)
        {
            if (Side < 0 || Side >= state.Sides.Count) return "There is no side " + Side.ToString(CultureInfo.InvariantCulture) + ".";
            if (state.Map.DeploymentPercent == 0) return "This map has no deployment zones.";
            return state.Sides[Side].HasDeployed ? "That side has finished deploying." : null;
        }

        public void Apply(BattleState state) => state.Sides[Side].HasDeployed = true;
    }

    /// <summary>Move (CMD-005): waypoints to walk to in order, added to any already queued (CMD-020).</summary>
    public sealed class MoveCommand : SectionCommand
    {
        public MoveCommand(int sectionId, params FixedVector2[] waypoints) : this(sectionId, false, waypoints) { }

        /// <summary>A Move whose waypoints are sprinted to when <paramref name="sprint"/> is on (CMD-024).</summary>
        public MoveCommand(int sectionId, bool sprint, params FixedVector2[] waypoints) : base(sectionId)
        {
            Sprint = sprint;
            Waypoints = Array.AsReadOnly((FixedVector2[])(waypoints ?? throw new ArgumentNullException(nameof(waypoints))).Clone());
        }

        public IReadOnlyList<FixedVector2> Waypoints { get; }

        public bool Sprint { get; }

        public override string Canonical => Name("move") + (Sprint ? " sprint" : "") + Points(Waypoints);

        internal static string Points(IReadOnlyList<FixedVector2> points) => string.Concat(points.Select(w =>
            string.Format(CultureInfo.InvariantCulture, " {0},{1}", w.X.Raw, w.Y.Raw)));

        private protected override string? Validate(BattleState state, BattleSection section) =>
            Refusal(state, "A Section", section.Waypoints.Count, Waypoints);

        // Shared with an Officer's Move (CMD-018).
        internal static string? Refusal(BattleState state, string who, int queued, IReadOnlyList<FixedVector2> added)
        {
            if (added.Count == 0) return "A Move needs at least one waypoint.";
            if (added.Count > state.Settings.MaxWaypoints - queued)
                return who + " can have at most " + state.Settings.MaxWaypoints.ToString(CultureInfo.InvariantCulture) + " waypoints.";
            return added.All(state.Map.Contains) ? null : "That is off the battlefield.";
        }

        private protected override void Apply(BattleSection section) => section.Move(Waypoints, Sprint);
    }

    /// <summary>
    /// One firing at a point on the ground, now. Not a standing order: choosing targets is not done here.
    /// </summary>
    public sealed class FireCommand : SectionCommand
    {
        public FireCommand(int sectionId, FixedVector2 aim) : base(sectionId) { Aim = aim; }

        public FixedVector2 Aim { get; }

        public override string Canonical =>
            Name("fire") + string.Format(CultureInfo.InvariantCulture, " {0},{1}", Aim.X.Raw, Aim.Y.Raw);

        private protected override string? Validate(BattleState state, BattleSection section)
        {
            if (state.AwaitsDeployment) return BattleState.NotStarted;
            if (!state.Map.Contains(Aim)) return "That is off the battlefield.";
            if (Aim.Equals(section.Position)) return "A Section cannot fire at where it stands.";
            return section.CannotFire(state.Step);
        }

        private protected override void Apply(BattleState state, BattleSection section) => section.Fire(state, Aim);
    }

    /// <summary>Stop (CMD-006): finish the waypoints, then hold; with none, hold here.</summary>
    public sealed class StopCommand : SectionCommand
    {
        public StopCommand(int sectionId) : base(sectionId) { }

        public override string Canonical => Name("stop");

        private protected override void Apply(BattleSection section) => section.Stop();
    }

    /// <summary>Clear waypoints (CMD-007): the only way to cancel queued movement.</summary>
    public sealed class ClearWaypointsCommand : SectionCommand
    {
        public ClearWaypointsCommand(int sectionId) : base(sectionId) { }

        public override string Canonical => Name("clearwaypoints");

        private protected override void Apply(BattleSection section) => section.ClearWaypoints();
    }

    /// <summary>Target (CMD-008): attack an enemy Section, firing whenever able.</summary>
    public sealed class TargetCommand : SectionCommand
    {
        public TargetCommand(int sectionId, int targetSectionId) : base(sectionId) { TargetSectionId = targetSectionId; }

        public int TargetSectionId { get; }

        public override string Canonical => Name("target") + " " + TargetSectionId.ToString(CultureInfo.InvariantCulture);

        private protected override string? Validate(BattleState state, BattleSection section) =>
            Refusal(state, state.SideOf(section), TargetSectionId);

        // Shared with an Officer's Target (CMD-018).
        internal static string? Refusal(BattleState state, BattleSide own, int targetSectionId)
        {
            var target = state.Sections.FirstOrDefault(s => s.Id == targetSectionId);
            if (target == null) return "There is no Section " + targetSectionId.ToString(CultureInfo.InvariantCulture) + ".";
            if (target.IsDestroyed) return "That Section has been destroyed.";
            if (target.HasEscaped) return "That Section has left the battle.";
            return state.SideOf(target) == own ? "Only an enemy Section can be targeted." : null;
        }

        private protected override void Apply(BattleState state, BattleSection section) =>
            section.Engage(state.Sections.First(s => s.Id == TargetSectionId), null, null);
    }

    /// <summary>Target ground (CMD-009): fire into an area, for any Section.</summary>
    public sealed class TargetGroundCommand : SectionCommand
    {
        public TargetGroundCommand(int sectionId, FixedVector2 centre, Fixed radius) : base(sectionId)
        {
            Area = new GroundArea(centre, radius);
        }

        public GroundArea Area { get; }

        public override string Canonical => Name("targetground") + " " + Area.Canonical;

        private protected override string? Validate(BattleState state, BattleSection section) =>
            Refusal(state, section.Weapon, Area);

        // Shared with an Officer's Target ground (CMD-018).
        internal static string? Refusal(BattleState state, Weapon weapon, GroundArea area)
        {
            if (!state.Map.Contains(area.Centre)) return "That is off the battlefield.";
            // The upper limit also keeps every aim point within Fixed.
            return area.Radius < Fixed.Zero || area.Radius > Fixed.FromInt(weapon.Range)
                ? "The area's radius must be from 0 to the weapon's range."
                : null;
        }

        private protected override void Apply(BattleSection section) => section.Engage(null, Area, null);
    }

    /// <summary>Protect (CMD-010): keep in front of an allied Section and engage enemies in reach of there.</summary>
    public sealed class ProtectCommand : SectionCommand
    {
        public ProtectCommand(int sectionId, int allySectionId) : base(sectionId) { AllySectionId = allySectionId; }

        public int AllySectionId { get; }

        public override string Canonical => Name("protect") + " " + AllySectionId.ToString(CultureInfo.InvariantCulture);

        private protected override string? Validate(BattleState state, BattleSection section)
        {
            if (section.Id == AllySectionId) return "A Section cannot protect itself.";
            var refusal = Refusal(state, state.SideOf(section), AllySectionId);
            if (refusal != null) return refusal;
            // No protected Section is ever a protector, so Protects cannot form a ring.
            return state.Sections.Any(s => s.IsProtecting(section)) || state.Officers.Any(o => o.IsProtecting(section))
                ? "A protected Section cannot protect another."
                : null;
        }

        // Shared with an Officer's Protect (CMD-018).
        internal static string? Refusal(BattleState state, BattleSide own, int allySectionId)
        {
            var ally = state.Sections.FirstOrDefault(s => s.Id == allySectionId);
            if (ally == null) return "There is no Section " + allySectionId.ToString(CultureInfo.InvariantCulture) + ".";
            if (ally.IsDestroyed) return "That Section has been destroyed.";
            if (ally.HasEscaped) return "That Section has left the battle.";
            if (state.SideOf(ally) != own) return "Only an allied Section can be protected.";
            return state.Sections.Any(ally.IsProtecting) ? "A Section that is protecting another cannot be protected." : null;
        }

        private protected override void Apply(BattleState state, BattleSection section) =>
            section.Protect(state.Sections.First(s => s.Id == AllySectionId));
    }

    /// <summary>Fall back (CMD-011): drop the waypoints, go to the own side's edge and hold. Not a rout.</summary>
    public sealed class FallBackCommand : SectionCommand
    {
        public FallBackCommand(int sectionId) : base(sectionId) { }

        public override string Canonical => Name("fallback");

        private protected override void Apply(BattleSection section) => section.FallBack();
    }
}
