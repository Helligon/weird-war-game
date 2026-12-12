using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Battle;

namespace WeirdWar.Screen
{
    /// <summary>One shot to draw (CMD-028): a line on the battlefield plane, in metres, and a marker where it hit.</summary>
    public readonly struct ShotTracer
    {
        public ShotTracer(float fromX, float fromY, float toX, float toY, bool officerShot, bool lineShown, bool markerShown)
        {
            FromX = fromX;
            FromY = fromY;
            ToX = toX;
            ToY = toY;
            OfficerShot = officerShot;
            LineShown = lineShown;
            MarkerShown = markerShown;
        }

        /// <summary>The shooter.</summary>
        public float FromX { get; }
        public float FromY { get; }

        /// <summary>Where the shot stopped, which is where a hit marker goes.</summary>
        public float ToX { get; }
        public float ToY { get; }

        /// <summary>The shooter is an Officer, so its weapon is held higher.</summary>
        public bool OfficerShot { get; }

        /// <summary>The tracer line is still to be shown.</summary>
        public bool LineShown { get; }

        /// <summary>A hit marker is still to be shown. Only a shot that struck a Unit or an Officer has one.</summary>
        public bool MarkerShown { get; }
    }

    /// <summary>
    /// Which shots to draw and for how long (CMD-028, DEC-179). It only reads <see cref="BattleState.Shots"/>, which holds
    /// the shots of the latest step, so it must see every step; <see cref="Observe"/> is called after each. It changes
    /// nothing in the battle, so the state hash is the same with or without it. How long things last are looks, not game
    /// values.
    /// </summary>
    public sealed class ShotTracers
    {
        /// <summary>How long a tracer shows, in seconds.</summary>
        public const float TracerSeconds = 0.15f;

        /// <summary>How long a hit marker shows, in seconds.</summary>
        public const float MarkerSeconds = 0.4f;

        private readonly List<(float FromX, float FromY, float ToX, float ToY, bool Officer, bool Hit, int Born)> _live =
            new List<(float, float, float, float, bool, bool, int)>();
        /// <summary>How many shots have been taken in all.</summary>
        public int Taken { get; private set; }

        private int _seenStep = -1;
        private int _seenShots;

        /// <summary>Takes the shots of the state's latest step not yet taken, including those fired by command since the step
        /// was taken. Calling it again with nothing new adds nothing.</summary>
        public void Observe(BattleState state)
        {
            if (state.Step != _seenStep)
            {
                _seenStep = state.Step;
                _seenShots = 0;
            }
            var fresh = state.Shots.Skip(_seenShots).ToList();
            _seenShots = state.Shots.Count;
            Taken += fresh.Count;
            foreach (var shot in fresh)
                _live.Add((SkirmishSession.Metres(shot.Origin.X), SkirmishSession.Metres(shot.Origin.Y),
                    SkirmishSession.Metres(shot.End.X), SkirmishSession.Metres(shot.End.Y), shot.ShooterOfficerId >= 0,
                    shot.Kind == ShotHitKind.Unit || shot.Kind == ShotHitKind.Officer, state.Step));
        }

        /// <summary>The shots still to draw at the state's step, oldest first.</summary>
        public IReadOnlyList<ShotTracer> Shown(BattleState state)
        {
            var perSecond = state.Settings.StepsPerSecond;
            var lineSteps = Math.Max(1, (int)Math.Ceiling(TracerSeconds * perSecond));
            var markerSteps = Math.Max(lineSteps, (int)Math.Ceiling(MarkerSeconds * perSecond));
            _live.RemoveAll(s => state.Step - s.Born >= (s.Hit ? markerSteps : lineSteps));
            return _live.ConvertAll(s => new ShotTracer(s.FromX, s.FromY, s.ToX, s.ToY, s.Officer,
                state.Step - s.Born < lineSteps, s.Hit));
        }
    }
}
