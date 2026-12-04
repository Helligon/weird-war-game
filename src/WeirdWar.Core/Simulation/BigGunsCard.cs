using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Commands;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The "Call In The Big Guns" Card (BRG-032): forms a Brigade whose Sections the player chooses, not rolls. The target is
    /// "&lt;location id&gt; &lt;section type&gt; ... [officer=&lt;officer id&gt;]" with 3 to 5 types (BRG-035, P-BRG-01) from the standard roster (BRG-031). It forms at
    /// the own HQ or FOB named, on the forming hex (BRG-026, BRG-005). Interim choices from the Story, for Alex to confirm: the Sections' SP
    /// cost (BRG-034) is paid from the reserve in one step on play (as at confirm in BRG-037) and the Brigade starts with P-BRG-07 SP.
    /// The officer is chosen as at confirm (BRG-007, OFF-022): an available named officer, or a Generic Officer if omitted. Nothing is drawn from the random generator.
    /// </summary>
    internal sealed class BigGunsCard : ICardEffect
    {
        public const string CardId = "bigGuns";

        private const string OfficerPrefix = "officer=";

        /// <summary>Splits the target. The officer is optional and only read as the last part; "=" is not allowed in a Section type id.</summary>
        private static (string Location, string[] Types, string Officer) Parse(string target)
        {
            var parts = target.Split(' ');
            var officer = Officer.Generic;
            var end = parts.Length;
            if (end > 1 && parts[end - 1].StartsWith(OfficerPrefix, StringComparison.Ordinal))
                officer = parts[--end].Substring(OfficerPrefix.Length);
            return (parts[0], parts.Skip(1).Take(end - 1).ToArray(), officer);
        }

        /// <summary>The target text <see cref="Parse"/> reads.</summary>
        internal static string Target(string location, IEnumerable<string> types, string officer)
            => location + " " + string.Join(" ", types) + (officer == Officer.Generic ? "" : " " + OfficerPrefix + officer);

        public string? CanPlay(GameState state, FactionState player, string target)
        {
            if (state.Map == null || state.BrigadeRules == null || state.SectionTypes == null) return "There is no campaign to form a Brigade in";
            var (location, types, officer) = Parse(target);
            var min = state.BrigadeRules.MinFormedSections;
            var max = state.BrigadeRules.MaxSections;
            if (types.Length < min || types.Length > max)
                return "A Brigade is formed with " + min + " to " + max + " Sections (BRG-035, P-BRG-01), not " + types.Length;
            foreach (var t in types)
                if (!state.SectionTypes.TryGet(t, out _)) return "\"" + t + "\" is not a Section type in the roster (BRG-032)";
            var where = RollBrigadeCommand.FormingPlace(state, player.Id, location);
            if (where.Reason != null) return where.Reason;
            var cost = Cost(state, types);
            if (player.Reserve < cost) return "The Sections cost " + cost + " SP and the reserve has " + player.Reserve + " (BRG-034, RES-003)";
            if (!state.Officers.IsAvailable(player.Id, officer)) return "The officer \"" + officer + "\" is not available to " + player.Id + " (BRG-007)";
            return null;
        }

        public void Apply(GameState state, FactionState player, string target)
        {
            var (location, types, officer) = Parse(target);
            var hex = RollBrigadeCommand.FormingPlace(state, player.Id, location).Hex!.Value;
            var sections = types.Select(id => new Section(id, state.SectionTypes!.Get(id).Health)).ToList();
            player.Reserve -= Cost(state, types);
            state.TakeOfficer(player.Id, officer);
            state.AddBrigade(new Brigade(state.TakeBrigadeId(), player.Id, state.BrigadeRules!.NewBrigadeSp, hex, sections, officer));
        }

        private static int Cost(GameState state, string[] types) => types.Sum(id => state.SectionTypes!.Get(id).SpCost);
    }
}
