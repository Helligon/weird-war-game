using System.Collections.Generic;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>FR1-121: the officer roster, an officer on each Brigade, Generic Officers (OFF-001, OFF-011, OFF-015, OFF-022, BRG-001, BRG-007, BRG-023).</summary>
public class OfficerTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":6,\"height\":4,\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[5,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}],\"setup\":" +
        "{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1" +
        "\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    /// <summary>The unlocked officers (a game-definition input) and who leads the starting Brigade of one Faction (chosen by the setup commands, BRG-038).</summary>
    private sealed record Cfg(OfficerSetup Officers, string Faction, string Starting);

    private static Cfg Setup(string faction, string[] unlocked, string? starting = null)
        => new Cfg(new OfficerSetup(new Dictionary<string, IReadOnlyList<string>> { [faction] = unlocked }), faction, starting ?? Officer.Generic);

    /// <summary>A new game with every Faction's starting Brigade rolled and confirmed through the setup commands; each leader is Generic except the one in <paramref name="cfg"/>.</summary>
    private static GameState NewGame(Cfg? cfg = null)
    {
        var game = new GameState(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), cfg?.Officers);
        foreach (var f in new[] { "east", "west" })
        {
            Assert.True(game.ApplyCommand(new PickOfficerCommand(f, cfg != null && cfg.Faction == f ? cfg.Starting : Officer.Generic)).Accepted);
            Assert.True(game.ApplyCommand(new RollBrigadeCommand(f, "hq-" + f, 3)).Accepted);
            Assert.True(game.ApplyCommand(new ConfirmBrigadeCommand(f)).Accepted);
        }
        return game;
    }

    private static Brigade Start(GameState g, string faction) => g.Brigades.Single(b => b.Faction == faction);

    /// <summary>Stands in for forming (FR1-122): takes the officer and adds the Brigade, as forming will.</summary>
    private static Brigade Form(GameState g, string faction, string officerId, HexCoord at, int sections)
    {
        Assert.True(g.Officers.IsAvailable(faction, officerId));
        g.TakeOfficer(faction, officerId);
        var list = new List<Section>();
        for (var i = 0; i < sections; i++) list.Add(new Section("infantry", 10));
        var b = new Brigade(g.TakeBrigadeId(), faction, 0, at, list, officerId);
        g.AddBrigade(b);
        return b;
    }

    private static void Disband(GameState g, Brigade b)
    {
        while (g.Brigades.Contains(b)) g.RemoveSectionFromBrigade(b, 0);
    }

    [Fact]
    public void OFF_001_every_brigade_has_exactly_one_officer()
    {
        var game = NewGame();
        Form(game, "west", Officer.Generic, HexCoord.FromOffset(2, 1), 2);

        Assert.All(game.Brigades, b => Assert.False(string.IsNullOrEmpty(b.OfficerId)));
    }

    [Fact]
    public void OFF_022_any_number_of_generic_brigades_can_be_formed()
    {
        var game = NewGame();
        for (var i = 0; i < 20; i++)
        {
            Assert.True(game.Officers.IsAvailable("west", Officer.Generic));
            Form(game, "west", Officer.Generic, HexCoord.FromOffset(2, 1), 1);
        }

        Assert.True(game.Officers.IsAvailable("west", Officer.Generic));
        Assert.Equal(21, game.Brigades.Count(b => b.Faction == "west" && b.OfficerId == Officer.Generic));
    }

    [Fact]
    public void OFF_022_a_disbanded_generic_officer_does_not_return_to_a_pool_and_one_is_still_available()
    {
        var game = NewGame();
        var b = Form(game, "west", Officer.Generic, HexCoord.FromOffset(2, 1), 1);
        var hash = game.ComputeHash();
        Disband(game, b);

        Assert.Empty(game.Officers.Available("west"));
        Assert.True(game.Officers.IsAvailable("west", Officer.Generic));
        Assert.DoesNotContain("officers=", game.CanonicalText());
        Assert.NotEqual(hash, game.ComputeHash()); // only the Brigade and its id changed; no roster entry appeared
    }

    [Fact]
    public void BRG_023_OFF_022_a_disbanded_named_officer_returns_to_the_roster()
    {
        var game = NewGame(Setup("west", new[] { "foch", "haig" }, "foch"));
        var b = Form(game, "west", "haig", HexCoord.FromOffset(2, 1), 1);
        Assert.Empty(game.Officers.Available("west"));

        Disband(game, b);

        Assert.Equal(new[] { "haig" }, game.Officers.Available("west"));
        Assert.Contains("officers=west:haig\n", game.CanonicalText());
    }

    [Fact]
    public void BRG_023_a_named_officer_returns_when_a_transfer_empties_the_brigade()
    {
        var game = NewGame(Setup("west", new[] { "foch", "haig" }, "foch"));
        var start = Start(game, "west");
        var small = Form(game, "west", "haig", start.Position.Neighbours().First(), 1);
        Assert.Equal("west", game.ActiveFaction); // seed 7 (see TurnTests)

        Assert.True(game.ApplyCommand(new TransferSectionCommand("west", small.Id, 0, start.Id)).Accepted);

        Assert.DoesNotContain(game.Brigades, b => b.Id == small.Id);
        Assert.Equal(new[] { "haig" }, game.Officers.Available("west"));
        Assert.Equal("foch", start.OfficerId);
    }

    [Fact]
    public void BRG_023_named_officers_are_limited_and_a_taken_one_is_not_available()
    {
        var game = NewGame(Setup("west", new[] { "foch", "haig" }, "foch"));

        Assert.False(game.Officers.IsAvailable("west", "foch")); // leads the starting Brigade
        Assert.True(game.Officers.IsAvailable("west", "haig"));
        Assert.False(game.Officers.IsAvailable("east", "haig")); // another Faction's roster
        Assert.False(game.Officers.IsAvailable("west", "pershing")); // never unlocked
    }

    [Fact]
    public void OFF_011_with_no_named_officer_available_a_generic_officer_can_be_picked()
    {
        var game = NewGame(Setup("west", new[] { "foch" }, "foch"));
        Assert.Empty(game.Officers.Available("west"));

        Assert.True(game.Officers.IsAvailable("west", Officer.Generic));
        Assert.Equal(Officer.Generic, Form(game, "west", Officer.Generic, HexCoord.FromOffset(2, 1), 1).OfficerId);
    }

    [Fact]
    public void OFF_011_picking_a_generic_officer_neither_takes_from_nor_returns_to_a_pool()
    {
        var game = NewGame(Setup("west", new[] { "foch", "haig" }, "foch"));
        var before = game.Officers.Available("west");

        var b = Form(game, "west", Officer.Generic, HexCoord.FromOffset(2, 1), 1);
        Assert.Equal(before, game.Officers.Available("west"));
        Disband(game, b);
        Assert.Equal(before, game.Officers.Available("west"));
    }

    [Fact]
    public void OFF_015_a_section_transfer_leaves_each_brigade_with_its_officer()
    {
        var game = NewGame(Setup("west", new[] { "foch", "haig" }, "foch"));
        var start = Start(game, "west");
        var second = Form(game, "west", "haig", start.Position.Neighbours().First(), 2);
        Assert.Equal("west", game.ActiveFaction); // seed 7 (see TurnTests)

        Assert.True(game.ApplyCommand(new TransferSectionCommand("west", start.Id, 0, second.Id)).Accepted);

        Assert.Equal("foch", start.OfficerId);
        Assert.Equal("haig", second.OfficerId);
    }

    [Fact]
    public void BRG_001_the_starting_brigade_can_be_led_by_any_unlocked_officer_of_the_players_choice()
    {
        var game = NewGame(Setup("west", new[] { "foch", "haig" }, "haig"));

        Assert.Equal("haig", Start(game, "west").OfficerId);
        Assert.Equal(new[] { "foch" }, game.Officers.Available("west"));
        Assert.Equal(Officer.Generic, Start(game, "east").OfficerId);
    }

    [Fact]
    public void BRG_001_OFF_022_the_starting_brigade_may_choose_a_generic_officer_even_with_others_unlocked()
    {
        var game = NewGame(Setup("west", new[] { "foch", "haig" }, Officer.Generic));

        Assert.Equal(Officer.Generic, Start(game, "west").OfficerId);
        Assert.Equal(new[] { "foch", "haig" }, game.Officers.Available("west"));
    }

    [Fact]
    public void BRG_001_a_starting_officer_that_is_not_unlocked_fails_at_game_start()
    {
        var game = new GameState(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), Setup("west", new[] { "foch" }).Officers);
        var hash = game.ComputeHash();
        Assert.False(game.ApplyCommand(new PickOfficerCommand("west", "haig")).Accepted);
        Assert.Equal(hash, game.ComputeHash());
        Assert.Throws<ArgumentException>(() => NewGame(Setup("mars", new[] { "foch" })));
    }

    [Fact]
    public void OFF_022_with_no_other_officer_unlocked_the_starting_brigade_defaults_to_a_generic_officer()
    {
        var game = NewGame();

        Assert.All(game.Brigades, b => Assert.Equal(Officer.Generic, b.OfficerId));
        Assert.Empty(game.Officers.Available("west"));
        Assert.Empty(game.Officers.Available("east"));
    }

    [Fact]
    public void BRG_007_a_new_brigade_is_assigned_an_available_officer_who_is_then_no_longer_available()
    {
        var game = NewGame(Setup("west", new[] { "foch", "haig" }, "foch"));

        var b = Form(game, "west", "haig", HexCoord.FromOffset(2, 1), 1);

        Assert.Equal("haig", b.OfficerId);
        Assert.False(game.Officers.IsAvailable("west", "haig"));
        Assert.Empty(game.Officers.Available("west"));
    }

    [Fact]
    public void TEC_008_officers_are_in_the_hash_and_the_same_setup_gives_the_same_hash()
    {
        var plain = NewGame().ComputeHash();
        var a = NewGame(Setup("west", new[] { "foch", "haig" }, "foch"));
        var b = NewGame(Setup("west", new[] { "haig", "foch" }, "foch"));

        Assert.NotEqual(plain, a.ComputeHash());
        Assert.Equal(a.ComputeHash(), b.ComputeHash()); // unlock order does not matter
        Assert.NotEqual(a.ComputeHash(), NewGame(Setup("west", new[] { "foch", "haig" }, "haig")).ComputeHash());
        Assert.NotEqual(a.ComputeHash(), NewGame(Setup("west", new[] { "foch", "haig" })).ComputeHash());
    }

    [Fact]
    public void TEC_008_replay_with_the_same_officer_setup_reproduces_the_hash()
    {
        var setup = Setup("west", new[] { "foch", "haig" }, "foch");
        var game = NewGame(setup);
        Assert.True(game.ApplyCommand(new EndTurnCommand(game.ActiveFaction)).Accepted);

        var replayed = GameState.Replay(7, game.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), setup.Officers);

        Assert.Equal(game.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void TEC_008_swapping_which_officer_leads_which_brigade_changes_the_hash()
    {
        var a = NewGame(Setup("west", new[] { "foch", "haig" }, "foch"));
        Form(a, "west", "haig", HexCoord.FromOffset(2, 1), 1);
        var b = NewGame(Setup("west", new[] { "foch", "haig" }, "haig"));
        Form(b, "west", "foch", HexCoord.FromOffset(2, 1), 1);

        Assert.Empty(a.Officers.Available("west"));
        Assert.Empty(b.Officers.Available("west"));
        Assert.NotEqual(a.ComputeHash(), b.ComputeHash());
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("a,b")]
    [InlineData("a:b")]
    [InlineData("a b")]
    [InlineData("a\tb")]
    [InlineData("a\nb")]
    public void TEC_008_an_officer_id_that_could_break_the_hash_text_is_rejected(string? id)
    {
        Assert.Throws<ArgumentException>(() => Setup("west", new[] { id! }));
        var game = NewGame(Setup("west", new[] { "foch" }, "foch"));
        Assert.Throws<ArgumentException>(() => game.TakeOfficer("west", id!));
        Assert.Throws<ArgumentException>(() => game.Officers.Return("west", id!));
    }

    [Fact]
    public void BRG_007_taking_an_unavailable_officer_gives_one_clear_error_with_or_without_a_roster_entry()
    {
        var game = NewGame(Setup("west", new[] { "foch", "haig" }, "foch"));

        var noEntry = Assert.Throws<InvalidOperationException>(() => game.TakeOfficer("east", "haig"));
        var withEntry = Assert.Throws<InvalidOperationException>(() => game.TakeOfficer("west", "pershing"));
        Assert.Contains("not available", noEntry.Message);
        Assert.Contains("not available", withEntry.Message);
        Assert.Equal(new[] { "haig" }, game.Officers.Available("west"));
    }
}
