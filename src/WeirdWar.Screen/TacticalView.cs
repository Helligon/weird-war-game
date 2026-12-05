using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WeirdWar.Core.Battle;

namespace WeirdWar.Screen
{
    /// <summary>How the tactical view looks and handles. These have no parameter ID: they are looks and feel.</summary>
    public sealed class TacticalSettings
    {
        /// <summary>How long the camera takes each way (PCH-011).</summary>
        public double SweepSeconds { get; set; } = 0.6;

        /// <summary>The camera's height, as a share of the least that shows the whole map.</summary>
        public double HeightScale { get; set; } = 1.1;

        /// <summary>How near a Unit a click must be to select its Section, in metres.</summary>
        public double PickRadius { get; set; } = 3;

        /// <summary>The radius of the area Target ground covers, in metres (CMD-009): data, from battle.json.</summary>
        public int GroundAreaRadius { get; set; } = BattleSettings.LoadShippedGroundAreaRadius();
    }

    /// <summary>
    /// A camera in metres on the battlefield plane. Yaw is the way it faces, in degrees anticlockwise from east, and
    /// Pitch how far it looks down from level. At 90, the yaw is the way that is up on the screen.
    /// </summary>
    public readonly struct ViewPose
    {
        public ViewPose(float x, float y, float height, float yaw, float pitch)
        {
            X = x;
            Y = y;
            Height = height;
            Yaw = yaw;
            Pitch = pitch;
        }

        public float X { get; }
        public float Y { get; }
        public float Height { get; }
        public float Yaw { get; }
        public float Pitch { get; }
    }

    /// <summary>
    /// The orders given by button or key. With Move, by a click on the ground, they are all the player is offered:
    /// no ability (CMD-013, PCH-008) and no formation (CMD-015).
    /// </summary>
    public enum TacticalOrder
    {
        Stop,
        ClearWaypoints,
        FallBack,

        /// <summary>Waits for a click on the ground (CMD-009).</summary>
        TargetGround,

        /// <summary>Waits for a click on an allied Section (CMD-010).</summary>
        Protect,
    }

    /// <summary>
    /// Switches between third person and the tactical view straight above the map (CMD-001, PCH-011), where one
    /// friendly Section (CMD-016) or uncontrolled friendly Officer (CMD-018) at a time is selected and ordered by command
    /// (DLV-013). The battle is paused from the switch until the camera is back
    /// behind the Officer (CMD-002, CMP-005), unless the player resumes time in the view, when the AI has the player's
    /// Officer (CMD-004). With no Officer left it is the only view (PCH-006). Pausing and selecting are not part of the
    /// battle's state.
    /// Before a battle on a map with zones starts it is also the deployment screen: the only view until the player has
    /// finished, where Sections are selected and placed (DEP-001).
    /// </summary>
    public sealed class TacticalView
    {
        private readonly SkirmishSession _session;
        private readonly OfficerControls _controls;

        // Where each Section or Officer told to fall back is going, so that its order can be named (CMD-011).
        private readonly Dictionary<string, FixedVector2> _fallingBack = new Dictionary<string, FixedVector2>();

        // CMD-018: a Section and an Officer are offered the same.
        private static readonly TacticalOrder[] AllOrders = (TacticalOrder[])Enum.GetValues(typeof(TacticalOrder));

        // 0 is third person, 1 the tactical view.
        private double _progress;

        public TacticalView(SkirmishSession session, OfficerControls controls, TacticalSettings settings)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _controls = controls ?? throw new ArgumentNullException(nameof(controls));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public TacticalSettings Settings { get; }

        /// <summary>Whether the tactical view is the one switched to, even while the camera is still on its way.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Whether the view is anything but third person: the Officer then gets no input.</summary>
        public bool Active => Deploying || IsOpen || _progress > 0;

        /// <summary>Whether the player's side has yet to finish deploying, on a map with zones (DEP-001).</summary>
        public bool Deploying => _session.State.Map.DeploymentPercent > 0
            && !_session.State.Sides[_session.OwnSide].HasDeployed;

