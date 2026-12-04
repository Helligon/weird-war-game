using System;
using WeirdWar.Core.Maps;

namespace WeirdWar.Screen
{
    /// <summary>A picture as 0xRRGGBB values, row by row from the top.</summary>
    public sealed class PixelImage
    {
        public PixelImage(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new int[width * height];
        }

        public int Width { get; }
        public int Height { get; }
        public int[] Pixels { get; }

        public int At(int x, int y) => Pixels[y * Width + x];
    }

    /// <summary>
    /// Draws the map from code in 2-pixel blocks (SCR-001, SCR-018): hexes, terrain symbols, bridges, fog (SCR-015)
    /// and flags. Flag names are text, so the screen writes them. Colours and shapes are the mockup's.
    /// </summary>
    public static class MapPainter
    {
        public const int Block = 2;

        public const int Background = 0x121218;
        public const int Snow = 0xcecec4;
        public const int Wave = 0x4e768a;
        public const int BridgeDeck = 0x8a6a46;
        public const int FogDark = 0x0e1016;
        public const int Gold = 0xc9a03a;
        public const int East = 0xdc6050;
        public const int West = 0x6890d8;

        private const int HexEdge = 0x161816;
        private const int Pole = 0x141414;
        private const int BridgeRail = 0xc0a878;
        private const int BridgeShadow = 0x3a2a1c;
        /// <summary>How much of a colour a fogged block keeps, in hundredths.</summary>
        private const int FogShade = 66;

        // The hex in blocks, so symbols are placed by block offsets from its centre.
        private const int HalfWidth = HexLayout.Width / 2 / Block;
        private const int HalfHeight = HexLayout.Height / 2 / Block;

        // s snow, l lit face, d shaded face, e the smaller peak.
        private static readonly string[] Mountain =
        {
            "............ss.......................",
            "............ss.......................",
            "............ssss.....................",
            "...........sssss.....................",
            "..........ssssss.....................",
            "..........sssssss....................",
            ".........ssssssss....................",
            "........sslllsssss........ss.........",
            "........lllllsssdd........ss.........",
            ".......lllllllldddd......ssss........",
            ".......llllllllldddd....sseess.......",
            "......lllllllllldddd....eeeeee.......",
            "......llllllllllddddd..eeeeeeee......",
            ".....lllllllllllddddd..eeeeeeee......",
            ".....llllllllllldddddd.eeeeeeeee.....",
            "....lllllllllllllddddeeeeeeeeeeee....",
            "....llllllllllllllddddeeeeeeeeeeee...",
            "...llllllllllllllddd.eeeeeeeeeeeeee..",
            "...llllllllllllllddd.eeeeeeeeeeeeee..",
            "..lllllllllllllllld.eeeeeeeeeeeeeeee.",
            ".llllllllllllllll..eeeeeeeeeeeeeeeeee",
        };

        private static readonly string[] Waves =
        {
            ".....ww........ww..........",
            "....wwww......wwww.........",
            "...wwwwww....wwwwww....wwww",
            "..www..www..www..www..wwww.",
            ".www....wwwwww....wwwwwww..",
            ".w......wwww......wwww.....",
            "..........ww...............",
        };

        public static int FlagColour(string? owner) => owner == "east" ? East : owner == "west" ? West : Gold;

        public static PixelImage Paint(MapModel map)
        {
            var (width, height) = HexLayout.MapSize(map.Columns, map.Rows);
            var image = new PixelImage(width, height);
            Array.Fill(image.Pixels, Background);
            // All edges first, so that no edge covers a neighbour's fill.
            foreach (var hex in map.Hexes) PaintEdge(image, hex);
            foreach (var hex in map.Hexes) PaintHex(image, hex);
            foreach (var flag in map.Flags) PaintFlag(image, flag);
            return image;
        }

        private static void PaintEdge(PixelImage image, MapHex hex)
        {
            var (cx, cy) = HexLayout.Centre(hex.Column, hex.Row);
            const int halfWidth = HalfWidth + HexLayout.Edge / Block;
            const int halfHeight = HalfHeight + HexLayout.Edge / Block;
            for (var y = -halfHeight; y < halfHeight; y++)
                for (var x = -halfWidth; x < halfWidth; x++)
                    if (HexLayout.Inside(x + 0.5f, y + 0.5f, halfWidth, halfHeight))
                        Set(image, cx, cy, x, y, HexEdge);
        }

