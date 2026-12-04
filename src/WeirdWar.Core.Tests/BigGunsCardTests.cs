using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>CD2-271: the Call In The Big Guns Card (BRG-032, CRD-001, CRD-025, BRG-005, BRG-026, BRG-034, BRG-035, DLV-013, DLV-014).</summary>
public class BigGunsCardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"a-inf\":{\"class\":\"Infantry\",\"spCost\":3,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"d-art\":{\"class\":\"Artillery\",\"spCost\":9,\"healthPerUnit\":1,\"maxUnits\":6,\"health\":6,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":2,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":10,\"height\":6,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[9,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[4,3]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a-inf\",\"a-inf\",\"a-inf\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"a-inf\",\"a-inf\",\"a-inf\"]}}}}";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"bigGuns\":{\"name\":\"Call In The Big Guns\",\"pool\":\"Core\",\"cpCost\":2,\"copies\":3}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 30\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1" +
        "\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8";

    private static GameState NewGame(ulong seed = 7)
        => StartedGame.New(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));

    private static FactionState Active(GameState g) => g.Factions.Single(f => f.Id == g.ActiveFaction);
    private static string Hq(GameState g) => "hq-" + g.ActiveFaction;

    private static GameState Ready(int cp = 5, int reserve = 50)
    {
        var g = NewGame();
        var f = Active(g);
        f._hand.Clear();
        f._hand.Add("bigGuns");
        f.Cp = cp;
        f.Reserve = reserve;
        return g;
    }

    private static CommandResult Play(GameState g, string target) => g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, "bigGuns", target));

    private static OfficerSetup Unlocked()
        => new OfficerSetup(new Dictionary<string, IReadOnlyList<string>> { ["east"] = new[] { "foch", "haig" }, ["west"] = new[] { "foch", "haig" } });

    private static GameState NewOfficerGame(ulong seed = 7)
        => new GameState(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), null, Unlocked(), startInSetup: false, cards: CardTable.Parse(CardsJson));

    private static GameState ReadyWithOfficers()
    {
        var g = NewOfficerGame();
        var f = Active(g);
        f._hand.Clear();
        f._hand.Add("bigGuns");
        f._hand.Add("bigGuns");
        f.Cp = 5;
        f.Reserve = 50;
        return g;
    }

    private static Brigade Newest(GameState g) => g.Brigades.Single(x => x.Id == g.Brigades.Max(y => y.Id));

    private static void AssertRejectedUnchanged(GameState g, string target, string? part = null)
    {
        var (hash, logged) = (g.ComputeHash(), g.Log.Count);
        var r = Play(g, target);
        Assert.False(r.Accepted);
        if (part != null) Assert.Contains(part, r.Reason);
        Assert.Equal(hash, g.ComputeHash());
        Assert.Equal(logged, g.Log.Count);
    }

    [Fact]
    public void BRG_032_forms_a_brigade_with_exactly_the_chosen_sections_on_the_forming_hex_and_discards_the_card()
    {
        var g = Ready();
        var f = Active(g);
        var hq = g.Locations.Single(l => l.Id == Hq(g));
        var r = Play(g, Hq(g) + " d-art a-inf d-art");
        Assert.True(r.Accepted, r.Reason);
        var b = g.Brigades.Single(x => x.Id == g.Brigades.Max(y => y.Id));
        Assert.Equal(new[] { "d-art", "a-inf", "d-art" }, b.Sections.Select(s => s.TypeId));
        Assert.Equal(f.Id, b.Faction);
        Assert.Contains(b.Position, new[] { hq.Position }.Concat(g.Map!.Neighbours(hq.Position)));
        Assert.DoesNotContain("bigGuns", f._hand);
        Assert.Equal(new[] { "bigGuns" }, f._discard.Where(c => c == "bigGuns"));
    }

    [Fact]
    public void SCR_020_a_big_guns_brigade_takes_the_next_number_of_its_side()
    {
        var g = Ready();
        Assert.True(Play(g, Hq(g) + " d-art d-art d-art").Accepted);
        Assert.Equal(2, Newest(g).Number);
    }

    [Fact]
    public void BRG_032_forms_at_an_own_fob()
    {
        var g = Ready();
        var f = Active(g);
        var fobHex = HexCoord.FromOffset(4, 2);
        g.AddLocation(new LocationState(new Location("fob-x", LocationType.Fob, fobHex, null), f.Id, 10));
        var r = Play(g, "fob-x a-inf a-inf a-inf");
        Assert.True(r.Accepted, r.Reason);
        Assert.Equal(fobHex, g.Brigades.Single(x => x.Id == g.Brigades.Max(y => y.Id)).Position);
    }

    [Fact]
    public void CRD_001_the_play_spends_the_cards_cp_from_data()
    {
        var g = Ready(cp: 5);
        Assert.True(Play(g, Hq(g) + " a-inf a-inf a-inf").Accepted);
        Assert.Equal(3, Active(g).Cp);
    }

    [Fact]
    public void CRD_001_a_play_the_player_cannot_pay_in_cp_is_rejected_and_changes_nothing()
    {
        var g = Ready(cp: 1);
        AssertRejectedUnchanged(g, Hq(g) + " a-inf a-inf a-inf", "costs 2 CP");
    }

    [Fact]
    public void BRG_032_a_chosen_list_gives_the_same_brigade_each_time_and_draws_no_random()
    {
        var a = Ready();
        var b = Ready();
        Assert.True(Play(a, Hq(a) + " d-art a-inf a-inf").Accepted);
        Assert.True(Play(b, Hq(b) + " d-art a-inf a-inf").Accepted);
        Assert.Equal(a.ComputeHash(), b.ComputeHash());
        var untouched = Ready();
        Assert.Equal(untouched.Random.NextInt(1000000), a.Random.NextInt(1000000));
    }

    [Fact]
    public void BRG_035_fewer_than_3_or_more_than_5_sections_is_rejected()
    {
        var g = Ready();
        AssertRejectedUnchanged(g, Hq(g) + " a-inf a-inf", "3 to 5");
        AssertRejectedUnchanged(g, Hq(g), "3 to 5");
        AssertRejectedUnchanged(g, Hq(g) + " a-inf a-inf a-inf a-inf a-inf a-inf", "3 to 5");
        Assert.True(Play(g, Hq(g) + " a-inf a-inf a-inf a-inf a-inf").Accepted);
    }

    [Fact]
    public void BRG_005_a_target_that_is_not_an_own_hq_or_fob_is_rejected()
    {
        var g = Ready();
        var enemy = g.ActiveFaction == "east" ? "hq-west" : "hq-east";
        AssertRejectedUnchanged(g, enemy + " a-inf a-inf a-inf");
        AssertRejectedUnchanged(g, "supply-1 a-inf a-inf a-inf");
        AssertRejectedUnchanged(g, "nowhere a-inf a-inf a-inf");
    }

    [Fact]
    public void BRG_026_a_target_with_no_free_hex_at_or_next_to_it_is_rejected()
    {
        var g = Ready();
        var hq = g.Locations.Single(l => l.Id == Hq(g));
        foreach (var h in new[] { hq.Position }.Concat(g.Map!.Neighbours(hq.Position)))
            if (g.Map.IsPassable(h) && !g.Brigades.Any(x => x.Position == h))
                g.AddBrigade(new Brigade(g.TakeBrigadeId(), g.ActiveFaction!, 5, h, new List<Section> { new Section("a-inf", 10) }));
        AssertRejectedUnchanged(g, Hq(g) + " a-inf a-inf a-inf", "BRG-026");
    }

    [Fact]
    public void BRG_032_a_section_type_not_in_the_roster_is_rejected()
    {
        var g = Ready();
        AssertRejectedUnchanged(g, Hq(g) + " a-inf nope a-inf", "roster");
        AssertRejectedUnchanged(g, Hq(g) + "  a-inf a-inf a-inf", "roster");
    }

    [Fact]
    public void BRG_007_OFF_022_the_chosen_named_officer_leads_the_brigade_and_leaves_the_roster()
    {
        var g = ReadyWithOfficers();
        var r = Play(g, Hq(g) + " a-inf a-inf a-inf officer=haig");
        Assert.True(r.Accepted, r.Reason);
        Assert.Equal("haig", Newest(g).OfficerId);
        Assert.Equal(3, Newest(g).Sections.Count);
        Assert.Equal(new[] { "foch" }, g.Officers.Available(g.ActiveFaction));
    }

    [Fact]
    public void BRG_007_an_officer_who_is_not_available_is_rejected()
    {
        var g = ReadyWithOfficers();
        AssertRejectedUnchanged(g, Hq(g) + " a-inf a-inf a-inf officer=nobody", "BRG-007");
        AssertRejectedUnchanged(g, Hq(g) + " a-inf a-inf a-inf officer=", "BRG-007");
        Assert.True(Play(g, Hq(g) + " a-inf a-inf a-inf officer=haig").Accepted);
        AssertRejectedUnchanged(g, Hq(g) + " a-inf a-inf a-inf officer=haig", "BRG-007"); // already leading
    }

    [Fact]
    public void OFF_022_a_generic_officer_named_or_omitted_takes_nothing_from_the_roster()
    {
        var g = ReadyWithOfficers();
        Assert.True(Play(g, Hq(g) + " a-inf a-inf a-inf officer=generic").Accepted);
        Assert.Equal(Officer.Generic, Newest(g).OfficerId);
        Assert.True(Play(g, Hq(g) + " a-inf a-inf a-inf").Accepted);
        Assert.Equal(Officer.Generic, Newest(g).OfficerId);
        Assert.Equal(new[] { "foch", "haig" }, g.Officers.Available(g.ActiveFaction));
    }

    [Fact]
    public void BRG_035_the_officer_does_not_count_as_a_section()
    {
        var g = ReadyWithOfficers();
        AssertRejectedUnchanged(g, Hq(g) + " a-inf a-inf officer=haig", "3 to 5");
        Assert.True(Play(g, Hq(g) + " a-inf a-inf a-inf a-inf a-inf officer=haig").Accepted);
    }

    [Fact]
    public void DLV_013_a_play_naming_an_officer_replays_to_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        GameState g = null!;
        ulong seed;
        for (seed = 1; seed < 500; seed++)
        {
            g = NewOfficerGame(seed);
            if (Active(g).Hand.Contains("bigGuns") && Active(g).Cp >= 2 && Active(g).Reserve >= 9) break;
        }
        Assert.True(Play(g, Hq(g) + " a-inf a-inf a-inf officer=haig").Accepted);
        var run = registry.ReadLog(registry.WriteLog(seed, g.Log));
        var replayed = GameState.Replay(seed, run.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), Unlocked(), false, null, CardTable.Parse(CardsJson));
        Assert.Equal("haig", Newest(replayed).OfficerId);
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void BRG_034_the_sections_sp_cost_is_paid_from_the_reserve_and_the_brigade_starts_with_P_BRG_07_sp()
    {
        var g = Ready(reserve: 50);
        Assert.True(Play(g, Hq(g) + " d-art a-inf a-inf").Accepted); // 9 + 3 + 3
        Assert.Equal(35, Active(g).Reserve);
        Assert.Equal(7, g.Brigades.Single(x => x.Id == g.Brigades.Max(y => y.Id)).SP);
        Assert.Equal(Officer.Generic, g.Brigades.Single(x => x.Id == g.Brigades.Max(y => y.Id)).OfficerId);
    }

    [Fact]
    public void BRG_034_a_play_the_reserve_cannot_pay_for_is_rejected()
    {
        var g = Ready(reserve: 14);
        AssertRejectedUnchanged(g, Hq(g) + " d-art a-inf a-inf", "reserve");
        Assert.True(Play(Ready(reserve: 15), Hq(g) + " d-art a-inf a-inf").Accepted);
    }

    [Fact]
    public void DLV_013_the_play_is_a_logged_command_and_replays_to_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        GameState g = null!;
        ulong seed;
        for (seed = 1; seed < 500; seed++)
        {
            g = NewGame(seed);
            if (Active(g).Hand.Contains("bigGuns") && Active(g).Cp >= 2 && Active(g).Reserve >= 9) break;
        }
        Assert.Contains("bigGuns", Active(g).Hand);
        Assert.True(Play(g, Hq(g) + " a-inf a-inf a-inf").Accepted);
        var run = registry.ReadLog(registry.WriteLog(seed, g.Log));
        Assert.Contains(run.Log.Entries, e => e.Command is PlayCardCommand { CardId: "bigGuns" });
        var replayed = StartedGame.Replay(seed, run.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void DLV_014_the_shipped_card_data_has_the_card_with_cp_cost_and_copies_and_an_effect()
    {
        Assert.True(CardTable.LoadShipped().TryGet("bigGuns", out var card));
        Assert.Equal("Call In The Big Guns", card.Name);
        Assert.True(card.CpCost >= 1);
        Assert.True(card.Copies >= 1);
        Assert.NotNull(card.Effect);
    }
}
