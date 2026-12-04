using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>CD2-364: naming an enemy Brigade is rejected with exactly the reason an unknown Brigade id gets (FOW-021, DEC-149).</summary>
public class EnemyRejectionTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"a-inf\":{\"class\":\"Infantry\",\"spCost\":3,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":10,\"height\":6,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[9,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a-inf\",\"a-inf\",\"a-inf\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"a-inf\",\"a-inf\",\"a-inf\"]}}}}";

    private const int Unknown = 999;
    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);

    private static GameState NewGame()
        => StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.LoadShipped(), CardTable.LoadShipped());

    // The active Faction's own Brigade at (5,3) and the enemy's at the given hex, damaged so that healing it would do something.
    private static (GameState G, int Own, int Enemy) Ready(int enemyColumn)
    {
        var g = NewGame();
        var f = g.Factions.Single(x => x.Id == g.ActiveFaction);
        f.Cp = 20;
        var own = g.Brigades.Single(b => b.Faction == f.Id);
        var enemy = g.Brigades.Single(b => b.Faction != f.Id);
        own.Position = At(5, 3);
        enemy.Position = At(enemyColumn, 3);
        enemy.Sections[0].Health = 1;
        return (g, own.Id, enemy.Id);
    }

    private static string Reason(GameState g, ICommand command)
    {
        var text = g.CanonicalText();
        var logged = g.Log.Count;
        var result = g.ApplyCommand(command);
        Assert.False(result.Accepted);
        Assert.Equal(text, g.CanonicalText());
        Assert.Equal(logged, g.Log.Count);
        return result.Reason!;
    }

    // The reason for an id may echo the id itself and nothing else about the Brigade.
    private static void SameAsUnknown(GameState g, int enemy, Func<int, ICommand> command)
        => Assert.Equal(Reason(g, command(Unknown)).Replace(Unknown.ToString(), enemy.ToString()), Reason(g, command(enemy)));

    [Theory]
    [InlineData("healBrigade", "{0}")]
    [InlineData("extraSection", "{0}")]
    [InlineData("rousingSpeech", "{0}")]
    [InlineData("resupply", "{0} 5")]
    [InlineData("forcedMarch", "{0} 6,3")]
    [InlineData("fieldDepot", "{0} 6,3")]
    [InlineData("newFob", "{0} 6,3")]
    [InlineData("bridgelayer", "{0} 6,3")]
    public void FOW_021_a_Card_naming_an_enemy_Brigade_gives_the_unknown_Brigade_reason(string card, string target)
    {
        foreach (var column in new[] { 6, 8 })
        {
            var (g, _, enemy) = Ready(column);
            var f = g.Factions.Single(x => x.Id == g.ActiveFaction);
            f._hand.Clear();
            f._hand.Add(card);
            SameAsUnknown(g, enemy, id => new PlayCardCommand(g.ActiveFaction, card, string.Format(target, id)));
        }
    }

    [Theory]
    [InlineData(6)]
    [InlineData(8)]
    public void FOW_021_a_command_naming_an_enemy_Brigade_gives_the_unknown_Brigade_reason(int column)
    {
        var (g, own, enemy) = Ready(column);
        var me = g.ActiveFaction;
        var path = new[] { At(5, 4) };
        SameAsUnknown(g, enemy, id => new MoveBrigadeCommand(me, id, path));
        SameAsUnknown(g, enemy, id => new ForcedMarchContinueCommand(me, id, path));
        SameAsUnknown(g, enemy, id => new DistributeSpCommand(me, id, 1));
        SameAsUnknown(g, enemy, id => new TransferSectionCommand(me, id, 0, own));
        SameAsUnknown(g, enemy, id => new TransferSectionCommand(me, own, 0, id));
        SameAsUnknown(g, enemy, id => new BaseAttackCommand(me, me == "east" ? "hq-east" : "hq-west", id));
    }

    [Fact]
    public void FOW_021_a_transfer_from_an_enemy_Brigade_to_an_unknown_one_does_not_tell_them_apart()
    {
        var (g, _, enemy) = Ready(6);
        var me = g.ActiveFaction;
        Assert.Equal(
            Reason(g, new TransferSectionCommand(me, Unknown, 0, 998)).Replace(Unknown.ToString(), enemy.ToString()),
            Reason(g, new TransferSectionCommand(me, enemy, 0, 998)));
    }

    // A battle between east and west. "north" is in neither side, so it sees nothing of it (FOW-016).
    private static (GameState G, int Attacker, int Defender) Battle()
    {
        var (g, own, enemy) = Ready(6);
        var moved = g.ApplyCommand(new MoveBrigadeCommand(g.ActiveFaction, own, new[] { At(6, 3) }));
        Assert.True(moved.Accepted, moved.Reason);
        Assert.Single(g.Battles);
        return (g, own, enemy);
    }

    [Fact]
    public void FOW_021_FOW_016_a_battle_command_from_a_Faction_outside_the_battle_gives_the_unknown_Brigade_reason()
    {
        var (g, attacker, _) = Battle();
        SameAsUnknown(g, attacker, id => new ChooseBattleCommand("north", id, DefenderChoice.Fight));
        SameAsUnknown(g, attacker, id => new RetreatCommand("north", id, At(7, 3)));
        SameAsUnknown(g, attacker, id => new AnswerAutoResolveCommand("north", id, true));
        SameAsUnknown(g, attacker, id => new ReinforceCommand("north", id, null));
        SameAsUnknown(g, attacker, id => new BattleResultCommand("north", id, BattleOutcome.Draw, new SectionLoss[0]));
    }

    [Fact]
    public void FOW_021_reinforcing_with_an_enemy_Brigade_gives_the_unknown_Brigade_reason()
    {
        var (g, attacker, defender) = Battle();
        var side = g.Brigades.Single(b => b.Id == defender).Faction;
        Assert.True(g.ApplyCommand(new ChooseBattleCommand(side, attacker, DefenderChoice.Fight)).Accepted);
        // The attacker's own id is an enemy Brigade to the defender.
        SameAsUnknown(g, attacker, id => new ReinforceCommand(side, attacker, id));
    }
}
