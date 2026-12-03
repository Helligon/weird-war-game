using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Sabotage" Card (CRD-024, TRN-016): pauses an enemy ST's or FOB's income until its owner's next Income phase. The target is the
    /// location's id. The location MUST be an ST or an FOB owned by another Faction, and its hex MUST be one the player can see (FOW-003).
    /// The pause is <see cref="LocationState.IncomePaused"/>. Only that location is paused: the owner's other locations and the HQ still pay.
    /// </summary>
    internal sealed class SabotageCard : ICardEffect
    {
        public const string CardId = "sabotage";

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            var l = state.Locations.FirstOrDefault(x => x.Id == target);
            // FOW-023: first, and with one reason for an unseen or missing location, so it tells nothing unseen.
            if (l == null || state.FogOfWar == null || !state.FogOfWar.VisibleHexes(state, player.Id).Contains(l.Position))
                return "Sabotage needs the id of an enemy ST or FOB in sight as its target (CRD-024, FOW-003, FOW-023)";
            if (l.Owner == null || l.Owner == player.Id) return "Sabotage needs an enemy location, and " + l.Id + " is not owned by an enemy (CRD-024)";
            if (l.Type == LocationType.Hq) return "Sabotage needs an ST or an FOB, and " + l.Id + " is an HQ (CRD-024)";
            return null;
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            state.Locations.First(x => x.Id == target).IncomePaused = true;
        }
    }
}
