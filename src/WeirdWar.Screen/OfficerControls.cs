using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Battle;

namespace WeirdWar.Screen
{
    /// <summary>What the keyboard and mouse hold in one frame. The host reads them; this says what they mean.</summary>
    public struct OfficerInput
    {
        public bool Forward;
        public bool Back;
        public bool Left;
        public bool Right;
        public bool Sprint;

        /// <summary>Mouse movement sideways this frame, in pixels, right positive.</summary>
        public double LookX;

        /// <summary>The fire button went down this frame.</summary>
        public bool Click;

        /// <summary>The key that frees the mouse went down this frame.</summary>
        public bool Free;

        /// <summary>The key that switches between third person and the tactical view went down this frame.</summary>
        public bool SwitchView;

        /// <summary>The button that drops the tactical view's selection went down this frame.</summary>
        public bool Deselect;

        /// <summary>The Stop key went down this frame (tactical view).</summary>
        public bool StopOrder;

        /// <summary>The Clear waypoints key went down this frame (tactical view).</summary>
        public bool ClearOrder;

        /// <summary>The Fall back key went down this frame (tactical view).</summary>
        public bool FallBackOrder;

        /// <summary>The Target ground key went down this frame (tactical view, CMD-009).</summary>
        public bool TargetGroundOrder;

        /// <summary>The Protect key went down this frame (tactical view, CMD-010).</summary>
        public bool ProtectOrder;

        /// <summary>The key that resumes or pauses time went down this frame (tactical view, CMD-002).</summary>
        public bool ToggleTime;

        /// <summary>Where the pointer is, 0 to 1 across the view from its left, for the tactical view.</summary>
        public double PointerX;

        /// <summary>Where the pointer is, 0 to 1 up the view from its foot.</summary>
        public double PointerY;
    }

    /// <summary>
    /// How the third-person view looks and handles, all in one place. These have no parameter ID: they are looks and
    /// feel, not game values. The distances and sensitivity start from Spike 2's (PCH-010).
    /// </summary>
    public sealed class ThirdPersonSettings
    {
        /// <summary>How far behind the Officer the camera sits, in metres.</summary>
        public float Distance { get; set; } = 9;

        /// <summary>How high the camera sits, in metres.</summary>
        public float Height { get; set; } = 6;

        /// <summary>How far ahead of the Officer the camera looks, which fixes its pitch, in metres.</summary>
        public float LookAhead { get; set; } = 8;

        public float FieldOfView { get; set; } = 60;

        /// <summary>Turn for each pixel the mouse moves.</summary>
        public double DegreesPerPixel { get; set; } = 0.17;

        /// <summary>See <see cref="EasedTurn"/>.</summary>
        public double EasingSeconds { get; set; } = 0.12;

        public float AimLineStart { get; set; } = 8;
        public float AimLineEnd { get; set; } = 20;
    }

    /// <summary>Where the third-person camera is and the ground point it looks at, in metres on the battlefield plane.</summary>
    public readonly struct CameraPose
    {
        public CameraPose(float x, float y, float height, float lookX, float lookY)
        {
            X = x;
            Y = y;
            Height = height;
            LookX = lookX;
            LookY = lookY;
        }

        public float X { get; }
        public float Y { get; }
        public float Height { get; }
        public float LookX { get; }
        public float LookY { get; }
    }

    /// <summary>
    /// Turns input into the player's Officer's commands (PCH-001, PCH-009, PCH-010) and places the camera behind it.
    /// It only ever commands that Officer, never a Section or a Unit (PCH-004), and changes state only through
    /// commands (DLV-013). The Officer is aimed where the eased camera points, so shots go where the player looks.
    /// </summary>
    public sealed class OfficerControls
    {
        private const double AngleUnits = 4294967296.0;

        private readonly SkirmishSession _session;
        private EasedTurn _turn;

        // The step of the last aim and move sent: only one of each counts in a step, so no more are sent.
        private int _aimStep = -1;
        private int _moveStep = -1;

        // A click whose shot waits for the aim to catch up in the next step (PCH-012).
        private bool _fire;

        public OfficerControls(SkirmishSession session, ThirdPersonSettings settings)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _turn = new EasedTurn(settings.EasingSeconds);
            Follow();
        }

        public ThirdPersonSettings Settings { get; }

        /// <summary>The Officer being played, or null when no player's Officer is left (PCH-006).</summary>
        public BattleOfficer? Officer { get; private set; }

        /// <summary>Whether the mouse is held by the game. While it is not, the Officer gets no input.</summary>
        public bool Captured { get; private set; } = true;

