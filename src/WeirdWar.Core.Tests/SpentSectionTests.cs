using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>AR1-402: a Section that fired or fought this turn cannot fire from another Brigade (BOM-034).</summary>
public class SpentSectionTests
{
    private static string MapJson(int width) =>
        "{\"version\":1,\"width\":" + width + ",\"height\":3,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[" + (width - 1) + ",1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,1],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"riflemen\",\"riflemen\",\"riflemen\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"field-gun\",\"riflemen\",\"riflemen\"]}}}}";

    private static HexCoord At(int column, int row = 1) => HexCoord.FromOffset(column, row);
    private static void Accepted(CommandResult r) => Assert.True(r.Accepted, r.Reason);
    private static Brigade East(GameState g) => g.Brigades.Single(b => b.Faction == "east");

    private static Brigade Add(GameState g, HexCoord at, params string[] types)
    {
        var b = new Brigade(g.TakeBrigadeId(), "west", 20, at, types.Select(t => new Section(t, g.SectionTypes!.Get(t).Health)).ToList());
        g.AddBrigade(b);
        return b;
    }

    /// <summary>The west's Brigade (one gun, at 0,1) and a second west Brigade next to it with the given Sections.</summary>
    private static (GameState G, Brigade First, Brigade Second) Ready(params string[] second)
    {
        var g = StartedGame.New(7, MapImporter.Parse(MapJson(14)), SectionTypeTable.LoadShipped(), ParameterTable.LoadShipped(), CardTable.LoadShipped());
        g.ActiveFaction = "west";
        East(g).Position = At(5);
        var first = g.Brigades.Single(b => b.Faction == "west");
        first.SP = 20;
        return (g, first, Add(g, At(1), second));
    }

    private static BombardCommand Shot(GameState g, Brigade shooter)
    {
        var enemy = East(g);
        foreach (var s in enemy.Sections) s.Health = 10;
        g.AddReconReveal("west", enemy.Position);
        return new BombardCommand("west", null, enemy.Position, shooter.Id);
    }

    private static void Transfer(GameState g, Brigade from, string type, Brigade to)
    {
        var index = from.Sections.ToList().FindIndex(s => s.TypeId == type);
        Accepted(g.ApplyCommand(new TransferSectionCommand("west", from.Id, index, to.Id)));
    }

    private static void RejectedByBom034(GameState g, Brigade shooter)
    {
        var shot = Shot(g, shooter);
        var before = g.ComputeHash();
        var count = g.Log.Count;
        var r = g.ApplyCommand(shot);
        Assert.False(r.Accepted);
        Assert.Contains("BOM-034", r.Reason);
        Assert.Equal(before, g.ComputeHash());
        Assert.Equal(count, g.Log.Count);
    }

    private static int DamageDone(GameState g, Brigade shooter)
    {
        var shot = Shot(g, shooter);
        var before = East(g).Sections.Sum(s => s.Health);
        Accepted(g.ApplyCommand(shot));
        return before - East(g).Sections.Sum(s => s.Health);
    }

