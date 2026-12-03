using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>AR1-381: one Brigade shot a turn, which ends its movement, and none after a battle (BOM-011, BOM-023, BOM-033).</summary>
public class BrigadeBombardLimitTests
{
    private const string MapJson =
        "{\"version\":1,\"width\":14,\"height\":3,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[13,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,1],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"field-gun\",\"field-gun\",\"riflemen\"]}}}}";

    private static HexCoord At(int column, int row = 1) => HexCoord.FromOffset(column, row);
    private static Brigade Of(GameState g, string faction) => g.Brigades.Single(b => b.Faction == faction);

    private static GameState Ready(int enemy = 5)
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.LoadShipped(), ParameterTable.LoadShipped(), CardTable.LoadShipped());
        g.ActiveFaction = "west";
        Of(g, "east").Position = At(enemy);
        Of(g, "west").SP = 20;
        return g;
    }

    private static CommandResult Fire(GameState g)
    {
        var target = Of(g, "east").Position;
        g.AddReconReveal("west", target);
        return g.ApplyCommand(new BombardCommand("west", null, target, Of(g, "west").Id));
    }

    private static CommandResult Move(GameState g, HexCoord to) =>
        g.ApplyCommand(new MoveBrigadeCommand("west", Of(g, "west").Id, new[] { to }));

    private static void Rejected(GameState g, Func<CommandResult> order, string rule)
    {
        var before = g.ComputeHash();
        var count = g.Log.Count;
        var r = order();
        Assert.False(r.Accepted);
        Assert.Contains(rule, r.Reason);
        Assert.Equal(before, g.ComputeHash());
        Assert.Equal(count, g.Log.Count);
    }

    /// <summary>Ends turns until the west is active again.</summary>
    private static void NextWestTurn(GameState g)
    {
        do
        {
            var r = g.ApplyCommand(new EndTurnCommand(g.ActiveFaction));
            Assert.True(r.Accepted, r.Reason);
        } while (g.ActiveFaction != "west");
    }

    [Fact]
    public void BOM_011_a_Brigade_that_moved_may_bombard_from_its_new_hex()
    {
        var g = Ready(6); // out of range (5) until it moves
        Assert.True(Move(g, At(1)).Accepted);
        var r = Fire(g);
        Assert.True(r.Accepted, r.Reason);
    }

    [Theory]
    [InlineData(20)] // normal move
    [InlineData(0)]  // 0 SP limp: the shot takes the last SP
    public void BOM_011_after_bombarding_a_move_or_limp_is_rejected(int spLeft)
    {
        var g = Ready();
        Of(g, "west").SP = spLeft + 2;
        Assert.True(Fire(g).Accepted);
        Assert.Equal(spLeft, Of(g, "west").SP);
        Rejected(g, () => Move(g, At(1)), "BOM-011");
    }

    [Fact]
    public void BOM_011_after_bombarding_an_attack_order_is_rejected()
    {
        var g = Ready(1);
        Assert.True(Fire(g).Accepted);
        g.AddReconReveal("west", At(1));
        Rejected(g, () => Move(g, At(1)), "BOM-011");
    }

    [Fact]
    public void BOM_011_after_bombarding_a_Forced_march_is_rejected_and_nothing_is_spent()
    {
        var g = Ready();
        var west = g.Factions.Single(f => f.Id == "west");
        west.Cp = 10;
        west._hand.Clear();
        west._hand.Add("forcedMarch");
        Assert.True(Fire(g).Accepted);
        Rejected(g, () => g.ApplyCommand(new PlayCardCommand("west", "forcedMarch", Of(g, "west").Id + " 1,1")), "BOM-011");
        Assert.Equal(10, west.Cp);
        Assert.Contains("forcedMarch", west.Hand);
    }

    [Fact]
    public void BOM_011_after_bombarding_a_Forced_march_continuation_is_rejected()
    {
        var g = Ready();
        var b = Of(g, "west");
        ForcedMarchCard.KeepUnspent(g, b, 2);
        Assert.True(Fire(g).Accepted);
        Rejected(g, () => g.ApplyCommand(new ForcedMarchContinueCommand("west", b.Id, new[] { At(1) })), "BOM-011");
    }

    [Fact]
    public void BOM_011_on_its_owners_next_turn_it_may_move_again()
    {
        var g = Ready();
        Assert.True(Fire(g).Accepted);
        NextWestTurn(g);
        var r = Move(g, At(1));
        Assert.True(r.Accepted, r.Reason);
    }

    [Fact]
    public void BOM_023_a_second_shot_in_the_turn_is_rejected_with_nothing_spent()
    {
        var g = Ready();
        Assert.True(Fire(g).Accepted);
        g.AddReconReveal("west", At(5));
        var sp = Of(g, "west").SP;
        Rejected(g, () => g.ApplyCommand(new BombardCommand("west", null, At(5), Of(g, "west").Id)), "BOM-023");
        Assert.Equal(sp, Of(g, "west").SP);
    }

    [Fact]
    public void BOM_023_on_its_owners_next_turn_it_may_bombard_again()
    {
        var g = Ready();
        Assert.True(Fire(g).Accepted);
        NextWestTurn(g);
        Of(g, "west").SP = 20;
        var r = Fire(g);
        Assert.True(r.Accepted, r.Reason);
    }

    [Fact]
    public void BOM_033_a_Brigade_that_fought_this_turn_cannot_bombard_until_the_next()
    {
        var g = Ready();
        Of(g, "west").FoughtTurn = g.TurnNumber;
        g.AddReconReveal("west", At(5));
        Rejected(g, () => g.ApplyCommand(new BombardCommand("west", null, At(5), Of(g, "west").Id)), "BOM-033");
        NextWestTurn(g);
        Of(g, "west").SP = 20;
        var r = Fire(g);
        Assert.True(r.Accepted, r.Reason);
    }

    [Fact]
    public void TEC_008_the_bombarded_turn_is_part_of_the_hashed_state()
    {
        var g = Ready();
        Assert.DoesNotContain(" bombarded=", g.CanonicalText());
        Assert.True(Fire(g).Accepted);
        Assert.Contains(" bombarded=" + g.TurnNumber, g.CanonicalText());
    }
}
