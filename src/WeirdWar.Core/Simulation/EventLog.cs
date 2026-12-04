using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>What an event log entry is about, as the side whose log it is may know it (SCR-013).</summary>
    public enum EventAction
    {
        /// <summary>The side's own command.</summary>
        Own,
        /// <summary>Something changed on this side during another side's command, with nothing said about that command.</summary>
        Other,
        EnemyShelling,
        EnemyBaseAttack,
        EnemySabotage,
        EnemyAttack,
    }

    public enum EventResultKind
    {
        BrigadeFormed, BrigadeLost, BrigadeMoved, SpChanged, MoraleChanged,
        SectionAdded, SectionRemoved, SectionHealthChanged,
        LocationGained, LocationLost, BaseHealthChanged, IncomeSabotaged,
        ReserveChanged, CpChanged,
        BattleStarted, BattleWon, BattleLost, BattleDrawn,
        /// <summary>The side's own defender retreated, ending the battle unfought (BIN-005).</summary>
        Retreated,
        /// <summary>The enemy retreated from the side's attack (BIN-016).</summary>
        EnemyRetreated,
    }

    /// <summary>One of the side's own Brigades as it was named at the time, so a lost one can still be named (SCR-020).</summary>
    public sealed class EventBrigade
    {
        internal EventBrigade(int id, int number, BrigadeTitle title) { Id = id; Number = number; Title = title; }
        public int Id { get; }
        public int Number { get; }
        public BrigadeTitle Title { get; }
    }

    /// <summary>One change to the side's own Brigades, locations or stores.</summary>
    public sealed class EventResult
    {
        internal EventResult(EventResultKind kind) { Kind = kind; }
        public EventResultKind Kind { get; }
        public EventBrigade? Brigade { get; internal set; }
        public string? SectionTypeId { get; internal set; }
        public string? LocationId { get; internal set; }
        public HexCoord? From { get; internal set; }
        public HexCoord? To { get; internal set; }
        /// <summary>The signed change, for the "Changed" kinds; otherwise 0.</summary>
        public int Amount { get; internal set; }
    }

    /// <summary>
    /// One entry of a side's event log (SCR-013). It names only that side's own things, plus what the player chose (a target hex or
    /// location) and, for an enemy action, what of this side it was aimed at. It never holds the command object, an enemy Brigade or
    /// where an enemy action came from (FOW-001).
    /// </summary>
    public sealed class EventEntry
    {
        internal EventEntry(int turn, EventAction action, IReadOnlyList<EventResult> results) { Turn = turn; Action = action; Results = results; }
        public int Turn { get; }
        public EventAction Action { get; }
        public IReadOnlyList<EventResult> Results { get; }
        /// <summary>The command's <see cref="ICommand.Type"/>; only for <see cref="EventAction.Own"/>.</summary>
        public string? CommandType { get; internal set; }
        public string? CardId { get; internal set; }
        /// <summary>The name of the Card the side itself played.</summary>
        public string? CardName { get; internal set; }
        /// <summary>The own Brigade that was ordered to move or bombard, or that a base attack was aimed at.</summary>
        public EventBrigade? Brigade { get; internal set; }
        public string? LocationId { get; internal set; }
        /// <summary>The bombarded hex.</summary>
        public HexCoord? Hex { get; internal set; }
    }

    /// <summary>
    /// Derives the entries of one accepted command by comparing each side's own things before and after it. Not part of the state and
    /// not saved or hashed: replaying the command log makes the same entries (TEC-008). Reads only; no random draw.
    /// </summary>
    internal sealed class EventRecorder
    {
        private sealed class BrigadeBefore
        {
            public EventBrigade Name = null!;
            public Brigade Brigade = null!;
            public HexCoord Position;
            public int SP, Morale;
            public List<(Section Section, int Health)> Sections = null!;
        }

        private sealed class SideBefore
        {
            public string Faction = "";
            public int Reserve, Cp;
            public List<BrigadeBefore> Brigades = null!;
            public Dictionary<string, (int Health, bool Paused)> Locations = null!;
        }

        private readonly GameState _state;
        private readonly int _turn;
        private readonly List<SideBefore> _sides;
        private readonly List<PendingBattle> _battles;

        public EventRecorder(GameState state)
        {
            _state = state;
            _turn = state.TurnNumber;
            _battles = state.Battles.ToList();
            _sides = state.Factions.Select(f => new SideBefore
            {
                Faction = f.Id,
                Reserve = f.Reserve,
                Cp = f.Cp,
                Brigades = state.Brigades.Where(b => b.Faction == f.Id).Select(b => new BrigadeBefore
                {
                    Name = Name(b),
                    Brigade = b,
                    Position = b.Position,
                    SP = b.SP,
                    Morale = state.MoraleOf(b),
                    Sections = b.Sections.Select(s => (s, s.Health)).ToList(),
                }).ToList(),
                Locations = state.Locations.Where(l => l.Owner == f.Id).ToDictionary(l => l.Id, l => (l.Health, l.IncomePaused)),
            }).ToList();
        }

        private EventBrigade Name(Brigade b) => new EventBrigade(b.Id, b.Number, _state.BrigadeTitles!.TitleOf(b));

        /// <summary>Called after the command has been applied. Gives the new entries by Faction.</summary>
        public IEnumerable<(string Faction, EventEntry Entry)> Entries(ICommand command)
        {
            foreach (var side in _sides)
            {
                var results = Results(side, command);
                var entry = side.Faction == command.Issuer ? Own(side, command, results) : FromOthers(side, command, results);
                if (entry != null) yield return (side.Faction, entry);
            }
        }

        private EventEntry Own(SideBefore side, ICommand command, List<EventResult> results)
        {
            var entry = new EventEntry(_turn, EventAction.Own, results) { CommandType = command.Type };
            int? brigade = null;
            switch (command)
            {
                case MoveBrigadeCommand c: brigade = c.BrigadeId; break;
                case ForcedMarchContinueCommand c: brigade = c.BrigadeId; break;
                case PlayCardCommand c:
                    entry.CardId = c.CardId;
                    if (_state.Cards != null && _state.Cards.TryGet(c.CardId, out var card)) entry.CardName = card.Name;
                    break;
                case BaseAttackCommand c: entry.LocationId = c.LocationId; break;
                case UpgradeFobCommand c: entry.LocationId = c.LocationId; break;
                case BombardCommand c:
                    brigade = c.BrigadeId;
                    entry.LocationId = c.BrigadeId == null ? c.LocationId : null;
                    entry.Hex = c.Target;
                    break;
            }
            entry.Brigade = side.Brigades.FirstOrDefault(b => b.Name.Id == brigade)?.Name;
            return entry;
        }

        // SCR-013 (DEC-154): what another side did to this one. Null when it did nothing to it.
        private EventEntry? FromOthers(SideBefore side, ICommand command, List<EventResult> results)
        {
            switch (command)
            {
                case BombardCommand c when side.Brigades.Any(b => b.Position.Equals(c.Target))
                    || _state.Locations.Any(l => l.Position.Equals(c.Target) && side.Locations.ContainsKey(l.Id)):
                    return new EventEntry(_turn, EventAction.EnemyShelling, results) { Hex = c.Target };
                case BaseAttackCommand c:
                    var target = side.Brigades.FirstOrDefault(b => b.Name.Id == c.BrigadeId);
                    if (target != null) return new EventEntry(_turn, EventAction.EnemyBaseAttack, results) { Brigade = target.Name };
                    break;
                case PlayCardCommand c when c.CardId == SabotageCard.CardId && side.Locations.ContainsKey(c.Target):
                    return new EventEntry(_turn, EventAction.EnemySabotage, results) { LocationId = c.Target };
            }
            if (results.Count == 0) return null;
            var attacked = results.Any(r => r.Kind == EventResultKind.BattleStarted);
            return new EventEntry(_turn, attacked ? EventAction.EnemyAttack : EventAction.Other, results);
        }

        private List<EventResult> Results(SideBefore side, ICommand command)
        {
            var results = new List<EventResult>();
            EventResult Add(EventResultKind kind, EventBrigade? brigade = null, int amount = 0, string? location = null)
            {
                var r = new EventResult(kind) { Brigade = brigade, Amount = amount, LocationId = location };
                results.Add(r);
                return r;
            }

            // Both sides of a battle know of it and its outcome (FOW-016).
            foreach (var battle in _state.Battles.Where(a => _battles.All(b => b.AttackerId != a.AttackerId)))
                foreach (var b in _state.Brigades.Where(b => b.Faction == side.Faction && (b.Id == battle.AttackerId || b.Id == battle.DefenderId)))
                    Add(EventResultKind.BattleStarted, Name(b));
            var settled = command is BattleResultCommand result ? (result.AttackerBrigadeId, result.Outcome)
                : command is AutoResolveCommand ? (_state.LastAutoResolve!.AttackerBrigadeId, _state.LastAutoResolve.Outcome)
                : ((int AttackerId, BattleOutcome Outcome)?)null;
            if (settled is { } end)
                foreach (var battle in _battles.Where(b => b.AttackerId == end.Item1))
                    foreach (var b in side.Brigades.Where(b => battle.Involves(b.Name.Id)))
                    {
                        var attacking = b.Name.Id == battle.AttackerId || b.Name.Id == battle.AttackerReinforcementId;
                        Add(end.Item2 == BattleOutcome.Draw ? EventResultKind.BattleDrawn
                            : attacking == (end.Item2 == BattleOutcome.AttackerWins) ? EventResultKind.BattleWon : EventResultKind.BattleLost, b.Name);
                    }

            // A retreat ends the battle with no result command, so it is said here (BIN-005, BIN-016).
            if (command is RetreatCommand retreat)
                foreach (var battle in _battles.Where(b => b.AttackerId == retreat.AttackerBrigadeId))
                    foreach (var b in side.Brigades.Where(b => b.Name.Id == battle.AttackerId || b.Name.Id == battle.DefenderId))
                        Add(b.Name.Id == battle.DefenderId ? EventResultKind.Retreated : EventResultKind.EnemyRetreated, b.Name);

            var now = _state.Brigades.Where(b => b.Faction == side.Faction).ToList();
            foreach (var b in now.Where(n => side.Brigades.All(o => o.Name.Id != n.Id)))
                Add(EventResultKind.BrigadeFormed, Name(b));
            foreach (var old in side.Brigades)
            {
                var b = old.Brigade;
                var gone = !now.Contains(b);
                if (!gone && !b.Position.Equals(old.Position))
                {
                    var moved = Add(EventResultKind.BrigadeMoved, old.Name);
                    moved.From = old.Position;
                    moved.To = b.Position;
                }
                if (b.SP != old.SP) Add(EventResultKind.SpChanged, old.Name, b.SP - old.SP);
                var morale = _state.MoraleOf(b);
                if (!gone && morale != old.Morale) Add(EventResultKind.MoraleChanged, old.Name, morale - old.Morale);
                foreach (var (section, health) in old.Sections)
                {
                    if (!b.Sections.Contains(section)) Add(EventResultKind.SectionRemoved, old.Name).SectionTypeId = section.TypeId;
                    else if (section.Health != health) Add(EventResultKind.SectionHealthChanged, old.Name, section.Health - health).SectionTypeId = section.TypeId;
                }
                foreach (var section in b.Sections.Where(s => old.Sections.All(o => o.Section != s)))
                    Add(EventResultKind.SectionAdded, old.Name).SectionTypeId = section.TypeId;
                if (gone) Add(EventResultKind.BrigadeLost, old.Name);
            }

            foreach (var l in _state.Locations)
            {
                var had = side.Locations.TryGetValue(l.Id, out var old);
                if (l.Owner != side.Faction)
                {
                    if (had) Add(EventResultKind.LocationLost, location: l.Id); // FOW-022
                    continue;
                }
                if (!had) { Add(EventResultKind.LocationGained, location: l.Id); continue; }
                if (l.Health != old.Health) Add(EventResultKind.BaseHealthChanged, amount: l.Health - old.Health, location: l.Id);
                if (l.IncomePaused && !old.Paused) Add(EventResultKind.IncomeSabotaged, location: l.Id);
            }

            var f = _state.Factions.Single(x => x.Id == side.Faction);
            if (f.Reserve != side.Reserve) Add(EventResultKind.ReserveChanged, amount: f.Reserve - side.Reserve);
            if (f.Cp != side.Cp) Add(EventResultKind.CpChanged, amount: f.Cp - side.Cp);
            return results;
        }
    }
}