        /// <summary>The way the camera points.</summary>
        public FixedAngle Aim => FixedAngle.FromRaw(unchecked((uint)(long)Math.Round(_turn.Current * AngleUnits)));

        public CameraPose? Camera
        {
            get
            {
                if (Officer == null) return null;
                var x = SkirmishSession.Metres(Officer.Position.X);
                var y = SkirmishSession.Metres(Officer.Position.Y);
                var east = (float)Math.Cos(_turn.Current * 2 * Math.PI);
                var north = (float)Math.Sin(_turn.Current * 2 * Math.PI);
                return new CameraPose(x - east * Settings.Distance, y - north * Settings.Distance, Settings.Height,
                    x + east * Settings.LookAhead, y + north * Settings.LookAhead);
            }
        }

        /// <summary>Frees the mouse, as when the window loses focus.</summary>
        public void Release() => Captured = false;

        /// <summary>
        /// Drops what is held or waiting, as when the tactical view opens: the Officer is stopped and a click not yet
        /// fired is forgotten. Returns the commands sent.
        /// </summary>
        public IReadOnlyList<IBattleCommand> Suspend()
        {
            var sent = new List<IBattleCommand>();
            Follow();
            _fire = false;
            _moveStep = -1;
            if (Officer?.Heading != null) Send(sent, new OfficerStopCommand(Officer.Id));
            return sent;
        }

        /// <summary>One frame of input. Returns the commands sent, whether or not the battle accepted them.</summary>
        public IReadOnlyList<IBattleCommand> Update(OfficerInput input, double seconds)
        {
            var sent = new List<IBattleCommand>();
            Follow();
            // The picker has the mouse: nothing pressed there is meant for an Officer.
            if (_session.State.AwaitsOfficerChoice) return sent;
            // The click that takes the mouse back does nothing else.
            var held = Captured;
            if (input.Free)
            {
                Captured = false;
                _fire = false;
            }
            else if (input.Click) Captured = true;
            if (Officer == null || _session.State.Report != null) return sent;
            if (!held || !Captured) input = default;

            // Mouse right is clockwise.
            _turn.Target -= input.LookX * Settings.DegreesPerPixel / 360;
            _turn.Advance(seconds);
            var id = Officer.Id;
            var step = _session.State.Step;
            if (!Aim.Equals(Officer.Facing) && step != _aimStep)
            {
                Send(sent, new OfficerAimCommand(id, Aim));
                _aimStep = step;
            }

            var ahead = (input.Forward ? 1 : 0) - (input.Back ? 1 : 0);
            var left = (input.Left ? 1 : 0) - (input.Right ? 1 : 0);
            IBattleCommand? move = null;
            if (ahead == 0 && left == 0)
            {
                if (Officer.Heading != null) move = new OfficerStopCommand(id);
            }
            else
            {
                // The keys make eighths of a turn from the aim.
                var eighths = (int)Math.Round(Math.Atan2(left, ahead) / (Math.PI / 4));
                var heading = Aim + FixedAngle.FromDegrees(eighths * 45);
                if (!heading.Equals(Officer.Heading) || input.Sprint != Officer.IsSprinting)
                    move = new OfficerMoveCommand(id, heading, input.Sprint);
            }
            if (move != null && step != _moveStep)
            {
                Send(sent, move);
                _moveStep = step;
            }

            // After the aim and the move, so the shot uses both.
            _fire |= input.Click;
            if (_fire && Aim.Equals(Officer.Facing))
            {
                Send(sent, new OfficerFireCommand(id));
                _fire = false;
            }
            return sent;
        }

        private void Send(List<IBattleCommand> sent, IBattleCommand command)
        {
            _session.State.ApplyCommand(command);
            sent.Add(command);
        }

        /// <summary>
        /// Takes up the player's Officer once chosen, or the next when control has passed (PCH-001, PCH-002, PCH-003):
        /// the view starts out facing as it does.
        /// </summary>
        public void Follow()
        {
            var now = _session.State.Sides[_session.OwnSide].Brigades.Select(b => b.Officer)
                .FirstOrDefault(o => o.IsPlayerControlled && !o.IsDead);
            if (now == Officer) return;
            Officer = now;
            _aimStep = _moveStep = -1;
            _fire = false;
            if (now != null) FaceAsOfficer();
        }

        /// <summary>
        /// Points the view the way the Officer now faces, as when it is taken back from the AI, which may have turned it
        /// (CMD-004, PCH-001).
        /// </summary>
        internal void FaceAsOfficer()
        {
            if (Officer != null) _turn = new EasedTurn(Settings.EasingSeconds, Officer.Facing.Raw / AngleUnits);
        }
    }
}
