using System;
using WeirdWar.Core.Battle;

namespace WeirdWar.Screen
{
    /// <summary>A rectangle on the battlefield plane: its middle and size, in metres.</summary>
    public readonly struct GroundRect
    {
        public GroundRect(float x, float y, float width, float depth)
        {
            X = x;
            Y = y;
            Width = width;
            Depth = depth;
        }

        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Depth { get; }

        public static GroundRect Between(FixedVector2 min, FixedVector2 max)
        {
            var (left, bottom) = (SkirmishSession.Metres(min.X), SkirmishSession.Metres(min.Y));
            var (right, top) = (SkirmishSession.Metres(max.X), SkirmishSession.Metres(max.Y));
            return new GroundRect((left + right) / 2, (bottom + top) / 2, right - left, top - bottom);
        }
    }

    /// <summary>Layout and camera maths of the greybox battle scene. These are looks, not game values.</summary>
    public static class BattleView
    {
        /// <summary>How far the overview camera looks down from level, in degrees.</summary>
        public const float CameraPitch = 60;

        public const float LowCoverHeight = 1;
        public const float TallCoverHeight = 3;
        public const float UnitHeight = 1.8f;
        public const float OfficerHeight = 3;
        public const float EdgeWidth = 2;

        // Room round the map, for the edge strips and for labels at the far side.
        private const float Margin = 1.1f;

        /// <summary>A strip just outside a side's own edge (BMP-004).</summary>
        public static GroundRect Edge(BattleMap map, BattleEdge edge)
        {
            var m = GroundRect.Between(map.Min, map.Max);
            var x = (m.Width + EdgeWidth) / 2;
            var y = (m.Depth + EdgeWidth) / 2;
            return edge switch
            {
                BattleEdge.West => new GroundRect(m.X - x, m.Y, EdgeWidth, m.Depth),
                BattleEdge.East => new GroundRect(m.X + x, m.Y, EdgeWidth, m.Depth),
                BattleEdge.South => new GroundRect(m.X, m.Y - y, m.Width, EdgeWidth),
                BattleEdge.North => new GroundRect(m.X, m.Y + y, m.Width, EdgeWidth),
                _ => throw new ArgumentOutOfRangeException(nameof(edge)),
            };
        }

        /// <summary>Half the height an orthographic camera at <see cref="CameraPitch"/> needs to show the whole map.</summary>
        public static float CameraHalfHeight(BattleMap map, float aspect)
        {
            var m = GroundRect.Between(map.Min, map.Max);
            var pitch = CameraPitch * Math.PI / 180;
            var width = m.Width + 2 * EdgeWidth;
            var height = (float)((m.Depth + 2 * EdgeWidth) * Math.Sin(pitch) + OfficerHeight * Math.Cos(pitch));
            return Math.Max(height, width / aspect) / 2 * Margin;
        }
    }
}
