using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;

namespace WeirdWar.Core.Simulation
{
    /// <summary>The scenario data is malformed, or its Brigades cannot be placed.</summary>
    public sealed class ScenarioException : Exception
    {
        public ScenarioException(string message) : base(message) { }
    }

    /// <summary>
    /// A scenario's data: each side's starting Brigades and where they are (DEM-007). Format:
    /// {"version":1,"brigades":[{"faction":"west","at":[column,row],"sections":["riflemen"]}]}.
    /// </summary>
    public sealed class Scenario
    {
        private readonly List<PlaceBrigadeCommand> _brigades;

        private Scenario(List<PlaceBrigadeCommand> brigades) { _brigades = brigades; }

        public static Scenario Parse(string json)
        {
            try
            {
                if (!(Json.Parse(json) is Dictionary<string, object?> d)
                    || d.Keys.Any(k => k != "version" && k != "brigades")
                    || !(d.TryGetValue("version", out var v) && v is long version && version == 1)
                    || !(d.TryGetValue("brigades", out var b) && b is List<object?> list))
                    throw new ScenarioException("A scenario must be {\"version\":1,\"brigades\":[...]}");
                var brigades = new List<PlaceBrigadeCommand>();
                foreach (var item in list)
                {
                    if (!(item is Dictionary<string, object?> o)
                        || o.Keys.Any(k => k != "faction" && k != "at" && k != "sections")
                        || !(o.TryGetValue("faction", out var f) && f is string))
                        throw new ScenarioException("A scenario Brigade must be {\"faction\",\"at\",\"sections\"}");
                    brigades.Add(PlaceBrigadeCommand.FromJson(o));
                }
                return new Scenario(brigades);
            }
            catch (JsonException e)
            {
                throw new ScenarioException("Not a valid scenario: " + e.Message);
            }
        }

        /// <summary>
        /// Starts a game from this scenario (DEM-005, DEM-007): a new scenario game, then one logged setup command per Brigade in data
        /// order and one to end each Faction's placement (DLV-013), so turn 1 has begun. Throws <see cref="ScenarioException"/> when a command is refused.
        /// </summary>
        public GameState Start(ulong seed, HexMap map, SectionTypeTable sectionTypes, ParameterTable parameters, OfficerSetup? officers = null, CardTable? cards = null)
        {
            var state = GameState.NewScenario(seed, map, sectionTypes, parameters, officers, cards);
            var commands = _brigades.Cast<ICommand>().Concat(state.Factions.Select(f => new EndPlacementCommand(f.Id)));
            foreach (var command in commands)
            {
                var result = state.ApplyCommand(command);
                if (!result.Accepted) throw new ScenarioException("The scenario cannot be set up: " + result.Reason);
            }
            return state;
        }
    }
}
