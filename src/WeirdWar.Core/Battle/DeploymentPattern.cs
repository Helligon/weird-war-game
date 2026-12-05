namespace WeirdWar.Core.Battle
{
    /// <summary>The patterns an Overextended Brigade is placed in (DEP-002).</summary>
    public enum DeploymentPattern { CaughtOnTheMarch, Scattered, Bunched, Split }

    /// <summary>The sizes of the patterns, in whole metres (Data/battle-pieces.json, DLV-014).</summary>
    internal sealed class PatternSizes
    {
        public PatternSizes(int columnSpacing, int scatteredGap, int bunchedSpacing, int splitGap)
        {
            ColumnSpacing = columnSpacing;
            ScatteredGap = scatteredGap;
            BunchedSpacing = bunchedSpacing;
            SplitGap = splitGap;
        }

        public int ColumnSpacing { get; }
        public int ScatteredGap { get; }
        public int BunchedSpacing { get; }
        public int SplitGap { get; }
    }
}
