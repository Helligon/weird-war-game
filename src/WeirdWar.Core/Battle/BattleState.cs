using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Battle
{
    /// <summary>One accepted command and the clock step it was applied at.</summary>
    public sealed class BattleLogEntry
    {
        public BattleLogEntry(int step, IBattleCommand command)
        {
            Step = step;
            Command = command ?? throw new ArgumentNullException(nameof(command));
        }

        public int Step { get; }
        public IBattleCommand Command { get; }
    }

    /// <summary>
    /// A deterministic, command-driven battle (MUL-015): one clock in fixed steps, one entry point for commands,
    /// a step-numbered log and a seeded random source. All numbers are integers or fixed-point (MUL-016).
    /// Later Stories add fields, and MUST add each one to <see cref="ComputeHash"/>.
    /// </summary>
    public sealed class BattleState
    {
        private readonly List<BattleLogEntry> _log = new List<BattleLogEntry>();
        private string _logDigest = "";
        private readonly List<BattleShot> _shots = new List<BattleShot>();

        public BattleState(BattleSettings settings, ulong seed, BattleSetup setup, SectionTypeTable types, HitRules hits,
            BattleRules rules)
        {
            Hits = hits ?? throw new ArgumentNullException(nameof(hits));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            Sides = BattleForces.Build(setup ?? throw new ArgumentNullException(nameof(setup)),
                types ?? throw new ArgumentNullException(nameof(types)), settings, rules.DefaultMorale);
            if (setup.Sides.Any(s => s.Reinforcement != null && s.Brigades.Count >= rules.MaxBrigadesPerSide))
                throw new ArgumentException("A side has too many Brigades to be reinforced (DEP-005, P-DEP-02).");
            _rout = rules.Rout();
            // PCH-002: with one Officer there is nothing to choose.
            for (var i = 0; i < Sides.Count; i++)
                if (setup.Sides[i].PlayerChooses)
                {
                    if (Sides[i].Brigades.Count == 1) Sides[i].Brigades[0].Officer.IsPlayerControlled = true;
                    else Sides[i].AwaitsOfficerChoice = Sides[i].Brigades.Count > 1;
                }
            foreach (var brigade in Sides.SelectMany(side => side.Brigades)) Watch(brigade);
            Setup = setup;
            Map = setup.Map;
            Seed = seed;
            DataVersion = Sha256("weirdwar.battledata.v1\n" + settings.CanonicalText() + types.CanonicalText()
                + "armourshare=" + hits.ArmourShare.Raw.ToString(CultureInfo.InvariantCulture) + "\n"
                + "basemorale=" + rules.DefaultMorale.ToString(CultureInfo.InvariantCulture) + "\n"
                + "rout=" + RoutText() + "\n");
            Random = new SeededRandom(seed);
            Log = _log.AsReadOnly();
            Shots = _shots.AsReadOnly();
        }

        private readonly RoutRules _rout;

        private void Watch(BattleBrigade brigade)
        {
            foreach (var section in brigade.Sections)
            {
                section.Destroyed = OnDestroyed;
                section.Shaken = RollToRout;
            }
            brigade.Officer.Died = OnDied;
        }

        // DEP-004, DEP-006: it appears where its setup puts it, with no choice and no command. A player whose Officers
        // have all died takes up its Officer (PCH-003).
        private void Reinforce()
        {
            for (var i = 0; i < Sides.Count; i++)
            {
                var side = Sides[i];
                if (side.Pending is not BattleBrigade late || Step < side.ArrivalStep) continue;
                var played = Setup.Sides[i].PlayerChooses || Setup.Sides[i].Brigades.Any(b => b.Officer.PlayerControlled);
                Watch(late);
                side.Arrive();
                if (played && !side.Brigades.Any(b => !b.Officer.IsDead && b.Officer.IsPlayerControlled))
                    late.Officer.IsPlayerControlled = true;
            }
        }

        private string RoutText() => string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4}",
            _rout.Threshold, _rout.Slope, HitRules.ToFixed(_rout.EscapedHealth).Raw, _rout.CoverDetour, _rout.EscapedMoraleLoss);

        public BattleSettings Settings { get; }
        public ulong Seed { get; }
        public BattleMap Map { get; }

        /// <summary>What the battle started from, kept for the written log (MUL-015).</summary>
        internal BattleSetup Setup { get; }

        /// <summary>A digest of the battle values, Section types, P-HIE-03 and P-MOR-01 in use: a log replays only on the same (MUL-015).</summary>
        internal string DataVersion { get; }

        /// <summary>The two sides, in setup order.</summary>
        public IReadOnlyList<BattleSide> Sides { get; }

        /// <summary>The game clock: fixed steps taken since the battle started.</summary>
        public int Step { get; private set; }

        /// <summary>Accepted commands only (TEC-021), in the order applied.</summary>
        public IReadOnlyList<BattleLogEntry> Log { get; }

        internal SeededRandom Random { get; }

        internal HitRules Hits { get; }

        /// <summary>The shots fired since the last step was taken, in the order fired, with what each hit.</summary>
        public IReadOnlyList<BattleShot> Shots { get; }

        internal void Record(BattleShot shot) => _shots.Add(shot);

        /// <summary>Takes one fixed step, in which reinforcements due arrive (DEP-006), Sections (CMD-005) and Officers (CMD-018) walk, protectors move to their
        /// place (CMD-010), Sections with no orders move (DAI-001), uncontrolled Officers protect and fire (DAI-005) and
        /// Sections fire when they can (DAI-006). Nothing else moves the clock.</summary>
        public void Advance()
        {
            if (Report != null || IsHeld) return;
            Step = checked(Step + 1);
            _shots.Clear();
            Reinforce();
            foreach (var section in Sections)
                section.SeekCover(Fixed.FromInt(_rout.CoverDetour), _rout.Threshold);
            // A Section that walked its own orders this step takes no follow step as well.
            var walked = Sections.Where(section => section.Walk()).ToList();
            foreach (var officer in Officers) officer.Walk();
            // Before firing: a Section that has reached its edge is gone (VIC-003).
            foreach (var section in walked) section.TryEscape(_rout);
            // After all walking, so a protector sees where its ward now is whatever their order.
            foreach (var section in Sections.Except(walked)) if (section.Protected != null) section.Follow(Settings.ProtectDistance, EnemiesOf(SideOf(section)));
            // Last, so Sections with no orders head for where the enemy now is (DAI-001).
            foreach (var section in Sections.Except(walked)) Engagement.Advance(this, section);
            foreach (var officer in Officers) Engagement.Advance(this, officer);
            foreach (var section in Sections) Engagement.Fire(this, section);
            foreach (var officer in Officers) Engagement.Fire(this, officer);
            // After all firing, so a shot on the last step of the wait counts (MOR-012).
            foreach (var section in Sections) section.TryRunOn(Step, checked(Settings.RunOnSeconds * Settings.StepsPerSecond));
            // After all firing, so a Section fired on this step does not recover in it.
            foreach (var section in Sections) section.Recover(Step, RecoveryRate(section));
            // After all firing too. A Medic nearby heals, however many there are (ROS-004, ROS-009).
            foreach (var section in Sections)
                section.Heal(Step, IsNearMedic(section), Settings.HealingPerMinute);
            // After recovery, so it rallies on the step its morale climbs back (MOR-012).
            foreach (var section in Sections) section.TryRally(_rout.Threshold);
            // Once the whole step is done, so both sides can go in it (VIC-007).
            Judge();
        }

        /// <summary>Whether a player has yet to pick an Officer, which holds the clock (PCH-002).</summary>
        public bool AwaitsOfficerChoice => Sides.Any(side => side.AwaitsOfficerChoice);

        /// <summary>
        /// Whether a side on a map with zones has yet to finish deploying, which holds the clock and all firing (DEP-001).
        /// </summary>
        public bool AwaitsDeployment => Map.DeploymentPercent > 0 && !Sides.All(side => side.HasDeployed);

        private bool IsHeld => AwaitsOfficerChoice || AwaitsDeployment;

        internal const string NotStarted = "The battle has not started.";

        /// <summary>How the battle ended, or null while it goes on: there is no time limit (VIC-004).</summary>
        public BattleReport? Report { get; private set; }

        // A side is out when every Section is destroyed, routing or escaped, whatever Officers are alive, and it has no
        // reinforcement still to arrive (VIC-001).
        private void Judge()
        {
            var out0 = IsOut(Sides[0]);
            var out1 = IsOut(Sides[1]);
            if (!out0 && !out1) return;
            // Those still routing count as escaped (VIC-001, VIC-003).
            foreach (var section in Sections.Where(s => s.IsRouting))
                section.Escape(_rout);
            var winner = out0 && out1 ? BattleWinner.Draw : out0 ? BattleWinner.Second : BattleWinner.First;
            Report = new BattleReport(winner, Sides.SelectMany((side, i) =>
                side.Brigades.Select((brigade, j) => new BrigadeReport(i, j, brigade, _rout.EscapedMoraleLoss))));
        }

        private static bool IsOut(BattleSide side) => side.Pending == null && side.Brigades.All(brigade =>
            brigade.Sections.All(s => s.IsDestroyed || s.IsRouting || s.HasEscaped));

        // A Medic Section of its own side, itself included, that is still in the battle (ROS-009).
        private bool IsNearMedic(BattleSection section)
        {
            var reach = Fixed.FromInt(Settings.HealingReach);
            return SideOf(section).Brigades.SelectMany(brigade => brigade.Sections).Any(medic =>
                medic.TypeId == AutoResolveRules.MedicTypeId && !medic.IsDestroyed && !medic.HasEscaped
                && (medic.Position - section.Position).Length <= reach);
        }

        // Doubled (P-MOR-05) in cover near a living friendly Officer (MOR-019).
        private int RecoveryRate(BattleSection section)
        {
            var nearby = Fixed.FromInt(Settings.MoraleNearby);
            var led = section.Cover != null && SideOf(section).Brigades.Any(brigade =>
                !brigade.Officer.IsDead && (brigade.Officer.Position - section.Position).Length <= nearby);
            return Settings.MoraleRecovery * (led ? Settings.CoverRecoveryFactor : 1);
        }

        internal IEnumerable<BattleSection> Sections =>
            Sides.SelectMany(side => side.Brigades).SelectMany(brigade => brigade.Sections);

        internal BattleSide SideOf(BattleSection section) =>
            Sides.First(side => side.Brigades.Any(brigade => brigade.Sections.Contains(section)));

        internal BattleSide SideOf(BattleOfficer officer) =>
            Sides.First(side => side.Brigades.Any(brigade => brigade.Officer == officer));

        /// <summary>Where each enemy Section and living Officer still in the battle stands (CMD-010).</summary>
        internal IReadOnlyList<FixedVector2> EnemiesOf(BattleSide own) =>
            Sides.Where(side => side != own).SelectMany(side => side.Brigades).SelectMany(brigade =>
                brigade.Sections.Where(s => !s.IsDestroyed && !s.HasEscaped).Select(s => s.Position)
                    .Concat(brigade.Officer.IsDead ? Enumerable.Empty<FixedVector2>() : new[] { brigade.Officer.Position })).ToList();

        internal IEnumerable<BattleOfficer> Officers =>
            Sides.SelectMany(side => side.Brigades).Select(brigade => brigade.Officer);

        // The morale events of a Section's destruction (MOR-019).
        private void OnDestroyed(BattleSection lost) =>
            OnLost(lost, Settings.FriendlyDestroyedMorale);

        // One roll, from the seeded source, only when there is a chance (MOR-007, MOR-008, MOR-010).
        private void RollToRout(BattleSection section)
        {
            if (section.IsRouting) return;
            var chance = _rout.Chance(section.Morale);
            if (chance == 0 || Random.NextInt(100) >= chance) return;
            section.Rout();
            OnLost(section, Settings.FriendlyRoutedMorale);
        }

        // A Section destroyed or routing: friends nearby lose, enemies that fired on it gain (MOR-019).
        private void OnLost(BattleSection lost, int friendlyChange)
        {
            var own = SideOf(lost);
            var nearby = Fixed.FromInt(Settings.MoraleNearby);
            foreach (var section in Sections.Where(s => s != lost))
                if (SideOf(section) == own)
                {
                    if ((section.Position - lost.Position).Length <= nearby) section.Shake(friendlyChange);
                }
                else if (lost.FiredOnBy.Contains(section.Id)) section.Shake(Settings.EnemyDestroyedMorale);
        }

        // An Officer's death, and the last one's: one event (MOR-019, PCH-005).
        private void OnDied(BattleOfficer dead)
        {
            var side = SideOf(dead);
            var change = Settings.OfficerDeathMorale;
            // An Officer still to arrive is not dead (PCH-005).
            if (side.Pending == null && side.Brigades.All(b => b.Officer.IsDead)) change -= Settings.LeaderlessPenalty;
            foreach (var section in side.Brigades.SelectMany(b => b.Sections)) section.Shake(change);
            if (dead.IsPlayerControlled) PassControl(side, dead);
        }

        // To the first living Officer of the side in setup order that no player has (PCH-003). With none left, no
        // Officer is controlled (PCH-006). It follows from the simulation, so it is not a command and is not logged.
        private static void PassControl(BattleSide side, BattleOfficer dead)
        {
            var handedOver = dead.IsHandedOver;
            dead.IsPlayerControlled = false;
            var next = side.Brigades.Select(b => b.Officer).FirstOrDefault(o => !o.IsDead && !o.IsPlayerControlled);
            if (next == null) return;
            next.IsPlayerControlled = true;
            // CMD-004: time still runs in the tactical view.
            next.IsHandedOver = handedOver;
        }

        /// <summary>The one entry point for actions (DLV-013). A rejected command changes nothing and is not logged.</summary>
        public CommandResult ApplyCommand(IBattleCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (Report != null) return CommandResult.Reject("The battle is over.");
            var reason = command.Validate(this);
            if (reason != null) return CommandResult.Reject(reason);
            var canonical = command.Canonical;
            command.Apply(this);
            _log.Add(new BattleLogEntry(Step, command));
            _logDigest = Sha256(_logDigest + "\n" + Step.ToString(CultureInfo.InvariantCulture) + " " + canonical);
            // A command that fires can remove the last enemy (VIC-006).
            Judge();
            return CommandResult.Accept();
        }

        /// <summary>
        /// A new battle with the same setup and seed, with each logged command applied at its step, run on to
        /// <paramref name="endStep"/>. Throws <see cref="ReplayDivergenceException"/> if the log does not reproduce.
        /// </summary>
        public static BattleState Replay(BattleSettings settings, ulong seed, BattleSetup setup, SectionTypeTable types,
            HitRules hits, BattleRules rules, IEnumerable<BattleLogEntry> log, int endStep)
        {
            var state = new BattleState(settings, seed, setup, types, hits, rules);
            foreach (var entry in log)
            {
                if (entry.Step < state.Step || entry.Step > endStep)
                    throw new ReplayDivergenceException("Log entry out of order or after the end: step " + entry.Step);
                while (state.Step < entry.Step && state.Report == null && !state.IsHeld) state.Advance();
                if (state.Step < entry.Step && state.IsHeld)
                    throw new ReplayDivergenceException("A step was logged before the battle could take it.");
                var result = state.ApplyCommand(entry.Command);
                if (!result.Accepted)
                    throw new ReplayDivergenceException("Command at step " + entry.Step + " was rejected: " + result.Reason);
            }
            while (state.Step < endStep && state.Report == null && !state.IsHeld) state.Advance();
            if (state.Step < endStep)
                throw new ReplayDivergenceException("The battle stopped at step " + state.Step + ", before the log did.");
            return state;
        }

        /// <summary>SHA-256 (lowercase hex) of the state as canonical text; the chained log digest stands in for the log.</summary>
        public string ComputeHash()
        {
            var text = new StringBuilder(string.Format(CultureInfo.InvariantCulture,
                "weirdwar.battle.v1\nstepspersecond={0}\nmaxwaypoints={6}\nseed={1}\nstep={2}\nrandom={3}\nlog={4}\ndigest={5}\n",
                Settings.StepsPerSecond, Seed, Step, Random.Position, _log.Count, _logDigest, Settings.MaxWaypoints));
            text.Append(string.Format(CultureInfo.InvariantCulture, "coverdistance={0}\nmap={1},{2} {3},{4} edges={5},{6}\n",
                Settings.CoverDistance, Map.Min.X.Raw, Map.Min.Y.Raw, Map.Max.X.Raw, Map.Max.Y.Raw, Map.SideEdges[0], Map.SideEdges[1]));
            text.Append(string.Format(CultureInfo.InvariantCulture, "movingspread={0} radius={1} spacing={2} protect={3} lowcover={4}\n",
                Settings.MovingSpread, Settings.TargetRadius.Raw, Settings.UnitSpacing.Raw, Settings.ProtectDistance.Raw, Settings.LowCoverDefence));
            text.Append("moraleevents=").Append(Settings.MoraleEventText()).Append('\n');
            text.Append("moralerecovery=").Append(Settings.MoraleRecoveryText()).Append('\n');
            text.Append("rout=").Append(RoutText()).Append('\n');
            text.Append("healing=").Append(Settings.HealingText()).Append('\n');
            text.Append("nearbycover=").Append(Settings.NearbyCoverDistance).Append('\n');
            text.Append("armourshare=").Append(Hits.ArmourShare.Raw).Append('\n');
            text.Append("officerai=").Append(Settings.OfficerAiText()).Append('\n');
            // The rest of the report follows from the Sections and Officers below.
            text.Append("winner=").Append(Report?.Winner.ToString() ?? "-").Append('\n');
            text.Append("deployment=").Append(Map.DeploymentPercent).Append('\n');
            foreach (var c in Map.Cover)
                text.Append(string.Format(CultureInfo.InvariantCulture, "cover={0},{1} {2},{3} {4}\n",
                    c.Min.X.Raw, c.Min.Y.Raw, c.Max.X.Raw, c.Max.Y.Raw, c.Height));
            foreach (var d in Map.Defences)
                text.Append(string.Format(CultureInfo.InvariantCulture, "defences={0},{1} {2},{3}\n",
                    d.Min.X.Raw, d.Min.Y.Raw, d.Max.X.Raw, d.Max.Y.Raw));
            foreach (var side in Sides)
            {
                text.Append("side=").Append(side.FactionId).Append(" awaiting=").Append(side.AwaitsOfficerChoice ? 1 : 0).Append('\n');
                // Written only when set, so that a battle on a map without zones hashes as it did.
                if (side.HasDeployed) text.Append("deployed=1\n");
                foreach (var brigade in side.Brigades)
                {
                    var officer = brigade.Officer;
                    text.Append(string.Format(CultureInfo.InvariantCulture, "brigade officer={0} x={1} y={2} facing={3}\n",
                        officer.OfficerId, officer.Position.X.Raw, officer.Position.Y.Raw, officer.Facing.Raw));
                    text.Append(string.Format(CultureInfo.InvariantCulture,
                        "health={0} heading={1} sprint={2} stepdistance={3} sprintdistance={4}\n",
                        officer.Health.Raw, officer.Heading?.Raw.ToString(CultureInfo.InvariantCulture) ?? "-",
                        officer.IsSprinting ? 1 : 0, officer.StepDistance.Raw, officer.SprintDistance.Raw));
                    // Written only when set, so that a battle with no hand-over hashes as it did.
                    if (officer.IsHandedOver) text.Append("handedover=1\n");
                    text.Append(string.Format(CultureInfo.InvariantCulture, "player={0} following={1}\n",
                        officer.IsPlayerControlled ? 1 : 0, officer.IsFollowing ? 1 : 0));
                    text.Append(string.Format(CultureInfo.InvariantCulture, "order={0} stoppending={1}",
                        officer.Order, officer.StopPending ? 1 : 0));
                    for (var i = 0; i < officer.Waypoints.Count; i++)
                        text.Append(string.Format(CultureInfo.InvariantCulture, " {0},{1},{2}",
                            officer.Waypoints[i].X.Raw, officer.Waypoints[i].Y.Raw, officer.Sprints[i] ? 1 : 0));
                    text.Append('\n');
                    text.Append(string.Format(CultureInfo.InvariantCulture, "attack={0} ground={1} protect={2}\n",
                        officer.Target?.Id ?? -1, officer.GroundTarget?.Canonical ?? "-", officer.Protected?.Id ?? -1));
                    text.Append(string.Format(CultureInfo.InvariantCulture,
                        "weapon={0} range={1} interval={2} spread={3} shots={4} damage={5} next={6}\n",
                        officer.Weapon.Id, officer.Weapon.Range, officer.FiringInterval, officer.Weapon.Spread,
                        officer.Weapon.ShotsPerFiring, officer.Weapon.Damage, officer.NextFiringStep));
                    foreach (var s in brigade.Sections)
                    {
                        text.Append(string.Format(CultureInfo.InvariantCulture,
                            "section={0} type={1} health={2} max={3} hpu={4} x={5} y={6} facing={7} start={8}\n",
                            s.Id, s.TypeId, s.Health.Raw, s.MaxHealth.Raw, s.HealthPerUnit.Raw, s.Position.X.Raw, s.Position.Y.Raw, s.Facing.Raw,
                            s.StartingHealth.Raw));
                        // Cover is hashed by its place in the map's list, or -1 for none.
                        var cover = -1;
                        var headingFor = -1;
                        for (var i = 0; i < Map.Cover.Count; i++)
                        {
                            if (Map.Cover[i] == s.Cover) cover = i;
                            if (Map.Cover[i] == s.HeadingFor) headingFor = i;
                        }
                        text.Append(string.Format(CultureInfo.InvariantCulture,
                            "order={0} stoppending={1} stepdistance={2} sprintdistance={3} cover={4}",
                            s.Order, s.StopPending ? 1 : 0, s.StepDistance.Raw, s.SprintDistance.Raw, cover));
                        for (var i = 0; i < s.Waypoints.Count; i++)
                            text.Append(string.Format(CultureInfo.InvariantCulture, " {0},{1},{2}",
                                s.Waypoints[i].X.Raw, s.Waypoints[i].Y.Raw, s.Sprints[i] ? 1 : 0));
                        text.Append('\n');
                        text.Append(string.Format(CultureInfo.InvariantCulture, "attack={0} ground={1} protect={2} following={3} advancing={4} headingfor={5}\n",
                            s.Target?.Id ?? -1, s.GroundTarget?.Canonical ?? "-", s.Protected?.Id ?? -1, s.IsFollowing ? 1 : 0, s.IsAdvancing ? 1 : 0, headingFor));
                        text.Append(string.Format(CultureInfo.InvariantCulture, "target={0} weaponkind={1} defence={2} morale={3}\n",
                            s.Type.Target, s.Type.Weapon, s.Defence.Raw, s.Morale));
                        text.Append(string.Format(CultureInfo.InvariantCulture,
                            "weapon={0} range={1} interval={2} spread={3} shots={4} damage={5} movingfire={6} next={7}\n",
                            s.Weapon.Id, s.Weapon.Range, s.FiringInterval, s.Weapon.Spread, s.Weapon.ShotsPerFiring,
                            s.Weapon.Damage, s.FiresWhileMoving ? 1 : 0, s.NextFiringStep));
                        text.Append(string.Format(CultureInfo.InvariantCulture, "lost={0} firedonby={1}\n",
                            s.HealthLost.Raw, string.Join(",", s.FiredOnBy)));
                        text.Append(string.Format(CultureInfo.InvariantCulture, "routing={0} escaped={1}\n",
                            s.IsRouting ? 1 : 0, s.HasEscaped ? 1 : 0));
                        text.Append(string.Format(CultureInfo.InvariantCulture, "startmorale={0} lastfired={1} recovery={2}\n",
                            s.StartingMorale, s.LastFiredOnStep, s.RecoveryProgress));
                        text.Append("healing=").Append(s.HealingProgress).Append('\n');
                        text.Append(string.Format(CultureInfo.InvariantCulture, "waitfrom={0} shotagain={1} leftcover={2}\n",
                            s.WaitFrom, s.ShotAgain ? 1 : 0,
                            string.Join(",", Enumerable.Range(0, Map.Cover.Count).Where(i => s.HasLeft(Map.Cover[i])))));
                        text.Append("attackers=").Append(string.Join(" ", s.Attackers.Select(a =>
                            a.Key.ToString(CultureInfo.InvariantCulture) + ":" + a.Value.ToString(CultureInfo.InvariantCulture)))).Append('\n');
                    }
                }
            }
            // Written only when there is one, so that a battle without reinforcements hashes as it did.
            for (var i = 0; i < Sides.Count; i++)
                if (Sides[i].Pending is BattleBrigade late)
                {
                    text.Append(string.Format(CultureInfo.InvariantCulture, "pending={0} at={1} officer={2} x={3} y={4} facing={5}\n",
                        i, Sides[i].ArrivalStep, late.Officer.OfficerId, late.Officer.Position.X.Raw, late.Officer.Position.Y.Raw,
                        late.Officer.Facing.Raw));
                    foreach (var s in late.Sections)
                        text.Append(string.Format(CultureInfo.InvariantCulture, "pendingsection={0} type={1} health={2} x={3} y={4} facing={5} morale={6} defence={7}\n",
                            s.Id, s.TypeId, s.Health.Raw, s.Position.X.Raw, s.Position.Y.Raw, s.Facing.Raw, s.Morale, s.Defence.Raw));
                }
            foreach (var shot in _shots)
                text.Append(string.Format(CultureInfo.InvariantCulture, "shot={0},{1} direction={2} end={3},{4} hit={5} section={6} unit={7} officer={8} hitofficer={9} lowcover={10}\n",
                    shot.ShooterSectionId, shot.ShooterUnit, shot.Direction.Raw, shot.End.X.Raw, shot.End.Y.Raw, shot.Kind,
                    shot.Section?.Id ?? -1, shot.Unit, shot.ShooterOfficerId, shot.Officer?.Id ?? -1, shot.LowCoverDefence.Raw));
            return Sha256(text.ToString());
        }

        private static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
            {
                var hex = new StringBuilder();
                foreach (var b in sha.ComputeHash(Encoding.UTF8.GetBytes(text)))
                    hex.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }
    }
}
