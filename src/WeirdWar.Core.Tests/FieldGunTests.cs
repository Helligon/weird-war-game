using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>AR1-378: the field gun Section, read from the shipped data (ROS-008, P-ROS-01, TAG-012, BRG-031, BRG-032).</summary>
public class FieldGunTests
{
    private const string FieldGun = "field-gun";

    private const string MapJson =
        "{\"version\":1,\"width\":10,\"height\":6,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[9,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[4,3]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}}}}";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"bigGuns\":{\"name\":\"Call In The Big Guns\",\"pool\":\"Core\",\"cpCost\":2,\"copies\":3}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private static GameState NewGame(ulong seed)
        => StartedGame.New(seed, MapImporter.Parse(MapJson), SectionTypeTable.LoadShipped(), ParameterTable.LoadShipped(), CardTable.Parse(CardsJson));

    [Fact]
    public void ROS_008_the_shipped_field_gun_has_the_P_ROS_01_values()
    {
        var gun = SectionTypeTable.LoadShipped().Get(FieldGun);

        Assert.Equal(SectionClass.Artillery, gun.Class);
        Assert.Equal(20, gun.SpCost);
        Assert.Equal(3, gun.MaxUnits);
        Assert.Equal(3, gun.HealthPerUnit);
        Assert.Equal(9, gun.Health);
        Assert.Equal(1, gun.Sight);
        Assert.Equal(30, gun.CapacityContribution);
        Assert.Equal(2, gun.ConsumptionPerHex);
        Assert.False(gun.Slow);
        Assert.False(gun.Strange);
    }

    [Fact]
    public void ROS_008_a_field_gun_section_at_4_health_has_2_guns()
    {
        Assert.Equal(2, SectionTypeTable.LoadShipped().UnitsOf(new Section(FieldGun, 4)));
    }

    [Fact]
    public void TAG_012_a_field_gun_section_is_heavy_weaponry()
    {
        Assert.True(SectionTypeTable.IsHeavyWeaponry(SectionTypeTable.LoadShipped().Get(FieldGun)));
    }

    [Fact]
    public void BRG_031_a_normal_draw_is_even_over_all_section_types_the_field_gun_included()
    {
        var counts = SectionTypeTable.LoadShipped().All.ToDictionary(t => t.Id, _ => 0);
        for (ulong seed = 1; seed <= 700; seed++)
        {
            var g = NewGame(seed);
            var faction = g.ActiveFaction;
            var r = g.ApplyCommand(new RollBrigadeCommand(faction, "hq-" + faction, 5));
            Assert.True(r.Accepted, r.Reason);
            foreach (var typeId in g.Factions.Single(f => f.Id == faction).PendingRoll!.SectionTypeIds)
                counts[typeId]++;
        }

        // 700 rolls of 5 Sections over 7 types: 500 each on average, standard deviation about 21.
        Assert.Equal(7, counts.Count);
        Assert.Contains(FieldGun, counts.Keys);
        Assert.All(counts, c => Assert.InRange(c.Value, 420, 580));
    }

    [Fact]
    public void BRG_032_the_big_guns_card_forms_a_brigade_of_field_guns_and_the_reserve_pays()
    {
        var g = NewGame(7);
        var f = g.Factions.Single(x => x.Id == g.ActiveFaction);
        f._hand.Clear();
        f._hand.Add("bigGuns");
        f.Cp = 5;
        f.Reserve = 100;

        var r = g.ApplyCommand(new PlayCardCommand(f.Id, "bigGuns", "hq-" + f.Id + " field-gun field-gun field-gun"));

        Assert.True(r.Accepted, r.Reason);
        var brigade = g.Brigades.Single(b => b.Id == g.Brigades.Max(y => y.Id));
        Assert.Equal(new[] { FieldGun, FieldGun, FieldGun }, brigade.Sections.Select(s => s.TypeId));
        Assert.All(brigade.Sections, s => Assert.Equal(9, s.Health));
        Assert.Equal(40, f.Reserve);
    }
}
