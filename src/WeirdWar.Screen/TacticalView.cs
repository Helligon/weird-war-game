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
    public enum TacticalOrder { Stop, ClearWaypoints, FallBack }

    /// <summary>
    /// Switches between third person and the tactical view straight above the map (CMD-001, PCH-011), where one
    /// friendly Section at a time is selected (CMD-016) and ordered by command (DLV-013). The battle is paused from the switch until the camera is back
    /// behind the Officer (CMD-002, CMP-005). Pausing and selecting are not part of the battle's state.
    /// </summary>
    public sealed class TacticalView
    {
        private readonly SkirmishSession _session;
        private readonly OfficerControls _controls;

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
        public bool Active => IsOpen || _progress > 0;

        /// <summary>Whether the camera has arrived above the map.</summary>
        public bool Arrived => IsOpen && _progress >= 1;

        /// <summary><see cref="BattleSection.Id"/> of the one selected Section.</summary>
        public int? SelectedSectionId { get; private set; }

        /// <summary>Why the battle refused the last order to the selected Section, or null.</summary>
        public string? Refusal { get; private set; }

        /// <summary>The selected Section's current order in words, or null with none selected.</summary>
        public string? OrderText
        {
            get
            {
                if (!(Selected() is BattleSection section)) return null;
                if (section.Order == SectionOrder.Holding) return "Holding";
                if (section.Order != SectionOrder.Moving) return "No orders";
                return string.Format(CultureInfo.InvariantCulture, "Moving: {0} of {1} waypoints{2}",
                    section.Waypoints.Count, _session.State.Settings.MaxWaypoints,
                    section.StopPending ? ", then hold" : "");
            }
        }

        /// <summary>
        /// The selected Section's position and then its queued waypoints, in metres. Empty when it has none queued.
        /// </summary>
        public IReadOnlyList<(float X, float Y)> Route => Selected() is BattleSection section && section.Waypoints.Count > 0
            ? new[] { section.Position }.Concat(section.Waypoints)
                .Select(p => (SkirmishSession.Metres(p.X), SkirmishSession.Metres(p.Y))).ToList()
            : (IReadOnlyList<(float X, float Y)>)Array.Empty<(float X, float Y)>();

        /// <summary>One frame of input. Returns the commands sent.</summary>
        public IReadOnlyList<IBattleCommand> Update(OfficerInput input, double seconds, float aspect)
        {
            var sent = new List<IBattleCommand>();
            if (input.SwitchView) Switch(sent);
            if (!Active) return _controls.Update(input, seconds);

            var step = seconds / Settings.SweepSeconds;
            _progress = Math.Max(0, Math.Min(1, _progress + (IsOpen ? step : -step)));
            _session.Runner.Paused = Active;
            if (input.Deselect) Choose(null);
            else if (input.Click && Arrived) Click(input, aspect, sent);
            if (input.StopOrder) Give(TacticalOrder.Stop, sent);
            if (input.ClearOrder) Give(TacticalOrder.ClearWaypoints, sent);
            if (input.FallBackOrder) Give(TacticalOrder.FallBack, sent);
            return sent;
        }

        /// <summary>Selects a friendly Section, in the tactical view only (CMD-001).</summary>
        public bool Select(int sectionId)
        {
            if (!IsOpen || !Own().Any(s => s.Id == sectionId)) return false;
            Choose(sectionId);
            return true;
        }

        /// <summary>Gives the selected Section an order, as its button does. Returns the commands sent.</summary>
        public IReadOnlyList<IBattleCommand> Give(TacticalOrder order)
        {
            var sent = new List<IBattleCommand>();
            Give(order, sent);
            return sent;
        }

        private void Give(TacticalOrder order, List<IBattleCommand> sent)
        {
            if (!(SelectedSectionId is int id)) return;
            Send(order == TacticalOrder.Stop ? new StopCommand(id)
                : order == TacticalOrder.ClearWaypoints ? new ClearWaypointsCommand(id)
                : (IBattleCommand)new FallBackCommand(id), sent);
        }

        private void Send(IBattleCommand command, List<IBattleCommand> sent)
        {
            Refusal = _session.State.ApplyCommand(command).Reason;
            sent.Add(command);
        }

        private void Choose(int? sectionId)
        {
            SelectedSectionId = sectionId;
            Refusal = null;
        }

        private BattleSection? Selected() => Own().FirstOrDefault(s => s.Id == SelectedSectionId);

        /// <summary>Where the camera now is, or null when there is no Officer to be behind.</summary>
        public ViewPose? Camera(float aspect)
        {
            if (!(_controls.Camera is CameraPose third)) return null;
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

        private void Switch(List<IBattleCommand> sent)
        {
            if (IsOpen)
            {
                IsOpen = false;
                Choose(null);
                return;
            }
            _controls.Follow();
            if (_controls.Officer == null || _session.State.AwaitsOfficerChoice || _session.Result != null) return;
            sent.AddRange(_controls.Suspend());
            IsOpen = true;
            _session.Runner.Paused = true;
        }

        // Straight above the middle of the map, the player's own edge at the bottom, high enough to show all of it.
        private ViewPose Above(float aspect)
        {
            var map = _session.State.Map;
            var ground = GroundRect.Between(map.Min, map.Max);
            var edge = map.SideEdges[_session.OwnSide];
            var sideways = edge == BattleEdge.West || edge == BattleEdge.East;
            var up = (sideways ? ground.Width : ground.Depth) + 2 * BattleView.EdgeWidth;
            var across = (sideways ? ground.Depth : ground.Width) + 2 * BattleView.EdgeWidth;
            var half = Math.Max(up, across / aspect) / 2;
            var height = (float)(half / HalfSlope() * Settings.HeightScale);
            var yaw = edge == BattleEdge.West ? 0 : edge == BattleEdge.South ? 90 : edge == BattleEdge.East ? 180 : 270;
            return new ViewPose(ground.X, ground.Y, height, yaw, 90);
        }

        private double HalfSlope() => Math.Tan(_controls.Settings.FieldOfView * Math.PI / 360);

        // A click on a friendly Unit selects its Section; elsewhere it is a waypoint for the selected one (CMD-005).
        private void Click(OfficerInput input, float aspect, List<IBattleCommand> sent)
        {
            if (Pick(input, aspect) is int picked) Choose(picked);
            else if (SelectedSectionId is int id)
            {
                var (east, north) = Under(input, aspect, 0);
                Send(new MoveCommand(id, input.Sprint, new FixedVector2(ToFixed(east), ToFixed(north))), sent);
            }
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

        private int? Pick(OfficerInput input, float aspect)
        {
            var (x, y) = Under(input, aspect, BattleView.UnitHeight / 2);

            double Away(FixedVector2 unit)
            {
                var (dx, dy) = (SkirmishSession.Metres(unit.X) - x, SkirmishSession.Metres(unit.Y) - y);
                return Math.Sqrt(dx * dx + dy * dy);
            }

            return Own()
                .SelectMany(s => s.UnitPositions.Select(p => (s.Id, Away: Away(p))))
                .Where(u => u.Away <= Settings.PickRadius)
                .OrderBy(u => u.Away)
                .Select(u => (int?)u.Id)
                .FirstOrDefault();
        }

        private IEnumerable<BattleSection> Own() => _session.State.Sides[_session.OwnSide].Brigades
            .SelectMany(b => b.Sections).Where(s => !s.IsDestroyed && !s.HasEscaped);

        private static float Degrees(double radians) => (float)(radians * 180 / Math.PI);
    }
}
