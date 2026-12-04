using System;
using System.Linq;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The phases of one Faction's turn that CC1 builds (TRN-005). Timers and the undead rot
    /// check are not built yet; their Stories add a phase or a step in the hook below.
    /// </summary>
    public enum TurnPhase
    {
        StartOfTurn = 0,
        Income = 1,
        Draw = 2,
        Actions = 3,
        EndOfTurn = 4,
    }

    /// <summary>
    /// The phase hooks (TRN-005). Each runs once per Faction turn, in order, inside the commands that move the turn on
    /// (see <see cref="GameState"/> and EndTurnCommand). They take the Faction whose turn it is and change the state
    /// directly: they run only inside a command's Apply, so DLV-013 holds.
    /// A later Story adds its rule by adding a call inside the matching method, and nothing else:
    ///   StartOfTurn: resolve captures (TRN-009, CC1-75), then HQ and FOB recovery (MAP-038), then Brigade healing on a friendly HQ or FOB (MAP-039).
    ///   Income: SP to the reserve (CC1-70). Resupply (CC1-74) is a player action, so it is a command in Actions.
    ///   Draw: the active Faction draws P-CRD-02 Cards (CD1-140).
    ///   EndOfTurn: may record capture candidates (TRN-009: ending your own turn on the ST, CC1-75), then upkeep (UPK-008), then desertion (UPK-004); rot is a later Feature.
    /// </summary>
    internal static class TurnPhases
    {
        internal static void StartOfTurn(GameState state, string faction)
        {
            // TRN-009, TRN-005: a capture started at the end of this Faction's last turn completes if its Brigade is still
            // on the ST. It resolves before income (TRN-005), so the new ST pays this turn. Marks are always cleared here.
            foreach (var l in state.Locations)
            {
                if (l.Capturing != faction) continue;
                var starter = l.CapturingBrigade;
                l.Capturing = null;
                l.CapturingBrigade = null;
                // Only the Brigade that started the capture completes it (TRN-009); another Brigade of the Faction does not.
                if (state.Brigades.Any(b => b.Id == starter && b.Faction == faction && b.Position.Equals(l.Position)))
                {
                    // CRD-024 (DEC-130): a sabotaged location captured before its owner's next Income phase stops being paused
                    // the moment it changes owner, so the new owner is paid for it normally. This is the only place an owner changes.
                    if (l.Owner != faction) l.IncomePaused = false;
                    var former = l.Owner;
                    l.Owner = faction;
                    // FOW-022: the Faction it was taken from sees the change, in sight or not. Only this location's record changes.
                    if (former != null && former != faction) state.Factions.Single(x => x.Id == former).Remember(l.Id, l.Owner, l.Type);
                    // BRG-039: a roll made at a location its Faction no longer owns is dropped, so no Faction is stuck with one.
                    foreach (var other in state.Factions)
                        if (other.PendingRoll != null && other.PendingRoll.LocationId == l.Id && other.Id != faction) other.PendingRoll = null;
                }
            }
            // MAP-038, TRN-005: after captures, each HQ and FOB the Faction owns recovers. Only the Faction whose turn begins recovers.
            foreach (var l in state.Locations)
                if (l.Owner == faction) state.BaseRules!.Recover(l);
            // MAP-039, BRG-041, TRN-005: then each Brigade of the Faction on a hex holding its own HQ or FOB heals, using the owners as they are after captures.
            foreach (var b in state.Brigades)
            {
                if (b.Faction != faction) continue;
                if (state.Locations.Any(l => l.Owner == faction && BaseRules.HasHealth(l.Type) && l.Position.Equals(b.Position)))
                    state.BaseRules!.Heal(b, state.SectionTypes!);
            }
        }

        internal static void Income(GameState state, string faction)
        {
            // TRN-001, TRN-005: only the active Faction is paid. SP to the reserve, CP to the player.
            var income = state.IncomeRules!.Calculate(state, faction);
            var f = state.Factions.Single(x => x.Id == faction);
            f.Reserve += income.Sp;
            f.Cp += income.Cp;
            // DEM-009: demo only. Each Faction's first turn (one of the game's first turns, one per Faction) starts on P-DEM-05 SP,
            // in place of its starting reserve plus income. It runs inside the logged command that begins the turn (DLV-013).
            if (state.TurnNumber <= state.Factions.Count && state.IncomeRules.FirstTurnReserve is int reserve) f.Reserve = reserve;
            // CRD-024: Sabotage lasts until its owner's next Income phase, so this phase was the last one it skipped.
            foreach (var l in state.Locations)
                if (l.Owner == faction) l.IncomePaused = false;
        }

        internal static void Draw(GameState state, string faction)
        {
            // CRD-005, P-CRD-02, TRN-005: only the active Faction draws, from the top of its deck into its hand. CRD-014: a full
            // hand still draws (the discard down to 8 is CRD-006, a command). No Card data means no Cards.
            if (state.Cards == null) return;
            DrawCards(state, state.Factions.Single(x => x.Id == faction), state.CardsPerTurn);
        }

        /// <summary>Draws <paramref name="count"/> Cards from the top of the deck into the hand, reshuffling the discard pile when the deck runs out (CRD-015). Shared by the Draw step and Draw 2 (CRD-007).</summary>
        internal static void DrawCards(GameState state, FactionState f, int count)
        {
            for (var n = 0; n < count; n++)
            {
                if (f._deck.Count == 0)
                {
                    // CRD-015: the discard pile is shuffled, from the state's seeded source, to make the new deck.
                    // Assumed (Alex to confirm): with deck and discard both empty, nothing is drawn and the turn goes on.
                    if (f._discard.Count == 0) return;
                    f._deck.AddRange(f._discard);
                    f._discard.Clear();
                    for (var i = f._deck.Count - 1; i > 0; i--)
                    {
                        var j = state.Random.NextInt(i + 1);
                        var t = f._deck[i]; f._deck[i] = f._deck[j]; f._deck[j] = t;
                    }
                }
                f._hand.Add(f._deck[0]);
                f._deck.RemoveAt(0);
            }
        }

        internal static void EndOfTurn(GameState state, string faction)
        {
            // FOW-008: a Recon reveal ends with the turn it lasts to, which is the enemy's next turn.
            state.EndReconReveals(state.TurnNumber);
            // TRN-009: a Brigade that ends its owner's turn on an ST it does not own starts a capture. A capture started
            // this turn is not resolved this turn: it waits for the start of the Faction's next turn. HQs are not STs.
            foreach (var l in state.Locations)
            {
                // MAP-010: an FOB is never captured directly.
                if (l.Type == LocationType.Hq || l.Type == LocationType.Fob || l.Owner == faction) continue;
                // Safeguard only: TRN-020 means no two Brigades share a hex, so at most one is found. If a bug ever allowed two, the lowest id would start the capture, so the choice is the same on every replay.
                var starter = state.Brigades.Where(b => b.Faction == faction && b.Position.Equals(l.Position)).OrderBy(b => b.Id).FirstOrDefault();
                if (starter == null) continue;
                l.Capturing = faction;
                l.CapturingBrigade = starter.Id;
            }
            // UPK-008, TRN-005: after the capture marks, the Faction's Brigades outside its territory pay upkeep from their own SP.
            state.UpkeepRules!.Apply(state, faction);
            // OFF-017: a turn of this Faction has passed, so its wounded officers count down. Before desertion, so an officer wounded below starts the full cooldown.
            state.Officers.EndTurn(faction);
            // UPK-004, UPK-009, UPK-010: then each Brigade of the Faction left at 0 SP suffers desertion.
            state.UpkeepRules.Desert(state, faction);
        }

        /// <summary>Runs the start-of-turn, income and draw phases for <paramref name="faction"/>, then rests in Actions.</summary>
        internal static void BeginTurn(GameState state, string faction)
        {
            Enter(state, TurnPhase.StartOfTurn, faction);
            StartOfTurn(state, faction);
            Enter(state, TurnPhase.Income, faction);
            Income(state, faction);
            Enter(state, TurnPhase.Draw, faction);
            Draw(state, faction);
            Enter(state, TurnPhase.Actions, faction);
        }

        /// <summary>Runs the end-of-turn phase for <paramref name="faction"/>.</summary>
        internal static void FinishTurn(GameState state, string faction)
        {
            Enter(state, TurnPhase.EndOfTurn, faction);
            EndOfTurn(state, faction);
        }

        private static void Enter(GameState state, TurnPhase phase, string faction)
        {
            state.Phase = phase;
            state.PhaseObserver?.Invoke(phase, faction);
        }
    }
}
