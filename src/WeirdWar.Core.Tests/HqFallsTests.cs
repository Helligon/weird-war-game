using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// An HQ at 0 health ends the game and the other Faction wins; both HQs at 0 in one action give the win to the Faction that dealt the damage
/// (MAP-004, CMP-008, TRN-009, DEC-134). Nothing damages a base until BB1, so tests call the internal reduce-health method directly
/// (interim, shared with the FOB Story). Game over rejects every later command (interim, BS1 Feature).
/// </summary>
public class HqFallsTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":10,\"height\":4,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[9,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[2,1]}," +
        "{\"id\":\"supply-2\",\"type\":\"supply\",\"at\":[5,1]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 5\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=4 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 7\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static GameState NewGame()
        => StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));

    private static LocationState Hq(GameState g, string faction) => g.Locations.Single(l => l.Type == LocationType.Hq && l.Owner == faction);
    private static string Other(string f) => f == "east" ? "west" : "east";
    private static void Hit(GameState g, LocationState l, int amount, string? source) => g.BaseRules!.ReduceHealth(g, l, amount, source);

    [Theory]
    [InlineData("east")]
    [InlineData("west")]
    public void MAP_004_CMP_008_TRN_009_an_HQ_reaching_0_ends_the_game_and_the_other_Faction_wins(string loser)
    {
        var g = NewGame();
        Assert.False(g.IsGameOver);
        Assert.Null(g.Winner);
        Hit(g, Hq(g, loser), 40, Other(loser));
        Assert.True(g.IsGameOver);
        Assert.Equal(Other(loser), g.Winner);
    }

    [Fact]
    public void MAP_004_an_HQ_with_health_above_0_does_not_end_the_game()
    {
        var g = NewGame();
        Hit(g, Hq(g, "east"), 39, "west");
        Assert.Equal(1, Hq(g, "east").Health);
        Assert.False(g.IsGameOver);
        Assert.Null(g.Winner);
        Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);
    }

    [Theory]
    [InlineData("east", "east")]
    [InlineData("east", "west")]
    [InlineData("west", "east")]
    [InlineData("west", "west")]
    public void MAP_004_CMP_008_TRN_009_DEC_134_both_HQs_reaching_0_in_one_action_give_the_win_to_the_Faction_that_dealt_the_damage(string first, string dealer)
    {
        var g = NewGame();
        Hit(g, Hq(g, first), 40, dealer);
        Hit(g, Hq(g, Other(first)), 40, dealer);
        Assert.Equal(dealer, g.Winner);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("east")]
    [InlineData("west")]
    public void TRN_009_the_check_is_on_the_health_not_on_who_dealt_the_damage(string? source)
    {
        var g = NewGame();
        Hit(g, Hq(g, "east"), 100, source);
        Assert.Equal("west", g.Winner);
    }

    [Fact]
    public void TRN_009_an_enemy_Brigade_staying_on_an_HQ_hex_for_a_full_turn_does_not_capture_it_or_end_the_game()
    {
        var g = NewGame();
        var hq = Hq(g, "east");
        foreach (var b in g.Brigades.Where(x => x.Faction == "east")) b.Position = HexCoord.FromOffset(5, 3);
        g.Brigades.First(x => x.Faction == "west").Position = hq.Position;
        for (var i = 0; i < 6; i++) Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);
        Assert.Equal("east", hq.Owner);
        Assert.Equal(LocationType.Hq, hq.Type);
        Assert.Equal(40, hq.Health);
        Assert.False(g.IsGameOver);
    }

    [Fact]
    public void MAP_004_DLV_013_after_game_over_every_command_is_rejected_and_nothing_changes()
    {
        var g = NewGame();
        var sibling = NewGame();
        var active = g.ActiveFaction!;
        var brigade = g.Brigades.First(b => b.Faction == active);
        var step = new[] { brigade.Position.Neighbours().First(n => n.ToOffset().Column >= 0 && n.ToOffset().Row >= 0 && g.Brigades.All(b => b.Position != n)) };
        // Before the end each of these is a command the game would take (or a rejection for another reason), so the rejection below is the game over.
        Assert.True(sibling.ApplyCommand(new MoveBrigadeCommand(active, brigade.Id, step)).Accepted);
        Hit(g, Hq(g, Other(active)), 40, active);
        var hash = g.ComputeHash();
        var log = g.Log.Count;
        var commands = new ICommand[]
        {
            new EndTurnCommand(active), new EndTurnCommand(Other(active)),
            new MoveBrigadeCommand(active, brigade.Id, step),
            new UpgradeFobCommand(active, "supply-1"), new DiscardCommand(active, "none"), new PlayCardCommand(active, "none"),
        };
        foreach (var c in commands)
        {
            var r = g.ApplyCommand(c);
            Assert.False(r.Accepted);
            Assert.Contains("game is over", r.Reason);
            Assert.Equal(hash, g.ComputeHash());
            Assert.Equal(log, g.Log.Count);
        }
    }

    [Fact]
    public void MAP_004_TEC_008_the_winner_is_in_the_canonical_text_and_the_hash()
    {
        var g = NewGame();
        var before = g.ComputeHash();
        Assert.DoesNotContain("winner=", g.CanonicalText());
        Hit(g, Hq(g, "east"), 40, "west");
        var lines = g.CanonicalText().Split('\n');
        Assert.Equal("winner=west", lines[System.Array.FindIndex(lines, l => l.StartsWith("turn=")) - 1]);
        Assert.NotEqual(before, g.ComputeHash());
        var h = NewGame();
        Hit(h, Hq(h, "east"), 40, "west");
        Assert.Equal(g.ComputeHash(), h.ComputeHash());
        var other = NewGame();
        Hit(other, Hq(other, "west"), 40, "east");
        Assert.NotEqual(g.ComputeHash(), other.ComputeHash());
    }

    [Fact]
    public void DLV_013_TEC_008_a_replayed_log_reaches_the_same_state_and_the_same_end()
    {
        var g = NewGame();
        Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);
        Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);
        var replay = StartedGame.Replay(7, g.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
        Assert.Equal(g.ComputeHash(), replay.ComputeHash());
        Hit(g, Hq(g, "west"), 40, "east");
        Hit(replay, Hq(replay, "west"), 40, "east");
        Assert.Equal("east", replay.Winner);
        Assert.Equal(g.ComputeHash(), replay.ComputeHash());
    }

    [Theory]
    [InlineData("east")]
    [InlineData("west")]
    public void MUL_014_MAP_004_both_Factions_see_the_end_and_the_winner(string viewer)
    {
        var g = NewGame();
        Assert.Null(g.FogOfWar!.ViewFor(g, viewer).Winner);
        Hit(g, Hq(g, "east"), 40, "west");
        Assert.Equal("west", g.FogOfWar!.ViewFor(g, viewer).Winner);
    }
}
