using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>The shipped hit rules (P-HIE-03), for battles in tests.</summary>
internal static class TestHits
{
    public static HitRules Shipped { get; } = new(ParameterTable.LoadShipped());
}
