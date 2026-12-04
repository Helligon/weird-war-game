using System.IO;
using WeirdWar.Core.Maps;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// The campaign demo's starting position (DEM-001 to DEM-007), built from the shipped data: Data/demo-map.json,
    /// Data/demo-scenario.json and the demo's parameter values. Call <see cref="Start"/> again to restart it.
    /// </summary>
    public static class DemoGame
    {
        /// <summary>The fixed seed (DEM-005). Chosen so that east, on the left of the map, moves first.</summary>
        public const ulong Seed = 2;

        public static GameState Start()
        {
            var parameters = ParameterTable.LoadShippedDemo();
            var map = MapImporter.Parse(File.ReadAllText(ParameterTable.ShippedPath("demo-map.json")), parameters);
            var scenario = Scenario.Parse(File.ReadAllText(ParameterTable.ShippedPath("demo-scenario.json")));
            return scenario.Start(Seed, map, SectionTypeTable.LoadShipped(), parameters, cards: CardTable.LoadShipped());
        }
    }
}
