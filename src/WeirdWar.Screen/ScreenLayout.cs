using System;

namespace WeirdWar.Screen
{
    /// <summary>The size the screen is laid out at (SCR-017) and where its parts sit (SCR-011), as in the mockup.</summary>
    public static class ScreenLayout
    {
        public const int Width = 1280;
        public const int Height = 720;

        /// <summary>The side panel's text size, also used on the map (SCR-022). Sharp only in steps of <see cref="FontGrid"/> (SCR-017).</summary>
        public const int PanelTextSize = 16;

        /// <summary>Silkscreen is drawn on a grid of this many pixels to the em: other sizes make its pixels uneven.</summary>
        public const int FontGrid = 8;

        /// <summary>Height of the top and bottom bars.</summary>
        public const int BarHeight = 24;
        /// <summary>What each further line adds to the bottom bar.</summary>
        public const int BottomLineStep = 18;
        public const int PanelWidth = 316;
        public const int PanelX = Width - PanelWidth;
        public const int PanelY = BarHeight + 2;
        public const int PanelHeight = Height - 2 * PanelY;
        /// <summary>The map stops just short of the panel, leaving a strip of background.</summary>
        public const int MapWidth = PanelX - 4;

        /// <summary>The layout in a window of this many pixels (SCR-017).</summary>
        public static ScreenSize Fit(int windowWidth, int windowHeight) => new ScreenSize(windowWidth, windowHeight);
    }

    /// <summary>
    /// The layout as it fills one window (SCR-017). Art is scaled by <see cref="Scale"/>, the most at which 1280x720
    /// fits, and the spare space makes the layout wider or taller. The sizes are in layout pixels.
    /// </summary>
    public readonly struct ScreenSize
    {
        public ScreenSize(int windowWidth, int windowHeight)
        {
            WindowWidth = windowWidth;
            WindowHeight = windowHeight;
            Scale = Math.Min(windowWidth / (float)ScreenLayout.Width, windowHeight / (float)ScreenLayout.Height);
            Width = (int)(windowWidth / Scale + 0.001f);
            Height = (int)(windowHeight / Scale + 0.001f);
        }

        public int WindowWidth { get; }
        public int WindowHeight { get; }
        public float Scale { get; }
        public int Width { get; }
        public int Height { get; }
        public int PanelX => Width - ScreenLayout.PanelWidth;
        public int PanelHeight => Height - 2 * ScreenLayout.PanelY;
        public int MapWidth => PanelX - 4;

        /// <summary>
        /// The text size in window pixels: the largest sharp step not above the layout size times the scale. A window
        /// under half the layout takes the smallest step.
        /// </summary>
        public int TextPixels =>
            Math.Max(1, (int)(ScreenLayout.PanelTextSize * Scale / ScreenLayout.FontGrid + 0.001f)) * ScreenLayout.FontGrid;

        // The layout is a whole number of pixels, so its far edges are put on the window's.
        public int PixelX(float x) => x == Width ? WindowWidth : (int)Math.Round(x * Scale);
        public int PixelY(float y) => y == Height ? WindowHeight : (int)Math.Round(y * Scale);

        /// <summary>A mouse position, which Unity counts from the window's bottom left, as a layout point.</summary>
        public (float X, float Y) FromPointer(float pointerX, float pointerY, int windowHeight) =>
            (pointerX / Scale, (windowHeight - pointerY) / Scale);
    }
}
