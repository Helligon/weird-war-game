using System;
using WeirdWar.Core.Battle;

namespace WeirdWar.Screen
{
    /// <summary>
    /// Which figures and labels the third-person camera draws (PCH-015, DEC-179). Tall cover between the camera and an enemy
    /// hides it; low cover never does (HIE-017); the player's own side is always shown, and so is everything while the
    /// tactical view is open or sweeping. Only what is drawn: the battle, the AI and the state hash never see it, so this is
    /// not fog of war (FOW-011). It is a pure function of the map and the camera, asked again every frame.
    /// </summary>
    public static class FigureSight
    {
        /// <summary>
        /// Whether to draw the figure or label at (x, y) metres. The camera is its ground position in metres, or null when
        /// it is not the third-person camera behind the Officer: the tactical view open or sweeping (SkirmishScreen uses
        /// TacticalView.Active), the overview, or no Officer chosen yet.
        /// </summary>
        public static bool Shown(BattleMap map, (float X, float Y)? camera, float x, float y, bool own)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (own || !(camera is (float cameraX, float cameraY))) return true;
            return !CoverSight.TallCoverBetween(map, At(cameraX, cameraY), At(x, y));
        }

        private static FixedVector2 At(float x, float y) => new FixedVector2(Metres(x), Metres(y));

        private static Fixed Metres(float value) => Fixed.FromRaw((long)Math.Round(value * (double)Fixed.One.Raw));
    }
}
