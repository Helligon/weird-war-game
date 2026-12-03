using System;

namespace WeirdWar.Core.Simulation
{
    /// <summary>
    /// HQ bombardment values, read at game start by parameter ID (DLV-014): P-BOM-03 SP cost (BOM-024), P-BOM-04 cooldown in the
    /// owner's turns (BOM-012) and P-BOM-06 range in hexes (BOM-003). Each is a whole number of at least 1.
    /// </summary>
    public sealed class BombardRules
    {
        public BombardRules(ParameterTable parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            SpCost = AtLeastOne(parameters, "P-BOM-03");
            Cooldown = AtLeastOne(parameters, "P-BOM-04");
            Range = AtLeastOne(parameters, "P-BOM-06");
        }

        public int SpCost { get; }
        public int Cooldown { get; }
        public int Range { get; }

        private static int AtLeastOne(ParameterTable parameters, string id)
        {
            var v = parameters.GetInt(id);
            if (v < 1) throw new ParameterFormatException(id + " = " + v + " must be at least 1.");
            return v;
        }
    }
}
