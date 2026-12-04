using System;

namespace WeirdWar.Screen
{
    /// <summary>
    /// Where the hand (SCR-011) and the log (SCR-013) sit in the side panel. A hand over the limit is closed up so that
    /// every Card stays on screen to be discarded, and the log takes what is left below.
    /// </summary>
    public readonly struct HandLayout
    {
        public const int HeadingTop = 276;
        public const int CardsTop = 300;
        private const int Room = 216;
        /// <summary>How far above the foot of the screen the log stops.</summary>
        private const int LogFoot = 60;
        /// <summary>Where the side panel's inside starts on the screen, plus a gap above the bottom bar.</summary>
        private const int AboveBar = ScreenLayout.PanelY + 4;
        public const int LogLineHeight = 18;
        public const int LogTextSize = MapLabels.TextSize;

        private readonly int _logBottom;

        private HandLayout(int cards, int step, int bottomBarHeight, int screenHeight)
        {
            // A bottom bar grown to hold a long line must not cover the log (SCR-012, SCR-013).
            _logBottom = Math.Min(screenHeight - LogFoot, screenHeight - bottomBarHeight - AboveBar);
            Step = step;
            LogHeadingTop = CardsTop + cards * step + 8;
        }

        /// <summary>The hand's heading: how many Cards are held out of the limit (SCR-024).</summary>
        public static string Heading(int cards, int limit, bool discard) =>
            "CARDS " + cards + "/" + limit + (discard ? ": DISCARD ONE" : "");

        /// <summary>From one Card to the next; a Card is 2 less high.</summary>
        public int Step { get; }
        public int LogHeadingTop { get; }
        public int LogTop => LogHeadingTop + 22;
        public int LogLines => (_logBottom - LogTop) / LogLineHeight;

        public static HandLayout For(int cards, int bottomBarHeight = ScreenLayout.BarHeight,
            int screenHeight = ScreenLayout.Height) =>
            new HandLayout(cards, cards == 0 ? 24 : Math.Min(24, Room / cards), bottomBarHeight, screenHeight);
    }
}
