using System;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// Test seam (BRG-038): a game already past the setup phase, each Faction with the starting Brigade from the map's setup block,
/// so the tests of later rules need not play the setup commands. Tests of the setup phase itself use the public constructor.
/// </summary>
internal static class StartedGame
{
    public static GameState New(ulong seed, HexMap map, SectionTypeTable types, ParameterTable parameters, OfficerSetup? officers = null)
        => new GameState(seed, map, types, parameters, null, officers, startInSetup: false);

    public static GameState New(ulong seed, HexMap map, SectionTypeTable types, ParameterTable parameters, Action<TurnPhase, string> observer)
        => new GameState(seed, map, types, parameters, observer, null, startInSetup: false);

    public static GameState Replay(ulong seed, CommandLog log, HexMap map, SectionTypeTable types, ParameterTable parameters, OfficerSetup? officers = null)
        => GameState.Replay(seed, log, map, types, parameters, officers, false);
}
