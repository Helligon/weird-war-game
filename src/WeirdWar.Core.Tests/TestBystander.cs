using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

// A side with no Sections has lost (VIC-001). Tests of other rules give such a side one far from the action.
internal static class TestBystander
{
    public static SectionSetup[] OrBystander(this SectionSetup[]? sections, int x, int y) =>
        sections is { Length: > 0 } ? sections : new[] { At(x, y) };

    public static SectionSetup At(int x, int y) =>
        new("riflemen", 10, new FixedVector2(Fixed.FromInt(x), Fixed.FromInt(y)), default);
}