        /// <summary>The played side's zone while it deploys, in metres, otherwise null (DEP-009).</summary>
        public GroundRect? Zone => Deploying && _session.State.Map.DeploymentZone(_session.OwnSide) is DeploymentZone zone
            ? GroundRect.Between(zone.Min, zone.Max) : (GroundRect?)null;

        /// <summary>Whether the player has resumed time in the view (CMD-002).</summary>
        public bool TimeRunning { get; private set; }

        /// <summary>Whether the camera has arrived above the map.</summary>
        public bool Arrived => Deploying || (IsOpen && _progress >= 1);

        /// <summary><see cref="BattleSection.Id"/> of the one selected Section.</summary>
        public int? SelectedSectionId { get; private set; }

        /// <summary><see cref="BattleOfficer.Id"/> of the one selected Officer; no Section is selected with it.</summary>
        public int? SelectedOfficerId { get; private set; }

        /// <summary>The label key of what is selected, or null.</summary>
        public string? SelectedKey =>
            // One that has left the battle while time ran is selected no longer.
            Selected() is BattleSection section ? "section-" + section.Id.ToString(CultureInfo.InvariantCulture)
            : SelectedOfficer() is BattleOfficer officer ? "officer-" + officer.Id.ToString(CultureInfo.InvariantCulture)
            : null;

        /// <summary>The orders the selection may be given by button or key.</summary>
        public IReadOnlyList<TacticalOrder> Offered => SelectedKey != null && !Deploying ? AllOrders : Array.Empty<TacticalOrder>();

        /// <summary>Why the battle refused the last order to the selection, or null.</summary>
        public string? Refusal { get; private set; }

        /// <summary>The order waiting for its click, or null.</summary>
        public TacticalOrder? Awaiting { get; private set; }

        /// <summary>
        /// From the selected Section or Officer to the enemy Section it targets, in metres, or null when there is none
        /// still in the battle (CMD-026, CMD-018).
        /// </summary>
        public ((float X, float Y) From, (float X, float Y) To)? TargetLine
        {
            get
            {
                var section = Selected();
                var officer = SelectedOfficer();
                var target = section?.Target ?? officer?.Target;
                if (!InBattle(target)) return null;
                return (Metres(section?.Position ?? officer!.Position), Metres(target!.Position));
            }
        }

        /// <summary>The selection's current order in words, or null with nothing selected.</summary>
        public string? OrderText
        {
            get
            {
                if (SelectedOfficer() is BattleOfficer officer)
                    return Words(officer.Order, officer.Waypoints, officer.StopPending,
                        officer.Target, officer.GroundTarget, officer.Protected);
                return Selected() is BattleSection section
                    ? Words(section.Order, section.Waypoints, section.StopPending,
                        section.Target, section.GroundTarget, section.Protected)
                    : null;
            }
        }

        private string Words(SectionOrder order, IReadOnlyList<FixedVector2> waypoints, bool stopPending,
            BattleSection? target, GroundArea? ground, BattleSection? ward)
        {
            if (order == SectionOrder.Holding) return "Holding";
            if (order == SectionOrder.Moving) return Moving(waypoints, stopPending);
            return InBattle(target) ? "Targeting"
                : ground != null ? "Targeting ground"
                : InBattle(ward) ? "Protecting"
                : "No orders";
        }

        private string Moving(IReadOnlyList<FixedVector2> waypoints, bool stopPending)
        {
            if (waypoints.Count == 1 && _fallingBack.TryGetValue(SelectedKey!, out var edge) && waypoints[0].Equals(edge))
                return "Falling back";
            return string.Format(CultureInfo.InvariantCulture, "Moving: {0} of {1} waypoints{2}",
                waypoints.Count, _session.State.Settings.MaxWaypoints, stopPending ? ", then hold" : "");
        }

