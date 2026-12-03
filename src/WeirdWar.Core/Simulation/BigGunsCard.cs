using System.Linq;
using WeirdWar.Core.Commands;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Call In The Big Guns" Card (BRG-032): forms a Brigade whose Sections the player chooses, not rolls. The target is
    /// "&lt;location id&gt; &lt;section type&gt; ..." with 3 to 5 types (BRG-035, P-BRG-01) from the standard roster (BRG-031). It forms at
    /// the own HQ or FOB named, on the forming hex (BRG-026, BRG-005). Interim choices from the Story, for Alex to confirm: the Sections' SP
    /// cost (BRG-034) is paid from the reserve in one step on play (as at confirm in BRG-037), the Brigade starts with P-BRG-07 SP, and its
    /// officer is a Generic Officer. Nothing is drawn from the random generator.
    /// </summary>
    internal sealed class BigGunsCard : ICardEffect
    {
        public const string CardId = "bigGuns";

        private static string[] Types(string target) => target.Split(' ').Skip(1).ToArray();

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            if (state.Map == null || state.BrigadeRules == null || state.SectionTypes == null) return "There is no campaign to form a Brigade in";
            var types = Types(target);
            var min = state.BrigadeRules.MinFormedSections;
            var max = state.BrigadeRules.MaxSections;
            if (types.Length < min || types.Length > max)
                return "A Brigade is formed with " + min + " to " + max + " Sections (BRG-035, P-BRG-01), not " + types.Length;
            foreach (var t in types)
                if (!state.SectionTypes.TryGet(t, out _)) return "\"" + t + "\" is not a Section type in the roster (BRG-032)";
            var where = RollBrigadeCommand.FormingPlace(state, player.Id, target.Split(' ')[0]);
            if (where.Reason != null) return where.Reason;
            var cost = Cost(state, types);
            if (player.Reserve < cost) return "The Sections cost " + cost + " SP and the reserve has " + player.Reserve + " (BRG-034, RES-003)";
            return null;
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            var types = Types(target);
            var hex = RollBrigadeCommand.FormingPlace(state, player.Id, target.Split(' ')[0]).Hex!.Value;
            var sections = types.Select(id => new Section(id, state.SectionTypes!.Get(id).Health)).ToList();
            player.Reserve -= Cost(state, types);
            state.AddBrigade(new Brigade(state.TakeBrigadeId(), player.Id, state.BrigadeRules!.NewBrigadeSp, hex, sections, Officer.Generic));
        }

        private static int Cost(GameState state, string[] types) => types.Sum(id => state.SectionTypes!.Get(id).SpCost);
    }
}
