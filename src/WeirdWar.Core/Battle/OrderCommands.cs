using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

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
            return Validate(state, section);
        }

        public void Apply(BattleState state) => Apply(state, state.Sections.First(s => s.Id == SectionId));

        private protected virtual string? Validate(BattleState state, BattleSection section) => null;

        private protected virtual void Apply(BattleState state, BattleSection section) => Apply(section);

        private protected virtual void Apply(BattleSection section) { }

        private protected string Name(string order) => order + " " + SectionId.ToString(CultureInfo.InvariantCulture);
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

        public override string Canonical => Name("move") + (Sprint ? " sprint" : "") + string.Concat(Waypoints.Select(w =>
            string.Format(CultureInfo.InvariantCulture, " {0},{1}", w.X.Raw, w.Y.Raw)));

        private protected override string? Validate(BattleState state, BattleSection section)
        {
            if (Waypoints.Count == 0) return "A Move needs at least one waypoint.";
            if (Waypoints.Count > state.Settings.MaxWaypoints - section.Waypoints.Count)
                return "A Section can have at most " + state.Settings.MaxWaypoints.ToString(CultureInfo.InvariantCulture) + " waypoints.";
            if (!Waypoints.All(state.Map.Contains)) return "That is off the battlefield.";
            return null;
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

    /// <summary>Fall back (CMD-011): drop the waypoints, go to the own side's edge and hold. Not a rout.</summary>
    public sealed class FallBackCommand : SectionCommand
    {
        public FallBackCommand(int sectionId) : base(sectionId) { }

        public override string Canonical => Name("fallback");

        private protected override void Apply(BattleSection section) => section.FallBack();
    }
}
