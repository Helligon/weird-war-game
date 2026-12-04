using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Battle
{
    public sealed class BattleSide
    {
        internal BattleSide(string factionId, IReadOnlyList<BattleBrigade> brigades)
        {
            FactionId = factionId;
            Brigades = brigades;
        }

        public string FactionId { get; }
        public IReadOnlyList<BattleBrigade> Brigades { get; }
    }

    public sealed class BattleBrigade
    {
        internal BattleBrigade(IReadOnlyList<BattleSection> sections, BattleOfficer officer)
        {
            Sections = sections;
            Officer = officer;
        }

        public IReadOnlyList<BattleSection> Sections { get; }

        /// <summary>Held by the Brigade, not by a Section (HIE-006).</summary>
        public BattleOfficer Officer { get; }
    }

    /// <summary>
    /// A Section in battle: Units of one type (HIE-002) sharing one health, from which the Unit count follows (HIE-004).
    /// </summary>
    public sealed class BattleSection
    {
        private readonly List<FixedVector2> _waypoints = new List<FixedVector2>();

        // A Stop was given: pending while there are waypoints, holding once there are none (CMD-006).
        private bool _stop;

        internal Fixed HealthPerUnit { get; }

        /// <summary>How far the Section walks in one step.</summary>
        internal Fixed StepDistance { get; }

        internal BattleSection(int id, SectionSetup setup, SectionType type, BattleSettings settings)
        {
            // Centimetres per second to distance per step (P-CMD-10).
            StepDistance = Fixed.FromRaw(Fixed.FromInt(settings.WalkSpeed(type.Id)).Raw / (100 * settings.StepsPerSecond));
            Waypoints = _waypoints.AsReadOnly();
            // P-HIE-01 and P-HIE-02, from the Section type data (DLV-014).
            MaxHealth = Fixed.FromInt(checked(type.MaxUnits * type.HealthPerUnit));
            HealthPerUnit = Fixed.FromInt(type.HealthPerUnit);
            Health = Fixed.FromInt(setup.Health);
            if (Health <= Fixed.Zero || Health > MaxHealth)
                throw new ArgumentException("A \"" + type.Id + "\" Section needs health above 0 and no more than its full size (HIE-002, HIE-004).");
            Id = id;
            TypeId = type.Id;
            Position = setup.Position;
            Facing = setup.Facing;
        }

        /// <summary>The Section's number in this battle, from 0 in setup order.</summary>
        public int Id { get; }
        public string TypeId { get; }
        public Fixed Health { get; private set; }
        public Fixed MaxHealth { get; }
        public FixedVector2 Position { get; internal set; }
        public FixedAngle Facing { get; internal set; }

        /// <summary>Health rounded up to whole Units (HIE-010).</summary>
        public int UnitCount => (int)((Health.Raw + HealthPerUnit.Raw - 1) / HealthPerUnit.Raw);

        public bool IsDestroyed => Health == Fixed.Zero;

        /// <summary>Waypoints still to reach, in order (CMD-005).</summary>
        public IReadOnlyList<FixedVector2> Waypoints { get; }

        public SectionOrder Order => _waypoints.Count > 0 ? SectionOrder.Moving
            : _stop ? SectionOrder.Holding : SectionOrder.DefaultBehaviour;

        /// <summary>A Stop that applies after the last waypoint (CMD-006).</summary>
        public bool StopPending => _stop && _waypoints.Count > 0;

        /// <summary>Appends to the queue (CMD-020). A Move ends a hold; a pending Stop stays the final order.</summary>
        internal void Move(IEnumerable<FixedVector2> waypoints)
        {
            if (_waypoints.Count == 0) _stop = false;
            _waypoints.AddRange(waypoints);
        }

        internal void Stop() => _stop = true;

        /// <summary>A pending Stop or a hold stays, so the Section holds where it is (CMD-007).</summary>
        internal void ClearWaypoints() => _waypoints.Clear();

        /// <summary>One step's walk towards the next waypoint. Distance left over on arrival is not carried on.</summary>
        internal void Walk()
        {
            if (IsDestroyed || _waypoints.Count == 0) return;
            var target = _waypoints[0];
            var delta = target - Position;
            var length = delta.Length;
            if (length <= StepDistance)
            {
                Position = target;
                _waypoints.RemoveAt(0);
                return;
            }
            Position += new FixedVector2(Part(delta.X, length), Part(delta.Y, length));
        }

        private Fixed Part(Fixed component, Fixed length) =>
            Fixed.FromRaw(checked(component.Raw * StepDistance.Raw) / length.Raw);

        internal void Damage(Fixed amount)
        {
            if (amount < Fixed.Zero) throw new ArgumentOutOfRangeException(nameof(amount));
            Health = amount >= Health ? Fixed.Zero : Health - amount;
        }

        /// <summary>Returns Units up to the full size; a destroyed Section stays destroyed.</summary>
        internal void Restore(Fixed amount)
        {
            if (amount < Fixed.Zero) throw new ArgumentOutOfRangeException(nameof(amount));
            if (IsDestroyed) return;
            Health = amount >= MaxHealth - Health ? MaxHealth : Health + amount;
        }
    }

    /// <summary>What a Section's orders have it doing. Default behaviour itself is the DAI rules' (CMD-012).</summary>
    public enum SectionOrder { DefaultBehaviour, Moving, Holding }

    /// <summary>An Officer: one Unit of its own, in no Section (HIE-006).</summary>
    public sealed class BattleOfficer
    {
        internal BattleOfficer(BattleOfficerSetup setup)
        {
            OfficerId = setup.OfficerId;
            Position = setup.Position;
            Facing = setup.Facing;
        }

        public string OfficerId { get; }
        public FixedVector2 Position { get; internal set; }
        public FixedAngle Facing { get; internal set; }
    }

    internal static class BattleForces
    {
        public static IReadOnlyList<BattleSide> Build(BattleSetup setup, SectionTypeTable types, BattleSettings settings)
        {
            var nextId = 0;
            return Array.AsReadOnly(setup.Sides.Select(side => new BattleSide(side.FactionId,
                Array.AsReadOnly(side.Brigades.Select(brigade => new BattleBrigade(
                    Array.AsReadOnly(brigade.Sections.Select(s => new BattleSection(nextId++, s, types.Get(s.TypeId), settings)).ToArray()),
                    new BattleOfficer(brigade.Officer))).ToArray()))).ToArray());
        }
    }
}
