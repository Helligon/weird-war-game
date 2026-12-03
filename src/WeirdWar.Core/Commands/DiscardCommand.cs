using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>
    /// Discards one chosen Card from the issuer's hand to its discard pile (CRD-006, CRD-020). It is only legal while the hand holds
    /// more than the limit (P-CRD-03): the owner picks the Cards, one command each, until the hand is back at the limit. While the
    /// hand is over the limit, <see cref="GameState"/> rejects every other command (CRD-020),
    /// except the answers to a battle (interim, BT1-321). A discard is itself rejected while a battle is unsettled (BIN-014). Assumed (Alex to confirm): a hand at or
    /// under the limit has nothing to discard, so a discard then is rejected.
    /// </summary>
    public sealed class DiscardCommand : ICommand, IEquatable<DiscardCommand>
    {
        public const string TypeName = "discard";

        public DiscardCommand(string? faction, string cardId)
        {
            Issuer = faction ?? "";
            CardId = cardId ?? "";
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => TurnPhase.Actions;
        public string CardId { get; }

        public string? Validate(GameState state)
        {
            if (state.Map == null || state.Cards == null) return "There is no campaign with Cards to discard in";
            var faction = state.Factions.Single(f => f.Id == Issuer);
            if (faction._hand.Count <= state.HandLimit) return Issuer + " holds " + faction._hand.Count + " Cards, within the limit of " + state.HandLimit + "; nothing to discard (CRD-006)";
            if (!faction._hand.Contains(CardId)) return Issuer + " has no " + CardId + " Card in hand";
            return null;
        }

        public void Apply(GameState state)
        {
            var faction = state.Factions.Single(f => f.Id == Issuer);
            faction._hand.Remove(CardId);
            faction._discard.Add(CardId);
            // BRG-043: discarding the Card drops its draw. Interim: while another copy is still held, the draw stays.
            if (faction.PendingRoll?.CardId == CardId && !faction._hand.Contains(CardId)) faction.PendingRoll = null;
        }

        public Dictionary<string, object?> ToJson() => CommandRegistry.WithIssuer(new Dictionary<string, object?> { ["card"] = CardId }, Issuer);

        public static DiscardCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            if (!json.TryGetValue("card", out var v) || !(v is string card)) throw new JsonException("Field 'card' must be a string");
            return new DiscardCommand(CommandRegistry.OptionalIssuer(json), card);
        }

        public bool Equals(DiscardCommand? other) => other != null && other.Issuer == Issuer && other.CardId == CardId;
        public override bool Equals(object? obj) => Equals(obj as DiscardCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, CardId);
    }
}
