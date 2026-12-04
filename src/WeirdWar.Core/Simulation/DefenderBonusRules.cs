using System;
using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>A defender's bonus, in percentage points added to its morale and defence values (MAP-030, TEC-017).</summary>
    public readonly struct DefenderBonus
    {
        public DefenderBonus(int moralePoints, int defencePoints) { MoralePoints = moralePoints; DefencePoints = defencePoints; }
        public int MoralePoints { get; }
        public int DefencePoints { get; }

        /// <summary>The defence points as the fraction <see cref="HitRules.Damage"/> adds to the target's own (HIE-014).</summary>
        public decimal Defence => DefencePoints / 100m;
    }

    /// <summary>
    /// The defender bonus for an ST, a base or a trenched hex (MAP-030, CRD-028). P-MAP-08, written "morale=10 defence=10",
    /// is read by parameter ID (DLV-014). Plain ground gives nothing, whoever's territory it is.
    /// </summary>
    public sealed class DefenderBonusRules
    {
        private readonly DefenderBonus _bonus;

        public DefenderBonusRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            var v = parameters.GetKeyedInts("P-MAP-08", "morale", "defence");
            if (v["morale"] < 0 || v["defence"] < 0) throw new ParameterFormatException("P-MAP-08 points must not be negative.");
            _bonus = new DefenderBonus(v["morale"], v["defence"]);
        }

        /// <summary>
        /// The bonus of a defender on a hex holding <paramref name="on"/> (null for no location). Every location type is an ST
        /// or a base and gives the same bonus; trenches give it too, and it is counted once.
        /// </summary>
        public DefenderBonus For(LocationType? on, bool trenches) => on != null || trenches ? _bonus : default;

        /// <summary>
        /// The bonus of one Brigade in a battle. Only the defender itself gets one: the attacker and reinforcing Brigades
        /// (BIN-009, BIN-010) get none.
        /// </summary>
        public DefenderBonus For(GameState state, PendingBattle battle, int brigadeId)
        {
            if (brigadeId != battle.DefenderId) return default;
            var hex = state.Brigades.First(b => b.Id == brigadeId).Position;
            return For(state.Locations.FirstOrDefault(l => l.Position == hex)?.Type, state.HasTrenches(hex));
        }
    }
}
