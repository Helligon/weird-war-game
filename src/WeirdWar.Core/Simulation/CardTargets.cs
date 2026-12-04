using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>One accepted way to play a Card, with the command to send for it.</summary>
    public sealed class CardTarget
    {
        internal CardTarget(PlayCardCommand command, HexCoord? hex = null, int? brigadeId = null, string? locationId = null,
            IReadOnlyList<HexCoord>? path = null, bool isAttack = false, int? maxAmount = null)
        { Command = command; Hex = hex; BrigadeId = brigadeId; LocationId = locationId; Path = path; IsAttack = isAttack; MaxAmount = maxAmount; }

        public PlayCardCommand Command { get; }
        /// <summary>The hex chosen, or the last hex of a march path. Null when the target is not a hex.</summary>
        public HexCoord? Hex { get; }
        /// <summary>The own Brigade named by the target, if any.</summary>
        public int? BrigadeId { get; }
        /// <summary>The location named by the target, if any.</summary>
        public string? LocationId { get; }
        /// <summary>The hexes of a Forced march, in order (CRD-022); null for other Cards.</summary>
        public IReadOnlyList<HexCoord>? Path { get; }
        /// <summary>True when the march ends in an attack on a seen enemy (TRN-008).</summary>
        public bool IsAttack { get; }
        /// <summary>Resupply only: every amount from 1 to this is accepted; <see cref="Command"/> asks for this much (CRD-021, SUP-028).</summary>
        public int? MaxAmount { get; }
        /// <summary>Resupply only: the play for a chosen amount (CRD-021).</summary>
        public PlayCardCommand WithAmount(int amount) => new PlayCardCommand(Command.Issuer, Command.CardId,
            BrigadeId!.Value.ToString(CultureInfo.InvariantCulture) + " " + amount.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>A Section type that can be chosen, and its SP cost (BRG-034).</summary>
    public sealed class SectionChoice
    {
        internal SectionChoice(string typeId, int spCost) { TypeId = typeId; SpCost = spCost; }
        public string TypeId { get; }
        public int SpCost { get; }
    }

    /// <summary>
    /// The parts of Call In The Big Guns (BRG-032): any combination of one location, an allowed count of Section types whose costs
    /// add up to no more than <see cref="Reserve"/>, and one officer is accepted.
    /// </summary>
    public sealed class BigGunsChoices
    {
        internal BigGunsChoices(string faction, IReadOnlyList<string> locations, IReadOnlyList<SectionChoice> sections,
            IReadOnlyList<int> counts, IReadOnlyList<string> officers, int reserve)
        { _faction = faction; Locations = locations; Sections = sections; Counts = counts; Officers = officers; Reserve = reserve; }

        private readonly string _faction;
        /// <summary>The own HQs and FOBs with a free forming hex (BRG-005, BRG-026), by id.</summary>
        public IReadOnlyList<string> Locations { get; }
        public IReadOnlyList<SectionChoice> Sections { get; }
        /// <summary>The Section counts the reserve can pay for (BRG-035, P-BRG-01).</summary>
        public IReadOnlyList<int> Counts { get; }
        /// <summary>The Generic Officer and the available named officers (BRG-007, OFF-022).</summary>
        public IReadOnlyList<string> Officers { get; }
        public int Reserve { get; }

        public PlayCardCommand Command(string locationId, IEnumerable<string> sectionTypeIds, string officer = Officer.Generic)
            => new PlayCardCommand(_faction, BigGunsCard.CardId, BigGunsCard.Target(locationId, sectionTypeIds, officer));
    }

    /// <summary>What can be done with one Card now. Not playable means there is nothing to choose.</summary>
    public sealed class CardOptions
    {
        internal CardOptions(string cardId, IReadOnlyList<CardTarget> targets, BigGunsChoices? bigGuns = null)
        { CardId = cardId; Targets = targets; BigGuns = bigGuns; }

        public string CardId { get; }
        /// <summary>Every accepted play; a Brigade's march paths are listed shortest first. A Card that takes no target has one, with an empty target. Empty for Call In The Big Guns.</summary>
        public IReadOnlyList<CardTarget> Targets { get; }
        /// <summary>The choices of Call In The Big Guns when it can be played, else null.</summary>
        public BigGunsChoices? BigGuns { get; }
        public bool Playable => Targets.Count > 0 || BigGuns != null;
    }

    /// <summary>A further order a Brigade may give after a halted Forced march (CRD-031).</summary>
    public sealed class MarchOrder
    {
        internal MarchOrder(ForcedMarchContinueCommand command, bool isAttack) { Command = command; IsAttack = isAttack; }
        public ForcedMarchContinueCommand Command { get; }
        public bool IsAttack { get; }
    }

    /// <summary>A Brigade with unspent Forced march hexes and the further orders it may give (CRD-031).</summary>
    public sealed class MarchFollowUp
    {
        internal MarchFollowUp(int brigadeId, int hexesLeft, IReadOnlyList<MarchOrder> orders) { BrigadeId = brigadeId; HexesLeft = hexesLeft; Orders = orders; }
        public int BrigadeId { get; }
        public int HexesLeft { get; }
        /// <summary>Every accepted further order, shortest path first.</summary>
        public IReadOnlyList<MarchOrder> Orders { get; }
    }

    /// <summary>The Faction's waiting Random small Brigade draw (BRG-042, BRG-043) and what can be done with it now.</summary>
    public sealed class CardRoll
    {
        internal CardRoll(string cardId, IReadOnlyList<SectionChoice> sections, int rerollCp, bool canReroll, IReadOnlyList<string> locations, IReadOnlyList<string> officers, string? refusalLocation)
        { RefusalLocation = refusalLocation; CardId = cardId; Sections = sections; RerollCp = rerollCp; CanReroll = canReroll; Locations = locations; Officers = officers; }
        /// <summary>The Card that made the draw, which stays in the hand until the confirm (BRG-043).</summary>
        public string CardId { get; }
        /// <summary>The rolled Sections, in roll order, so an index here is the index to hold (BRG-037).</summary>
        public IReadOnlyList<SectionChoice> Sections { get; }
        /// <summary>The SP a confirm takes from the reserve (BRG-008, BRG-034).</summary>
        public int SpCost => Sections.Sum(s => s.SpCost);
        /// <summary>The CP the next re-roll costs (BRG-003).</summary>
        public int RerollCp { get; }
        public bool CanReroll { get; }
        /// <summary>The HQs and FOBs the Brigade can be confirmed at now (BRG-008); empty if it cannot be confirmed.</summary>
        public IReadOnlyList<string> Locations { get; }
        /// <summary>Where to send a confirm when <see cref="Locations"/> is empty, so that its refusal says why (SCR-012).</summary>
        public string? RefusalLocation { get; }
        /// <summary>The officers a confirm accepts (BRG-007); empty if it cannot be confirmed.</summary>
        public IReadOnlyList<string> Officers { get; }
    }

    /// <summary>
    /// The valid targets and follow-ups of the Cards (SCR-006, SCR-001). Candidates come only from the Faction's own pieces and the
    /// hexes it can see (FOW-003, CRD-032), except Recon, which reveals any map hex (FOW-005). Each is judged by the turn checks and
    /// the command's own validation, so the rules live in one place. Queries: they change nothing and draw nothing (DLV-013, TEC-008).
    /// </summary>
    public static class CardTargets
    {
        public static CardOptions Of(GameState state, string faction, string cardId)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var player = state.Factions.FirstOrDefault(f => f.Id == faction);
            if (state.Map == null || player == null || !player.Hand.Contains(cardId))
                return new CardOptions(cardId, new List<CardTarget>());
            if (cardId == BigGunsCard.CardId) return new CardOptions(cardId, new List<CardTarget>(), BigGuns(state, player));
            return new CardOptions(cardId, Candidates(state, player, cardId).Where(t => Accepts(state, t.Command)).ToList());
        }

        /// <summary>Why a Card in hand cannot be played now (SCR-006, SCR-012), or null if it can.</summary>
        public static string? Refusal(GameState state, string faction, string cardId)
        {
            if (Of(state, faction, cardId).Playable) return null;
            var play = new PlayCardCommand(faction, cardId);
            var turn = state.CheckTurn(play);
            if (turn != null) return turn;
            var player = state.Factions.FirstOrDefault(f => f.Id == faction);
            // The command's own reason says what is wrong, unless it would only be that no target was named.
            if (player == null || state.Cards == null || !state.Cards.TryGet(cardId, out var card)
                || !player.Hand.Contains(cardId) || player.Cp < card.CpCost || TakesNoTarget(state, player, cardId))
                return play.Validate(state);
            if (cardId == BigGunsCard.CardId && BigGunsRefusal(state, player) is string why) return why;
            return card.Name + " has no valid target now";
        }

        // The own HQ or FOB to ask a refusal of when none accepts: one with a free forming hex first, so that a full one
        // does not hide the real reason (SCR-012).
        private static string? RefusalLocation(GameState state, string faction) =>
            state.Locations.Where(l => l.Owner == faction && (l.Type == LocationType.Hq || l.Type == LocationType.Fob))
                .Select(l => l.Id).OrderBy(id => RollBrigadeCommand.FormingPlace(state, faction, id).Reason == null ? 0 : 1)
                .ThenBy(id => id, StringComparer.Ordinal).FirstOrDefault();

        // The command's reason for the cheapest Brigade at an HQ or FOB: too little SP, or no free hex.
        private static string? BigGunsRefusal(GameState state, FactionState player)
        {
            var at = RefusalLocation(state, player.Id);
            var cheapest = state.SectionTypes?.All.OrderBy(t => t.SpCost).FirstOrDefault();
            if (at == null || cheapest == null || state.BrigadeRules == null) return null;
            return new PlayCardCommand(player.Id, BigGunsCard.CardId, BigGunsCard.Target(at,
                Enumerable.Repeat(cheapest.Id, state.BrigadeRules.MinFormedSections), Officer.Generic)).Validate(state);
        }

        /// <summary>
        /// The Section types Call In The Big Guns accepts next, after those picked, in a Brigade of <paramref name="count"/>
        /// Sections: with each, the rest can still be paid for (BRG-032, BRG-034). Empty once the count is picked.
        /// </summary>
        public static IReadOnlyList<string> BigGunsNext(GameState state, string faction, int count, IReadOnlyList<string> picked)
        {
            if (picked == null) throw new ArgumentNullException(nameof(picked));
            var choices = Of(state, faction, BigGunsCard.CardId).BigGuns;
            if (choices == null || !choices.Counts.Contains(count) || picked.Count >= count) return new List<string>();
            var cheapest = choices.Sections.OrderBy(s => s.SpCost).First().TypeId;
            return choices.Sections.Select(s => s.TypeId)
                .Where(id => Accepts(state, choices.Command(choices.Locations[0],
                    picked.Append(id).Concat(Enumerable.Repeat(cheapest, count - picked.Count - 1)))))
                .ToList();
        }

        // Such a Card's one candidate names nothing. Call In The Big Guns has its own choices instead of candidates.
        private static bool TakesNoTarget(GameState state, FactionState player, string cardId) =>
            cardId != BigGunsCard.CardId && Candidates(state, player, cardId).Any(t => t.Command.Target.Length == 0);

        private static IEnumerable<CardTarget> Candidates(GameState state, FactionState player, string cardId)
        {
            PlayCardCommand Play(string target) => new PlayCardCommand(player.Id, cardId, target);
            var own = state.Brigades.Where(b => b.Faction == player.Id).OrderBy(b => b.Id).ToList();
            var visible = new HashSet<HexCoord>(state.FogOfWar!.VisibleHexes(state, player.Id));
            CardTarget OnBrigade(Brigade b) => new CardTarget(Play(Text(b.Id)), brigadeId: b.Id);
            CardTarget OnLocation(LocationState l) => new CardTarget(Play(l.Id), locationId: l.Id);
            var ownLocations = state.Locations.Where(l => l.Owner == player.Id).OrderBy(l => l.Id, StringComparer.Ordinal);

            switch (cardId)
            {
                case ExtraSectionCard.CardId:
                case HealBrigadeCard.CardId:
                case RousingSpeechCard.CardId:
                    return own.Select(OnBrigade);
                case ContinuousShellingCard.CardId:
                    return ownLocations.Select(OnLocation).Concat(own.Select(OnBrigade));
                case RepairCard.HastyRepairsId:
                case RepairCard.FortifiedPositionId:
                    return ownLocations.Select(OnLocation);
                case SabotageCard.CardId:
                    return state.Locations.Where(l => visible.Contains(l.Position)).OrderBy(l => l.Id, StringComparer.Ordinal).Select(OnLocation);
                case ResupplyCard.CardId:
                    return own.Select(b => (b.Id, Max: Math.Min(state.Supply!.CapacityOf(b) - b.SP, player.Reserve)))
                        .Where(x => x.Max > 0)
                        .Select(x => new CardTarget(Play(Text(x.Id) + " " + Text(x.Max)), brigadeId: x.Id, maxAmount: x.Max));
                case ReconCard.CardId:
                    return Sorted(from c in Enumerable.Range(0, state.Map!.Width)
                                  from r in Enumerable.Range(0, state.Map.Height)
                                  select HexCoord.FromOffset(c, r))
                        .Select(h => new CardTarget(Play(Text(h)), hex: h));
                case DigInCard.CardId:
                    return Sorted(own.Select(b => b.Position).Distinct()).Select(h => new CardTarget(Play(Text(h)), hex: h));
                case BridgelayerCard.CardId:
                case FieldDepotCard.CardId:
                case NewFobCard.CardId:
                    // CRD-032: only seen hexes. One target per hex: the first own Brigade on or next to it that is accepted.
                    var near = from b in own
                               from h in b.Position.Neighbours().Append(b.Position)
                               where visible.Contains(h)
                               select new CardTarget(Play(Text(b.Id) + " " + Text(h)), hex: h, brigadeId: b.Id);
                    return near.Where(t => Accepts(state, t.Command)).GroupBy(t => t.Hex!.Value)
                        .OrderBy(g => g.Key.Q).ThenBy(g => g.Key.R).Select(g => g.First());
                case ForcedMarchCard.CardId:
                    return from b in own
                           from path in Paths(state, b.Position, state.ForcedMarchHexes)
                           select new CardTarget(Play(Text(b.Id) + " " + string.Join(" ", path.Select(Text))), hex: path[path.Length - 1],
                               brigadeId: b.Id, path: Array.AsReadOnly(path), isAttack: IsAttack(state, b, path));
                default:
                    return new[] { new CardTarget(Play("")) };
            }
        }

        /// <summary>The Brigades with unspent Forced march hexes and at least one further order (CRD-031).</summary>
        public static IReadOnlyList<MarchFollowUp> ForcedMarch(GameState state, string faction)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var found = new List<MarchFollowUp>();
            foreach (var b in state.Brigades.Where(b => b.Faction == faction).OrderBy(b => b.Id))
            {
                var left = b.MarchHexesLeftIn(state.TurnNumber);
                if (left == 0) continue;
                var orders = Paths(state, b.Position, left)
                    .Select(p => new MarchOrder(new ForcedMarchContinueCommand(faction, b.Id, p), IsAttack(state, b, p)))
                    .Where(o => Accepts(state, o.Command))
                    .ToList();
                if (orders.Count > 0) found.Add(new MarchFollowUp(b.Id, left, orders));
            }
            return found;
        }

        /// <summary>The Faction's waiting Card draw, or null if it has none (BRG-042, BRG-043).</summary>
        public static CardRoll? PendingRoll(GameState state, string faction)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var roll = state.Factions.FirstOrDefault(f => f.Id == faction)?.PendingRoll;
            if (roll?.CardId == null) return null;
            var own = state.Locations.Where(l => l.Owner == faction).Select(l => l.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();
            var officers = new[] { Officer.Generic }.Concat(state.Officers.Available(faction)).ToList();
            var locations = own.Where(l => Accepts(state, new ConfirmBrigadeCommand(faction, Officer.Generic, l))).ToList();
            return new CardRoll(
                roll.CardId,
                roll.SectionTypeIds.Select(id => new SectionChoice(id, state.SectionTypes!.Get(id).SpCost)).ToList(),
                state.BrigadeRules!.RerollCp(roll.RerollCount),
                Accepts(state, new RerollBrigadeCommand(faction)),
                locations,
                locations.Count == 0 ? new List<string>() : officers.Where(o => Accepts(state, new ConfirmBrigadeCommand(faction, o, locations[0]))).ToList(),
                RefusalLocation(state, faction));
        }

        private static BigGunsChoices? BigGuns(GameState state, FactionState player)
        {
            if (state.BrigadeRules == null || state.SectionTypes == null) return null;
            var all = state.SectionTypes.All.Select(t => new SectionChoice(t.Id, t.SpCost)).ToList();
            if (all.Count == 0) return null;
            var cheapest = all.OrderBy(s => s.SpCost).First();
            var min = state.BrigadeRules.MinFormedSections;
            bool Plays(string location, IEnumerable<string> types, string officer)
                => Accepts(state, new PlayCardCommand(player.Id, BigGunsCard.CardId, BigGunsCard.Target(location, types, officer)));
            var fewest = Enumerable.Repeat(cheapest.TypeId, min).ToList();
            var locations = state.Locations.Where(l => l.Owner == player.Id).Select(l => l.Id).OrderBy(id => id, StringComparer.Ordinal)
                .Where(l => Plays(l, fewest, Officer.Generic)).ToList();
            if (locations.Count == 0) return null;
            var at = locations[0];
            return new BigGunsChoices(player.Id, locations,
                all.Where(s => Plays(at, fewest.Skip(1).Append(s.TypeId), Officer.Generic)).ToList(),
                Enumerable.Range(min, state.BrigadeRules.MaxSections - min + 1)
                    .Where(n => Plays(at, Enumerable.Repeat(cheapest.TypeId, n), Officer.Generic)).ToList(),
                new[] { Officer.Generic }.Concat(state.Officers.Available(player.Id)).Where(o => Plays(at, fewest, o)).ToList(),
                player.Reserve);
        }

        // Every chain of adjacent on-map hexes of 1 to `most` hexes; the command judges each. A refused path is still extended,
        // as a march may pass a friendly Brigade it may not end on (TRN-020).
        private static IEnumerable<HexCoord[]> Paths(GameState state, HexCoord start, int most)
        {
            var frontier = new List<HexCoord[]> { new HexCoord[0] };
            for (var length = 1; length <= most; length++)
            {
                frontier = (from path in frontier
                            from hex in (path.Length == 0 ? start : path[path.Length - 1]).Neighbours()
                            where state.Map!.Contains(hex) && state.TerrainCostFactor(hex) != null
                            select path.Append(hex).ToArray()).ToList();
                foreach (var path in frontier) yield return path;
            }
        }

        // Only a seen enemy makes an attack, so an unseen one tells nothing (CRD-031, TRN-041).
        private static bool IsAttack(GameState state, Brigade mover, HexCoord[] path)
        {
            var last = path[path.Length - 1];
            return state.Brigades.Any(b => b.Faction != mover.Faction && b.Position == last) && !state.IsHidden(mover.Faction, last);
        }

        private static IEnumerable<HexCoord> Sorted(IEnumerable<HexCoord> hexes) => hexes.OrderBy(h => h.Q).ThenBy(h => h.R);

        private static string Text(int n) => n.ToString(CultureInfo.InvariantCulture);

        private static string Text(HexCoord hex)
        {
            var (c, r) = hex.ToOffset();
            return Text(c) + "," + Text(r);
        }

        private static bool Accepts(GameState state, ICommand command) => (state.CheckTurn(command) ?? command.Validate(state)) == null;
    }
}
