using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>
/// Neutral damage (no Faction as its source) that takes both HQs to 0 in one action is a draw: nobody wins (MAP-004, CMP-008, TRN-009,
/// DEC-136). A Faction's damage still gives that Faction the win (DEC-134). Interim representation (BS1-268): <c>IsDraw</c> with a
/// null <c>Winner</c>, a <c>draw</c> line in the hash only in a draw.
/// </summary>
public class HqDrawTests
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

    private static GameState Drawn()
    {
        var g = NewGame();
        Hit(g, Hq(g, "east"), 40, null);
        Hit(g, Hq(g, "west"), 40, null);
        return g;
    }

    [Theory]
    [InlineData("east")]
    [InlineData("west")]
    public void MAP_004_CMP_008_TRN_009_DEC_136_neutral_damage_taking_both_HQs_to_0_in_one_action_is_a_draw(string first)
    {
        var g = NewGame();
        Hit(g, Hq(g, first), 40, null);
        Hit(g, Hq(g, Other(first)), 40, null);
        Assert.True(g.IsDraw);
        Assert.Null(g.Winner);
        Assert.True(g.IsGameOver);
    }

    [Theory]
    [InlineData("east")]
    [InlineData("west")]
    public void MAP_004_DEC_136_neutral_damage_taking_one_HQ_to_0_while_the_other_stays_up_gives_the_other_Faction_the_win(string loser)
    {
        var g = NewGame();
        Hit(g, Hq(g, loser), 40, null);
        Assert.False(g.IsDraw);
        Assert.Equal(Other(loser), g.Winner);
        Assert.True(g.IsGameOver);
    }

    [Theory]
    [InlineData("east")]
    [InlineData("west")]
    public void MAP_004_CMP_008_DEC_134_a_Faction_taking_both_HQs_to_0_in_one_action_wins_and_it_is_not_a_draw(string dealer)
    {
        var g = NewGame();
        Hit(g, Hq(g, "east"), 40, dealer);
        Hit(g, Hq(g, "west"), 40, dealer);
        Assert.False(g.IsDraw);
        Assert.Equal(dealer, g.Winner);
    }

    [Theory]
    [InlineData("east")]
    [InlineData("west")]
    public void MAP_004_DEC_136_neutral_damage_in_a_later_action_does_not_make_the_game_a_draw_or_change_the_winner(string first)
    {
        var g = NewGame();
        Hit(g, Hq(g, first), 40, null);
        Assert.Equal(Other(first), g.Winner);
        g.Log.Append(new EndTurnCommand(g.ActiveFaction)); // a later action: the log has moved on
        Hit(g, Hq(g, Other(first)), 40, null);
        Assert.Equal(Other(first), g.Winner);
        Assert.False(g.IsDraw);
    }

    [Fact]
    public void MAP_004_DEC_136_a_winner_decided_by_an_earlier_fall_is_not_changed_by_a_later_HQ_falling_to_neutral_damage()
    {
        var g = NewGame();
        Hit(g, Hq(g, "east"), 40, "west");
        Assert.Equal("west", g.Winner);
        g.Log.Append(new EndTurnCommand(g.ActiveFaction));
        Hit(g, Hq(g, "west"), 40, null);
        Assert.Equal("west", g.Winner);
        Assert.False(g.IsDraw);
    }

    [Theory]
    [InlineData("east", "west")]
    [InlineData("west", "east")]
    [InlineData("east", null)]
    [InlineData("west", null)]
    public void MAP_004_CMP_008_DEC_136_a_draw_is_not_changed_by_further_damage_to_an_HQ_at_0(string hqFaction, string? source)
    {
        var g = Drawn();
        var hash = g.ComputeHash();
        Hit(g, Hq(g, hqFaction), 1, source);
        Assert.True(g.IsDraw);
        Assert.Null(g.Winner);
        Assert.Equal(hash, g.ComputeHash());
    }

    [Fact]
    public void TRN_009_DEC_136_after_a_draw_every_command_is_rejected_naming_the_draw_and_nothing_changes()
    {
        var g = Drawn();
        var active = g.ActiveFaction!;
        var hash = g.ComputeHash();
        var log = g.Log.Count;
        var commands = new ICommand[]
        {
            new EndTurnCommand(active), new EndTurnCommand(Other(active)),
            new UpgradeFobCommand(active, "supply-1"), new DiscardCommand(active, "none"), new PlayCardCommand(active, "none"),
        };
        foreach (var c in commands)
        {
            var r = g.ApplyCommand(c);
            Assert.False(r.Accepted);
            Assert.Contains("draw", r.Reason);
            Assert.Equal(hash, g.ComputeHash());
            Assert.Equal(log, g.Log.Count);
        }
    }

    [Theory]
    [InlineData("east")]
    [InlineData("west")]
    public void CMP_008_MUL_014_both_Factions_see_a_draw_and_no_winner(string viewer)
    {
        var g = NewGame();
        var before = g.FogOfWar!.ViewFor(g, viewer);
        Assert.False(before.IsDraw);
        var v = Drawn().FogOfWar!.ViewFor(Drawn(), viewer);
        Assert.True(v.IsDraw);
        Assert.Null(v.Winner);
    }

    [Fact]
    public void TEC_008_a_draw_is_in_the_canonical_text_and_the_hash_and_differs_from_every_other_end()
    {
        var plain = NewGame();
        Assert.DoesNotContain("draw", plain.CanonicalText().Split('\n'));
        var g = Drawn();
        var lines = g.CanonicalText().Split('\n');
        Assert.Equal("draw", lines[System.Array.FindIndex(lines, l => l.StartsWith("turn=")) - 1]);
        Assert.DoesNotContain("winner=", g.CanonicalText());
        Assert.NotEqual(plain.ComputeHash(), g.ComputeHash());
        Assert.Equal(Drawn().ComputeHash(), g.ComputeHash());
        foreach (var w in new[] { "east", "west" })
        {
            var won = NewGame();
            Hit(won, Hq(won, Other(w)), 40, w);
            Assert.NotEqual(won.ComputeHash(), g.ComputeHash());
        }
    }

    [Fact]
    public void DLV_013_TEC_008_a_replayed_log_ending_in_a_draw_has_the_same_hash_and_is_drawn()
    {
        var g = NewGame();
        Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);
        var replay = StartedGame.Replay(7, g.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
        foreach (var x in new[] { g, replay }) { Hit(x, Hq(x, "east"), 40, null); Hit(x, Hq(x, "west"), 40, null); }
        Assert.True(replay.IsDraw);
        Assert.Null(replay.Winner);
        Assert.Equal(g.ComputeHash(), replay.ComputeHash());
    }
}
