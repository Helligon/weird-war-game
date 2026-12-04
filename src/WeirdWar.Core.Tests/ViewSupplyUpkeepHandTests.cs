using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>VW1-391: supply state, upkeep projection and hand in the Faction view (SUP-004, UPK-012, SCR-003, SCR-010, SCR-011).</summary>
public class ViewSupplyUpkeepHandTests
{
    private const string MapJson =
        "{\"version\":1,\"width\":14,\"height\":4,\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[13,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private static readonly HexCoord Inside = HexCoord.FromOffset(0, 2);
    private static readonly HexCoord Outside = HexCoord.FromOffset(7, 0);

    private static GameState Started(bool cards = true)
    {
        var map = MapImporter.Parse(MapJson);
        var types = SectionTypeTable.Parse(SaveTests.TypesJson);
        var parameters = ParameterTable.Parse(SaveTests.Params);
        return cards ? StartedGame.New(7, map, types, parameters, SaveTests.Cards()) : StartedGame.New(7, map, types, parameters);
    }

    // Three infantry Sections: capacity 105.
    private static Brigade Add(GameState g, string faction, int sp, HexCoord at)
    {
        var b = new Brigade(g.TakeBrigadeId(), faction, sp, at, Enumerable.Range(0, 3).Select(_ => new Section("infantry", 10)).ToList());
        g.AddBrigade(b);
        return b;
    }

    private static FactionView View(GameState g, string faction) => g.FogOfWar!.ViewFor(g, faction);

    private static FactionState Faction(GameState g, string id) => g.Factions.Single(f => f.Id == id);

    [Fact]
    public void SUP_004_the_view_gives_each_own_brigade_its_supply_state()
    {
        var g = Started();
        var well = Add(g, "west", 100, Inside);
        var supplied = Add(g, "west", 50, Inside);
        var over = Add(g, "west", 10, Inside);

        var own = View(g, "west").OwnBrigades.ToDictionary(b => b.Id, b => b.SupplyState);

        Assert.Equal(SupplyState.WellSupplied, own[well.Id]);
        Assert.Equal(SupplyState.Supplied, own[supplied.Id]);
        Assert.Equal(SupplyState.Overextended, own[over.Id]);
    }

    [Fact]
    public void SCR_003_an_own_brigade_has_its_sections_health_sp_and_supply_state()
    {
        var g = Started();
        var b = Add(g, "west", 50, Inside);
        b.Sections[1].Health = 4;

        var seen = View(g, "west").OwnBrigades.Single(x => x.Id == b.Id);

        Assert.Equal(new[] { ("infantry", 10), ("infantry", 4), ("infantry", 10) }, seen.Sections.Select(s => (s.TypeId, s.Health)));
        Assert.Equal(50, seen.SP);
        Assert.Equal(SupplyState.Supplied, seen.SupplyState);
    }

    [Fact]
    public void UPK_012_the_view_gives_the_sp_that_end_turn_then_takes()
    {
        var g = Started(cards: false);
        var faction = g.ActiveFaction!;
        var home = g.Brigades.Single(b => b.Faction == faction).Position;
        Add(g, faction, 50, home);
        Add(g, faction, 50, Outside);
        Add(g, faction, 50, HexCoord.FromOffset(7, 3));
        int Total() => g.Brigades.Where(b => b.Faction == faction).Sum(b => b.SP);

        var projected = View(g, faction).Upkeep.TotalSp;
        var before = Total();
        var end = g.ApplyCommand(new EndTurnCommand(faction));
        Assert.True(end.Accepted, end.Reason);

        Assert.Equal(2, projected); // two outside at 1 each, inside pays nothing
        Assert.Equal(projected, before - Total());
    }

    [Fact]
    public void UPK_012_only_brigades_that_will_be_at_0_sp_are_listed_as_about_to_desert()
    {
        var g = Started();
        var lastSp = Add(g, "west", 1, Outside);
        var empty = Add(g, "west", 0, Inside);
        Add(g, "west", 2, Outside);
        Add(g, "west", 1, Inside);

        Assert.Equal(new[] { lastSp.Id, empty.Id }, View(g, "west").Upkeep.DesertingBrigades);
    }

    [Fact]
    public void SCR_010_the_view_has_the_reserve_cp_and_projection_of_that_faction_only()
    {
        var g = Started();
        Faction(g, "west").Reserve = 11;
        Faction(g, "west").Cp = 2;
        Faction(g, "east").Reserve = 33;
        Faction(g, "east").Cp = 4;
        var west = Add(g, "west", 1, Outside);
        var east = Add(g, "east", 1, HexCoord.FromOffset(5, 2));
        Add(g, "east", 9, HexCoord.FromOffset(5, 3));

        var w = View(g, "west");
        var e = View(g, "east");

        Assert.Equal((11, 2, 1), (w.Reserve, w.Cp, w.Upkeep.TotalSp));
        Assert.Equal(new[] { west.Id }, w.Upkeep.DesertingBrigades);
        Assert.Equal((33, 4, 2), (e.Reserve, e.Cp, e.Upkeep.TotalSp));
        Assert.Equal(new[] { east.Id }, e.Upkeep.DesertingBrigades);
    }

    [Fact]
    public void SCR_011_the_view_lists_the_own_hand_with_id_name_and_cp_cost()
    {
        var g = Started();
        // Different hands, so showing the wrong one or a deck would fail.
        Faction(g, "west")._hand.Clear();
        Faction(g, "west")._hand.AddRange(new[] { "gamma", "alpha", "alpha" });
        Faction(g, "east")._hand.Clear();
        Faction(g, "east")._hand.Add("bravo");
        Assert.NotEmpty(Faction(g, "west").Deck);

        Assert.Equal(new[] { ("gamma", "Gamma", 3), ("alpha", "Alpha", 1), ("alpha", "Alpha", 1) },
            View(g, "west").Hand.Select(c => (c.Id, c.Name, c.CpCost)));
        Assert.Equal(new[] { "bravo" }, View(g, "east").Hand.Select(c => c.Id));
    }

    [Fact]
    public void SCR_011_a_game_without_cards_has_an_empty_hand()
        => Assert.Empty(View(Started(cards: false), "west").Hand);

    [Fact]
    public void SCR_011_an_earlier_view_is_unchanged_when_a_card_is_played()
    {
        var g = Started();
        var faction = g.ActiveFaction!;
        Faction(g, faction).Cp = 10;
        var earlier = View(g, faction);
        var ids = earlier.Hand.Select(c => c.Id).ToArray();

        var play = g.ApplyCommand(new PlayCardCommand(faction, ids[0]));
        Assert.True(play.Accepted, play.Reason);

        Assert.Equal(ids, earlier.Hand.Select(c => c.Id));
        Assert.Equal(10, earlier.Cp);
        Assert.Equal(ids.Length - 1, View(g, faction).Hand.Count);
    }

    [Fact]
    public void SCR_001_TEC_008_asking_for_a_view_changes_no_state_and_draws_nothing()
    {
        var g = Started();
        Add(g, "west", 1, Outside);
        var before = g.CanonicalText();
        var hash = g.ComputeHash();

        View(g, "west");

        Assert.Equal(before, g.CanonicalText());
        Assert.Equal(hash, g.ComputeHash());
    }
}
