using System;
using System.Linq;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;
using Xunit;

namespace WeirdWar.Core.Tests;

public class CampaignBattleTests
{
    // West attacks from (0,0) at east on (0,1).
    private static string MapJson(string location) =>
        "{\"version\":1,\"width\":4,\"height\":10," +
        "\"factions\":[\"east\",\"west\"]," +
        "\"locations\":[{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[3,9],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}" + location + "]," +
        "\"setup\":{" +
        "\"east\":{\"brigade\":{\"sections\":[\"riflemen\",\"medic\",\"riflemen\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"riflemen\",\"heavy-infantry\",\"field-gun\"]}}}}";

    private const string SupplySt = ",{\"id\":\"st\",\"type\":\"supply\",\"at\":[0,1]}";
    private const int Defender = 1, Attacker = 2; // map setup: east is Brigade 1, west is 2

    private static readonly BattleMapPieces Pieces = BattleMapPieces.LoadShipped();

    private static GameState Pending(string location = "")
    {
        var game = StartedGame.New(7, MapImporter.Parse(MapJson(location)), SectionTypeTable.LoadShipped(), ParameterTable.LoadShipped());
        Brigade(game, Defender).Position = HexCoord.FromOffset(0, 1);
        Assert.Equal("west", game.ActiveFaction);
        Accept(game, new MoveBrigadeCommand("west", Attacker, new[] { HexCoord.FromOffset(0, 1) }));
        Assert.Single(game.Battles);
        return game;
    }

