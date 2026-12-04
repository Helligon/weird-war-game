using System;
using System.Linq;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;
using Xunit;

namespace WeirdWar.Core.Tests;

public class MaxSectionsParameterTests
{
    private static string Map(int sections)
    {
        var list = "{\"brigade\":{\"sections\":[" + string.Join(",", Enumerable.Repeat("\"infantry\"", sections)) + "]}}";
        return "{\"version\":1,\"width\":4,\"height\":2,\"factions\":[\"west\",\"east\"],\"locations\":[{\"id\":\"hq-w\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"},{\"id\":\"hq-e\",\"type\":\"hq\",\"at\":[3,1],\"faction\":\"east\"}],\"setup\":{\"west\":" + list + ",\"east\":" + list + "}}";
    }

    private static ParameterTable Table(string? max)
        => ParameterTable.Parse(max == null ? "P-BRG-05 = 3" : "P-BRG-01 = min=3 max=" + max);

    [Fact]
    public void DLV_014_max_sections_per_brigade_equals_the_p_brg_01_value_in_the_data()
    {
        Assert.Equal(5, MapImporter.MaxSectionsPerBrigade(ParameterTable.LoadShipped()));
        Assert.Equal(6, MapImporter.MaxSectionsPerBrigade(Table("6")));
    }

    [Fact]
    public void DLV_014_with_the_data_changed_to_6_a_brigade_of_6_loads_and_7_is_rejected()
    {
        var six = Table("6");

        Assert.Equal(6, MapImporter.Parse(Map(6), six).Setup.First().SectionTypeIds.Count);
        var e = Assert.Throws<MapFormatException>(() => MapImporter.Parse(Map(7), six));
        Assert.Contains("1 to 6", e.Message);
    }

    [Fact]
    public void DLV_014_a_missing_p_brg_01_fails_loading()
    {
        Assert.Throws<MissingParameterException>(() => MapImporter.Parse(Map(3), Table(null)));
        Assert.Throws<MissingParameterException>(() => MapImporter.MaxSectionsPerBrigade(Table(null)));
    }

    [Fact]
    public void BRG_021_with_the_data_of_5_a_brigade_of_6_is_rejected_and_5_loads()
    {
        var five = Table("5");

        Assert.Equal(5, MapImporter.Parse(Map(5), five).Setup.First().SectionTypeIds.Count);
        Assert.Contains("BRG-021", Assert.Throws<MapFormatException>(() => MapImporter.Parse(Map(6), five)).Message);
        Assert.Contains("BRG-021", Assert.Throws<MapFormatException>(() => MapImporter.Parse(Map(6))).Message);
    }

    [Fact]
    public void BRG_021_a_game_whose_setup_brigade_has_more_sections_than_p_brg_01_fails_at_start()
    {
        // The map is parsed against a table that allows 5; the game then starts on a table with P-BRG-01 = min=3 max=4 and P-BRG-05 = 5.
        var map = MapImporter.Parse(Map(5), Table("5"));
        var types = SectionTypeTable.Parse("{\"version\":1,\"sectionTypes\":{\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}");
        var parameters = ParameterTable.Parse("P-BRG-06 = 1\nP-BRG-01 = min=3 max=4\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 5\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10");

        var e = Assert.Throws<MapFormatException>(() => StartedGame.New(1, map, types, parameters));
        Assert.Contains("BRG-021", e.Message);
    }
}
