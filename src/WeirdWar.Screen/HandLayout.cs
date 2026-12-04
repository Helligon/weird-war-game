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
        private const int LogBottom = 660;
        public const int LogLineHeight = 14;
        public const int LogTextSize = MapLabels.TextSize;

        private HandLayout(int cards, int step)
        {
            Step = step;
            LogHeadingTop = CardsTop + cards * step + 8;
        }

        /// <summary>From one Card to the next; a Card is 2 less high.</summary>
        public int Step { get; }
        public int LogHeadingTop { get; }
        public int LogTop => LogHeadingTop + 22;
        public int LogLines => (LogBottom - LogTop) / LogLineHeight;

        public static HandLayout For(int cards) => new HandLayout(cards, cards == 0 ? 24 : Math.Min(24, Room / cards));
    }
}
