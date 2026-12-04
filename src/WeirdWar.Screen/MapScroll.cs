using System;

namespace WeirdWar.Screen
{
    /// <summary>
    /// Which part of the map picture the map area shows (SCR-016): the picture point at its top left, kept so that
    /// the view never leaves the map. The map is drawn at a whole number of times its size, so it stays sharp (SCR-017).
    /// </summary>
    public sealed class MapScroll
    {
        public const int MaxZoom = 2;

        private readonly int _mapWidth;
        private readonly int _mapHeight;
        private float _x;
        private float _y;

        public MapScroll(int mapWidth, int mapHeight, int viewWidth, int viewHeight)
        {
            _mapWidth = mapWidth;
            _mapHeight = mapHeight;
            ViewWidth = viewWidth;
            ViewHeight = viewHeight;
            By(0, 0);
        }

        public int ViewWidth { get; private set; }
        public int ViewHeight { get; private set; }

        /// <summary>The zoom step (SCR-016): 1 or <see cref="MaxZoom"/>.</summary>
        public int Zoom { get; private set; } = 1;

        /// <summary>Whole layout pixels, so the picture's edges stay hard (SCR-017).</summary>
        public int X => (int)Math.Round(_x);
        public int Y => (int)Math.Round(_y);

        public void By(float dx, float dy)
        {
            _x = Keep(_x + dx, _mapWidth * Zoom - ViewWidth);
            _y = Keep(_y + dy, _mapHeight * Zoom - ViewHeight);
        }

        // A map smaller than the view sits in its middle.
        private static float Keep(float value, int furthest) =>
            furthest < 0 ? furthest / 2 : Math.Max(0, Math.Min(furthest, value));

        /// <summary>Changes the view's size, keeping its middle where it is as far as the edges allow (SCR-017).</summary>
        public void Resize(int viewWidth, int viewHeight)
        {
            _x += (ViewWidth - viewWidth) / 2;
            _y += (ViewHeight - viewHeight) / 2;
            ViewWidth = viewWidth;
            ViewHeight = viewHeight;
            By(0, 0);
        }

        /// <summary>Changes the step, keeping the middle of the view where it is as far as the edges allow.</summary>
        public void ZoomTo(int zoom)
        {
            var scale = Math.Max(1, Math.Min(MaxZoom, zoom)) / (float)Zoom;
            Zoom = Math.Max(1, Math.Min(MaxZoom, zoom));
            _x = (_x + ViewWidth / 2) * scale - ViewWidth / 2;
            _y = (_y + ViewHeight / 2) * scale - ViewHeight / 2;
            By(0, 0);
        }

        /// <summary>The jump: this point of the unzoomed map in the middle, as far as the edges allow.</summary>
        public void CentreOn((int X, int Y) point)
        {
            _x = _y = 0;
            By(point.X * Zoom - ViewWidth / 2, point.Y * Zoom - ViewHeight / 2);
        }
    }
}
