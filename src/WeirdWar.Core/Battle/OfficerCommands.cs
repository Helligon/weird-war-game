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

        private protected override string? Validate(BattleState state, BattleOfficer officer) => officer.CannotFire(state.Step);

        private protected override void Apply(BattleState state, BattleOfficer officer) => officer.Fire(state);
    }
}