        private static void PaintHex(PixelImage image, MapHex hex)
        {
            var (cx, cy) = HexLayout.Centre(hex.Column, hex.Row);
            for (var y = -HalfHeight; y < HalfHeight; y++)
                for (var x = -HalfWidth; x < HalfWidth; x++)
                {
                    if (!HexLayout.Inside(x + 0.5f, y + 0.5f, HalfWidth, HalfHeight)) continue;
                    var colour = ColourAt(hex, x, y);
                    if (hex.Fogged) colour = ((x + y) & 1) == 0 ? FogDark : Darken(colour);
                    Set(image, cx, cy, x, y, colour);
                }
        }

        /// <summary>The colour of one block of a clear hex, x and y in blocks from its centre.</summary>
        private static int ColourAt(MapHex hex, int x, int y)
        {
            if (hex.Bridge && BridgeAt(x, y) is int bridge) return bridge;
            // The sparse speckle that keeps a flat fill from looking flat.
            var speckle = ((x + HalfWidth) * 3 + (y + HalfHeight) * 7) % 29 == 0;
            switch (hex.Terrain)
            {
                case TerrainType.Mountain:
                    return Symbol(Mountain, x + 18, y + 13) switch
                    {
                        's' => Snow,
                        'l' => 0x766c60,
                        'd' => 0x4e4642,
                        'e' => 0x625a52,
                        _ => speckle ? 0x3d3b39 : 0x343230,
                    };
                case TerrainType.Sea:
                    return IsWave(hex, x, y) ? Wave : speckle ? 0x21314b : 0x182842;
                case TerrainType.River:
                    return IsWave(hex, x, y) ? Wave : speckle ? 0x2d3d3b : 0x243432;
                default:
                    return speckle ? 0x394731 : 0x303e28;
            }
        }

        private static bool IsWave(MapHex hex, int x, int y)
        {
            // A bridge covers the middle, so its waves move out towards the ends of the hex.
            var upper = hex.Bridge ? -17 : -10;
            var lower = hex.Bridge ? 11 : 4;
            return Symbol(Waves, x + 14, y - upper) == 'w' || Symbol(Waves, x + 14, y - lower) == 'w';
        }

        /// <summary>A plank deck from side to side with a pale rail and posts along each edge.</summary>
        private static int? BridgeAt(int x, int y)
        {
            var fromLeft = x + HalfWidth;
            var post = fromLeft % 8 < 2;
            if (y >= -5 && y < 5) return fromLeft % 4 == 0 ? BridgeShadow : BridgeDeck;
            if (y == -7 || y == 6) return BridgeRail;
            if (y == -6 || y == 5) return post ? BridgeRail : BridgeShadow;
            if ((y == -8 || y == 7) && post) return BridgeRail;
            return null;
        }

        private static char Symbol(string[] art, int x, int y) =>
            y >= 0 && y < art.Length && x >= 0 && x < art[y].Length ? art[y][x] : '.';

        private static void PaintFlag(PixelImage image, MapFlag flag)
        {
            var (cx, cy) = HexLayout.Centre(flag.Column, flag.Row);
            var cloth = FlagColour(flag.Owner);
            Fill(image, cx, cy, -8, -15, 2, 18, Pole);
            Fill(image, cx, cy, -6, -15, 12, 8, cloth);
            Fill(image, cx, cy, -4, -13, 4, 4, Darken(Darken(cloth)));
        }

        private static void Fill(PixelImage image, int cx, int cy, int x, int y, int width, int height, int colour)
        {
            for (var dy = 0; dy < height; dy++)
                for (var dx = 0; dx < width; dx++)
                    Set(image, cx, cy, x + dx, y + dy, colour);
        }

        /// <summary>Fills one block, x and y in blocks from a hex centre.</summary>
        private static void Set(PixelImage image, int cx, int cy, int x, int y, int colour)
        {
            var left = cx + x * Block;
            var top = cy + y * Block;
            for (var py = top; py < top + Block; py++)
                for (var px = left; px < left + Block; px++)
                    image.Pixels[py * image.Width + px] = colour;
        }

        private static int Darken(int rgb) =>
            ((rgb >> 16) * FogShade / 100 << 16)
            | (((rgb >> 8) & 255) * FogShade / 100 << 8)
            | ((rgb & 255) * FogShade / 100);
    }
}
