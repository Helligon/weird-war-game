using System;

namespace WeirdWar.Screen
{
    /// <summary>
    /// Which part of the map picture the map area shows (SCR-016): the picture point at its top left, kept so that
    /// the view never leaves the map. Hexes stay one size.
    /// </summary>
    public sealed class MapScroll
    {
        private readonly int _maxX;
        private readonly int _maxY;
        private float _x;
        private float _y;

        public MapScroll(int mapWidth, int mapHeight, int viewWidth, int viewHeight)
        {
            _maxX = Math.Max(0, mapWidth - viewWidth);
            _maxY = Math.Max(0, mapHeight - viewHeight);
            ViewWidth = viewWidth;
            ViewHeight = viewHeight;
        }

        public int ViewWidth { get; }
        public int ViewHeight { get; }

        /// <summary>Whole layout pixels, so the picture's edges stay hard (SCR-017).</summary>
        public int X => (int)Math.Round(_x);
        public int Y => (int)Math.Round(_y);

        public void By(float dx, float dy)
        {
            _x = Math.Max(0, Math.Min(_maxX, _x + dx));
            _y = Math.Max(0, Math.Min(_maxY, _y + dy));
        }

        /// <summary>The jump: this picture point in the middle, as far as the edges allow.</summary>
        public void CentreOn((int X, int Y) point)
        {
            _x = _y = 0;
            By(point.X - ViewWidth / 2, point.Y - ViewHeight / 2);
        }
    }
}