    private static GameState Fighting(string location = "")
    {
        var game = Pending(location);
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight));
        return game;
    }

    private static Brigade Brigade(GameState game, int id) => game.Brigades.Single(b => b.Id == id);

    private static void Accept(GameState game, ICommand command)
    {
        var result = game.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    private static CampaignBattle Build(GameState game, string player = "west") => CampaignBattle.From(game, Attacker, player, Pieces);

    private static BattleState Start(GameState game, BattleSetup setup, ulong seed) =>
        new(BattleSettings.LoadShipped(), seed, setup, game.SectionTypes!, TestHits.Shipped, TestHits.Rules);

    [Fact]
    public void BIN_001_a_battle_the_defender_chose_to_fight_holds_both_Brigades_with_their_Sections_and_health()
    {
        var game = Pending();
        Brigade(game, Defender).Sections[1].Health = 2;
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight));
        var before = game.ComputeHash();

        var battle = Build(game);

        Assert.Equal(new[] { "west", "east" }, battle.Setup.Sides.Select(s => s.FactionId)); // the defender second (BMP-008)
        foreach (var (side, id) in new[] { (0, Attacker), (1, Defender) })
        {
            var brigade = Assert.Single(battle.Setup.Sides[side].Brigades);
            Assert.Equal(Brigade(game, id).Sections.Select(s => (s.TypeId, s.Health)), brigade.Sections.Select(s => (s.TypeId, s.Health)));
            Assert.Equal(Brigade(game, id).OfficerId, brigade.Officer.OfficerId);
            Assert.False(brigade.Officer.PlayerControlled);
        }
        Assert.Equal(before, game.ComputeHash());
        Start(game, battle.Setup, battle.Seed);
    }

    [Fact]
    public void BIN_001_no_battle_is_built_until_the_defender_chooses_fight()
    {
        var game = Pending();

        Assert.Throws<InvalidOperationException>(() => Build(game));
        Assert.Throws<InvalidOperationException>(() => CampaignBattle.From(game, 99, "west", Pieces));
        Assert.Throws<ArgumentException>(() => Build(Fighting(), "north"));
    }

    [Fact]
    public void MOR_004_each_Brigade_brings_its_base_morale()
    {
        var game = Fighting();
        Brigade(game, Defender).ChangedMorale = 63;

        var sides = Build(game).Setup.Sides;

        Assert.Equal(game.BattleRules!.DefaultMorale, sides[0].Brigades[0].BaseMorale);
        Assert.Equal(63, sides[1].Brigades[0].BaseMorale);
    }

    [Fact]
    public void BIN_002_the_battle_uses_the_supply_states_fixed_when_it_started()
    {
        var game = Fighting();
        var fixedStates = new[] { game.Battles[0].AttackerSupply, game.Battles[0].DefenderSupply };
        foreach (var brigade in game.Brigades) brigade.SP = 0;
        Assert.NotEqual(fixedStates[0], game.Supply!.StateOf(Brigade(game, Attacker)));

        var sides = Build(game).Setup.Sides;

        Assert.Equal(fixedStates, sides.Select(s => s.Brigades[0].Supply));
    }

    [Fact]
    public void MAP_030_only_the_defender_gets_the_defence_bonus_and_no_morale_bonus_here()
    {
        var game = Fighting(SupplySt);

        var sides = Build(game).Setup.Sides;

        Assert.Equal(default, sides[0].Brigades[0].DefenderBonus);
        Assert.Equal(new DefenderBonus(0, 10), sides[1].Brigades[0].DefenderBonus);
    }

    [Fact]
    public void TRN_010_a_defender_on_an_ST_fights_as_usual_on_that_STs_map()
    {
        var battle = Build(Fighting(SupplySt));

        var expected = Pieces.Generate(TerrainType.Open, battle.Seed, LocationType.Supply);
        string Blocks(BattleMap map) => string.Join(";", map.Cover.Select(c => (c.Min, c.Max, c.Height))) + "|"
            + string.Join(";", map.Defences.Select(d => (d.Min, d.Max)));
        Assert.Equal(Blocks(expected), Blocks(battle.Setup.Map));
        // A Supply ST adds its cover to the terrain's (BMP-002).
        Assert.True(battle.Setup.Map.Cover.Count > Pieces.Generate(TerrainType.Open, battle.Seed).Cover.Count);
    }

    [Fact]
    public void CRD_028_a_trenched_hex_gives_its_map_defences()
    {
        var game = Fighting();
        game.AddTrenches(Brigade(game, Defender).Position);

        Assert.NotEmpty(Build(game).Setup.Map.Defences);
    }

    [Fact]
    public void MUL_015_the_same_game_gives_the_same_battle_seed()
    {
        Assert.Equal(Build(Fighting()).Seed, Build(Fighting()).Seed);
    }

    [Theory]
    [InlineData("west", 1, false)]
    [InlineData("east", 0, true)]
    public void AIO_008_the_AI_side_attacks_or_defends_by_its_role(string player, int aiSide, bool attacking)
    {
        var battle = Build(Fighting(), player);

        Assert.Equal((aiSide, attacking), (battle.AiSide, battle.AiAttacking));
        Assert.Equal(new[] { player == "west", player == "east" }, battle.Setup.Sides.Select(s => s.PlayerChooses));
    }

    [Fact]
    public void DEP_001_Sections_start_in_the_default_layout_of_their_zone_facing_the_enemy()
    {
        var setup = Build(Fighting()).Setup;

        for (var side = 0; side < 2; side++)
        {
            var brigade = setup.Sides[side].Brigades[0];
            var layout = setup.Map.DefaultDeployment(side, brigade.Sections.Count + 1);
            Assert.Equal(layout, brigade.Sections.Select(s => s.Position).Append(brigade.Officer.Position));
            Assert.All(brigade.Sections, s => Assert.Equal(FixedAngle.FromDegrees(side == 0 ? 0 : 180), s.Facing));
        }
    }

    [Fact]
    public void CMD_017_two_six_Section_Brigades_on_a_side_are_all_accepted()
    {
        var game = Fighting();
        var sections = Brigade(game, Defender).Sections;
        while (sections.Count < 6) Brigade(game, Defender).AddSection(new Section("riflemen", 10));
        var built = Build(game).Setup;
        var six = built.Sides[1].Brigades[0];
        Assert.Equal(6, six.Sections.Count);

        var setup = new BattleSetup(built.Sides[0], new SideSetup("east", new[] { six, six }), built.Map);

        Assert.Equal(12, Start(game, setup, 1).Sides[1].Brigades.Sum(b => b.Sections.Count));
    }
}