        /// <summary>
        /// The selection's position and then its queued waypoints, in metres. Empty when it has none queued.
        /// </summary>
        public IReadOnlyList<(float X, float Y)> Route =>
            Selected() is BattleSection section ? Way(section.Position, section.Waypoints)
            : SelectedOfficer() is BattleOfficer officer ? Way(officer.Position, officer.Waypoints)
            : Array.Empty<(float X, float Y)>();

        private static IReadOnlyList<(float X, float Y)> Way(FixedVector2 from, IReadOnlyList<FixedVector2> waypoints) =>
            waypoints.Count > 0
                ? new[] { from }.Concat(waypoints).Select(Metres).ToList()
                : (IReadOnlyList<(float X, float Y)>)Array.Empty<(float X, float Y)>();

        /// <summary>One frame of input. Returns the commands sent.</summary>
        public IReadOnlyList<IBattleCommand> Update(OfficerInput input, double seconds, float aspect)
        {
            var sent = new List<IBattleCommand>();
            _controls.Follow();
            if (Deploying)
            {
                if (input.Deselect) Choose(null);
                else if (input.Click) Place(input, aspect, sent);
                return sent;
            }
            if (NoOfficerLeft)
            {
                // PCH-006: there is nowhere to sweep from or back to.
                if (!IsOpen) Open(sent);
                _progress = 1;
            }
            else if (input.SwitchView) Switch(sent);
            if (!Active)
            {
                sent.AddRange(_controls.Update(input, seconds));
                return sent;
            }

            var step = seconds / Settings.SweepSeconds;
            _progress = Math.Max(0, Math.Min(1, _progress + (IsOpen ? step : -step)));
            if (input.ToggleTime) ToggleTime(sent);
            _session.Runner.Paused = Active && !TimeRunning;
            if (input.Deselect) Choose(null);
            else if (input.Click && Arrived) Click(input, aspect, sent);
            if (input.StopOrder) Give(TacticalOrder.Stop, sent);
            if (input.ClearOrder) Give(TacticalOrder.ClearWaypoints, sent);
            if (input.FallBackOrder) Give(TacticalOrder.FallBack, sent);
            if (input.TargetGroundOrder) Give(TacticalOrder.TargetGround, sent);
            if (input.ProtectOrder) Give(TacticalOrder.Protect, sent);
            return sent;
        }

        /// <summary>
        /// Ends the player's deployment, by command (DEP-001, DLV-013), and goes behind the Officer. Returns the commands
        /// sent.
        /// </summary>
        public IReadOnlyList<IBattleCommand> FinishDeploying()
        {
            var sent = new List<IBattleCommand>();
            if (!Deploying) return sent;
            Choose(null);
            Command(new FinishDeployingCommand(_session.OwnSide), sent);
            return sent;
        }

        // A click on a friendly Unit selects its Section; elsewhere it places the selected one, which the battle may
        // refuse (DEP-001, DEP-009). It stays selected, to be moved again.
        private void Place(OfficerInput input, float aspect, List<IBattleCommand> sent)
        {
            var picked = Pick(input, aspect).Section;
            if (picked != null && Own().Contains(picked)) Choose(picked.Id);
            else if (SelectedSectionId is int id)
            {
                var (east, north) = Under(input, aspect, 0);
                Send(new PlaceSectionCommand(id, new FixedVector2(ToFixed(east), ToFixed(north))), sent);
            }
        }

        /// <summary>Selects a friendly Section, in the tactical view only (CMD-001).</summary>
        public bool Select(int sectionId)
        {
            if (!IsOpen || !Own().Any(s => s.Id == sectionId)) return false;
            Choose(sectionId);
            return true;
        }

        /// <summary>Selects a friendly Officer the player does not control, in the tactical view only (CMD-018).</summary>
        public bool SelectOfficer(int officerId)
        {
            if (!IsOpen || !OwnOfficers().Any(o => o.Id == officerId)) return false;
            Choose(null, officerId);
            return true;
        }

