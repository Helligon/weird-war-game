using System;
using System.Collections.Generic;
using System.Linq;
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

    /// <summary>A box on the screen in pixels, from its top left corner, y down.</summary>
    public readonly struct ScreenBox
    {
        public ScreenBox(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Height { get; }

        public bool Overlaps(ScreenBox other) => X < other.X + other.Width && other.X < X + Width
            && Y < other.Y + other.Height && other.Y < Y + Height;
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

        public const float BackdropHeight = 6;

        // The backdrop's size: how far it stretches along the edge and out from it, and its gap from the map.
        private const float BackdropLength = 20;
        private const float BackdropDepth = 12;
        private const float BackdropGap = 4;

        /// <summary>How far a backdrop reaches beyond the map.</summary>
        public const float BackdropReach = BackdropGap + BackdropDepth;

        // Room round the map, for the edge strips and for labels at the far side.
        private const float Margin = 1.1f;

        /// <summary>
        /// Where the labels go so that none covers a Unit or another label (CMD-017): each moves up or down, towards the
        /// middle of the screen, until clear. Those farthest from the middle are placed first. In the order given.
        /// </summary>
        public static IReadOnlyList<ScreenBox> Unstack(IReadOnlyList<ScreenBox> labels, IReadOnlyList<ScreenBox> units,
            float middle)
        {
            var taken = units.ToList();
            var placed = labels.ToArray();
            foreach (var i in Enumerable.Range(0, placed.Length)
                         .OrderByDescending(i => Math.Abs(placed[i].Y + placed[i].Height / 2 - middle)))
            {
                var box = placed[i];
                var down = box.Y + box.Height / 2 < middle;
                // Each move clears one box for good, so this ends. The nudge keeps rounding from leaving the label
                // touching the box it moved past, which would send it round again for ever.
                for (var hit = taken.FindIndex(box.Overlaps); hit >= 0; hit = taken.FindIndex(box.Overlaps))
                {
                    var y = down ? taken[hit].Y + taken[hit].Height : taken[hit].Y - box.Height;
                    if (!down)
                        while (y + box.Height > taken[hit].Y) y = NextBelow(y);
                    box = new ScreenBox(box.X, y, box.Width, box.Height);
                }
                taken.Add(box);
                placed[i] = box;
            }
            return placed;
        }

        // The next float below a finite one (MathF.BitDecrement is not in netstandard2.1).
        private static float NextBelow(float y)
        {
            if (y == 0) return -float.Epsilon;
            var bits = BitConverter.SingleToInt32Bits(y);
            return BitConverter.Int32BitsToSingle(y > 0 ? bits - 1 : bits + 1);
        }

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

        /// <summary>
        /// Where a backdrop stands (BMP-007): off the middle of an edge that is neither side's, north or else east, so
        /// that it is clear of both and at a side of the tactical view.
        /// </summary>
        public static GroundRect Backdrop(BattleMap map)
        {
            var m = GroundRect.Between(map.Min, map.Max);
            return NorthFlank(map)
                ? new GroundRect(m.X, m.Y + m.Depth / 2 + BackdropGap + BackdropDepth / 2, BackdropLength, BackdropDepth)
                : new GroundRect(m.X + m.Width / 2 + BackdropGap + BackdropDepth / 2, m.Y, BackdropDepth, BackdropLength);
        }

        private static bool NorthFlank(BattleMap map) =>
            map.SideEdges[0] == BattleEdge.West || map.SideEdges[0] == BattleEdge.East;

        /// <summary>
        /// Half the height an orthographic camera at <see cref="CameraPitch"/> needs to show the whole map, and any
        /// backdrop.
        /// </summary>
        public static float CameraHalfHeight(BattleMap map, float aspect, bool backdrop = false)
        {
            var m = GroundRect.Between(map.Min, map.Max);
            var pitch = CameraPitch * Math.PI / 180;
            // The camera stays over the middle of the map, so the room is made on both sides.
            var north = backdrop && NorthFlank(map) ? 2 * BackdropReach : 0;
            var east = backdrop && !NorthFlank(map) ? 2 * BackdropReach : 0;
            var width = m.Width + 2 * EdgeWidth + east;
            var height = (float)((m.Depth + 2 * EdgeWidth + north) * Math.Sin(pitch) + OfficerHeight * Math.Cos(pitch));
            return Math.Max(height, width / aspect) / 2 * Margin;
        }
    }
}
