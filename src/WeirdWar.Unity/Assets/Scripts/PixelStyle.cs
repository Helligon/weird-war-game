using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using WeirdWar.Screen;

namespace WeirdWar.Unity
{
    /// <summary>The retro pixel look: the mockup's palette, its font and hard-edged scaling (SCR-017).</summary>
    public static class PixelStyle
    {
        /// <summary>Silkscreen is drawn on a pixel grid: this size keeps its pixels whole.</summary>
        public const int FontSize = ScreenLayout.PanelTextSize;

        public static readonly Color32 Background = Rgb(0x121218);
        public static readonly Color32 PanelFill = Rgb(0x1e1e28);
        public static readonly Color32 Frame = Rgb(0x786a46);
        public static readonly Color32 FrameInner = Rgb(0x0c0c10);
        public static readonly Color32 ButtonFill = Rgb(0x4a3422);
        public static readonly Color32 Text = Rgb(0xd6ceb0);
        public static readonly Color32 MutedText = Rgb(0x827c6e);
        public static readonly Color32 East = Rgb(MapPainter.East);
        public static readonly Color32 West = Rgb(MapPainter.West);
        public static readonly Color32 Selection = Rgb(MapPainter.SelectionGold);
        public static readonly Color32 Health = Rgb(0x688c42);
        public static readonly Color32 HealthMissing = Rgb(0x3e2c2c);

        public static readonly Color32 CardFill = Rgb(0x362e28);
        public static readonly Color32 Warning = Rgb(0x8a3028);

        private static FontAsset font;

        /// <summary>Silkscreen (Open Font Licence, beside the font file), rastered without smoothing.</summary>
        public static FontAsset Font
        {
            get
            {
                if (font != null) return font;
                var source = Resources.Load<Font>("Fonts/Silkscreen-Regular");
                font = FontAsset.CreateFontAsset(source, FontSize, 2, GlyphRenderMode.RASTER_HINTED, 512, 512,
                    AtlasPopulationMode.Dynamic, false);
                font.atlasTexture.filterMode = FilterMode.Point;
                return font;
            }
        }

        /// <summary>The 1280x720 texture the panel draws into, scaled to the window without smoothing.</summary>
        public static RenderTexture CreateFrameTexture() =>
            new RenderTexture(ScreenLayout.Width, ScreenLayout.Height, 24, RenderTextureFormat.ARGB32)
            {
                filterMode = FilterMode.Point,
            };

        private static Color32 Rgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 0xff);
    }
}
