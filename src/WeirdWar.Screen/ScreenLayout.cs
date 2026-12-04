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

        /// <summary>
        /// Where the layout goes in a window: as many whole times its size as fits, centred, so every pixel stays
        /// square. A window smaller than the layout shrinks it to fit (SCR-017).
        /// </summary>
        public static Letterbox Fit(int windowWidth, int windowHeight)
        {
            var scale = Math.Min(windowWidth / (float)Width, windowHeight / (float)Height);
            if (scale >= 1) scale = (float)Math.Floor(scale);
            var width = (int)Math.Round(Width * scale);
            var height = (int)Math.Round(Height * scale);
            return new Letterbox(scale, (windowWidth - width) / 2, (windowHeight - height) / 2, width, height);
        }
    }

    /// <summary>A rectangle in window pixels, from the top left.</summary>
    public readonly struct Letterbox
    {
        public Letterbox(float scale, int x, int y, int width, int height)
        {
            Scale = scale;
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float Scale { get; }
        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }

        /// <summary>A window point as a layout point, for pointer input. Outside the layout in the bars.</summary>
        public (float X, float Y) ToLayout(float windowX, float windowY) =>
            ((windowX - X) / Scale, (windowY - Y) / Scale);

        /// <summary>A mouse position, which Unity counts from the window's bottom left, as a layout point.</summary>
        public (float X, float Y) FromPointer(float pointerX, float pointerY, int windowHeight) =>
            ToLayout(pointerX, windowHeight - pointerY);
    }
}