        /// <summary>Gives the selection an order, as its button does. Returns the commands sent.</summary>
        public IReadOnlyList<IBattleCommand> Give(TacticalOrder order)
        {
            var sent = new List<IBattleCommand>();
            Give(order, sent);
            return sent;
        }

        private void Give(TacticalOrder order, List<IBattleCommand> sent)
        {
            if (!Offered.Contains(order)) return;
            if (order == TacticalOrder.TargetGround || order == TacticalOrder.Protect)
            {
                Awaiting = order;
                Refusal = null;
                return;
            }
            Awaiting = null;
            if (SelectedOfficerId is int officer)
                Send(order == TacticalOrder.Stop ? new OfficerHoldCommand(officer)
                    : order == TacticalOrder.ClearWaypoints ? new OfficerClearWaypointsCommand(officer)
                    : (IBattleCommand)new OfficerFallBackCommand(officer), sent);
            else if (SelectedSectionId is int id)
                Send(order == TacticalOrder.Stop ? new StopCommand(id)
                    : order == TacticalOrder.ClearWaypoints ? new ClearWaypointsCommand(id)
                    : (IBattleCommand)new FallBackCommand(id), sent);
            var waypoints = SelectedOfficer()?.Waypoints ?? Selected()?.Waypoints;
            if (order == TacticalOrder.FallBack && Refusal == null && waypoints?.Count == 1)
                _fallingBack[SelectedKey!] = waypoints[0];
        }

        private void Send(IBattleCommand command, List<IBattleCommand> sent)
        {
            Refusal = _session.State.ApplyCommand(command).Reason;
            sent.Add(command);
        }

        private void Choose(int? sectionId, int? officerId = null)
        {
            SelectedSectionId = sectionId;
            SelectedOfficerId = officerId;
            Refusal = null;
            Awaiting = null;
        }

        private static bool InBattle(BattleSection? section) =>
            section != null && !section.IsDestroyed && !section.HasEscaped;

        private static (float X, float Y) Metres(FixedVector2 point) =>
            (SkirmishSession.Metres(point.X), SkirmishSession.Metres(point.Y));

        private BattleSection? Selected() => Own().FirstOrDefault(s => s.Id == SelectedSectionId);

        private BattleOfficer? SelectedOfficer() => OwnOfficers().FirstOrDefault(o => o.Id == SelectedOfficerId);

        /// <summary>Where the camera now is, or null in third person with no Officer to be behind.</summary>
        public ViewPose? Camera(float aspect)
        {
            if (Deploying) return Above(aspect);
            if (!(_controls.Camera is CameraPose third)) return Active ? Above(aspect) : (ViewPose?)null;
            var (east, north) = (third.LookX - third.X, third.LookY - third.Y);
            var behind = new ViewPose(third.X, third.Y, third.Height,
                Degrees(Math.Atan2(north, east)),
                Degrees(Math.Atan2(third.Height, Math.Sqrt(east * east + north * north))));
            if (_progress <= 0) return behind;
            var above = Above(aspect);
            if (_progress >= 1) return above;

            // Slow at both ends.
            var t = (float)(_progress * _progress * (3 - 2 * _progress));
            float Between(float from, float to) => from + (to - from) * t;
            return new ViewPose(Between(behind.X, above.X), Between(behind.Y, above.Y),
                Between(behind.Height, above.Height),
                // The short way round.
                behind.Yaw + (float)Math.IEEERemainder(above.Yaw - behind.Yaw, 360) * t,
                Between(behind.Pitch, above.Pitch));
        }

        /// <summary>
        /// Resumes or pauses time with the view open (CMD-002), handing the player's Officer to the AI the first time it
        /// runs (CMD-004). Returns the commands sent.
        /// </summary>
        public IReadOnlyList<IBattleCommand> ToggleTime()
        {
            var sent = new List<IBattleCommand>();
            ToggleTime(sent);
            return sent;
        }

