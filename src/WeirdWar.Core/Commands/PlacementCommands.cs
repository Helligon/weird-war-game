using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Commands
{
    /// <summary>
    /// Setup of a scenario game (DEM-007, DLV-013): puts one starting Brigade of the issuer on a hex, each Section at full health, with
    /// P-BRG-09 SP and a Generic Officer (OFF-022). It costs nothing. A side may place several, then sends <see cref="EndPlacementCommand"/>.
    /// </summary>
    public sealed class PlaceBrigadeCommand : ISetupOnlyCommand, IEquatable<PlaceBrigadeCommand>
    {
        public const string TypeName = "placeBrigade";

        private readonly string[] _sectionTypeIds;

        public PlaceBrigadeCommand(string? faction, HexCoord hex, IEnumerable<string>? sectionTypeIds)
        {
            Issuer = faction ?? "";
            Hex = hex;
            _sectionTypeIds = (sectionTypeIds ?? Array.Empty<string>()).ToArray();
        }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => null;
        public HexCoord Hex { get; }
        public IReadOnlyList<string> SectionTypeIds => _sectionTypeIds;

        public string? Validate(GameState state)
        {
            var reason = SetupChecks.Check(state, Issuer, out _);
            if (reason != null) return reason;
            if (!state.FromScenario) return "Brigades are only placed in a game set up from a scenario (DEM-007)";
            var max = state.BrigadeRules!.MaxSections;
            if (_sectionTypeIds.Length < 1 || _sectionTypeIds.Length > max)
                return "A Brigade has 1 to " + max + " Sections (BRG-021, P-BRG-01), not " + _sectionTypeIds.Length;
            foreach (var id in _sectionTypeIds)
                if (!state.SectionTypes!.TryGet(id, out _)) return "There is no Section type \"" + id + "\"";
            // A bridged river hex is passable (MAP-054).
            if (state.TerrainCostFactor(Hex) == null) return "Hex " + Hex + " is impassable or off the map (TRN-024)";
            if (state.Brigades.Any(b => b.Position == Hex)) return "Hex " + Hex + " is occupied; two Brigades cannot share a hex (TRN-020)";
            return null;
        }

        public void Apply(GameState state)
        {
            var sections = _sectionTypeIds.Select(id => new Section(id, state.SectionTypes!.Get(id).Health)).ToList();
            state.AddBrigade(new Brigade(state.TakeBrigadeId(), Issuer, state.StartingBrigadeSp, Hex, sections));
        }

        public Dictionary<string, object?> ToJson()
        {
            var (column, row) = Hex.ToOffset();
            return CommandRegistry.WithIssuer(new Dictionary<string, object?>
            {
                ["at"] = new List<object?> { (long)column, (long)row },
                ["sections"] = new List<object?>(_sectionTypeIds),
            }, Issuer);
        }

        public static PlaceBrigadeCommand FromJson(IReadOnlyDictionary<string, object?> json)
        {
            if (!(json.TryGetValue("at", out var at) && at is List<object?> pair && pair.Count == 2
                && pair[0] is long c && pair[1] is long r && c >= int.MinValue && c <= int.MaxValue && r >= int.MinValue && r <= int.MaxValue))
                throw new JsonException("Field 'at' must be [column,row] with two whole numbers");
            if (!(json.TryGetValue("sections", out var raw) && raw is List<object?> list)) throw new JsonException("Field 'sections' must be an array");
            var sections = list.Select(s => s as string ?? throw new JsonException("Each Section type must be a string")).ToList();
            return new PlaceBrigadeCommand(CommandRegistry.OptionalIssuer(json), HexCoord.FromOffset((int)c, (int)r), sections);
        }

        public bool Equals(PlaceBrigadeCommand? other) => other != null && other.Issuer == Issuer && other.Hex == Hex && other._sectionTypeIds.SequenceEqual(_sectionTypeIds);
        public override bool Equals(object? obj) => Equals(obj as PlaceBrigadeCommand);
        public override int GetHashCode() => HashCode.Combine(Issuer, Hex, _sectionTypeIds.Length);
    }

    /// <summary>Setup of a scenario game (DEM-007): the issuer has placed all its Brigades. When every Faction has, turn 1 begins (TRN-005).</summary>
    public sealed class EndPlacementCommand : ISetupOnlyCommand, IEquatable<EndPlacementCommand>
    {
        public const string TypeName = "endPlacement";

        public EndPlacementCommand(string? faction) { Issuer = faction ?? ""; }

        public string Type => TypeName;
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => null;

        public string? Validate(GameState state)
        {
            var reason = SetupChecks.Check(state, Issuer, out _);
            if (reason != null) return reason;
            if (!state.FromScenario) return "Placement only ends in a game set up from a scenario (DEM-007)";
            if (!state.Brigades.Any(b => b.Faction == Issuer)) return Issuer + " has placed no Brigade (DEM-007)";
            return null;
        }

        public void Apply(GameState state)
        {
            state.Factions.Single(f => f.Id == Issuer).StartConfirmed = true;
            state.LeaveSetupIfDone();
        }

        public Dictionary<string, object?> ToJson() => CommandRegistry.WithIssuer(new Dictionary<string, object?>(), Issuer);

        public static EndPlacementCommand FromJson(IReadOnlyDictionary<string, object?> json) => new EndPlacementCommand(CommandRegistry.OptionalIssuer(json));

        public bool Equals(EndPlacementCommand? other) => other != null && other.Issuer == Issuer;
        public override bool Equals(object? obj) => Equals(obj as EndPlacementCommand);
        public override int GetHashCode() => Issuer.GetHashCode();
    }
}
