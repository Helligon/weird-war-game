using System.Collections.Generic;
using System.Linq;

namespace WeirdWar.Screen
{
    /// <summary>
    /// Where the battle panel's reinforcement buttons go, so that they stay above the hand's heading (SCR-007, SCR-011):
    /// one under the other, or with four candidates or more, the candidates three to a row. The last button is "none".
    /// </summary>
    public static class BattleLayout
    {
        public const int Width = 284;
        public const int RowStep = 28;
        public const int ButtonHeight = 24;

        public static IReadOnlyList<(int X, int Y, int Width)> Reinforcements(int buttons, int top)
        {
            var candidates = buttons - 1;
            if (candidates < 4) return Enumerable.Range(0, buttons).Select(i => (0, top + i * RowStep, Width)).ToList();
            return Enumerable.Range(0, candidates).Select(i => (i % 3 * 97, top + i / 3 * RowStep, 90))
                .Append((0, top + (candidates + 2) / 3 * RowStep, Width)).ToList();
        }
    }
}
