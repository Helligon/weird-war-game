using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>
    /// The words of a side's event log (SCR-013). Everything named comes from the entry, which holds only that side's own
    /// things, and from its own view, so nothing fog hides can be said (FOW-001).
    /// </summary>
    public static class LogText
    {
        /// <summary>The log as the panel shows it, newest entry first, each line within the width.</summary>
        public static IReadOnlyList<string> Lines(FactionView view, int maxWidth, int textSize) =>
            view.Events.Reverse()
                .SelectMany(e => For(e, view))
                .SelectMany(line => TextWrap.Lines(line, maxWidth, textSize))
                .ToList();

        /// <summary>One entry: what was done, if there is anything to say of it, then what came of it.</summary>
        public static IEnumerable<string> For(EventEntry entry, FactionView view)
        {
            var heading = Heading(entry, view);
            if (heading != null) yield return heading;
            foreach (var result in entry.Results) yield return Result(result, view);
        }

        private static string? Heading(EventEntry entry, FactionView view) => entry.Action switch
        {
            EventAction.Own => Own(entry, view),
            EventAction.EnemyShelling => "THE ENEMY SHELLED YOU",
            EventAction.EnemyBaseAttack => "AN ENEMY BASE FIRED ON " + Name(entry.Brigade),
            EventAction.EnemySabotage => "THE ENEMY SABOTAGED YOUR " + Place(entry.LocationId, view),
            EventAction.EnemyAttack => "THE ENEMY ATTACKED YOU",
            // Another side's command: only what changed here is said.
            _ => null,
        };

        private static string? Own(EventEntry entry, FactionView view)
        {
            switch (entry.CommandType)
            {
                case EndTurnCommand.TypeName: return "YOU ENDED YOUR TURN";
                case DiscardCommand.TypeName: return "YOU DISCARDED A CARD";
                case MoveBrigadeCommand.TypeName:
                case ForcedMarchContinueCommand.TypeName:
                    // The move's own result says it; only a move that got nowhere needs words.
                    return entry.Results.Any(r => r.Kind == EventResultKind.BrigadeMoved) ? null : Name(entry.Brigade) + " DID NOT MOVE";
                case BombardCommand.TypeName:
                    return (entry.Brigade != null ? Name(entry.Brigade) : Place(entry.LocationId, view)) + " BOMBARDED";
                case BaseAttackCommand.TypeName: return "YOUR " + Place(entry.LocationId, view) + " ATTACKED";
                case PlayCardCommand.TypeName: return "YOU PLAYED " + (entry.CardName?.ToUpperInvariant() ?? "A CARD");
                // Any other command, the demo's setup among them: its results say what happened.
                default: return null;
            }
        }

        private static string Result(EventResult r, FactionView view) => r.Kind switch
        {
            EventResultKind.BrigadeFormed => Name(r.Brigade) + " FORMED",
            EventResultKind.BrigadeLost => Name(r.Brigade) + " WAS LOST",
            EventResultKind.BrigadeMoved => Name(r.Brigade) + " MOVED",
            EventResultKind.SpChanged => Name(r.Brigade) + " SP " + Signed(r.Amount),
            EventResultKind.MoraleChanged => Name(r.Brigade) + " MORALE " + Signed(r.Amount),
            EventResultKind.SectionAdded => Name(r.Brigade) + " GAINED " + Section(r),
            EventResultKind.SectionRemoved => Name(r.Brigade) + " LOST " + Section(r),
            EventResultKind.SectionHealthChanged => Name(r.Brigade) + " " + Section(r) + " HEALTH " + Signed(r.Amount),
            EventResultKind.LocationGained => "YOU TOOK " + APlace(r.LocationId, view),
            EventResultKind.LocationLost => "YOU LOST " + APlace(r.LocationId, view),
            EventResultKind.BaseHealthChanged => Place(r.LocationId, view) + " HEALTH " + Signed(r.Amount),
            EventResultKind.IncomeSabotaged => Place(r.LocationId, view) + " INCOME PAUSED",
            EventResultKind.ReserveChanged => "RESERVE SP " + Signed(r.Amount),
            EventResultKind.CpChanged => "CP " + Signed(r.Amount),
            EventResultKind.BattleStarted => Name(r.Brigade) + " IS IN A BATTLE",
            EventResultKind.BattleWon => Name(r.Brigade) + " WON THE BATTLE",
            EventResultKind.BattleLost => Name(r.Brigade) + " LOST THE BATTLE",
            EventResultKind.BattleDrawn => Name(r.Brigade) + " DREW THE BATTLE",
            EventResultKind.Retreated => Name(r.Brigade) + " RETREATED",
            EventResultKind.EnemyRetreated => "THE ENEMY RETREATED FROM " + Name(r.Brigade),
            _ => throw new System.ArgumentOutOfRangeException(nameof(r)),
        };

        private static string Name(EventBrigade? b) => b == null ? "A BRIGADE" : ScreenText.Label(b.Number, b.Title);

        private static string Section(EventResult r) => (r.SectionTypeId ?? "section").Replace('-', ' ').ToUpperInvariant();

        private static string Signed(int amount) =>
            (amount > 0 ? "+" : "") + amount.ToString(CultureInfo.InvariantCulture);

        /// <summary>A location as a sentence names it; the map's short names are for flags only.</summary>
        private static string Place(string? locationId, FactionView view) =>
            PlaceOf(view.Locations.FirstOrDefault(l => l.Id == locationId)?.Type);

        internal static string PlaceOf(LocationType? type) =>
            type switch
            {
                null => "LOCATION",
                LocationType.Hq => "HQ",
                LocationType.Fob => "FOB",
                LocationType.Supply => "SUPPLY TERRITORY",
                LocationType.Command => "COMMAND TERRITORY",
                LocationType.Major => "MAJOR TERRITORY",
                _ => throw new System.ArgumentOutOfRangeException(nameof(type)),
            };

        // "AN HQ" and "AN FOB", as the letters are said.
        private static string APlace(string? locationId, FactionView view)
        {
            var place = Place(locationId, view);
            return (place == "HQ" || place == "FOB" ? "AN " : "A ") + place;
        }
    }
}