        private void ToggleTime(List<IBattleCommand> sent)
        {
            if (!IsOpen || _session.Result != null) return;
            TimeRunning = !TimeRunning;
            _session.Runner.Paused = Active && !TimeRunning;
            _controls.Follow();
            if (TimeRunning && _controls.Officer is BattleOfficer officer && !officer.IsHandedOver)
                Command(new OfficerHandOverCommand(officer.Id), sent);
        }

        private bool NoOfficerLeft => !_session.State.AwaitsOfficerChoice && _session.Result == null
            && _session.State.Sides[_session.OwnSide].Brigades.All(b => b.Officer.IsDead);

        private void Switch(List<IBattleCommand> sent)
        {
            if (IsOpen)
            {
                IsOpen = false;
                TimeRunning = false;
                _session.Runner.Paused = true;
                if (_controls.Officer is BattleOfficer officer && officer.IsHandedOver)
                {
                    Command(new OfficerTakeBackCommand(officer.Id), sent);
                    _controls.FaceAsOfficer();
                }
                Choose(null);
                return;
            }
            if (_controls.Officer == null || _session.State.AwaitsOfficerChoice || _session.Result != null) return;
            Open(sent);
        }

        // CMD-002: it opens paused.
        private void Open(List<IBattleCommand> sent)
        {
            sent.AddRange(_controls.Suspend());
            IsOpen = true;
            _session.Runner.Paused = true;
        }

        // Not an order to the selection, so any refusal shown stays.
        private void Command(IBattleCommand command, List<IBattleCommand> sent)
        {
            _session.State.ApplyCommand(command);
            sent.Add(command);
        }

        // Straight above the middle of the map, the player's own edge at the bottom, high enough to show all of it.
        private ViewPose Above(float aspect)
        {
            var map = _session.State.Map;
            var ground = GroundRect.Between(map.Min, map.Max);
            var edge = map.SideEdges[_session.OwnSide];
            var sideways = edge == BattleEdge.West || edge == BattleEdge.East;
            var up = (sideways ? ground.Width : ground.Depth) + 2 * BattleView.EdgeWidth;
            var across = (sideways ? ground.Depth : ground.Width) + 2 * BattleView.EdgeWidth
                // BMP-007: a backdrop is at the left or right here.
                + (_session.Backdrop == null ? 0 : 2 * BattleView.BackdropReach);
            var half = Math.Max(up, across / aspect) / 2;
            var height = (float)(half / HalfSlope() * Settings.HeightScale);
            var yaw = edge == BattleEdge.West ? 0 : edge == BattleEdge.South ? 90 : edge == BattleEdge.East ? 180 : 270;
            return new ViewPose(ground.X, ground.Y, height, yaw, 90);
        }

        private double HalfSlope() => Math.Tan(_controls.Settings.FieldOfView * Math.PI / 360);

        // With an order waiting, the click gives it. Otherwise a click on a friendly Unit selects its Section, one on an
        // uncontrolled friendly Officer selects it (CMD-018), one on an enemy Unit has the selection target that
        // Section (CMD-008) and elsewhere it is a waypoint (CMD-005).
        private void Click(OfficerInput input, float aspect, List<IBattleCommand> sent)
        {
            var (picked, away) = Awaiting == TacticalOrder.TargetGround ? (null, double.MaxValue) : Pick(input, aspect);
            if (Awaiting == null)
            {
                // The nearer of an Officer and a Unit is the one clicked.
                if (PickOfficer(input, aspect, away) is BattleOfficer officer)
                {
                    Choose(null, officer.Id);
                    return;
                }
                if (picked != null && Own().Contains(picked))
                {
                    Choose(picked.Id);
                    return;
                }
            }
            if (SelectedKey == null) return;
            // CMD-018: an Officer takes its own commands for the same orders.
            var officerId = SelectedOfficerId;
            if (Awaiting == TacticalOrder.Protect)
            {
                // Empty ground names no Section: it goes on waiting. Who may be protected is the battle's to say.
                if (picked == null) return;
                Send(officerId is int id ? new OfficerProtectCommand(id, picked.Id)
                    : (IBattleCommand)new ProtectCommand(SelectedSectionId!.Value, picked.Id), sent);
            }
            else if (picked != null)
            {
                Send(officerId is int id ? new OfficerTargetCommand(id, picked.Id)
                    : (IBattleCommand)new TargetCommand(SelectedSectionId!.Value, picked.Id), sent);
            }
            else
            {
                var (east, north) = Under(input, aspect, 0);
                var point = new FixedVector2(ToFixed(east), ToFixed(north));
                var radius = Fixed.FromInt(Settings.GroundAreaRadius);
                if (Awaiting == TacticalOrder.TargetGround)
                    Send(officerId is int id ? new OfficerTargetGroundCommand(id, point, radius)
                        : (IBattleCommand)new TargetGroundCommand(SelectedSectionId!.Value, point, radius), sent);
                else
                    Send(officerId is int id ? new OfficerWaypointsCommand(id, input.Sprint, point)
                        : (IBattleCommand)new MoveCommand(SelectedSectionId!.Value, input.Sprint, point), sent);
            }
            Awaiting = null;
        }

