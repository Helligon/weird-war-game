using System;
using System.Linq;

namespace WeirdWar.Core.Battle
{
    /// <summary>
    /// The first battle AI (AIO-003, AIO-008). It is not part of the state: it acts only through
    /// <see cref="BattleState.ApplyCommand"/> (AIO-007), so its orders are logged and a replay does not rerun it.
    /// It keeps no memory and draws no random numbers.
    /// </summary>
    public sealed class BattleAi
    {
        private readonly bool _attacking;

        /// <param name="side">The side it commands, as an index into <see cref="BattleState.Sides"/>.</param>
        public BattleAi(int side, bool attacking)
        {
            if (side < 0 || side > 1) throw new ArgumentOutOfRangeException(nameof(side));
            Side = side;
            _attacking = attacking;
        }

        /// <summary>The side it commands, as an index into <see cref="BattleState.Sides"/>.</summary>
        public int Side { get; }

        /// <summary>Gives the orders now due. Call before each <see cref="BattleState.Advance"/>.</summary>
        public void Command(BattleState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            // Attacking, default behaviour already closes on and fires at the nearest enemy (DAI-001, DAI-006),
            // and any order would end it.
            if (_attacking) return;
            // A Section with waypoints or a hold has its order already: one that rallies has neither again (MOR-012).
            foreach (var section in state.Sides[Side].Brigades.SelectMany(brigade => brigade.Sections)
                .Where(s => !s.IsDestroyed && !s.HasEscaped && !s.IsRouting && s.Order == SectionOrder.DefaultBehaviour))
            {
                // Ordering keeps the map's order on a tie.
                var cover = state.Map.Cover.Select(c => c.NearestPoint(section.Position))
                    .OrderBy(p => (p - section.Position).Length).Take(1).ToArray();
                if (cover.Length > 0 && section.Cover == null && !section.HoldsByDefault)
                    state.ApplyCommand(new MoveCommand(section.Id, cover[0]));
                state.ApplyCommand(new StopCommand(section.Id));
            }
        }
    }
}
