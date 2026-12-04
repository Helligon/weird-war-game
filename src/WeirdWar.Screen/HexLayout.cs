using System;

namespace WeirdWar.Screen
{
    /// <summary>
    /// Where the flat-topped, odd-q hexes sit on the map picture (SCR-018, MAP-053), in layout pixels from the map's
    /// top left. Sizes are the mockup's.
    /// </summary>
    public static class HexLayout
    {
        public const int Width = 96;
        public const int Height = 84;
        public const int ColumnStep = 75;
        public const int RowStep = 88;
        public const int OddColumnDrop = 44;

        /// <summary>The dark edge round a hex; neighbouring edges meet.</summary>
        public const int Edge = 2;

        private const int FirstX = 66;
        private const int FirstY = 74;

        public static (int X, int Y) Centre(int column, int row) =>
            (FirstX + ColumnStep * column, FirstY + RowStep * row + OddColumnDrop * (column & 1));

        /// <summary>The size of the picture that holds every hex, with the same margins as before the first.</summary>
        public static (int Width, int Height) MapSize(int columns, int rows) =>
            (2 * FirstX + ColumnStep * (columns - 1), 2 * FirstY + RowStep * (rows - 1) + OddColumnDrop);

        /// <summary>True when the offset from a hex's centre is inside a flat-topped hex of this half width and half height.</summary>
        public static bool Inside(float dx, float dy, float halfWidth, float halfHeight)
        {
            var y = Math.Abs(dy) / halfHeight;
            // The side corners are twice as far out as the ends of the top edge.
            return y <= 1 && Math.Abs(dx) <= halfWidth * (1 - y / 2);
        }

        /// <summary>The hex (column, row) under a point, or null when there is none.</summary>
        public static (int Column, int Row)? Pick(float x, float y, int columns, int rows)
        {
            (int, int)? best = null;
            var bestDistance = float.MaxValue;
            for (var column = 0; column < columns; column++)
                for (var row = 0; row < rows; row++)
                {
                    var (cx, cy) = Centre(column, row);
                    float dx = x - cx, dy = y - cy;
                    var distance = dx * dx + dy * dy;
                    if (distance < bestDistance && Inside(dx, dy, Width / 2 + Edge, Height / 2 + Edge))
                    {
                        best = (column, row);
                        bestDistance = distance;
                    }
                }
            return best;
        }
    }
}