        // The point at this height under the pointer, which is 0 to 1 across the view, from its left and its foot.
        private (double X, double Y) Under(OfficerInput input, float aspect, double height)
        {
            var camera = Above(aspect);
            var half = (camera.Height - height) * HalfSlope();
            var right = (input.PointerX - 0.5) * 2 * half * aspect;
            var up = (input.PointerY - 0.5) * 2 * half;
            var yaw = camera.Yaw * Math.PI / 180;
            return (camera.X + up * Math.Cos(yaw) + right * Math.Sin(yaw),
                camera.Y + up * Math.Sin(yaw) - right * Math.Cos(yaw));
        }

        private static Fixed ToFixed(double metres) => Fixed.FromRaw((long)Math.Round(metres * Fixed.One.Raw));

        // The Section, of either side, with the Unit nearest the pointer, and how near.
        private (BattleSection? Section, double Away) Pick(OfficerInput input, float aspect)
        {
            var (x, y) = Under(input, aspect, BattleView.UnitHeight / 2);
            var nearest = _session.State.Sides.SelectMany(side => side.Brigades).SelectMany(b => b.Sections)
                .Where(InBattle)
                .SelectMany(s => s.UnitPositions.Select(p => (Section: s, Away: Away(p, x, y))))
                .Where(u => u.Away <= Settings.PickRadius)
                .OrderBy(u => u.Away)
                .FirstOrDefault();
            return nearest.Section == null ? (null, double.MaxValue) : nearest;
        }

        // The Officer that may be selected nearest the pointer, if nearer than <paramref name="than"/>.
        private BattleOfficer? PickOfficer(OfficerInput input, float aspect, double than)
        {
            var (x, y) = Under(input, aspect, BattleView.OfficerHeight / 2);
            return OwnOfficers()
                .Where(o => Away(o.Position, x, y) <= Settings.PickRadius && Away(o.Position, x, y) < than)
                .OrderBy(o => Away(o.Position, x, y))
                .FirstOrDefault();
        }

        private static double Away(FixedVector2 point, double x, double y)
        {
            var (dx, dy) = (SkirmishSession.Metres(point.X) - x, SkirmishSession.Metres(point.Y) - y);
            return Math.Sqrt(dx * dx + dy * dy);
        }

        private IEnumerable<BattleSection> Own() => _session.State.Sides[_session.OwnSide].Brigades
            .SelectMany(b => b.Sections).Where(InBattle);

        // CMD-018: never the Officer the player controls.
        private IEnumerable<BattleOfficer> OwnOfficers() => _session.State.Sides[_session.OwnSide].Brigades
            .Select(b => b.Officer).Where(o => !o.IsPlayerControlled && !o.IsDead);

        private static float Degrees(double radians) => (float)(radians * 180 / Math.PI);
    }
}
