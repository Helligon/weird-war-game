using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class EnemyLabelTests
{
    private const string Types =
        "{\"version\":1,\"sectionTypes\":{\"a\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    // West HQ (5,4) sees radius 3. East HQ (11,7). Seed 7 gives west the first turn.
    private const string Map =
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[5,4],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}},\"west\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}}}}";

    private const string Params =
        "P-BRG-01 = min=2 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 20\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\n" +
        "P-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static GameState NewGame() => StartedGame.New(7, MapImporter.Parse(Map), SectionTypeTable.Parse(Types), ParameterTable.Parse(Params));
    private static HexCoord Hex(int c, int r) => HexCoord.FromOffset(c, r);
    private static FactionView View(GameState g, string f) => g.FogOfWar!.ViewFor(g, f);
    private static FactionState Fac(GameState g, string f) => g.Factions.Single(x => x.Id == f);
    private static void Do(GameState g, ICommand c) => Assert.True(g.ApplyCommand(c).Accepted);
    private static void EndTurn(GameState g) => Do(g, new EndTurnCommand(g.ActiveFaction!));

    /// <summary>Puts a Brigade on the map directly: no command places one. Knowledge updates after the next command.</summary>
    private static Brigade Add(GameState g, int id, string faction, HexCoord at)
    {
        var b = new Brigade(id, faction, 40, at, new List<Section> { new Section("a", 10), new Section("a", 10) });
        ((List<Brigade>)g.Brigades).Add(b);
        return b;
    }

    // Inside west's HQ sight (radius 3 from (5,4)), and far outside it.
    private static readonly HexCoord Near1 = Hex(5, 2), Near2 = Hex(5, 1), Far = Hex(0, 0);

    private static string Label(GameState g, string viewer, int brigadeId) => Fac(g, viewer).EnemyLabels[brigadeId].ToString();

    [Fact]
    public void FOW_012_a_seen_enemy_brigade_shows_a_label_of_its_faction_name_and_a_number_and_nothing_else()
    {
        var g = NewGame();
        Add(g, 3, "east", Near1);
        EndTurn(g);

        var seen = View(g, "west").EnemyBrigades.Single();
        Assert.Equal("east", seen.Faction);
        Assert.Equal(Near1, seen.Position);
        Assert.Equal(2, seen.SectionCount);
        Assert.Equal("east 1", seen.Label);
        Assert.Matches("^east [0-9]+$", seen.Label);
    }

    [Fact]
    public void FOW_012_the_enemy_brigade_view_type_holds_no_sp_or_id()
    {
        var names = typeof(ViewEnemyBrigade).GetProperties().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "Faction", "InIdentifyingRange", "IsEnemy", "Label", "Name", "Number", "Position", "SectionCount", "Sections", "Title" }, names);
    }

    [Fact]
    public void FOW_018_the_first_enemy_brigade_seen_is_number_1_and_the_next_is_number_2()
    {
        var g = NewGame();
        Add(g, 3, "east", Near1);
        EndTurn(g);
        Add(g, 4, "east", Near2);
        EndTurn(g);

        Assert.Equal("east 1", Label(g, "west", 3));
        Assert.Equal("east 2", Label(g, "west", 4));
        Assert.Equal(new[] { "east 1", "east 2" }, View(g, "west").EnemyBrigades.OrderBy(e => e.Position == Near1 ? 0 : 1).Select(e => e.Label));
    }

    [Fact]
    public void FOW_018_each_viewer_numbers_the_enemy_faction_from_1_on_its_own()
    {
        var g = NewGame();
        Add(g, 3, "east", Near1);
        // A west Brigade inside the east HQ's sight but too far from the east Brigade for its own sight.
        Add(g, 4, "west", Hex(8, 7));
        EndTurn(g);

        Assert.Equal("east 1", Label(g, "west", 3));
        Assert.Equal("west 1", Label(g, "east", 4));
    }

    [Fact]
    public void FOW_018_each_viewers_numbers_follow_that_viewers_own_first_seen_order()
    {
        var g = NewGame();
        // West sees east Brigade 5 first, then Brigade 3. East sees west Brigade 4 only.
        Add(g, 5, "east", Near1);
        Add(g, 4, "west", Hex(8, 7));
        EndTurn(g);
        Add(g, 3, "east", Near2);
        EndTurn(g);

        Assert.Equal("east 1", Label(g, "west", 5));
        Assert.Equal("east 2", Label(g, "west", 3));
        // The hash lists a viewer's labels by Brigade id, not by the order they were given.
        var lines = g.CanonicalText().Split('\n').Where(l => l.StartsWith("label=west ")).ToArray();
        Assert.Equal(new[] { "label=west 3 east 2", "label=west 5 east 1" }, lines);
        Assert.Equal("west 1", Label(g, "east", 4));
    }

    [Fact]
    public void FOW_018_two_brigades_first_seen_in_the_same_update_are_numbered_lower_id_first()
    {
        var g = NewGame();
        Add(g, 9, "east", Near1);
        Add(g, 6, "east", Near2);
        EndTurn(g);

        Assert.Equal("east 1", Label(g, "west", 6));
        Assert.Equal("east 2", Label(g, "west", 9));
    }

    [Fact]
    public void FOW_018_a_brigade_seen_then_out_of_sight_then_seen_again_keeps_its_label()
    {
        var g = NewGame();
        var b = Add(g, 3, "east", Near1);
        EndTurn(g);
        Add(g, 4, "east", Near2);
        EndTurn(g);
        b.Position = Far;
        EndTurn(g);
        Assert.DoesNotContain(View(g, "west").EnemyBrigades, e => e.Position == Far);

        b.Position = Near1;
        EndTurn(g);

        Assert.Equal("east 1", Label(g, "west", 3));
        Assert.Equal("east 1", View(g, "west").EnemyBrigades.Single(e => e.Position == Near1).Label);
    }

    [Fact]
    public void FOW_018_the_label_is_in_the_hash_and_is_fixed_once_given()
    {
        var a = NewGame();
        var b = NewGame();
        Assert.Equal(a.ComputeHash(), b.ComputeHash());
        Fac(b, "west").Label(3, "east");
        Assert.NotEqual(a.ComputeHash(), b.ComputeHash());
        Assert.Contains("label=west 3 east 1\n", b.CanonicalText());
        Assert.All(b.CanonicalText().Split('\n').Where(l => l.StartsWith("label=")), l => Assert.DoesNotContain(".", l));

        // A label given once is not changed by a later sighting.
        Fac(b, "west").Label(3, "east");
        Assert.Contains("label=west 3 east 1\n", b.CanonicalText());
    }

    [Fact]
    public void FOW_018_each_enemy_faction_is_numbered_from_1_on_its_own_for_one_viewer()
    {
        // A map holds two Factions, so a third is given labels directly on the viewer's record.
        var g = NewGame();
        var west = Fac(g, "west");
        west.Label(3, "east");
        west.Label(4, "north");
        west.Label(5, "east");

        Assert.Equal("east 1", Label(g, "west", 3));
        Assert.Equal("north 1", Label(g, "west", 4));
        Assert.Equal("east 2", Label(g, "west", 5));
    }

    // HQs 2 hexes apart: each Brigade starts in the other's HQ sight, so labels exist from the start.
    private const string CloseMap =
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[7,4],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[5,4],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}},\"west\":{\"brigade\":{\"sections\":[\"a\",\"a\",\"a\"]}}}}";

    [Fact]
    public void FOW_018_TEC_008_a_replay_through_real_commands_keeps_every_label_and_the_hash()
    {
        var g = StartedGame.New(7, MapImporter.Parse(CloseMap), SectionTypeTable.Parse(Types), ParameterTable.Parse(Params));
        var own = g.Brigades.Single(b => b.Faction == g.ActiveFaction);
        var target = own.Position.Neighbours().OrderBy(n => n.DistanceTo(Hex(0, 0))).First();
        Do(g, new MoveBrigadeCommand(own.Faction, own.Id, new List<HexCoord> { target }));
        EndTurn(g);
        Assert.Equal("west 1", Label(g, "east", g.Brigades.Single(b => b.Faction == "west").Id));
        Assert.Equal("east 1", Label(g, "west", g.Brigades.Single(b => b.Faction == "east").Id));

        var replayed = StartedGame.Replay(7, g.Log, MapImporter.Parse(CloseMap), SectionTypeTable.Parse(Types), ParameterTable.Parse(Params));

        Assert.Equal(g.CanonicalText(), replayed.CanonicalText());
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
        foreach (var f in g.Factions)
            Assert.Equal(f.EnemyLabels.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value), Fac(replayed, f.Id).EnemyLabels.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value));
    }

    [Fact]
    public void FOW_003_MUL_014_an_enemy_never_seen_has_no_label_and_one_faction_cannot_read_the_others_labels()
    {
        var g = NewGame();
        Add(g, 3, "east", Far);
        Add(g, 4, "west", Hex(8, 7));
        EndTurn(g);

        Assert.Empty(View(g, "west").EnemyBrigades);
        Assert.False(Fac(g, "west").EnemyLabels.ContainsKey(3));
        Assert.Equal("west 1", Label(g, "east", 4));
        Assert.False(Fac(g, "west").EnemyLabels.ContainsKey(4));
        Assert.DoesNotContain("west 1", View(g, "west").EnemyBrigades.Select(e => e.Label));
    }

    [Fact]
    public void TEC_019_the_same_seed_and_commands_replayed_twice_give_every_faction_the_same_labels()
    {
        string Run()
        {
            var g = NewGame();
            Add(g, 3, "east", Near1);
            Add(g, 4, "west", Hex(8, 7));
            EndTurn(g);
            EndTurn(g);
            return string.Join("|", g.Factions.SelectMany(f => f.EnemyLabels.OrderBy(k => k.Key).Select(k => f.Id + ":" + k.Key + "=" + k.Value)));
        }
        var first = Run();
        Assert.Equal(first, Run());
        Assert.Contains("west:3=east 1", first);
        Assert.Contains("east:4=west 1", first);
    }

    private static string Named(string names) => Map.Replace("\"locations\":[", "\"factionNames\":" + names + ",\"locations\":[");
    private static GameState GameOn(string map) => StartedGame.New(7, MapImporter.Parse(map), SectionTypeTable.Parse(Types), ParameterTable.Parse(Params));

    [Fact]
    public void FOW_018_the_map_holds_each_factions_display_name()
    {
        var m = MapImporter.Parse(Named("{\"east\":\"Central Powers\",\"west\":\"Entente\"}"));
        Assert.Equal("Central Powers", m.FactionName("east"));
        Assert.Equal("Entente", m.FactionName("west"));
    }

    [Fact]
    public void FOW_012_a_label_uses_the_enemy_factions_display_name_and_keeps_its_faction_id()
    {
        var g = GameOn(Named("{\"east\":\"Central Powers\"}"));
        Add(g, 3, "east", Near1);
        Add(g, 4, "east", Near2);
        EndTurn(g);
        Assert.Equal("Central Powers 1", Label(g, "west", 3));
        Assert.Equal("Central Powers 2", Label(g, "west", 4));
        Assert.Equal("east", Fac(g, "west").EnemyLabels[3].Faction);
    }

    [Fact]
    public void FOW_012_a_faction_with_no_display_name_shows_its_id_and_a_named_one_its_name()
    {
        var g = GameOn(Named("{\"west\":\"Entente\"}"));
        Add(g, 3, "east", Near1);
        EndTurn(g);
        Assert.Equal("east 1", Label(g, "west", 3));
        Assert.Equal("Entente", g.Map!.FactionName("west"));
    }

    [Fact]
    public void FOW_018_a_label_already_given_does_not_change()
    {
        var g = GameOn(Named("{\"east\":\"Central Powers\"}"));
        Add(g, 3, "east", Near1);
        EndTurn(g);
        var first = Label(g, "west", 3);
        EndTurn(g); EndTurn(g);
        Assert.Equal(first, Label(g, "west", 3));
    }

    [Fact]
    public void TEC_008_a_faction_display_name_changes_the_map_digest_and_no_names_leaves_it_as_before()
    {
        var plain = MapImporter.Parse(Map);
        var a = MapImporter.Parse(Named("{\"east\":\"Central Powers\"}"));
        var b = MapImporter.Parse(Named("{\"east\":\"Central Power\"}"));
        Assert.NotEqual(a.Digest(), b.Digest());
        Assert.NotEqual(plain.Digest(), a.Digest());
        // Empty names object: nothing added, same digest as no names.
        Assert.Equal(plain.Digest(), MapImporter.Parse(Named("{}")).Digest());
        // Independent check: the named text is the plain text plus one line, hashed with SHA-256 directly.
        var expected = plain.FullCanonicalText() + "\nfactionname=east 13:Central Power";
        Assert.Equal(expected, b.FullCanonicalText());
        var hex = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(expected))).ToLowerInvariant();
        Assert.Equal(hex, b.Digest());
    }

    [Theory]
    [InlineData("{\"east\":\"\"}")]
    [InlineData("{\"east\":\"   \"}")]
    [InlineData("{\"north\":\"Nowhere\"}")]
    [InlineData("{\"east\":5}")]
    [InlineData("[\"east\"]")]
    public void MED_006_a_malformed_faction_name_is_rejected(string names)
    {
        Assert.Throws<MapFormatException>(() => MapImporter.Parse(Named(names)));
    }
}
