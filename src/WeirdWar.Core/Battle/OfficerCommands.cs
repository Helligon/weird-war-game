using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WeirdWar.Core.Battle
{
    /// <summary>A third-person action of an Officer (PCH-009). The Officer must exist, be a player's (DAI-005) and be alive.</summary>
    public abstract class OfficerCommand : IBattleCommand
    {
        private protected OfficerCommand(int officerId) { OfficerId = officerId; }

        /// <summary><see cref="BattleOfficer.Id"/>.</summary>
        public int OfficerId { get; }

        public abstract string Canonical { get; }

        public string? Validate(BattleState state)
        {
            var officer = state.Officers.FirstOrDefault(o => o.Id == OfficerId);
            if (officer == null) return "There is no Officer " + OfficerId.ToString(CultureInfo.InvariantCulture) + ".";
            if (!officer.IsPlayerControlled) return "The player does not control that Officer.";
            if (officer.IsDead) return "That Officer is dead.";
            if (officer.IsHandedOver) return "The AI has that Officer.";
            return Validate(state, officer);
        }

        public void Apply(BattleState state) => Apply(state, state.Officers.First(o => o.Id == OfficerId));

        private protected virtual string? Validate(BattleState state, BattleOfficer officer) => null;

        private protected abstract void Apply(BattleState state, BattleOfficer officer);

        private protected string Name(string action) => action + " " + OfficerId.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Play this Officer: given once, before the first step, by a side that has a choice (PCH-002).</summary>
    public sealed class ChooseOfficerCommand : IBattleCommand
    {
        public ChooseOfficerCommand(int officerId) { OfficerId = officerId; }

        /// <summary><see cref="BattleOfficer.Id"/>.</summary>
        public int OfficerId { get; }

        public string Canonical => "chooseofficer " + OfficerId.ToString(CultureInfo.InvariantCulture);

        public string? Validate(BattleState state)
        {
            if (state.Step != 0) return "The battle has started.";
            var officer = state.Officers.FirstOrDefault(o => o.Id == OfficerId);
            if (officer == null) return "There is no Officer " + OfficerId.ToString(CultureInfo.InvariantCulture) + ".";
            // An enemy's side, or one that has chosen already.
            if (!state.SideOf(officer).AwaitsOfficerChoice) return "That side has no Officer to choose.";
            return officer.IsDead ? "That Officer is dead." : null;
        }

        public void Apply(BattleState state)
        {
            var officer = state.Officers.First(o => o.Id == OfficerId);
            officer.IsPlayerControlled = true;
            state.SideOf(officer).AwaitsOfficerChoice = false;
        }
    }

    /// <summary>Gives the player's Officer to the AI while time runs in the tactical view (CMD-004).</summary>
    public sealed class OfficerHandOverCommand : IBattleCommand
    {
        public OfficerHandOverCommand(int officerId) { OfficerId = officerId; }

        /// <summary><see cref="BattleOfficer.Id"/>.</summary>
        public int OfficerId { get; }

        public string Canonical => "officerhandover " + OfficerId.ToString(CultureInfo.InvariantCulture);

        public string? Validate(BattleState state)
        {
            var officer = state.Officers.FirstOrDefault(o => o.Id == OfficerId);
            if (officer == null || !officer.IsPlayerControlled) return "The player does not control that Officer.";
            if (officer.IsDead) return "That Officer is dead.";
            return officer.IsHandedOver ? "The AI has that Officer." : null;
        }

        public void Apply(BattleState state)
        {
            var officer = state.Officers.First(o => o.Id == OfficerId);
            // A move still held from third person is not the AI's.
            officer.Stop();
            officer.IsHandedOver = true;
        }
    }

    /// <summary>Returns a handed-over Officer to the player (CMD-004).</summary>
    public sealed class OfficerTakeBackCommand : IBattleCommand
    {
        public OfficerTakeBackCommand(int officerId) { OfficerId = officerId; }

        /// <summary><see cref="BattleOfficer.Id"/>.</summary>
        public int OfficerId { get; }

        public string Canonical => "officertakeback " + OfficerId.ToString(CultureInfo.InvariantCulture);

        public string? Validate(BattleState state)
        {
            var officer = state.Officers.FirstOrDefault(o => o.Id == OfficerId);
            if (officer == null || !officer.IsHandedOver) return "The AI does not have that Officer.";
            return officer.IsDead ? "That Officer is dead." : null;
        }

        public void Apply(BattleState state) => state.Officers.First(o => o.Id == OfficerId).IsHandedOver = false;
    }

    /// <summary>Move this way until told otherwise; sprint is a mode of the move (CMD-024).</summary>
    public sealed class OfficerMoveCommand : OfficerCommand
    {
        public OfficerMoveCommand(int officerId, FixedAngle heading, bool sprint) : base(officerId)
        {
            Heading = heading;
            Sprint = sprint;
        }

        public FixedAngle Heading { get; }
        public bool Sprint { get; }

        public override string Canonical => Name("officermove") + " " + Heading.Raw.ToString(CultureInfo.InvariantCulture)
            + (Sprint ? " sprint" : "");

        private protected override void Apply(BattleState state, BattleOfficer officer) => officer.Move(Heading, Sprint);
    }

    /// <summary>Stop moving.</summary>
    public sealed class OfficerStopCommand : OfficerCommand
    {
        public OfficerStopCommand(int officerId) : base(officerId) { }

        public override string Canonical => Name("officerstop");

        private protected override void Apply(BattleState state, BattleOfficer officer) => officer.Stop();
    }

    /// <summary>Aim this way.</summary>
    public sealed class OfficerAimCommand : OfficerCommand
    {
        public OfficerAimCommand(int officerId, FixedAngle direction) : base(officerId) { Direction = direction; }

        public FixedAngle Direction { get; }

        public override string Canonical => Name("officeraim") + " " + Direction.Raw.ToString(CultureInfo.InvariantCulture);

        private protected override void Apply(BattleState state, BattleOfficer officer) => officer.Facing = Direction;
    }

    /// <summary>One firing along the aim, now.</summary>
    public sealed class OfficerFireCommand : OfficerCommand
    {
        public OfficerFireCommand(int officerId) : base(officerId) { }

        public override string Canonical => Name("officerfire");

        private protected override string? Validate(BattleState state, BattleOfficer officer) =>
            state.AwaitsDeployment ? BattleState.NotStarted : officer.CannotFire(state.Step);

        private protected override void Apply(BattleState state, BattleOfficer officer) => officer.Fire(state);
    }

    /// <summary>
    /// A tactical-view order to an Officer no player controls (CMD-018). The Officer must exist and be alive.
    /// </summary>
    public abstract class OfficerOrderCommand : IBattleCommand
    {
        private protected OfficerOrderCommand(int officerId) { OfficerId = officerId; }

        /// <summary><see cref="BattleOfficer.Id"/>.</summary>
        public int OfficerId { get; }

        public abstract string Canonical { get; }

        public string? Validate(BattleState state)
        {
            var officer = state.Officers.FirstOrDefault(o => o.Id == OfficerId);
            if (officer == null) return "There is no Officer " + OfficerId.ToString(CultureInfo.InvariantCulture) + ".";
            if (officer.IsPlayerControlled) return "The player's own Officer takes no orders.";
            if (officer.IsDead) return "That Officer is dead.";
            return Validate(state, officer);
        }

        public void Apply(BattleState state) => Apply(state, state.Officers.First(o => o.Id == OfficerId));

        private protected virtual string? Validate(BattleState state, BattleOfficer officer) => null;

        private protected abstract void Apply(BattleState state, BattleOfficer officer);

        private protected string Name(string order) => order + " " + OfficerId.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Move for an Officer (CMD-018), as <see cref="MoveCommand"/>.</summary>
    public sealed class OfficerWaypointsCommand : OfficerOrderCommand
    {
        public OfficerWaypointsCommand(int officerId, params FixedVector2[] waypoints) : this(officerId, false, waypoints) { }

        public OfficerWaypointsCommand(int officerId, bool sprint, params FixedVector2[] waypoints) : base(officerId)
        {
            Sprint = sprint;
            Waypoints = Array.AsReadOnly((FixedVector2[])(waypoints ?? throw new ArgumentNullException(nameof(waypoints))).Clone());
        }

        public IReadOnlyList<FixedVector2> Waypoints { get; }

        public bool Sprint { get; }

        public override string Canonical =>
            Name("officerwaypoints") + (Sprint ? " sprint" : "") + MoveCommand.Points(Waypoints);

        private protected override string? Validate(BattleState state, BattleOfficer officer) =>
            MoveCommand.Refusal(state, "An Officer", officer.Waypoints.Count, Waypoints);

        private protected override void Apply(BattleState state, BattleOfficer officer) => officer.MoveTo(Waypoints, Sprint);
    }

    /// <summary>Stop for an Officer (CMD-018, CMD-006). <see cref="OfficerStopCommand"/> is the third-person one.</summary>
    public sealed class OfficerHoldCommand : OfficerOrderCommand
    {
        public OfficerHoldCommand(int officerId) : base(officerId) { }

        public override string Canonical => Name("officerhold");

        private protected override void Apply(BattleState state, BattleOfficer officer) => officer.Hold();
    }

    /// <summary>Clear waypoints for an Officer (CMD-018, CMD-007).</summary>
    public sealed class OfficerClearWaypointsCommand : OfficerOrderCommand
    {
        public OfficerClearWaypointsCommand(int officerId) : base(officerId) { }

        public override string Canonical => Name("officerclearwaypoints");

        private protected override void Apply(BattleState state, BattleOfficer officer) => officer.ClearWaypoints();
    }

    /// <summary>Fall back for an Officer (CMD-018, CMD-011).</summary>
    public sealed class OfficerFallBackCommand : OfficerOrderCommand
    {
        public OfficerFallBackCommand(int officerId) : base(officerId) { }

        public override string Canonical => Name("officerfallback");

        private protected override void Apply(BattleState state, BattleOfficer officer) => officer.FallBack();
    }

    /// <summary>Target for an Officer (CMD-018, CMD-008), as <see cref="TargetCommand"/>.</summary>
    public sealed class OfficerTargetCommand : OfficerOrderCommand
    {
        public OfficerTargetCommand(int officerId, int targetSectionId) : base(officerId) { TargetSectionId = targetSectionId; }

        public int TargetSectionId { get; }

        public override string Canonical => Name("officertarget") + " " + TargetSectionId.ToString(CultureInfo.InvariantCulture);

        private protected override string? Validate(BattleState state, BattleOfficer officer) =>
            TargetCommand.Refusal(state, state.SideOf(officer), TargetSectionId);

        private protected override void Apply(BattleState state, BattleOfficer officer) =>
            officer.Engage(state.Sections.First(s => s.Id == TargetSectionId), null, null);
    }

    /// <summary>Target ground for an Officer (CMD-018, CMD-009), as <see cref="TargetGroundCommand"/>.</summary>
    public sealed class OfficerTargetGroundCommand : OfficerOrderCommand
    {
        public OfficerTargetGroundCommand(int officerId, FixedVector2 centre, Fixed radius) : base(officerId)
        {
            Area = new GroundArea(centre, radius);
        }

        public GroundArea Area { get; }

        public override string Canonical => Name("officertargetground") + " " + Area.Canonical;

        private protected override string? Validate(BattleState state, BattleOfficer officer) =>
            TargetGroundCommand.Refusal(state, officer.Weapon, Area);

        private protected override void Apply(BattleState state, BattleOfficer officer) => officer.Engage(null, Area, null);
    }

    /// <summary>Protect for an Officer (CMD-018, CMD-010): keep in front of an allied Section.</summary>
    public sealed class OfficerProtectCommand : OfficerOrderCommand
    {
        public OfficerProtectCommand(int officerId, int allySectionId) : base(officerId) { AllySectionId = allySectionId; }

        public int AllySectionId { get; }

        public override string Canonical => Name("officerprotect") + " " + AllySectionId.ToString(CultureInfo.InvariantCulture);

        private protected override string? Validate(BattleState state, BattleOfficer officer) =>
            ProtectCommand.Refusal(state, state.SideOf(officer), AllySectionId);

        private protected override void Apply(BattleState state, BattleOfficer officer) =>
            officer.Protect(state.Sections.First(s => s.Id == AllySectionId));
    }
}
