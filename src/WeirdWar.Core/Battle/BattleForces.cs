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
            _brigades = brigades.ToList();
            Brigades = _brigades.AsReadOnly();
        }

        private readonly List<BattleBrigade> _brigades;

        public string FactionId { get; }

        /// <summary>The Brigades on the map: a reinforcement is added when it arrives (DEP-004).</summary>
        public IReadOnlyList<BattleBrigade> Brigades { get; }

        /// <summary>The Brigade still to arrive, or null. Nothing on the map sees it.</summary>
        internal BattleBrigade? Pending { get; private set; }

        /// <summary>The clock step on which <see cref="Pending"/> arrives (DEP-006).</summary>
        internal int ArrivalStep { get; private set; }

        internal void Expect(BattleBrigade brigade, int step)
        {
            Pending = brigade;
            ArrivalStep = step;
        }

        internal void Arrive()
        {
            _brigades.Add(Pending!);
            Pending = null;
        }

        /// <summary>Whether the player has yet to pick an Officer: until then the battle takes no step (PCH-002).</summary>
        public bool AwaitsOfficerChoice { get; internal set; }

        /// <summary>Whether this side has declared its deployment finished, on a map with zones (DEP-001).</summary>
        public bool HasDeployed { get; internal set; }
    }

    public sealed class BattleBrigade
    {
        internal BattleBrigade(IReadOnlyList<BattleSection> sections, BattleOfficer officer, DefenderBonus defenderBonus,
            SupplyState supply)
        {
            Supply = supply;
            DefenderBonus = defenderBonus;
            Sections = sections;
            Officer = officer;
        }

        public IReadOnlyList<BattleSection> Sections { get; }

        /// <summary>Held by the Brigade, not by a Section (HIE-006).</summary>
        public BattleOfficer Officer { get; }

        public DefenderBonus DefenderBonus { get; }

        /// <summary>Its supply state as the battle started (SUP-003).</summary>
        public SupplyState Supply { get; }
    }

    /// <summary>
    /// A Section in battle: Units of one type (HIE-002) sharing one health, from which the Unit count follows (HIE-004).
    /// </summary>
    public sealed class BattleSection
    {
        private readonly WaypointQueue _orders = new WaypointQueue();

        private readonly BattleMap _map;
        private readonly BattleEdge _ownEdge;
        private readonly Fixed _coverDistance;

        private readonly Fixed _unitSpacing;
        private readonly int _movingSpread;

        private readonly int _casualtyMorale;
        private readonly int _casualtyHealthPercent;
        private readonly SortedSet<int> _firedOnBy = new SortedSet<int>();

        internal Weapon Weapon { get; }

        /// <summary>All health lost in this battle, which healing does not take back (MOR-019).</summary>
        internal Fixed HealthLost { get; private set; }

        /// <summary>The Ids of the enemy Sections that have fired on this one in this battle (MOR-019).</summary>
        internal IReadOnlyCollection<int> FiredOnBy => _firedOnBy;

        internal void MarkFiredOnBy(int sectionId) => _firedOnBy.Add(sectionId);

        private readonly int _takingFireSteps;
        private readonly int _stepsPerSecond;

        /// <summary>The morale the Section started with: its maximum for recovery (MOR-014).</summary>
        internal int StartingMorale { get; }

        /// <summary>The last clock step at which an enemy hit or fired at the Section, or -1.</summary>
        internal int LastFiredOnStep { get; private set; } = -1;

        /// <summary>Recovery towards the next point, in points times steps a second.</summary>
        internal int RecoveryProgress { get; private set; }

        // The last step each enemy hit or fired at the Section: a Section by its Id, an Officer by OfficerAttacker.
        private readonly SortedDictionary<int, int> _attackers = new SortedDictionary<int, int>();

        internal IReadOnlyDictionary<int, int> Attackers => _attackers;

        // Officers are numbered below 0, so they never meet a Section's Id.
        internal static int OfficerAttacker(int officerId) => -1 - officerId;

        internal void TakeFire(int step, int? attacker = null)
        {
            LastFiredOnStep = step;
            if (attacker is int by) _attackers[by] = step;
            if (!IsRouting || Cover == null || Waypoints.Count > 0) return;
            if (_waitFrom < 0) _waitFrom = step;
            // The shots of one step are one occasion of fire: only a later one is "again".
            else if (step > _waitFrom) _shotAgain = true;
        }

        // The step it was first shot at while waiting in cover, or -1, and whether it was shot at again since (MOR-012).
        private int _waitFrom = -1;
        private bool _shotAgain;

        // The cover it has been shot out of in this rout, which it does not go back to.
        private readonly HashSet<CoverObject> _leftCover = new HashSet<CoverObject>();

        internal int WaitFrom => _waitFrom;
        internal bool ShotAgain => _shotAgain;
        internal bool HasLeft(CoverObject cover) => _leftCover.Contains(cover);

        /// <summary>
        /// At the end of the wait a first shot gives it, a Section shot at again leaves the cover and runs on to its
        /// edge; otherwise it keeps waiting (MOR-012, P-MOR-10).
        /// </summary>
        internal void TryRunOn(int step, int waitSteps)
        {
            if (!IsRouting || _waitFrom < 0 || step - _waitFrom < waitSteps) return;
            if (_shotAgain && Cover != null)
            {
                _leftCover.Add(Cover);
                Cover = null;
                _orders.EndStop();
                FallBack();
            }
            _waitFrom = -1;
            _shotAgain = false;
        }

        private void ForgetFireInCover()
        {
            _waitFrom = -1;
            _shotAgain = false;
            _leftCover.Clear();
        }

        /// <summary>Whether that enemy is attacking it: "taking fire" (MOR-014), from that one (DAI-006).</summary>
        internal bool IsAttackedBy(int attacker, int step) =>
            _attackers.TryGetValue(attacker, out var last) && step - last <= _takingFireSteps;

        /// <summary>With no orders and in defences, the Section holds its position (DAI-003).</summary>
        public bool HoldsByDefault => HasNoOrders && _map.Defences.Any(d => d.Contains(Position));

        // An order whose Section is gone is no order (DAI-002, DAI-006).
        internal bool HasNoOrders => Order == SectionOrder.DefaultBehaviour && GroundTarget == null
            && IsGone(Target) && IsGone(Protected);

        private static bool IsGone(BattleSection? other) => other == null || other.IsDestroyed || other.HasEscaped;

        /// <summary>
        /// Whether it has a live Protect order on that Section (CMD-010). Another order or a rout drops the order, and a
        /// Section destroyed or gone neither protects nor is protected.
        /// </summary>
        internal bool IsProtecting(BattleSection ward) => !IsGone(this) && Protected == ward && !IsGone(ward);

        /// <summary>
        /// The one meaning of "taking fire" (MOR-014): an enemy shot hit the Section, or an enemy Section fired
        /// at it, no more than P-MOR-09 seconds ago.
        /// </summary>
        internal bool IsTakingFire(int step) => LastFiredOnStep >= 0 && step - LastFiredOnStep <= _takingFireSteps;

        /// <summary>One step's natural recovery at a rate in points a second (MOR-013, MOR-014).</summary>
        internal void Recover(int step, int pointsPerSecond)
        {
            // A routing Section recovers only once it has stopped in cover (MOR-012).
            if (IsDestroyed || (IsRouting && Cover == null) || HasEscaped || IsTakingFire(step) || Morale >= StartingMorale)
            {
                RecoveryProgress = 0;
                return;
            }
            RecoveryProgress += pointsPerSecond;
            var points = RecoveryProgress / _stepsPerSecond;
            RecoveryProgress %= _stepsPerSecond;
            ChangeMorale(points < StartingMorale - Morale ? points : StartingMorale - Morale);
        }

        /// <summary>Healing towards the next point of health, in points times steps a minute.</summary>
        internal int HealingProgress { get; private set; }

        /// <summary>One step's healing by a Medic, none while taking fire (ROS-009).</summary>
        internal void Heal(int step, bool medicInReach, int healthPerMinute)
        {
            if (!medicInReach || IsDestroyed || HasEscaped || IsTakingFire(step) || Health >= StartingHealth)
            {
                HealingProgress = 0;
                return;
            }
            HealingProgress += healthPerMinute;
            var stepsPerMinute = 60 * _stepsPerSecond;
            Restore(Fixed.FromInt(HealingProgress / stepsPerMinute));
            HealingProgress %= stepsPerMinute;
        }

        /// <summary>Told once, when the Section is destroyed.</summary>
        internal Action<BattleSection>? Destroyed { get; set; }

        /// <summary>Told after each event that lowers the morale of a Section still in the battle (MOR-010).</summary>
        internal Action<BattleSection>? Shaken { get; set; }

        /// <summary>A morale-changing event: the change, then, if it lowers morale, the chance to rout (MOR-010).</summary>
        internal void Shake(int points)
        {
            if (IsDestroyed || HasEscaped || points == 0) return;
            ChangeMorale(points);
            if (points < 0) Shaken?.Invoke(this);
        }

        /// <summary>Whether the Section is running for its own side's edge (MOR-009, VIC-002).</summary>
        public bool IsRouting { get; private set; }

        /// <summary>Whether it routed and left the map: it survives, out of the battle (VIC-003).</summary>
        public bool HasEscaped { get; private set; }

        /// <summary>Drops every order and walks straight to the own side's edge (MOR-009, VIC-002).</summary>
        internal void Rout()
        {
            FallBack();
            ForgetFireInCover();
            IsRouting = true;
        }

        /// <summary>Leaves the battle if a routing Section has reached its edge, keeping at most P-VIC-01 of full health,
        /// as in auto-resolve (VIC-003).</summary>
        internal void TryEscape(RoutRules rules)
        {
            if (!IsRouting || Waypoints.Count > 0 || !IsOnOwnEdge(Position)) return;
            Escape(rules);
        }

        /// <summary>Out of the battle, wherever it is: on reaching the edge, or still routing at the end (VIC-001).</summary>
        internal void Escape(RoutRules rules)
        {
            ClearWaypoints();
            IsRouting = false;
            HasEscaped = true;
            _orders.EndStop();
            var most = Fixed.FromInt(rules.EscapedCap((int)(MaxHealth.Raw / Fixed.One.Raw)));
            if (Health > most) Health = most;
        }

        private bool IsOnOwnEdge(FixedVector2 point) => _map.PointOnEdge(point, _ownEdge).Equals(point);

        /// <summary>
        /// A routing Section waits in cover it is in, or turns off for cover within <paramref name="detour"/> that is
        /// roughly on its way: its nearest point is nearer the own edge (MOR-012, P-MOR-08). One that started at or
        /// below the rout threshold could never rally, so it keeps running.
        /// </summary>
        internal void SeekCover(Fixed detour, int threshold)
        {
            if (IsDestroyed || !IsRouting || StartingMorale <= threshold || IsOnOwnEdge(Position)) return;
            if (Cover != null)
            {
                ClearWaypoints();
                return;
            }
            // Already turned off for cover.
            if (Waypoints.Count == 0 || !IsOnOwnEdge(Waypoints[0])) return;
            var toEdge = (_map.PointOnEdge(Position, _ownEdge) - Position).Length;
            // Ordering keeps the map's order on a tie.
            var near = _map.Cover.Where(c => !HasLeft(c)).Select(c => c.NearestPoint(Position))
                .Where(p => (p - Position).Length <= detour
                    && (p.Equals(Position) || (_map.PointOnEdge(p, _ownEdge) - p).Length < toEdge))
                .OrderBy(p => (p - Position).Length).Take(1).ToArray();
            if (near.Length == 0) return;
            ClearWaypoints();
            Move(near, false);
            Stop();
        }

        /// <summary>A routing Section whose morale is back above the threshold stops, with no orders (MOR-012).</summary>
        internal void TryRally(int threshold)
        {
            if (IsDestroyed || !IsRouting || Morale <= threshold) return;
            IsRouting = false;
            ForgetFireInCover();
            ClearWaypoints();
            _orders.EndStop();
        }

        /// <summary>The Section's type data: armour, anti-armour and defence (HIE-011, HIE-013).</summary>
        internal SectionType Type { get; }

        /// <summary>The share taken off a hit: the defence value plus the Brigade's defender bonus, at most all (HIE-014).</summary>
        internal Fixed Defence { get; }

        /// <summary>Steps from one firing to the next, rounded up so it is never faster than P-CMD-06.</summary>
        internal int FiringInterval { get; }

        /// <summary>Heavy and Artillery Sections do not (CMD-019).</summary>
        internal bool FiresWhileMoving { get; }

        /// <summary>The first clock step at which the Section may fire again (CMD-022).</summary>
        internal int NextFiringStep { get; set; }

        // Whether the last step moved the Section to its Protect place or to cover (CMD-010).
        internal bool IsFollowing { get; private set; }

        // Whether the last step moved the Section by default behaviour (DAI-001).
        internal bool IsAdvancing { get; private set; }

        // The cover a default walk is making for, kept until it is reached or can no longer be taken (DAI-001).
        internal CoverObject? HeadingFor { get; private set; }

        private bool IsMoving => Order == SectionOrder.Moving || IsFollowing || IsAdvancing;

        /// <summary>The enemy Section to attack, or null (CMD-008).</summary>
        public BattleSection? Target { get; private set; }

        /// <summary>The area of ground to fire into, or null (CMD-009).</summary>
        public GroundArea? GroundTarget { get; private set; }

        /// <summary>The allied Section being guarded, or null (CMD-010).</summary>
        public BattleSection? Protected { get; private set; }

        internal Fixed HealthPerUnit { get; }

        /// <summary>How far the Section walks in one step.</summary>
        internal Fixed StepDistance { get; }

        /// <summary>How far the Section sprints in one step (CMD-024).</summary>
        internal Fixed SprintDistance { get; }

        internal BattleSection(int id, SectionSetup setup, SectionType type, BattleSettings settings, BattleMap map, BattleEdge ownEdge,
            int defenceBonusPoints, int startingMorale)
        {
            Morale = startingMorale;
            StartingMorale = startingMorale;
            _stepsPerSecond = settings.StepsPerSecond;
            _takingFireSteps = checked(settings.TakingFireSeconds * settings.StepsPerSecond);
            _casualtyMorale = settings.CasualtyMorale;
            _casualtyHealthPercent = settings.CasualtyHealthPercent;
            Type = type;
            var defence = HitRules.ToFixed(type.Defence) + Fixed.FromRatio(defenceBonusPoints, 100);
            Defence = defence > Fixed.One ? Fixed.One : defence;
            _map = map;
            Weapon = settings.Weapon(type.Id);
            FiringInterval = Weapon.FiringInterval(settings.StepsPerSecond);
            FiresWhileMoving = type.Class != SectionClass.Heavy && type.Class != SectionClass.Artillery;
            _movingSpread = settings.MovingSpread;
            _unitSpacing = settings.UnitSpacing;
            _ownEdge = ownEdge;
            _coverDistance = Fixed.FromInt(settings.CoverDistance);
            SprintDistance = BattleSettings.StepDistance(settings.SprintSpeed(type.Id), settings.StepsPerSecond);
            // Centimetres per second to distance per step (P-CMD-10).
            StepDistance = BattleSettings.StepDistance(settings.WalkSpeed(type.Id), settings.StepsPerSecond);
            Waypoints = _orders.Waypoints;
            // P-HIE-01 and P-HIE-02, from the Section type data (DLV-014).
            MaxHealth = Fixed.FromInt(checked(type.MaxUnits * type.HealthPerUnit));
            HealthPerUnit = Fixed.FromInt(type.HealthPerUnit);
            Health = Fixed.FromInt(setup.Health);
            StartingHealth = Health;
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

        /// <summary>Its health as the battle started, which healing never passes (ROS-009).</summary>
        public Fixed StartingHealth { get; }
        public FixedVector2 Position { get; internal set; }
        public FixedAngle Facing { get; internal set; }

        /// <summary>Health rounded up to whole Units (HIE-010).</summary>
        public int UnitCount => (int)((Health.Raw + HealthPerUnit.Raw - 1) / HealthPerUnit.Raw);

        public bool IsDestroyed => Health == Fixed.Zero;

        /// <summary>The Section's own morale, a percentage (MOR-001, MOR-003).</summary>
        public int Morale { get; private set; }

        /// <summary>Adds percentage points, keeping morale from 0 to 100 (MOR-001, MOR-016).</summary>
        internal void ChangeMorale(int points) => Morale = ClampMorale((long)Morale + points);

        internal static int ClampMorale(long morale) =>
            morale < 0 ? 0 : morale > BattleRules.MaxMorale ? BattleRules.MaxMorale : (int)morale;

        /// <summary>
        /// Where each Unit stands (HIE-001): a line across the Section's facing, centred on its position,
        /// P-CMD-14 apart. It closes up as Units are lost (HIE-004).
        /// </summary>
        public IReadOnlyList<FixedVector2> UnitPositions
        {
            get
            {
                var across = new FixedVector2(-Facing.Sin(), Facing.Cos());
                // An escaped Section is not on the map: nothing can aim at it or hit it (VIC-003).
                var positions = new FixedVector2[HasEscaped ? 0 : UnitCount];
                for (var i = 0; i < positions.Length; i++)
                    positions[i] = Position + across * Fixed.FromRaw(_unitSpacing.Raw * (2 * i - (positions.Length - 1)) / 2);
                return positions;
            }
        }

        /// <summary>Why the Section may not fire at this step, or null (CMD-019, CMD-022, CMD-025).</summary>
        internal string? CannotFire(int step)
        {
            if (IsRouting || HasEscaped) return "A routing Section does not fire.";
            if (_orders.IsSprinting) return "A sprinting Section does not fire.";
            if (IsMoving && !FiresWhileMoving) return "That Section does not fire while moving.";
            if (step < NextFiringStep) return "That Section is not ready to fire again.";
            return null;
        }

        /// <summary>Every Unit fires its weapon at the aim point, each shot resolved on its own (HIE-012, HIE-016).</summary>
        internal void Fire(BattleState state, FixedVector2 aim)
        {
            // Moving widens the spread and does nothing else (CMD-023).
            var spread = Weapon.Spread + (IsMoving ? _movingSpread : 0);
            var positions = UnitPositions;
            // Aiming at an enemy Unit is firing on its Section, hit or miss (MOR-019).
            var own = state.SideOf(this);
            foreach (var enemy in state.Sections.Where(s => state.SideOf(s) != own))
                if (enemy.UnitPositions.Any(p => (p - aim).Length <= state.Settings.TargetRadius))
                {
                    enemy.MarkFiredOnBy(Id);
                    enemy.TakeFire(state.Step, Id);
                }
            for (var unit = 0; unit < positions.Count; unit++)
                for (var shot = 0; shot < Weapon.ShotsPerFiring; shot++)
                {
                    var fired = Ballistics.Shoot(state, this, unit, positions[unit], aim, spread);
                    state.Record(fired);
                    // Each shot lands before the next is resolved, so a Unit it removes no longer stands in the way.
                    // So is hitting it, whatever was aimed at.
                    fired.Section?.MarkFiredOnBy(Id);
                    fired.Section?.TakeFire(state.Step, Id);
                    fired.Section?.Hit(state.Hits, fired.Damage, Type.Weapon, fired.LowCoverDefence);
                    fired.Officer?.Hit(fired.Damage, fired.LowCoverDefence);
                }
            NextFiringStep = checked(state.Step + FiringInterval);
        }

        /// <summary>Waypoints still to reach, in order (CMD-005).</summary>
        public IReadOnlyList<FixedVector2> Waypoints { get; }

        public SectionOrder Order => _orders.Order;

        /// <summary>The cover taken on arriving at a waypoint, until the Section moves again (CMD-005).</summary>
        public CoverObject? Cover { get; private set; }

        internal IReadOnlyList<bool> Sprints => _orders.Sprints;

        /// <summary>A Stop that applies after the last waypoint (CMD-006).</summary>
        public bool StopPending => _orders.StopPending;

        internal void Move(IReadOnlyList<FixedVector2> waypoints, bool sprint) => _orders.Move(waypoints, sprint);

        internal void Stop() => _orders.Stop();

        internal void ClearWaypoints() => _orders.Clear();

        /// <summary>Walk straight to the own side's edge and hold there (CMD-011).</summary>
        internal void FallBack()
        {
            Engage(null, null, null);
            _orders.FallBack(_map.PointOnEdge(Position, _ownEdge));
        }

        /// <summary>Replaces the engagement order: a Section has at most one (CMD-008, CMD-009, CMD-010).</summary>
        internal void Engage(BattleSection? target, GroundArea? ground, BattleSection? ward)
        {
            Target = target;
            GroundTarget = ground;
            Protected = ward;
        }

        /// <summary>A hold, now or pending, would keep the Section from its ward, so Protect clears it (CMD-010).</summary>
        internal void Protect(BattleSection ward)
        {
            _orders.EndStop();
            Engage(null, null, ward);
        }

        /// <summary>
        /// One step's walk towards the place in front of the protected Section: <paramref name="distance"/> from it, on
        /// the line to the enemy nearest it. With no enemy left, towards the nearest cover (CMD-010). It never sprints.
        /// Waypoints and Stop come first.
        /// </summary>
        internal void Follow(Fixed distance, IReadOnlyList<FixedVector2> enemies)
        {
            if (IsDestroyed || Order != SectionOrder.DefaultBehaviour || Protected == null || Protected.IsDestroyed || Protected.HasEscaped) return;
            if (enemies.Count == 0)
            {
                TakeNearestCover();
                return;
            }
            var place = _map.ProtectPlace(Protected.Position, distance, enemies);
            if (place.Equals(Position)) return;
            Cover = null;
            StepTowards(place);
        }

        // Stops next to the cover (P-CMD-04), as a waypoint there would, not inside it.
        private void TakeNearestCover()
        {
            var cover = _map.NearestCover(Position);
            if (cover == null) return;
            if (cover.DistanceToEdge(Position) > _coverDistance) StepTowards(cover.NearestPoint(Position));
            if (cover.DistanceToEdge(Position) <= _coverDistance) Cover = cover;
        }

        // One walking step; a point within it is reached exactly.
        private void StepTowards(FixedVector2 point)
        {
            var delta = point - Position;
            var length = delta.Length;
            if (delta.Equals(default)) return;
            Position = length <= StepDistance ? point
                : Position + new FixedVector2(Part(delta.X, length, StepDistance), Part(delta.Y, length, StepDistance));
            IsFollowing = true;
        }

        /// <summary>Takes cover the Section is already standing on (DAI-001).</summary>
        internal void TakeCover(CoverObject cover) => Cover = cover;

        /// <summary>One step's default walk towards a point, taking <paramref name="cover"/> on arriving (DAI-001).</summary>
        internal void Advance(FixedVector2 point, CoverObject? cover)
        {
            var delta = point - Position;
            var length = delta.Length;
            var arrives = length <= StepDistance;
            Position = arrives ? point
                : Position + new FixedVector2(Part(delta.X, length, StepDistance), Part(delta.Y, length, StepDistance));
            Cover = arrives ? cover : null;
            HeadingFor = arrives ? null : cover;
            IsAdvancing = true;
        }

        /// <summary>One step's walk or sprint towards the next waypoint. Distance left over on arrival is not carried on.</summary>
        internal bool Walk()
        {
            IsFollowing = false;
            // Any step that was not a default walk forgets the cover being made for (DAI-002).
            if (!IsAdvancing) HeadingFor = null;
            IsAdvancing = false;
            if (IsDestroyed || Waypoints.Count == 0) return false;
            var target = Waypoints[0];
            Position = _orders.Step(Position, StepDistance, SprintDistance, out var arrived);
            Cover = arrived ? _map.CoverNear(target, _coverDistance) : null;
            return true;
        }

        internal static Fixed Part(Fixed component, Fixed length, Fixed step) =>
            Fixed.FromRaw(checked(component.Raw * step.Raw) / length.Raw);

        /// <summary>
        /// A hit on any Unit comes off the shared health (HIE-015), after armour (HIE-013) and defence (HIE-014),
        /// to which low cover may add (HIE-017).
        /// </summary>
        internal void Hit(HitRules hits, Fixed damage, WeaponKind weapon, Fixed coverDefence = default)
        {
            if (weapon == WeaponKind.Ordinary && Type.Target == TargetKind.Armoured) damage *= hits.ArmourShare;
            Damage(AfterDefence(damage, Defence + coverDefence));
        }

        // Defence takes its share off, at most all (HIE-014).
        internal static Fixed AfterDefence(Fixed damage, Fixed defence) =>
            defence >= Fixed.One ? Fixed.Zero : damage * (Fixed.One - defence);

        internal void Damage(Fixed amount)
        {
            if (amount < Fixed.Zero) throw new ArgumentOutOfRangeException(nameof(amount));
            if (IsDestroyed || HasEscaped) return;
            var lost = amount >= Health ? Health : amount;
            var before = CasualtyShares();
            Health -= lost;
            HealthLost += lost;
            // Counted on the total, so small losses add up (MOR-019).
            var change = checked((int)(CasualtyShares() - before) * _casualtyMorale);
            if (IsDestroyed)
            {
                IsRouting = false;
                ChangeMorale(change);
                Destroyed?.Invoke(this);
            }
            else Shake(change);
        }

        // How many whole shares of full health, each of P-MOR-05's percent, have been lost.
        private long CasualtyShares() => checked(HealthLost.Raw * 100) / (MaxHealth.Raw * _casualtyHealthPercent);

        /// <summary>Returns Units up to the starting health (ROS-009); a destroyed Section stays destroyed.</summary>
        internal void Restore(Fixed amount)
        {
            if (amount < Fixed.Zero) throw new ArgumentOutOfRangeException(nameof(amount));
            if (IsDestroyed) return;
            Health = amount >= StartingHealth - Health ? StartingHealth : Health + amount;
        }
    }

    /// <summary>
    /// The movement orders of a Section or an Officer: queued waypoints and a Stop (CMD-005 to CMD-007, CMD-011,
    /// CMD-018).
    /// </summary>
    internal sealed class WaypointQueue
    {
        private readonly List<FixedVector2> _waypoints = new List<FixedVector2>();

        // Whether each waypoint is sprinted to, in step with _waypoints (CMD-024).
        private readonly List<bool> _sprints = new List<bool>();

        // A Stop was given: pending while there are waypoints, holding once there are none (CMD-006).
        private bool _stop;

        public WaypointQueue()
        {
            Waypoints = _waypoints.AsReadOnly();
        }

        public IReadOnlyList<FixedVector2> Waypoints { get; }
        public IReadOnlyList<bool> Sprints => _sprints;
        public bool IsSprinting => _waypoints.Count > 0 && _sprints[0];
        public bool StopPending => _stop && _waypoints.Count > 0;

        public SectionOrder Order => _waypoints.Count > 0 ? SectionOrder.Moving
            : _stop ? SectionOrder.Holding : SectionOrder.DefaultBehaviour;

        /// <summary>Appends to the queue (CMD-020). A Move ends a hold; a pending Stop stays the final order.</summary>
        public void Move(IReadOnlyList<FixedVector2> waypoints, bool sprint)
        {
            if (_waypoints.Count == 0) _stop = false;
            _waypoints.AddRange(waypoints);
            _sprints.AddRange(Enumerable.Repeat(sprint, waypoints.Count));
        }

        public void Stop() => _stop = true;

        public void EndStop() => _stop = false;

        /// <summary>A pending Stop or a hold stays, so it holds where it is (CMD-007).</summary>
        public void Clear()
        {
            _waypoints.Clear();
            _sprints.Clear();
        }

        /// <summary>Walk straight to the point on the own side's edge and hold there (CMD-011).</summary>
        public void FallBack(FixedVector2 edge)
        {
            Clear();
            Move(new[] { edge }, false);
            Stop();
        }

        /// <summary>
        /// Where one step's walk or sprint towards the first waypoint ends, dropping the waypoint on arrival.
        /// Distance left over on arrival is not carried on. There must be a waypoint.
        /// </summary>
        public FixedVector2 Step(FixedVector2 position, Fixed walk, Fixed sprint, out bool arrived)
        {
            var target = _waypoints[0];
            var delta = target - position;
            var length = delta.Length;
            var step = _sprints[0] ? sprint : walk;
            arrived = length <= step;
            if (!arrived)
                return position + new FixedVector2(BattleSection.Part(delta.X, length, step), BattleSection.Part(delta.Y, length, step));
            _waypoints.RemoveAt(0);
            _sprints.RemoveAt(0);
            return target;
        }
    }

    /// <summary>What a Section's orders have it doing. Default behaviour itself is the DAI rules' (CMD-012).</summary>
    public enum SectionOrder { DefaultBehaviour, Moving, Holding }

    /// <summary>An Officer: one Unit of its own, in no Section (HIE-006).</summary>
    public sealed class BattleOfficer
    {
        private readonly BattleMap _map;

        internal BattleOfficer(int id, BattleOfficerSetup setup, BattleSettings settings, BattleMap map, BattleEdge ownEdge)
        {
            _ownEdge = ownEdge;
            Waypoints = _orders.Waypoints;
            Id = id;
            OfficerId = setup.OfficerId;
            Position = setup.Position;
            Facing = setup.Facing;
            _map = map;
            Health = Fixed.FromInt(settings.OfficerHealth);
            Weapon = settings.Weapon(BattleSettings.OfficerKey);
            FiringInterval = Weapon.FiringInterval(settings.StepsPerSecond);
            _movingSpread = settings.MovingSpread;
            IsPlayerControlled = setup.PlayerControlled;
            _aiSpread = settings.OfficerAiSpread;
            // The longer of P-DAI-03 and the weapon's interval stretched by P-DAI-06, so never faster than the weapon.
            var stretched = checked((int)(((long)FiringInterval * settings.OfficerAiIntervalPercent + 99) / 100));
            var least = checked(settings.OfficerAiFiringSeconds * settings.StepsPerSecond);
            _aiFiringInterval = least > stretched ? least : stretched;
            StepDistance = BattleSettings.StepDistance(settings.WalkSpeed(BattleSettings.OfficerKey), settings.StepsPerSecond);
            SprintDistance = BattleSettings.StepDistance(settings.SprintSpeed(BattleSettings.OfficerKey), settings.StepsPerSecond);
        }

        private readonly int _movingSpread;
        private readonly int _aiSpread;
        private readonly int _aiFiringInterval;

        private readonly BattleEdge _ownEdge;

        // The orders of an Officer no player controls (CMD-018).
        private readonly WaypointQueue _orders = new WaypointQueue();

        private bool _playerControlled;

        /// <summary>Whether a player controls this Officer; the AI runs every other one (DAI-005). It passes on when
        /// the Officer dies (PCH-003). Taking control drops the Officer's orders (CMD-018).</summary>
        public bool IsPlayerControlled
        {
            get => _playerControlled;
            internal set
            {
                _playerControlled = value;
                if (!value)
                {
                    IsHandedOver = false;
                    return;
                }
                Engage(null, null, null);
                _orders.Clear();
                _orders.EndStop();
            }
        }

        /// <summary>Whether the AI is running the player's Officer for now (CMD-004).</summary>
        public bool IsHandedOver { get; internal set; }

        /// <summary>Whether the AI moves and fires this Officer (DAI-005, DAI-007, CMD-004).</summary>
        internal bool IsAiRun => !IsPlayerControlled || IsHandedOver;

        /// <summary>Waypoints still to reach, in order (CMD-018, CMD-005).</summary>
        public IReadOnlyList<FixedVector2> Waypoints { get; }

        /// <summary>What the Officer's orders have it doing; with none, DAI-005 applies.</summary>
        public SectionOrder Order => _orders.Order;

        /// <summary>A Stop that applies after the last waypoint (CMD-006).</summary>
        public bool StopPending => _orders.StopPending;

        internal IReadOnlyList<bool> Sprints => _orders.Sprints;

        // Whether this step moved the Officer along its waypoints.
        private bool _walked;

        internal void MoveTo(IReadOnlyList<FixedVector2> waypoints, bool sprint) => _orders.Move(waypoints, sprint);

        internal void Hold() => _orders.Stop();

        internal void ClearWaypoints() => _orders.Clear();

        internal void FallBack()
        {
            Engage(null, null, null);
            _orders.FallBack(_map.PointOnEdge(Position, _ownEdge));
        }

        /// <summary>The enemy Section to attack, or null (CMD-018, CMD-008).</summary>
        public BattleSection? Target { get; private set; }

        /// <summary>The area of ground to fire into, or null (CMD-018, CMD-009).</summary>
        public GroundArea? GroundTarget { get; private set; }

        /// <summary>The allied Section being guarded by order, or null (CMD-018, CMD-010).</summary>
        public BattleSection? Protected { get; private set; }

        /// <summary>Replaces the engagement order, as a Section's.</summary>
        internal void Engage(BattleSection? target, GroundArea? ground, BattleSection? ward)
        {
            Target = target;
            GroundTarget = ground;
            Protected = ward;
        }

        /// <summary>As a Section's, Protect clears a hold, now or pending (CMD-010).</summary>
        internal void Protect(BattleSection ward)
        {
            _orders.EndStop();
            Engage(null, null, ward);
        }

        /// <summary>Whether it has a live Protect order on that Section (CMD-010).</summary>
        internal bool IsProtecting(BattleSection ward) => !IsDead && Protected == ward && !ward.IsDestroyed && !ward.HasEscaped;

        // Whether this step moved the Officer to keep up with a Section (DAI-005).
        internal bool IsFollowing { get; private set; }

        /// <summary>The Officer's number in this battle, from 0 in setup order.</summary>
        public int Id { get; }
        public string OfficerId { get; }
        public FixedVector2 Position { get; internal set; }

        /// <summary>Where the Officer is aiming.</summary>
        public FixedAngle Facing { get; internal set; }

        public Fixed Health { get; private set; }
        public bool IsDead => Health == Fixed.Zero;

        /// <summary>The way the Officer is moving, or null when standing.</summary>
        public FixedAngle? Heading { get; private set; }

        /// <summary>Whether the move, by heading or to a waypoint, is a sprint (CMD-024).</summary>
        public bool IsSprinting => _headingSprint || _orders.IsSprinting;

        private bool _headingSprint;

        internal Weapon Weapon { get; }
        /// <summary>Steps from one firing to the next at the weapon's rate of fire (CMD-022, P-CMD-06). Read-only, for the screen (CMD-029).</summary>
        public int FiringInterval { get; }

        /// <summary>The first step the Officer may fire again (CMD-022). Read-only, for the screen (CMD-029).</summary>
        public int NextFiringStep { get; private set; }
        internal Fixed StepDistance { get; }
        internal Fixed SprintDistance { get; }

        internal void Move(FixedAngle heading, bool sprint)
        {
            Heading = heading;
            _headingSprint = sprint;
        }

        internal void Stop()
        {
            Heading = null;
            _headingSprint = false;
        }

        /// <summary>One step's walk or sprint, stopping at the map's edge.</summary>
        internal void Walk()
        {
            IsFollowing = false;
            _walked = false;
            if (IsDead) return;
            if (Waypoints.Count > 0)
            {
                // An Officer arriving next to cover takes no cover state (CMD-005): nothing reads one for an Officer yet.
                Position = _orders.Step(Position, StepDistance, SprintDistance, out _);
                _walked = true;
                return;
            }
            if (!(Heading is FixedAngle heading)) return;
            var moved = Position + new FixedVector2(heading.Cos(), heading.Sin()) * (IsSprinting ? SprintDistance : StepDistance);
            Position = new FixedVector2(Within(moved.X, _map.Min.X, _map.Max.X), Within(moved.Y, _map.Min.Y, _map.Max.Y));
        }

        /// <summary>
        /// One step's walk towards the place in front of a Section, as CMD-010's Protect (DAI-005). With no enemy left,
        /// towards the nearest cover, to within <paramref name="coverDistance"/> of it.
        /// </summary>
        internal void Follow(FixedVector2 ward, Fixed distance, IReadOnlyList<FixedVector2> enemies, Fixed coverDistance)
        {
            // Orders come first, and a step that walked them takes no follow step as well (CMD-018).
            if (_walked || Order != SectionOrder.DefaultBehaviour) return;
            FixedVector2 place;
            if (enemies.Count > 0) place = _map.ProtectPlace(ward, distance, enemies);
            else
            {
                var cover = _map.NearestCover(Position);
                if (cover == null || cover.DistanceToEdge(Position) <= coverDistance) return;
                place = cover.NearestPoint(Position);
            }
            var delta = place - Position;
            var length = delta.Length;
            if (delta.Equals(default)) return;
            Position = length <= StepDistance ? place
                : Position + new FixedVector2(BattleSection.Part(delta.X, length, StepDistance), BattleSection.Part(delta.Y, length, StepDistance));
            IsFollowing = true;
        }

        private static Fixed Within(Fixed value, Fixed low, Fixed high) => value < low ? low : value > high ? high : value;

        /// <summary>Why the Officer may not fire at this step, or null (CMD-022, CMD-025).</summary>
        internal string? CannotFire(int step)
        {
            if (IsSprinting) return "A sprinting Officer does not fire.";
            if (step < NextFiringStep) return "That Officer is not ready to fire again.";
            return null;
        }

        /// <summary>Fires along the aim, with the same shot model as a Section's Units (HIE-012, HIE-016).</summary>
        internal void Fire(BattleState state)
        {
            // Moving widens the spread (CMD-023), and so does AI control (DAI-007, PCH-014).
            var spread = Weapon.Spread + (Heading != null || IsFollowing || Order == SectionOrder.Moving ? _movingSpread : 0)
                + (IsAiRun ? _aiSpread : 0);
            for (var shot = 0; shot < Weapon.ShotsPerFiring; shot++)
            {
                var fired = Ballistics.Shoot(state, this, Facing, spread);
                state.Record(fired);
                fired.Section?.TakeFire(state.Step, BattleSection.OfficerAttacker(Id));
                fired.Section?.Hit(state.Hits, fired.Damage, WeaponKind.Ordinary, fired.LowCoverDefence);
                fired.Officer?.Hit(fired.Damage, fired.LowCoverDefence);
            }
            NextFiringStep = checked(state.Step + (IsAiRun ? _aiFiringInterval : FiringInterval));
        }

        /// <summary>A hit by a shot: only low cover takes anything off it (HIE-017).</summary>
        internal void Hit(Fixed damage, Fixed coverDefence) => Damage(BattleSection.AfterDefence(damage, coverDefence));

        /// <summary>An Officer has no defence value: HIE-011 and P-HIE-04 give them to Sections only.</summary>
        internal void Damage(Fixed amount)
        {
            if (amount < Fixed.Zero) throw new ArgumentOutOfRangeException(nameof(amount));
            if (IsDead) return;
            Health = amount >= Health ? Fixed.Zero : Health - amount;
            if (IsDead) Died?.Invoke(this);
        }

        /// <summary>Told once, when the Officer dies.</summary>
        internal Action<BattleOfficer>? Died { get; set; }
    }

    internal static class BattleForces
    {
        private static int StartingMorale(BrigadeSetup brigade, BattleSettings settings, int defaultMorale)
        {
            var supply = brigade.Supply == SupplyState.WellSupplied ? settings.WellSuppliedMorale
                : brigade.Supply == SupplyState.Overextended ? settings.OverextendedMorale : 0;
            return BattleSection.ClampMorale((long)(brigade.BaseMorale ?? defaultMorale) + supply + brigade.DefenderBonus.MoralePoints);
        }

        public static IReadOnlyList<BattleSide> Build(BattleSetup setup, SectionTypeTable types, BattleSettings settings,
            int defaultMorale)
        {
            var nextId = 0;
            var nextOfficer = 0;
            BattleBrigade Brigade(BrigadeSetup brigade, BattleEdge ownEdge) => new BattleBrigade(
                Array.AsReadOnly(brigade.Sections.Select(s => new BattleSection(nextId++, s, types.Get(s.TypeId), settings,
                    setup.Map, ownEdge, brigade.DefenderBonus.DefencePoints,
                    // Each Section starts at its Brigade's base, changed by supply and any defender bonus (MOR-004, MOR-019, MAP-030).
                    StartingMorale(brigade, settings, defaultMorale))).ToArray()),
                new BattleOfficer(nextOfficer++, brigade.Officer, settings, setup.Map, ownEdge),
                brigade.DefenderBonus, brigade.Supply);

            var sides = setup.Sides.Select((side, i) => new BattleSide(side.FactionId,
                side.Brigades.Select(b => Brigade(b, setup.Map.SideEdges[i])).ToList())).ToArray();
            // Numbered after everything present at the start, so a reinforcement changes no other number.
            for (var i = 0; i < sides.Length; i++)
                if (setup.Sides[i].Reinforcement is BrigadeSetup late)
                    sides[i].Expect(Brigade(late, setup.Map.SideEdges[i]),
                        checked(settings.ReinforcementSeconds(late.Supply) * settings.StepsPerSecond));
            return Array.AsReadOnly(sides);
        }
    }
}
