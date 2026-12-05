using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Battle
{
    /// <summary>
    /// What a battle starts from, as immutable plain data: two sides and their Brigades. The same setup, seed and log
    /// replay the same battle (MUL-015).
    /// <para>Side order carries the roles: the first side is the attacker and the second the defender. Generated maps give
    /// the second side the defences (BMP-008).</para>
    /// </summary>
    public sealed class BattleSetup
    {
        /// <param name="first">The attacker.</param>
        /// <param name="second">The defender: the defences of a generated map are on its half (BMP-008).</param>
        public BattleSetup(SideSetup first, SideSetup second, BattleMap map)
        {
            Map = map ?? throw new ArgumentNullException(nameof(map));
            Sides = Array.AsReadOnly(new[]
            {
                first ?? throw new ArgumentNullException(nameof(first)),
                second ?? throw new ArgumentNullException(nameof(second)),
            });
            if (!Sides.SelectMany(s => s.Brigades).All(b => map.Contains(b.Officer.Position) && b.Sections.All(s => map.Contains(s.Position))))
                throw new ArgumentException("Every Section and Officer must start on the map.");
            for (var i = 0; i < Sides.Count; i++)
                if (map.DeploymentZone(i) is DeploymentZone zone && !Sides[i].Brigades.All(b =>
                        zone.Contains(b.Officer.Position) && b.Sections.All(s => zone.Contains(s.Position))))
                    throw new ArgumentException("Every Section and Officer must start in its side's deployment zone (DEP-001).");
            // DEP-006: a reinforcement appears on a map edge.
            foreach (var late in Sides.Select(s => s.Reinforcement).OfType<BrigadeSetup>())
                if (!late.Sections.Select(s => s.Position).Append(late.Officer.Position).All(map.IsOnEdge))
                    throw new ArgumentException("A reinforcement must arrive on a map edge (DEP-006).");
        }

        public IReadOnlyList<SideSetup> Sides { get; }
        public BattleMap Map { get; }

        internal static string Id(string id, string name) =>
            id != null && MapIds.IsValid(id) ? id : throw new ArgumentException("Ids may only use letters, digits, - and _", name);
    }

    public sealed class SideSetup
    {
        public SideSetup(string factionId, IEnumerable<BrigadeSetup> brigades, bool playerChooses = false,
            BrigadeSetup? reinforcement = null)
        {
            FactionId = BattleSetup.Id(factionId, nameof(factionId));
            Brigades = Array.AsReadOnly(brigades.ToArray());
            PlayerChooses = playerChooses;
            Reinforcement = reinforcement;
            if (reinforcement?.Officer.PlayerControlled == true)
                throw new ArgumentException("A reinforcement's Officer is not controlled until it has arrived (PCH-002).");
            if (playerChooses && Brigades.Any(b => b.Officer.PlayerControlled))
                throw new ArgumentException("No Officer is controlled before the player has chosen (PCH-002).");
        }

        /// <summary>Whether a player picks which of this side's Officers to play before the first step (PCH-002).</summary>
        public bool PlayerChooses { get; }

        public string FactionId { get; }
        public IReadOnlyList<BrigadeSetup> Brigades { get; }

        /// <summary>
        /// A Brigade that is absent at the start and arrives after the timer for its supply state, at the places it gives,
        /// which are on a map edge (DEP-004, DEP-006), or null for none.
        /// </summary>
        public BrigadeSetup? Reinforcement { get; }
    }

    /// <summary>A Brigade as it enters battle. It may have fewer Sections than it was formed with (HIE-005).</summary>
    public sealed class BrigadeSetup
    {
        public BrigadeSetup(IEnumerable<SectionSetup> sections, BattleOfficerSetup officer, DefenderBonus defenderBonus = default,
            int? baseMorale = null, SupplyState supply = SupplyState.Supplied)
        {
            if (baseMorale < 0 || baseMorale > BattleRules.MaxMorale) throw new ArgumentOutOfRangeException(nameof(baseMorale));
            BaseMorale = baseMorale;
            Supply = supply;
            if (defenderBonus.MoralePoints < 0 || defenderBonus.DefencePoints < 0) throw new ArgumentOutOfRangeException(nameof(defenderBonus));
            DefenderBonus = defenderBonus;
            Sections = Array.AsReadOnly(sections.ToArray());
            Officer = officer ?? throw new ArgumentNullException(nameof(officer));
        }

        public IReadOnlyList<SectionSetup> Sections { get; }
        public BattleOfficerSetup Officer { get; }

        /// <summary>This Brigade's defender bonus, or none. Who gets it is decided outside the battle (MAP-030, HIE-014, P-MAP-08).</summary>
        public DefenderBonus DefenderBonus { get; }

        /// <summary>The Brigade's base morale (MOR-002), or null for the default (P-MOR-01).</summary>
        public int? BaseMorale { get; }

        /// <summary>Its supply state at the start of the battle (SUP-003, MOR-019).</summary>
        public SupplyState Supply { get; }
    }

    public sealed class SectionSetup
    {
        public SectionSetup(string typeId, int health, FixedVector2 position, FixedAngle facing)
        {
            TypeId = BattleSetup.Id(typeId, nameof(typeId));
            Health = health;
            Position = position;
            Facing = facing;
        }

        public string TypeId { get; }
        public int Health { get; }
        public FixedVector2 Position { get; }
        public FixedAngle Facing { get; }
    }

    public sealed class BattleOfficerSetup
    {
        public BattleOfficerSetup(string officerId, FixedVector2 position, FixedAngle facing, bool playerControlled = false)
        {
            PlayerControlled = playerControlled;
            OfficerId = BattleSetup.Id(officerId, nameof(officerId));
            Position = position;
            Facing = facing;
        }

        public string OfficerId { get; }
        public FixedVector2 Position { get; }
        public FixedAngle Facing { get; }

        /// <summary>Whether a player controls this Officer; the AI runs every other one (DAI-005).</summary>
        public bool PlayerControlled { get; }
    }
}
