using System;

namespace WeirdWar.Screen
{
    /// <summary>The box with a hovered Brigade's full name, in layout pixels (SCR-022).</summary>
    public sealed class NameHover
    {
        public const int Height = 24;
        private const int Padding = 6;
        // How far the figure reaches above and below its hex centre, in map pixels.
        private const int FigureTop = 40;
        private const int FigureFoot = 12;

        private NameHover(string name, int x, int y, int width)
        {
            Name = name;
            X = x;
            Y = y;
            Width = width;
        }

        public string Name { get; }
        public int X { get; }
        public int Y { get; }
        public int Width { get; }

        /// <summary>Above the figure, or below it when there is no room, and always inside the map area.</summary>
        public static NameHover Over(string name, int centreX, int centreY, int zoom, ScreenSize size)
        {
            var width = (int)Math.Ceiling(MapLabels.WidthOf(name)) + 2 * Padding;
            var x = Math.Clamp(centreX - width / 2, 0, size.MapWidth - width);
            var y = centreY - FigureTop * zoom - Height;
            if (y < ScreenLayout.PanelY) y = centreY + FigureFoot * zoom;
            y = Math.Clamp(y, ScreenLayout.PanelY, ScreenLayout.PanelY + size.PanelHeight - Height);
            return new NameHover(name, x, y, width);
        }
    }
}