    private static void NextWestTurn(GameState g)
    {
        do Accepted(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)));
        while (g.ActiveFaction != "west");
    }

    [Fact]
    public void BOM_034_a_gun_that_fired_cannot_give_another_Brigade_a_shot()
    {
        var (g, first, other) = Ready("riflemen", "riflemen");
        Accepted(g.ApplyCommand(Shot(g, first)));
        Transfer(g, first, "field-gun", other);
        RejectedByBom034(g, other);
    }

    [Fact]
    public void BOM_034_a_Brigade_whose_only_gun_already_fired_says_why_whatever_the_target()
    {
        var (g, first, other) = Ready("riflemen", "riflemen");
        Accepted(g.ApplyCommand(Shot(g, first)));
        Transfer(g, first, "field-gun", other);
        Assert.Contains("BOM-034", new BombardCommand("west", null, default, other.Id).ShooterRefusal(g));
    }

    [Fact]
    public void BOM_034_a_gun_that_fired_adds_no_damage_to_another_Brigades_shot()
    {
        var (g, first, other) = Ready("field-gun", "riflemen");
        Accepted(g.ApplyCommand(Shot(g, first)));
        Transfer(g, first, "field-gun", other);
        Assert.Equal(4, DamageDone(g, other)); // P-BOM-02 fieldgun, one gun only
    }

    [Fact]
    public void BOM_034_a_gun_passed_on_twice_still_cannot_fire()
    {
        var (g, first, other) = Ready("riflemen", "riflemen");
        var third = Add(g, At(1, 0), "riflemen");
        Accepted(g.ApplyCommand(Shot(g, first)));
        Transfer(g, first, "field-gun", other);
        Transfer(g, other, "field-gun", third);
        RejectedByBom034(g, third);
    }

    [Theory]
    [InlineData(false)] // a real battle result
    [InlineData(true)]  // the defender retreats, which counts for the attacker (BIN-016)
    public void BOM_034_a_gun_that_fought_this_turn_cannot_fire_from_another_Brigade(bool retreat)
    {
        var (g, first, fighter) = Ready("riflemen", "riflemen");
        var fresh = Add(g, At(1, 0), "riflemen");
        Transfer(g, first, "field-gun", fighter);
        East(g).Position = At(2);
        g.AddReconReveal("west", At(2));
        Accepted(g.ApplyCommand(new MoveBrigadeCommand("west", fighter.Id, new[] { At(2) })));
        if (retreat)
        {
            Accepted(g.ApplyCommand(new RetreatCommand("east", fighter.Id, At(3))));
            fighter.Position = At(1); // back beside the receiver
        }
        else
        {
            Accepted(g.ApplyCommand(new ChooseBattleCommand("east", fighter.Id, DefenderChoice.Fight)));
            Accepted(g.ApplyCommand(new ReinforceCommand("east", fighter.Id, null)));
            Accepted(g.ApplyCommand(new ReinforceCommand("west", fighter.Id, null)));
            Accepted(g.ApplyCommand(new BattleResultCommand("west", fighter.Id, BattleOutcome.Draw, Array.Empty<SectionLoss>())));
        }
        East(g).Position = At(5);
        Transfer(g, fighter, "field-gun", fresh);
        RejectedByBom034(g, fresh);
    }

    [Fact]
    public void BOM_034_BOM_023_Continuous_Shelling_still_lets_the_same_Brigade_fire_the_gun_again()
    {
        var (g, first, _) = Ready("riflemen");
        var west = g.Factions.Single(f => f.Id == "west");
        west.Cp = 10;
        west._hand.Clear();
        west._hand.Add("continuousShelling");
        Accepted(g.ApplyCommand(Shot(g, first)));
        Accepted(g.ApplyCommand(new PlayCardCommand("west", "continuousShelling", first.Id.ToString())));
        Assert.Equal(4, DamageDone(g, first));
    }

    /// <summary>The first Brigade has fired, then received the gun of a second Brigade that fired or fought; it may have passed its own on.</summary>
    private static (GameState G, Brigade First) SwappedGuns(bool fought, bool keepOwn)
    {
        var (g, first, other) = Ready("field-gun", "riflemen");
        var west = g.Factions.Single(f => f.Id == "west");
        west.Cp = 10;
        west._hand.Clear();
        west._hand.Add("continuousShelling");
        Accepted(g.ApplyCommand(Shot(g, first)));
        if (fought) other.Fought(g.TurnNumber);
        else Accepted(g.ApplyCommand(Shot(g, other)));
        if (!keepOwn) Transfer(g, first, "field-gun", Add(g, At(1, 0), "riflemen"));
        Transfer(g, other, "field-gun", first);
        return (g, first);
    }

    private static CommandResult Shell(GameState g, Brigade b) => g.ApplyCommand(new PlayCardCommand("west", "continuousShelling", b.Id.ToString()));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BOM_035_Continuous_Shelling_is_refused_with_no_gun_able_to_fire(bool fought)
    {
        var (g, first) = SwappedGuns(fought, keepOwn: false);
        var west = g.Factions.Single(f => f.Id == "west");
        var before = g.ComputeHash();
        var count = g.Log.Count;
        var r = Shell(g, first);
        Assert.False(r.Accepted);
        Assert.Contains("BOM-035", r.Reason);
        Assert.Equal(10, west.Cp);
        Assert.Equal(new[] { "continuousShelling" }, west.Hand);
        Assert.Equal(before, g.ComputeHash());
        Assert.Equal(count, g.Log.Count);
    }

    [Fact]
    public void BOM_035_Continuous_Shelling_is_accepted_with_one_gun_able_to_fire()
    {
        var (g, first) = SwappedGuns(fought: false, keepOwn: true);
        Accepted(Shell(g, first));
        Assert.Equal(4, DamageDone(g, first)); // P-BOM-02 fieldgun, its own gun only
    }

    [Fact]
    public void BOM_034_on_the_owners_next_turn_the_gun_can_fire_from_its_new_Brigade()
    {
        var (g, first, other) = Ready("riflemen", "riflemen");
        Accepted(g.ApplyCommand(Shot(g, first)));
        Transfer(g, first, "field-gun", other);
        NextWestTurn(g);
        other.SP = 20;
        Assert.Equal(4, DamageDone(g, other));
    }

    [Fact]
    public void BOM_034_TEC_008_the_used_Section_is_hashed_only_while_it_matters()
    {
        var (g, first, _) = Ready("riflemen");
        Assert.DoesNotContain("/used=", g.CanonicalText());
        Accepted(g.ApplyCommand(Shot(g, first)));
        Assert.Contains("field-gun:" + first.Sections[0].Health + "/used=" + first.Id + ",", g.CanonicalText());
        var hash = g.ComputeHash();
        first.Sections[0].UsedFromBrigadeId = 0;
        Assert.NotEqual(hash, g.ComputeHash());
        NextWestTurn(g);
        Assert.DoesNotContain("/used=", g.CanonicalText());
    }

    [Fact]
    public void BOM_034_TEC_008_replay_restores_the_used_Section()
    {
        var map = MapImporter.Parse(MapJson(3)); // the enemy starts in range and in view
        var types = SectionTypeTable.LoadShipped();
        var parameters = ParameterTable.LoadShipped();
        var g = StartedGame.New(7, map, types, parameters);
        while (g.ActiveFaction != "west") Accepted(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)));
        var west = g.Brigades.Single(b => b.Faction == "west");
        Accepted(g.ApplyCommand(new BombardCommand("west", null, East(g).Position, west.Id)));
        var replayed = StartedGame.Replay(7, g.Log, map, types, parameters);
        Assert.Contains("/used=" + west.Id, replayed.CanonicalText());
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
    }
}
