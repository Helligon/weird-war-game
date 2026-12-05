using WeirdWar.Core.Battle;

namespace WeirdWar.Core.Tests;

// Sections fire by themselves (DAI-006). Tests of other rules silence them, to look at one thing at a time.
internal static class TestHoldFire
{
    // All Sections, or only those named.
    public static BattleState HoldFire(this BattleState state, params int[] ids)
    {
        foreach (var section in state.Sections.Where(s => ids.Length == 0 || ids.Contains(s.Id)))
            section.NextFiringStep = int.MaxValue;
        return state;
    }

    // Sections with no orders move by themselves (DAI-001). Tests of other rules stop them: all, or only those named.
    // Set without a command, so nothing is added to the log.
    public static BattleState HoldStill(this BattleState state, params int[] ids)
    {
        foreach (var section in state.Sections.Where(s => ids.Length == 0 || ids.Contains(s.Id)))
            section.Stop();
        return state;
    }

    // Lets a silenced Section be given a Fire command now.
    public static void Ready(this BattleState state, int id) => state.Sections.Single(s => s.Id == id).NextFiringStep = 0;
}
