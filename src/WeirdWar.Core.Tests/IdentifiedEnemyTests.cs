using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class IdentifiedEnemyTests
{
    // Type "a" has sight 1, "b" sight 2, "h" is Heavy with sight 1.
    private const string Types =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"a\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"b\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":2,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"h\":{\"class\":\"Heavy\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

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
    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction!)).Accepted);

    /// <summary>Puts a Brigade on the map directly (no command places one). Returns its Section list so a test can change it. Knowledge updates after the next command.</summary>
    private static (Brigade Brigade, List<Section> Sections) Add(GameState g, int id, string faction, HexCoord at, params string[] types)
    {
        var sections = types.Select(t => new Section(t, 10)).ToList();
        var b = new Brigade(id, faction, 40, at, sections);
        ((List<Brigade>)g.Brigades).Add(b);
        return (b, sections);
    }

    // West's own Brigade stands on its HQ (5,4) with sight 1. Near1 is 2 hexes away: in HQ view, outside Brigade sight.
    private static readonly HexCoord Hq = Hex(5, 4), Near1 = Hex(5, 2), Far = Hex(0, 0);

    private static HexCoord HexAt(HexCoord from, int distance, int minFromHq) =>
        Enumerable.Range(0, 12).SelectMany(c => Enumerable.Range(0, 8).Select(r => Hex(c, r)))
            .First(h => h.DistanceTo(from) == distance && h.DistanceTo(Hq) >= minFromHq);

    [Fact]
    public void FOW_017_an_enemy_brigade_within_sight_shows_sections_title_and_name_marked_as_an_enemy()
    {
        var g = NewGame();
        Add(g, 3, "east", Hq.Neighbours().First(), "a", "h", "h");
        EndTurn(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.True(e.InIdentifyingRange);
        Assert.Equal(new[] { "a", "h", "h" }, e.Sections!.Select(s => s.TypeId));
        Assert.Equal(BrigadeTitle.Heavy, e.Title);
        Assert.Equal("Heavy", e.Name);
        Assert.True(e.IsEnemy);
        Assert.Equal("east 1", e.Label);
    }

    /// <summary>East's setup Brigade is number 1 and stays unseen; the added one is number 2 but the first west sees, so label "east 1".</summary>
    private static Brigade AddNumbered(GameState g, HexCoord at)
    {
        var b = new Brigade(3, "east", 40, at, new List<Section> { new Section("a", 10), new Section("a", 10) });
        g.AddBrigade(b);
        return b;
    }

    [Fact]
    public void SCR_020_FOW_017_an_identified_enemy_brigade_gives_its_number_as_well_as_its_title()
    {
        var g = NewGame();
        AddNumbered(g, Hq.Neighbours().First());
        EndTurn(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.Equal(2, e.Number);
        Assert.Equal(BrigadeTitle.Infantry, e.Title);
        Assert.Equal("east 1", e.Label);
    }

    [Fact]
    public void FOW_017_a_spotted_only_enemy_brigade_gives_no_number()
    {
        var g = NewGame();
        AddNumbered(g, Near1);
        EndTurn(g);

        Assert.Null(View(g, "west").EnemyBrigades.Single().Number);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FOW_017_FOW_019_out_of_range_or_lost_the_last_seen_number_is_still_given(bool lost)
    {
        var g = NewGame();
        var b = AddNumbered(g, Hq.Neighbours().First());
        EndTurn(g);

        if (lost) ((List<Brigade>)g.Brigades).Remove(b);
        else b.Position = Far;
        EndTurn(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.False(e.InIdentifyingRange);
        Assert.Equal(2, e.Number);
        Assert.Contains(g.CanonicalText().Split('\n'), l => l.StartsWith("identified=west 3 number=2 "));
    }

    [Fact]
    public void FOW_017_an_identified_brigade_shows_no_sp()
    {
        var g = NewGame();
        var (b, _) = Add(g, 3, "east", Hq.Neighbours().First(), "a", "a");
        b.SP = 12345;
        EndTurn(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.DoesNotContain(typeof(ViewEnemyBrigade).GetProperties(), p => p.Name.Contains("SP") || p.Name == "Id");
        Assert.DoesNotContain("12345", g.CanonicalText().Split('\n').Where(l => l.StartsWith("identified=")).Aggregate("", (x, y) => x + y));
        Assert.NotNull(e.Sections);
    }

    [Fact]
    public void FOW_006_FOW_017_sight_2_identifies_at_2_hexes_and_not_at_3()
    {
        var g = NewGame();
        var own = Add(g, 3, "west", Far, "a", "b").Brigade; // best Section sight 2
        var at2 = HexAt(Far, 2, 4);
        var at3 = HexAt(Far, 3, 4);
        var two = Add(g, 4, "east", at2, "a", "a").Brigade;
        var three = Add(g, 5, "east", at3, "a", "a").Brigade;
        EndTurn(g);

        Assert.True(g.FogOfWar!.IsIdentified(g, "west", two));
        Assert.False(g.FogOfWar.IsIdentified(g, "west", three));
        Assert.Contains(4, Fac(g, "west").IdentifiedBrigades.Keys);
        Assert.DoesNotContain(5, Fac(g, "west").IdentifiedBrigades.Keys);
        Assert.Equal(2, g.FogOfWar.BrigadeSight(own));
    }

    [Fact]
    public void FOW_012_an_enemy_brigade_in_view_of_a_location_only_shows_faction_hex_count_and_label()
    {
        var g = NewGame();
        var (b, _) = Add(g, 3, "east", Near1, "a", "h");
        b.SP = 777;
        EndTurn(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.False(e.InIdentifyingRange);
        Assert.Equal("east", e.Faction);
        Assert.Equal(Near1, e.Position);
        Assert.Equal(2, e.SectionCount);
        Assert.Equal("east 1", e.Label);
        Assert.Null(e.Sections);
        Assert.Null(e.Title);
        Assert.Null(e.Name);
        Assert.False(e.IsEnemy);
        Assert.Empty(Fac(g, "west").IdentifiedBrigades);
    }

    [Fact]
    public void FOW_019_an_identified_brigade_out_of_range_shows_its_last_seen_values_and_its_label()
    {
        var g = NewGame();
        var (b, sections) = Add(g, 3, "east", Hq.Neighbours().First(), "a", "h", "h");
        EndTurn(g);
        var label = View(g, "west").EnemyBrigades.Single().Label;

        b.Position = Far;
        EndTurn(g);

        var e = View(g, "west").EnemyBrigades.Single();
        Assert.False(e.InIdentifyingRange);
        Assert.Null(e.Position); // FOW-020, DEC-132: the HQ still sees the hex it left, so the entry cleared; the last-seen values stay
        Assert.Equal(label, e.Label);
        Assert.Equal(3, e.SectionCount);
        Assert.Equal(new[] { "a", "h", "h" }, e.Sections!.Select(s => s.TypeId));
        Assert.Equal("Heavy", e.Name);
        Assert.NotEmpty(sections);
    }

    [Fact]
    public void FOW_019_last_seen_values_change_only_when_back_in_identifying_range()
    {
        var g = NewGame();
        var near = Hq.Neighbours().First();
        var (b, sections) = Add(g, 3, "east", near, "a", "h", "h");
        EndTurn(g);
        b.Position = Near1; // in view of the HQ, outside Brigade sight
        EndTurn(g);

        sections.RemoveAt(1);
        sections.RemoveAt(1); // live title is now Infantry; the last seen one is Heavy
        EndTurn(g);
        var spotted = View(g, "west").EnemyBrigades.Single();
        Assert.Equal(1, near.DistanceTo(Hq));
        Assert.Equal(new[] { "a", "h", "h" }, spotted.Sections!.Select(s => s.TypeId));
        Assert.Equal(3, spotted.SectionCount);
        Assert.Equal(BrigadeTitle.Heavy, spotted.Title);
        Assert.Equal(Near1, spotted.Position);

        b.Position = near;
        EndTurn(g);
        var back = View(g, "west").EnemyBrigades.Single();
        Assert.True(back.InIdentifyingRange);
        Assert.Equal(new[] { "a" }, back.Sections!.Select(s => s.TypeId));
        Assert.Equal(1, back.SectionCount);
        Assert.Equal(BrigadeTitle.Infantry, back.Title);
    }

    [Fact]
    public void FOW_019_a_brigade_never_identified_shows_its_label_only()
    {
        var g = NewGame();
        var (b, _) = Add(g, 3, "east", Near1, "a", "h", "h");
        EndTurn(g);
        b.Position = Far;
        EndTurn(g);
        var gone = View(g, "west").EnemyBrigades.Single(); // FOW-020, DEC-132: the HQ sees Near1 empty, so no hex; label only
        Assert.Null(gone.Position);
        Assert.Equal("east 1", gone.Label);
        Assert.Equal("east", gone.Faction);
        Assert.Null(gone.Sections);
        Assert.Null(gone.Title);
        Assert.Null(gone.Name);

        b.Position = Near1;
        EndTurn(g);
        var e = View(g, "west").EnemyBrigades.Single();
        Assert.Equal("east 1", e.Label);
        Assert.Null(e.Sections);
        Assert.Null(e.Title);
    }

    [Fact]
    public void FOW_003_MUL_014_the_real_sections_of_an_unidentified_brigade_are_not_reachable_from_the_view()
    {
        var g = NewGame();
        Add(g, 3, "east", Near1, "h", "h");
        EndTurn(g);
        var v = View(g, "west");
        var text = string.Join("|", v.EnemyBrigades.SelectMany(e => new object?[] { e.Sections, e.Title, e.Name }.Select(o => o?.ToString())));
        Assert.Equal("||", text);
        Assert.DoesNotContain("identified=west", g.CanonicalText());
    }

    [Fact]
    public void FOW_019_TEC_019_the_last_seen_values_are_in_the_hash_text_and_replay_identically()
    {
        string Play()
        {
            var g = NewGame();
            var (b, _) = Add(g, 3, "east", Hq.Neighbours().First(), "a", "h", "h");
            EndTurn(g);
            b.Position = Far;
            EndTurn(g);
            Assert.Contains("identified=west 3 number=0 sections=a:10,h:10,h:10\n", g.CanonicalText());
            return g.ComputeHash();
        }
        Assert.Equal(Play(), Play());
    }

    [Fact]
    public void FOW_019_FOW_003_MUL_014_a_disband_out_of_view_leaves_the_identified_entry_unchanged()
    {
        var g = NewGame();
        var (b, _) = Add(g, 3, "east", Hq.Neighbours().First(), "a", "h", "h");
        EndTurn(g);
        b.Position = Far;
        EndTurn(g);
        var before = View(g, "west").EnemyBrigades.Single();

        ((List<Brigade>)g.Brigades).Remove(b);
        EndTurn(g);

        var after = View(g, "west").EnemyBrigades.Single();
        Assert.Equal(before.Label, after.Label);
        Assert.Equal(before.Faction, after.Faction);
        Assert.Equal(before.SectionCount, after.SectionCount);
        Assert.Equal(before.Sections!.Select(x => x.TypeId), after.Sections!.Select(x => x.TypeId));
        Assert.Equal(before.Title, after.Title);
        Assert.Equal(before.Position, after.Position);
    }
}
