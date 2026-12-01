using System.Globalization;
using System.Linq;
using WeirdWar.Core.Commands;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Resupply" Card (CRD-021, SUP-012 Card part): works like the resupply command (SUP-028) with the same amount logic, but
    /// has no range limit and an adjacent enemy does not block it. The target is "&lt;brigade id&gt; &lt;amount&gt;". Plain reading, for Alex
    /// to check: the Brigade must be the player's own, and a play that would move 0 is rejected like the command's.
    /// </summary>
    internal sealed class ResupplyCard : ICardEffect
    {
        public const string CardId = "resupply";

        private static bool TryParse(GameState state, string target, out Brigade? brigade, out int amount)
        {
            brigade = null; amount = 0;
            var parts = target.Split(' ');
            if (parts.Length != 2
                || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out amount) || amount <= 0) return false;
            brigade = state.Brigades.FirstOrDefault(b => b.Id == id);
            return brigade != null;
        }

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            if (state.Supply == null) return "There is no campaign to play Resupply in";
            if (!TryParse(state, target, out var brigade, out _))
                return "Resupply needs the id of one of your Brigades and an amount of at least 1 as its target, like \"3 5\"";
            if (brigade!.Faction != player.Id) return "Brigade " + brigade.Id + " belongs to " + brigade.Faction + ", not " + player.Id;
            return DistributeSpCommand.NothingToMove(state, brigade, player);
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            TryParse(state, target, out var brigade, out var amount);
            DistributeSpCommand.Move(state, brigade!, player, amount);
        }
    }
}
