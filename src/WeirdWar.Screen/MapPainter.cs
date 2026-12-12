using System;
using System.Collections.Generic;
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
    /// trenches (SCR-026), flags and Brigade figures (SCR-019, SCR-021). Names are text, so the screen writes them. Colours and shapes are the mockup's.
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
        public const int EastFigure = 0xa83c34;
        public const int WestFigure = 0x3a5c98;
        public const int EyeWhite = 0xf0f0e8;
        public const int SelectionGold = 0xffe25a;
        /// <summary>The bottom bar's gold, which explains the reach (SCR-015).</summary>
        public const int ReachGold = 0xe8cc64;
        public const int ReachEdge = 0x8c7a40;
        public const int TargetRed = 0xff4830;
        public const int TrenchCut = 0x120c08;
        public const int TrenchBags = 0xb09a6c;
        private const int TintColour = 0xe8e4c0;
        /// <summary>How much of the pale tint lies over a reachable hex, in hundredths.</summary>
        private const int ReachTint = 5;
        private const int TargetTint = 30;
        /// <summary>Outline thickness in blocks.</summary>
        private const int ReachBorder = 2;
        private const int TargetBorder = 3;

        /// <summary>How far below a hex centre the names start: a Brigade's label, and a flag's with and without a Brigade on it.</summary>
        public const int BrigadeLabelTop = 14;
        public const int FlagNameTop = 10;
        public const int OccupiedFlagNameTop = 25;

        private const int EastShine = 0xe47870;
        private const int WestShine = 0x78a0e8;
        private const int Outline = 0x080808;
        /// <summary>How much of a remembered figure's colour stays over the ground, in hundredths.</summary>
        private const int RememberedShade = 40;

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

        // The mockup's meeple: o outline, f the Faction's colour, h its highlight.
        private static readonly string[] Figure =
        {
            ".........oooooo.........",
            "........ooffffoo........",
            ".......ooffffffoo.......",
            ".......offhfffffo.......",
            ".......offffffffo.......",
            ".......offffffffo.......",
            ".......offffffffo.......",
            ".......offffffffoo......",
            "...ooooooffffffoooooo...",
            ".oooffffffffffffffffooo.",
            "ooffffffffffffffffffffoo",
            "offffffffffffffffffffffo",
            "offffffffffffffffffffffo",
            "offffffffffffffffffffffo",
            "offffffffffffffffffffffo",
            "oooooooffffffffffooooooo",
            ".....offfffffffffoo.....",
            "....ooffffffffffffo.....",
            "....offffffffffffffoo...",
            "...ooffffffffffffffoo...",
            "...offffffffffffffffoo..",
            "..ooffffffooofffffffo...",
            "..offffffffooffffffffo..",
            ".oofffffffoooofffffffo..",
            ".offffffffo..offffffffo.",
            ".oooooooooo..oooooooooo.",
        };

        // A zigzag trench from side to side: s sandbags, d the dug cut.
        private static readonly string[] Trench =
        {
            "sssssssssss....ssssssssssss....sssssssssss",
            "sddddddddds....sdddddddddds....sddddddddds",
            "sddddddddds....sdddddddddds....sddddddddds",
            "ssssssssddssssssddssssssddssssssddssssssss",
            ".......sdddddddddds....sdddddddddds.......",
            ".......sdddddddddds....sdddddddddds.......",
            ".......ssssssssssss....ssssssssssss.......",
        };

        // Crossed blades: g gold on a dark ground.
        private static readonly string[] EnemyMark =
        {
            "ooooooooo",
            "ogooooogo",
            "oogooogoo",
            "ooogogooo",
            "oooogoooo",
            "ooogogooo",
            "oggoooggo",
            "oggoooggo",
            "ooooooooo",
        };

        // w the white of the eye, o the rim and pupil.
        private static readonly string[] Eye =
        {
            ".....ooooo.....",
            "...oowwwwwoo...",
            ".oowwwooowwwoo.",
            "owwwwoooowwwwwo",
            ".oowwwooowwwoo.",
            "...oowwwwwoo...",
            ".....ooooo.....",
        };

        public static int FlagColour(string? owner) => owner == "east" ? East : owner == "west" ? West : Gold;

        public static PixelImage Paint(MapModel map, (int Column, int Row)? selected = null,
            IEnumerable<(int Column, int Row)>? reachable = null, IEnumerable<(int Column, int Row)>? targets = null,
            IEnumerable<(int Column, int Row)>? battle = null)
        {
            var (width, height) = HexLayout.MapSize(map.Columns, map.Rows);
            var image = new PixelImage(width, height);
            Array.Fill(image.Pixels, Background);
            // All edges first, so that no edge covers a neighbour's fill.
            foreach (var hex in map.Hexes) PaintEdge(image, hex);
            foreach (var hex in map.Hexes) PaintHex(image, hex);
            // Under the flags and figures, so that both stay clear.
            if (reachable != null) PaintReach(image, new HashSet<(int, int)>(reachable), selected);
            if (targets != null)
                foreach (var hex in targets) PaintTarget(image, hex.Column, hex.Row);
            foreach (var flag in map.Flags)
                if (!map.Occupied(flag.Column, flag.Row)) PaintFlag(image, flag);
            foreach (var brigade in map.Brigades) PaintBrigade(image, brigade);
            // Across a figure's legs, so that the Brigade stands in it, and over fog, so that a remembered one stays
            // clear (SCR-026).
            foreach (var hex in map.Hexes)
                if (hex.Trenches) PaintTrench(image, hex.Column, hex.Row);
            // A flag with a Brigade on it is drawn small beside the figure's head, so that both can be seen.
            foreach (var flag in map.Flags)
                if (map.Occupied(flag.Column, flag.Row)) PaintSmallFlag(image, flag);
            if (battle != null)
                foreach (var hex in battle) PaintBrackets(image, hex.Column, hex.Row, TargetRed);
            // Over everything on the hex, so that no flag or remembered figure hides a dot (SCR-015).
            if (reachable != null)
                foreach (var hex in reachable) PaintDot(image, hex.Column, hex.Row);
            if (selected is (int column, int row)) PaintBrackets(image, column, row, SelectionGold);
            return image;
        }

        /// <summary>
        /// A faint tint on each reachable hex and a thin dim gold line, two blocks wide (DEC-162), round the outer edge of the area (SCR-015). The
        /// selected Brigade's own hex counts as part of the area, so that no ring is drawn inside it.
        /// </summary>
        private static void PaintReach(PixelImage image, HashSet<(int Column, int Row)> reachable,
            (int Column, int Row)? selected)
        {
            if (reachable.Count == 0) return;
            var area = new HashSet<(int Column, int Row)>(reachable);
            if (selected is (int, int) own) area.Add(own);
            foreach (var (column, row) in area)
            {
                var (cx, cy) = HexLayout.Centre(column, row);
                var tinted = reachable.Contains((column, row));
                // The row of the upper neighbours to the left and right: odd columns sit lower.
                var up = row - 1 + (column & 1);
                for (var y = -HalfHeight; y < HalfHeight; y++)
                    for (var x = -HalfWidth; x < HalfWidth; x++)
                    {
                        float dx = Math.Abs(x + 0.5f), dy = Math.Abs(y + 0.5f);
                        if (!HexLayout.Inside(dx, dy, HalfWidth, HalfHeight)) continue;
                        const int innerWidth = HalfWidth - ReachBorder, innerHeight = HalfHeight - ReachBorder;
                        var end = dy > innerHeight && !area.Contains((column, y < 0 ? row - 1 : row + 1));
                        var side = dx > innerWidth * (1 - dy / innerHeight / 2)
                            && !area.Contains((column + (x < 0 ? -1 : 1), y < 0 ? up : up + 1));
                        if (end || side) Set(image, cx, cy, x, y, ReachEdge);
                        else if (tinted)
                            Set(image, cx, cy, x, y, Mix(TintColour, image.At(cx + x * Block, cy + y * Block), ReachTint));
                    }
            }
        }

        /// <summary>The gold dot at the centre of a hex the Brigade can move to, a block cross with filled corners cut.</summary>
        private static void PaintDot(PixelImage image, int column, int row)
        {
            var (cx, cy) = HexLayout.Centre(column, row);
            Fill(image, cx, cy, -1, -2, 2, 4, ReachGold);
            Fill(image, cx, cy, -2, -1, 4, 2, ReachGold);
        }

        /// <summary>A solid red outline just inside the hex and a tint within it (SCR-005).</summary>
        private static void PaintTarget(PixelImage image, int column, int row)
        {
            var (cx, cy) = HexLayout.Centre(column, row);
            for (var y = -HalfHeight; y < HalfHeight; y++)
                for (var x = -HalfWidth; x < HalfWidth; x++)
                {
                    if (!HexLayout.Inside(x + 0.5f, y + 0.5f, HalfWidth, HalfHeight)) continue;
                    var inner = HexLayout.Inside(x + 0.5f, y + 0.5f, HalfWidth - TargetBorder, HalfHeight - TargetBorder);
                    Set(image, cx, cy, x, y,
                        inner ? Mix(TargetRed, image.At(cx + x * Block, cy + y * Block), TargetTint) : TargetRed);
                }
        }

        /// <summary>
        /// The corner brackets round a figure's place: gold for the selected Brigade (SCR-015), as in the mockup, and red
        /// for the other hexes of a battle (FOW-016).
        /// </summary>
        private static void PaintBrackets(PixelImage image, int column, int row, int colour)
        {
            const int left = -17, right = 17, top = -20, bottom = 6, arm = 6;
            var (cx, cy) = HexLayout.Centre(column, row);
            foreach (var x in new[] { left, right - arm + 1 })
            {
                Fill(image, cx, cy, x, top, arm, 1, colour);
                Fill(image, cx, cy, x, bottom, arm, 1, colour);
            }
            foreach (var x in new[] { left, right })
            {
                Fill(image, cx, cy, x, top, 1, arm, colour);
                Fill(image, cx, cy, x, bottom - arm + 1, 1, arm, colour);
            }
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

        private static void PaintSmallFlag(PixelImage image, MapFlag flag)
        {
            var (cx, cy) = HexLayout.Centre(flag.Column, flag.Row);
            Fill(image, cx, cy, 6, -19, 1, 9, Pole);
            Fill(image, cx, cy, 7, -19, 7, 5, FlagColour(flag.Owner));
        }

        private static void PaintTrench(PixelImage image, int column, int row)
        {
            var (cx, cy) = HexLayout.Centre(column, row);
            Stamp(image, cx, cy, -21, -1, Trench, c => c == 'd' ? TrenchCut : TrenchBags, 100);
        }

        private static void PaintBrigade(PixelImage image, MapBrigade brigade)
        {
            var (cx, cy) = HexLayout.Centre(brigade.Column, brigade.Row);
            var east = brigade.Faction == "east";
            Stamp(image, cx, cy, -12, -20, Figure,
                c => c == 'o' ? Outline : c == 'f' ? (east ? EastFigure : WestFigure) : (east ? EastShine : WestShine),
                brigade.Remembered ? RememberedShade : 100);
            if (brigade.EnemyMark) Stamp(image, cx, cy, -15, -19, EnemyMark, c => c == 'g' ? Gold : Outline, 100);
            if (brigade.Remembered) Stamp(image, cx, cy, -7, -10, Eye, c => c == 'w' ? EyeWhite : Outline, 100);
        }

        /// <summary>Draws block art with its top left at x, y; opacity in hundredths over what is there.</summary>
        private static void Stamp(PixelImage image, int cx, int cy, int x, int y, string[] art, Func<char, int> colour, int opacity)
        {
            for (var dy = 0; dy < art.Length; dy++)
                for (var dx = 0; dx < art[dy].Length; dx++)
                {
                    if (art[dy][dx] == '.') continue;
                    var under = image.At(cx + (x + dx) * Block, cy + (y + dy) * Block);
                    Set(image, cx, cy, x + dx, y + dy, Mix(colour(art[dy][dx]), under, opacity));
                }
        }

        private static int Mix(int over, int under, int opacity)
        {
            int Channel(int shift) => (((over >> shift) & 255) * opacity + ((under >> shift) & 255) * (100 - opacity)) / 100;
            return Channel(16) << 16 | Channel(8) << 8 | Channel(0);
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
