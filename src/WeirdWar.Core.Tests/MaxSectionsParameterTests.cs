using System;
using System.Linq;
using WeirdWar.Core.Maps;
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
        => ParameterTable.Parse(max == null ? "P-BRG-05 = 3" : "P-BRG-01 = " + max);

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
}
