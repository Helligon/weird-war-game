using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
    private const string MajorSt = ",{\"id\":\"st\",\"type\":\"major\",\"at\":[0,1]}";
    private const int Defender = 1, Attacker = 2; // map setup: east is Brigade 1, west is 2

    private static readonly BattleMapPieces Pieces = BattleMapPieces.LoadShipped();

    private static GameState Pending(string location = "", int? defenderSp = null, int? attackerSp = null, OfficerSetup? officers = null,
        ParameterTable? parameters = null)
    {
        var map = MapImporter.Parse(MapJson(location));
        var game = officers == null
            ? StartedGame.New(7, map, SectionTypeTable.LoadShipped(), ParameterTable.LoadShipped())
            : StartedGame.New(7, map, SectionTypeTable.LoadShipped(), parameters ?? ParameterTable.LoadShipped(), officers,
                new Dictionary<string, string> { ["west"] = "haig", ["east"] = "foch" });
        Brigade(game, Defender).Position = HexCoord.FromOffset(0, 1);
        // Supply is fixed when the battle starts (BIN-002).
        if (defenderSp is int sp) Brigade(game, Defender).SP = sp;
        if (attackerSp is int asp) Brigade(game, Attacker).SP = asp;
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
    public void MAP_030_only_the_defender_gets_the_bonus()
    {
        var game = Fighting(SupplySt);

        var sides = Build(game).Setup.Sides;

        Assert.Equal(default, sides[0].Brigades[0].DefenderBonus);
        Assert.Equal(new DefenderBonus(10, 10), sides[1].Brigades[0].DefenderBonus);
    }

    [Theory]
    [InlineData(63)]
    [InlineData(85)] // the bonus stops at 100 (MOR-001)
    public void MAP_030_Sections_defending_a_Major_ST_start_with_the_morale_points_on_top(int baseMorale)
    {
        var bonus = ParameterTable.LoadShipped().GetKeyedInts("P-MAP-08", "morale", "defence")["morale"];
        var game = Fighting(MajorSt);
        Brigade(game, Defender).ChangedMorale = baseMorale;
        Brigade(game, Attacker).ChangedMorale = baseMorale;
        var built = Build(game);
        Assert.All(built.Setup.Sides.Select(s => s.Brigades[0]), b => Assert.Equal(SupplyState.WellSupplied, b.Supply));
        var supplied = baseMorale + BattleSettings.LoadShipped().WellSuppliedMorale;

        var battle = Start(game, built.Setup, built.Seed);

        Assert.All(Sections(battle, 1), s => Assert.Equal(Math.Min(100, supplied + bonus), s.Morale));
        Assert.All(Sections(battle, 0), s => Assert.Equal(Math.Min(100, supplied), s.Morale));
    }

    [Fact]
    public void MAP_030_reinforcing_Brigades_get_no_bonus_at_a_Major_ST()
    {
        var sides = Build(Reinforced((1, 0), (0, 1), MajorSt)).Setup.Sides;

        Assert.All(sides, s => Assert.Equal(default, s.Reinforcement!.DefenderBonus));
    }

    [Fact]
    public void TRN_010_a_defender_on_an_ST_fights_as_usual_on_that_STs_map()
    {
        var battle = Build(Fighting(SupplySt));

        var expected = Pieces.Generate(TerrainType.Open, battle.Seed, LocationType.Supply,
            attackerEdge: BattleEdge.North); // the attacker came from the north (DEP-007)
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
            Assert.All(brigade.Sections, s => Assert.Equal(FixedAngle.FromDegrees(side == 0 ? 270 : 90), s.Facing));
        }
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    public void DEP_003_an_Overextended_Brigade_starts_in_the_pattern_drawn_from_the_battle_seed(bool trenched, int over)
    {
        var drawn = new HashSet<DeploymentPattern>();
        for (var attacker = 0; attacker < 6; attacker++)
            for (var turn = 0; turn < 8; turn++)
            {
                var (q, r) = new[] { (1, 0), (1, -1), (0, -1), (-1, 0), (-1, 1), (0, 1) }[attacker];
                var game = over == 1 ? Pending(defenderSp: 0) : Pending(attackerSp: 0);
                Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight));
                var hex = Brigade(game, Defender).Position;
                Brigade(game, Attacker).Position = new HexCoord(hex.Q + q, hex.R + r);
                game.TurnNumber += turn;
                if (trenched) game.AddTrenches(hex);

                var built = Build(game);

                var map = built.Setup.Map;
                var brigade = built.Setup.Sides[over].Brigades[0];
                Assert.Equal(SupplyState.Overextended, brigade.Supply);
                var pattern = Pieces.ChoosePattern(TerrainType.Open, trenched, over, built.Seed);
                drawn.Add(pattern);
                var count = brigade.Sections.Count + 1;
                Assert.Equal(Pieces.PatternPlaces(map, over, pattern, count, built.Seed),
                    brigade.Sections.Select(s => s.Position).Append(brigade.Officer.Position));
                // The other side is not Overextended, so it keeps the default layout (DEP-001).
                var other = built.Setup.Sides[1 - over].Brigades[0];
                Assert.Equal(map.DefaultDeployment(1 - over, other.Sections.Count + 1),
                    other.Sections.Select(s => s.Position).Append(other.Officer.Position));
                Start(game, built.Setup, built.Seed);
            }
        Assert.True(drawn.Count > 1);
    }

    // The six steps in axial (q, r): south-east, north-east, north, north-west, south-west and south.
    [Theory]
    [InlineData(1, 0, BattleEdge.East, BattleEdge.West)]
    [InlineData(1, -1, BattleEdge.East, BattleEdge.West)]
    [InlineData(0, -1, BattleEdge.North, BattleEdge.South)]
    [InlineData(-1, 0, BattleEdge.West, BattleEdge.East)]
    [InlineData(-1, 1, BattleEdge.West, BattleEdge.East)]
    [InlineData(0, 1, BattleEdge.South, BattleEdge.North)]
    public void DEP_007_the_attackers_edge_faces_the_hex_it_attacked_from_and_the_defenders_is_opposite(
        int q, int r, BattleEdge attacker, BattleEdge defender)
    {
        var setup = Build(AttackedFrom(q, r)).Setup;

        Assert.Equal(new[] { attacker, defender }, setup.Map.SideEdges);
        // The map is not turned: 108 m wide and 80 m deep in every case.
        Assert.Equal((Fixed.FromInt(108), Fixed.FromInt(80)),
            (setup.Map.Max.X - setup.Map.Min.X, setup.Map.Max.Y - setup.Map.Min.Y));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, -1)]
    [InlineData(-1, 0)]
    [InlineData(0, 1)]
    public void DEP_009_BMP_008_each_sides_zone_and_the_ST_cover_are_on_its_own_side(int q, int r)
    {
        var game = AttackedFrom(q, r);
        game.AddTrenches(Brigade(game, Defender).Position);
        var built = Build(game);
        var map = built.Setup.Map;

        // How far a point is from the middle of the map towards a side's edge.
        long Towards(int side, FixedVector2 p) => map.SideEdges[side] switch
        {
            BattleEdge.West => -p.X.Raw,
            BattleEdge.East => p.X.Raw,
            BattleEdge.South => -p.Y.Raw,
            _ => p.Y.Raw,
        };
        for (var side = 0; side < 2; side++)
        {
            var zone = map.DeploymentZone(side)!;
            Assert.True(Towards(side, zone.Min) > 0 && Towards(side, zone.Max) > 0);
            var brigade = built.Setup.Sides[side].Brigades[0];
            Assert.All(brigade.Sections, s =>
            {
                Assert.True(Towards(side, s.Position) > 0);
                // Facing the far side.
                var edge = map.SideEdges[side];
                Assert.Equal(FixedAngle.FromDegrees(edge == BattleEdge.West ? 0 : edge == BattleEdge.South ? 90
                    : edge == BattleEdge.East ? 180 : 270), s.Facing);
            });
        }
        // What the ST and the trenches add to the terrain's cover is all on the defender's side.
        var plain = Pieces.Generate(TerrainType.Open, built.Seed).Cover.Count;
        var added = map.Cover.Skip(plain).ToList();
        Assert.NotEmpty(added);
        Assert.All(added, c => Assert.True(Towards(1, c.Min) > 0 && Towards(1, c.Max) > 0));
        Assert.NotEmpty(map.Defences);
        Assert.All(map.Defences, d => Assert.True(Towards(1, d.Min) > 0 && Towards(1, d.Max) > 0));
        Start(game, built.Setup, built.Seed);
    }

    // A battle at a Supply ST with the attacker on the given neighbour of the defender's hex.
    private static GameState AttackedFrom(int q, int r)
    {
        var game = Fighting(SupplySt);
        var hex = Brigade(game, Defender).Position;
        Brigade(game, Attacker).Position = new HexCoord(hex.Q + q, hex.R + r);
        return game;
    }

    // Fighting, with both sides having declined to reinforce (BIN-005).
    private static GameState Chosen()
    {
        var game = Fighting();
        Accept(game, new ReinforceCommand("east", Attacker, null));
        Accept(game, new ReinforceCommand("west", Attacker, null));
        return game;
    }

    private static (GameState Game, CampaignBattle Built, BattleState Battle) Played(Action<GameState>? before = null)
    {
        var game = Chosen();
        before?.Invoke(game);
        var built = Build(game);
        var battle = Start(game, built.Setup, built.Seed);
        // DEP-001: no step is taken until both sides have finished deploying.
        for (var side = 0; side < 2; side++) Assert.True(battle.ApplyCommand(new FinishDeployingCommand(side)).Accepted);
        return (game, built, battle);
    }

    // The attacker on the east of the battle hex, so that the sides are the map's 108 m apart and out of rifle range at
    // the start (the map is 80 m between north and south, DEP-007).
    private static GameState FromTheEast(GameState game)
    {
        var hex = Brigade(game, Defender).Position;
        Brigade(game, Attacker).Position = new HexCoord(hex.Q + 1, hex.R);
        return game;
    }

    // A friend of each side next to the battle hex (0,1), both named as reinforcements. West's friend has no SP.
    private static GameState Reinforced((int Q, int R) west, (int Q, int R) east, string location = "",
        string eastOfficer = Officer.Generic)
    {
        var game = Fighting(location);
        var hex = Brigade(game, Defender).Position;
        foreach (var (id, faction, step, sp) in new[] { (3, "west", west, 0), (4, "east", east, 90) })
            ((List<Brigade>)game.Brigades).Add(new Brigade(id, faction, sp, new HexCoord(hex.Q + step.Q, hex.R + step.R),
                new List<Section> { new("riflemen", 10), new("riflemen", 10), new("riflemen", 10) },
                faction == "east" ? eastOfficer : Officer.Generic));
        Accept(game, new ReinforceCommand("east", Attacker, 4));
        Accept(game, new ReinforceCommand("west", Attacker, 3));
        return game;
    }

    [Fact]
    public void DEP_004_DEP_005_each_sides_named_Brigade_is_its_one_reinforcement()
    {
        var game = Reinforced((1, 0), (0, 1));

        var sides = Build(game).Setup.Sides;

        foreach (var (side, id) in new[] { (0, 3), (1, 4) })
        {
            Assert.Single(sides[side].Brigades);
            Assert.Equal(Brigade(game, id).Sections.Select(s => (s.TypeId, s.Health)),
                sides[side].Reinforcement!.Sections.Select(s => (s.TypeId, s.Health)));
        }
        Assert.Equal(new[] { SupplyState.Overextended, game.Battles[0].DefenderReinforcementSupply!.Value },
            sides.Select(s => s.Reinforcement!.Supply));
        Assert.Equal(default, sides[1].Reinforcement!.DefenderBonus);
    }

    [Theory]
    [InlineData(1, 0, BattleEdge.East)]
    [InlineData(1, -1, BattleEdge.East)]
    [InlineData(0, -1, BattleEdge.North)]
    [InlineData(-1, 0, BattleEdge.West)]
    [InlineData(-1, 1, BattleEdge.West)]
    [InlineData(0, 1, BattleEdge.South)]
    public void DEP_007_a_reinforcement_enters_from_the_edge_nearest_its_campaign_direction(int q, int r, BattleEdge edge)
    {
        var built = Build(Reinforced((1, 0), (q, r)));
        var map = built.Setup.Map;
        var late = built.Setup.Sides[1].Reinforcement!;

        var places = late.Sections.Select(s => s.Position).Append(late.Officer.Position).ToList();

        Assert.Equal(map.EdgePlaces(edge, places.Count), places);
        Assert.All(places, p => Assert.Equal(edge switch
        {
            BattleEdge.West => map.Min.X,
            BattleEdge.East => map.Max.X,
            BattleEdge.South => map.Min.Y,
            _ => map.Max.Y,
        }, edge is BattleEdge.West or BattleEdge.East ? p.X : p.Y));
    }

    [Fact]
    public void DEP_004_VIC_009_the_result_applies_to_a_reinforcement_that_arrived()
    {
        var game = FromTheEast(Reinforced((1, -1), (0, 1)));
        var twin = FromTheEast(Reinforced((1, -1), (0, 1)));
        var built = Build(game);
        var battle = Start(game, built.Setup, built.Seed);
        for (var side = 0; side < 2; side++) Assert.True(battle.ApplyCommand(new FinishDeployingCommand(side)).Accepted);
        var steps = BattleSettings.LoadShipped().ReinforcementSeconds(SupplyState.Overextended)
            * BattleSettings.LoadShipped().StepsPerSecond;
        // The two sides hold, so that neither reaches the other before the reinforcements are in.
        foreach (var side in new[] { 0, 1 })
            foreach (var section in Sections(battle, side)) Assert.True(battle.ApplyCommand(new StopCommand(section.Id)).Accepted);
        for (var i = 0; i < steps && battle.Report == null; i++) battle.Advance();
        Assert.Null(battle.Report);
        var late = battle.Sides[0].Brigades[1].Sections;
        Kill(late[0]);
        Escape(late[1]);
        foreach (var section in battle.Sides[1].Brigades.SelectMany(b => b.Sections).ToList()) Kill(section);
        battle.Advance();

        var command = built.Result("west", battle);
        Accept(game, command);

        Assert.Contains(command.Losses, l => l.BrigadeId == 3 && l.SectionIndex == 0);
        Assert.Contains((3, 1), command.Escaped);
        Assert.Equal(2, Brigade(game, 3).Sections.Count);
        Accept(twin, command);
        Assert.Equal(game.ComputeHash(), twin.ComputeHash());
    }

    [Fact]
    public void DEP_004_BIN_015_a_reinforcement_that_never_arrived_loses_no_health_and_does_not_move()
    {
        var game = Fighting();
        var hex = Brigade(game, Defender).Position;
        ((List<Brigade>)game.Brigades).Add(new Brigade(3, "west", 90, new HexCoord(hex.Q + 1, hex.R),
            new List<Section> { new("riflemen", 10), new("riflemen", 10), new("riflemen", 10) }));
        Accept(game, new ReinforceCommand("east", Attacker, null));
        Accept(game, new ReinforceCommand("west", Attacker, 3));
        var position = Brigade(game, 3).Position;
        var morale = game.MoraleOf(Brigade(game, 3));
        var built = Build(game);
        var battle = Start(game, built.Setup, built.Seed);
        for (var side = 0; side < 2; side++) Assert.True(battle.ApplyCommand(new FinishDeployingCommand(side)).Accepted);
        foreach (var section in Sections(battle, 1)) Kill(section);

        var command = Finish(built, battle);
        Accept(game, command);

        Assert.Equal(BattleOutcome.AttackerWins, command.Outcome);
        Assert.DoesNotContain(command.Losses, l => l.BrigadeId == 3);
        Assert.All(Brigade(game, 3).Sections, s => Assert.Equal(10, s.Health));
        Assert.Equal(position, Brigade(game, 3).Position);
        // MOR-015: it still rises with its side.
        Assert.Equal(morale + game.BattleRules!.MoraleChange, game.MoraleOf(Brigade(game, 3)));
    }

    private static IReadOnlyList<BattleSection> Sections(BattleState battle, int side) => battle.Sides[side].Brigades[0].Sections;

    private static void Kill(BattleSection section) => section.Damage(section.Health);
    private static void Escape(BattleSection section) => section.Escape(new RoutRules(ParameterTable.LoadShipped()));

    // Kills the side's Officer, so that it is out once its Sections are gone, and steps once to end the battle.
    private static BattleResultCommand Finish(CampaignBattle built, BattleState battle, params int[] losers)
    {
        foreach (var side in losers) battle.Sides[side].Brigades[0].Officer.Damage(battle.Sides[side].Brigades[0].Officer.Health);
        battle.Advance();
        Assert.NotNull(battle.Report);
        return built.Result("west", battle);
    }

    [Fact]
    public void TRN_011_TRN_013_MOR_015_VIC_003_VIC_009_an_attacking_win_applies_losses_then_retreats_and_advances()
    {
        var (game, built, battle) = Played();
        var hex = Brigade(game, Defender).Position;
        var from = Brigade(game, Attacker).Position;
        var full = Brigade(game, Defender).Sections.Select(s => s.Health).ToArray();
        Sections(battle, 0)[0].Damage(Fixed.FromInt(2));
        var attackerHealth = Brigade(game, Attacker).Sections[0].Health;
        Kill(Sections(battle, 1)[0]);
        Escape(Sections(battle, 1)[1]);
        Escape(Sections(battle, 1)[2]);
        var twin = Chosen();

        var command = Finish(built, battle, 1);
        Accept(game, command);

        var rules = game.BattleRules!;
        var defender = Brigade(game, Defender);
        Assert.Equal(2, defender.Sections.Count); // VIC-003: the destroyed one is removed
        var cap = ParameterTable.LoadShipped().GetDecimal("P-VIC-01");
        Assert.All(defender.Sections, section =>
            Assert.InRange(section.Health, 1, Math.Ceiling(game.SectionTypes!.Get(section.TypeId).Health * cap)));
        Assert.Equal(attackerHealth - 2, Brigade(game, Attacker).Sections[0].Health);
        Assert.Equal(rules.DefaultMorale + rules.MoraleChange, game.MoraleOf(Brigade(game, Attacker)));
        Assert.Equal(rules.DefaultMorale - rules.MoraleChange - 2 * rules.EscapedMoraleLoss(), game.MoraleOf(defender));
        Assert.NotEqual(hex, defender.Position);
        Assert.NotEqual(from, defender.Position);
        Assert.Equal(hex, Brigade(game, Attacker).Position);
        Assert.Empty(game.Battles);

        // CMP-014: the logged command alone gives the same game.
        var registry = CommandRegistry.CreateDefault();
        var read = registry.ReadCommand(registry.WriteCommand(command));
        Assert.Equal(command, read);
        Accept(twin, read);
        Assert.Equal(game.ComputeHash(), twin.ComputeHash());
    }

    // The west's third Section is a field gun, full health 9: a quarter is 2.25, which nearest would make 2.
    [Theory]
    [InlineData(9, 3)]
    [InlineData(2, 2)] // already below the cap: not healed up to it
    public void VIC_003_P_VIC_01_an_escaped_Section_comes_back_with_at_most_the_share_rounded_up(int health, int expected)
    {
        var (game, built, battle) = Played(g => Brigade(g, Attacker).Sections[2].Health = health);
        var sections = Sections(battle, 0);
        Escape(sections[2]);
        Kill(sections[0]);
        Kill(sections[1]);

        Accept(game, Finish(built, battle, 0));

        Assert.Equal(expected, Assert.Single(Brigade(game, Attacker).Sections).Health);
    }

    [Fact]
    public void TRN_012_TRN_015_VIC_009_a_defending_win_moves_nobody_and_a_winner_still_pays_for_its_escapes()
    {
        var (game, built, battle) = Played();
        var positions = game.Brigades.Select(b => b.Position).ToArray();
        Escape(Sections(battle, 1)[0]);
        foreach (var section in Sections(battle, 0)) Kill(section);

        Accept(game, Finish(built, battle, 0));

        var rules = game.BattleRules!;
        Assert.Equal(positions.Take(1), game.Brigades.Select(b => b.Position)); // the attacker was wiped out
        Assert.Equal(rules.DefaultMorale + rules.MoraleChange - rules.EscapedMoraleLoss(), game.MoraleOf(Brigade(game, Defender)));
    }

    [Fact]
    public void VIC_008_VIC_009_a_draw_keeps_both_Brigades_where_they_are_and_only_escapes_cost_morale()
    {
        var (game, built, battle) = Played();
        var positions = game.Brigades.Select(b => b.Position).ToArray();
        foreach (var side in new[] { 0, 1 })
            foreach (var section in Sections(battle, side)) Escape(section);

        Accept(game, Finish(built, battle, 0, 1));

        Assert.Equal(positions, game.Brigades.Select(b => b.Position));
        Assert.All(game.Brigades, b => Assert.Equal(game.BattleRules!.DefaultMorale - 3 * game.BattleRules.EscapedMoraleLoss(), game.MoraleOf(b)));
    }

    [Fact]
    public void ROS_009_a_Section_healed_in_the_battle_comes_back_no_higher_than_it_started()
    {
        var (game, built, battle) = Played(g => Brigade(g, Defender).Sections[0].Health = 2);
        var healed = Sections(battle, 1)[0];
        healed.Damage(Fixed.FromInt(1));
        healed.Restore(Fixed.FromInt(3));
        Assert.Equal(Fixed.FromInt(2), healed.Health);
        foreach (var section in Sections(battle, 0)) Kill(section);

        Accept(game, Finish(built, battle, 0));

        Assert.Equal(2, Brigade(game, Defender).Sections[0].Health);
    }

    [Fact]
    public void BIN_001_there_is_no_result_until_the_battle_has_ended()
    {
        var (_, built, battle) = Played();

        Assert.Throws<InvalidOperationException>(() => built.Result("west", battle));
    }

    [Fact]
    public void VIC_003_a_result_naming_an_impossible_escape_or_gain_is_refused()
    {
        var game = Chosen();
        var hash = game.ComputeHash();
        var health = Brigade(game, Defender).Sections[0].Health;
        BattleResultCommand With(SectionLoss[]? losses = null, (int, int)[]? escaped = null, SectionLoss[]? gains = null)
            => new("west", Attacker, BattleOutcome.Draw, losses ?? new SectionLoss[0], escaped, gains);

        foreach (var command in new[]
        {
            With(escaped: new[] { (Defender, 3) }),
            With(escaped: new[] { (99, 0) }),
            With(escaped: new[] { (Defender, 0), (Defender, 0) }),
            With(new[] { new SectionLoss(Defender, 0, health) }, new[] { (Defender, 0) }),
            With(gains: new[] { new SectionLoss(Defender, 0, 1000) }),
            With(gains: new[] { new SectionLoss(Defender, 0, 0) }),
            With(new[] { new SectionLoss(Defender, 0, 1) }, gains: new[] { new SectionLoss(Defender, 0, 1) }),
        })
            Assert.False(game.ApplyCommand(command).Accepted);
        Assert.Equal(hash, game.ComputeHash());
    }

    // P-OFF-02 and P-OFF-04 both ship as 3; here they differ, so the tests show which one is used.
    private const int WoundedTurns = 2;

    private static ParameterTable Parameters(int wounded = WoundedTurns, int wipeOut = 3)
    {
        var shipped = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "parameters.txt"));
        var changed = Regex.Replace(shipped, "(?m)^P-OFF-02 = 3", "P-OFF-02 = " + wounded);
        changed = Regex.Replace(changed, "(?m)^P-OFF-04 = 3", "P-OFF-04 = " + wipeOut);
        // The replacement must really have changed the data, or a test would pass on the shipped value.
        if (wounded != 3 || wipeOut != 3) Assert.NotEqual(shipped, changed);
        return ParameterTable.Parse(changed);
    }

    // West's starting Brigade is led by haig and east's by foch.
    private static GameState Officered(bool ironOfficers = false, ParameterTable? parameters = null)
    {
        var unlocked = new Dictionary<string, IReadOnlyList<string>> { ["west"] = new[] { "haig" }, ["east"] = new[] { "foch" } };
        var game = Pending(officers: new OfficerSetup(unlocked, ironOfficers), parameters: parameters ?? Parameters());
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight));
        Accept(game, new ReinforceCommand("east", Attacker, null));
        Accept(game, new ReinforceCommand("west", Attacker, null));
        return game;
    }

    // The defender's Officer dies; the loser's Sections are all destroyed and, for the attacker, its Officer too.
    private static BattleResultCommand OfficerFalls(GameState game, bool defenderWins = true)
    {
        var built = Build(game);
        var battle = Start(game, built.Setup, built.Seed);
        for (var side = 0; side < 2; side++) Assert.True(battle.ApplyCommand(new FinishDeployingCommand(side)).Accepted);
        if (defenderWins)
        {
            foreach (var section in Sections(battle, 0)) Kill(section);
            var officer = battle.Sides[1].Brigades[0].Officer;
            officer.Damage(officer.Health);
            return Finish(built, battle, 0);
        }
        foreach (var section in Sections(battle, 1).Skip(1)) Kill(section);
        Escape(Sections(battle, 1)[0]);
        return Finish(built, battle, 1);
    }

    [Fact]
    public void OFF_010_OFF_018_an_Officer_who_dies_is_wounded_and_a_surviving_Brigade_is_led_by_the_Generic_Officer()
    {
        var game = Officered();
        var twin = Officered();

        var command = OfficerFalls(game);
        Accept(game, command);

        Assert.Equal(new[] { "foch" }, game.Officers.Wounded("east"));
        Assert.Equal(WoundedTurns, game.Officers.CooldownLeft("east", "foch"));
        // The wiped-out attacker takes P-OFF-04, and the turn it fell in is not one of them (OFF-017, DEC-177).
        Assert.Equal(ParameterTable.LoadShipped().GetInt("P-OFF-04") + 1, game.Officers.CooldownLeft("west", "haig"));
        Assert.False(game.Officers.IsAvailable("east", "foch"));
        Assert.Equal(Officer.Generic, Brigade(game, Defender).OfficerId);
        // OFF-014: the wiped-out attacker's Officer is wounded as before.
        Assert.Equal(new[] { "haig" }, game.Officers.Wounded("west"));

        // CMP-014, MUL-017: the logged command alone gives the same game.
        var registry = CommandRegistry.CreateDefault();
        var read = registry.ReadCommand(registry.WriteCommand(command));
        Assert.Equal(command, read);
        Accept(twin, read);
        Assert.Equal(game.ComputeHash(), twin.ComputeHash());
    }

    [Fact]
    public void OFF_010_an_Officer_whose_Brigade_retreats_is_wounded()
    {
        var game = Officered();

        Accept(game, OfficerFalls(game, defenderWins: false));

        Assert.Equal(new[] { "foch" }, game.Officers.Wounded("east"));
        Assert.Equal(Officer.Generic, Brigade(game, Defender).OfficerId);
        Assert.Empty(game.Officers.Wounded("west"));
        Assert.Equal("haig", Brigade(game, Attacker).OfficerId);
    }

    [Fact]
    public void OFF_020_the_Officer_is_out_for_P_OFF_02_of_the_owners_turns_and_then_returns()
    {
        var game = Officered();
        Accept(game, OfficerFalls(game));

        // The battle was in west's turn, so east's turns are all still to come.
        for (var turn = 0; turn < WoundedTurns; turn++)
        {
            Accept(game, new EndTurnCommand("west"));
            Assert.False(game.Officers.IsAvailable("east", "foch"));
            Accept(game, new EndTurnCommand("east"));
        }

        Assert.True(game.Officers.IsAvailable("east", "foch"));
        Assert.Empty(game.Officers.Wounded("east"));
    }

    // The attacker wins and keeps its Brigade, but its Officer falls.
    private static BattleResultCommand AttackerOfficerFalls(GameState game)
    {
        var built = Build(game);
        var battle = Start(game, built.Setup, built.Seed);
        for (var side = 0; side < 2; side++) Assert.True(battle.ApplyCommand(new FinishDeployingCommand(side)).Accepted);
        foreach (var section in Sections(battle, 1)) Kill(section);
        return Finish(built, battle, 0);
    }

    // Ends turns until the officer is back, and returns how many of the owner's own turns ended meanwhile.
    private static int OwnTurnsEnded(GameState game, string owner, string officer)
    {
        var ended = 0;
        while (!game.Officers.IsAvailable(owner, officer) && ended < 10)
        {
            var active = game.ActiveFaction!;
            Accept(game, new EndTurnCommand(active));
            if (active == owner) ended++;
        }
        return ended;
    }

    [Fact]
    public void OFF_020_OFF_017_an_attackers_Officer_who_falls_in_its_own_turn_is_out_for_the_data_number_of_further_own_turns()
    {
        var game = Officered();

        var command = AttackerOfficerFalls(game);
        Accept(game, command);

        Assert.Equal(new[] { "haig" }, game.Officers.Wounded("west"));
        Assert.Equal(WoundedTurns + 1, game.Officers.CooldownLeft("west", "haig")); // the turn it fell in is counted at its end, and is not one of the further turns
        Accept(game, new EndTurnCommand("west"));
        Assert.Equal(WoundedTurns, game.Officers.CooldownLeft("west", "haig"));
        Accept(game, new EndTurnCommand("east"));
        for (var turn = 1; turn <= WoundedTurns; turn++)
        {
            Assert.False(game.Officers.IsAvailable("west", "haig"), "out for further own turn " + turn);
            Accept(game, new EndTurnCommand("west"));
            Accept(game, new EndTurnCommand("east"));
        }
        Assert.True(game.Officers.IsAvailable("west", "haig")); // back on the turn after
    }

    [Fact]
    public void OFF_020_OFF_017_a_defenders_Officer_who_falls_in_the_attackers_turn_misses_only_its_own_owners_turns()
    {
        var game = Officered();

        Accept(game, OfficerFalls(game));

        Assert.Equal(WoundedTurns, game.Officers.CooldownLeft("east", "foch"));
        Accept(game, new EndTurnCommand("west")); // the opponent's turn does not count
        Assert.Equal(WoundedTurns, game.Officers.CooldownLeft("east", "foch"));
        Assert.Equal(WoundedTurns, OwnTurnsEnded(game, "east", "foch"));
        Assert.True(game.Officers.IsAvailable("east", "foch"));
    }

    [Fact]
    public void OFF_017_a_wiped_out_attackers_Officer_returns_after_the_data_cooldown_of_further_own_turns()
    {
        var game = Officered();

        Accept(game, OfficerFalls(game)); // the attacker loses every Section, in its own turn

        Assert.Equal(3 + 1, game.Officers.CooldownLeft("west", "haig"));
        Assert.Equal(3 + 1, OwnTurnsEnded(game, "west", "haig")); // the turn it fell in, then three further
        Assert.True(game.Officers.IsAvailable("west", "haig"));
    }

    [Fact]
    public void OFF_017_P_OFF_02_P_OFF_04_a_changed_value_in_data_changes_the_absence()
    {
        var game = Officered(parameters: Parameters(wounded: 1, wipeOut: 2));

        Accept(game, OfficerFalls(game));

        Assert.Equal(1, game.Officers.CooldownLeft("east", "foch")); // defender, P-OFF-02
        Assert.Equal(2 + 1, game.Officers.CooldownLeft("west", "haig")); // attacker in its own turn, P-OFF-04 and the turn it fell in

        var wounded = Officered(parameters: Parameters(wounded: 1));
        Accept(wounded, AttackerOfficerFalls(wounded));
        Assert.Equal(1 + 1, wounded.Officers.CooldownLeft("west", "haig"));
    }

    [Fact]
    public void OFF_009_with_Iron_Officers_on_nothing_changes()
    {
        var game = Officered(ironOfficers: true);

        Accept(game, OfficerFalls(game));

        Assert.Empty(game.Officers.Wounded("east"));
        Assert.Equal("foch", Brigade(game, Defender).OfficerId);
    }

    [Fact]
    public void OFF_010_OFF_022_a_Generic_Officer_who_dies_adds_nothing_to_the_wounded()
    {
        var game = Chosen();

        var command = OfficerFalls(game);
        Accept(game, command);

        Assert.Empty(command.FallenOfficers);
        Assert.Empty(game.Officers.Wounded("east"));
    }

    [Fact]
    public void OFF_010_DEP_004_a_reinforcements_Officer_who_dies_is_wounded()
    {
        var game = FromTheEast(Reinforced((1, -1), (0, 1), eastOfficer: "joffre"));
        var built = Build(game);
        var battle = Start(game, built.Setup, built.Seed);
        for (var side = 0; side < 2; side++) Assert.True(battle.ApplyCommand(new FinishDeployingCommand(side)).Accepted);
        // The two sides hold, so that neither reaches the other before the reinforcements are in.
        foreach (var side in new[] { 0, 1 })
            foreach (var section in Sections(battle, side)) Assert.True(battle.ApplyCommand(new StopCommand(section.Id)).Accepted);
        while (battle.Sides.Any(s => s.Brigades.Count == 1) && battle.Report == null) battle.Advance();
        Assert.Null(battle.Report);
        var officer = battle.Sides[1].Brigades[1].Officer;
        officer.Damage(officer.Health);
        foreach (var section in battle.Sides[0].Brigades.SelectMany(b => b.Sections).ToList()) Kill(section);
        foreach (var late in battle.Sides[0].Brigades.Skip(1)) late.Officer.Damage(late.Officer.Health);

        Accept(game, Finish(built, battle, 0));

        Assert.Equal(new[] { "joffre" }, game.Officers.Wounded("east"));
        Assert.Equal(Officer.Generic, Brigade(game, 4).OfficerId);
    }

    [Fact]
    public void OFF_010_a_result_naming_a_fallen_Officer_outside_the_battle_or_twice_is_refused()
    {
        var game = Officered();
        var hash = game.ComputeHash();

        foreach (var fallen in new[] { new[] { 99 }, new[] { Defender, Defender } })
            Assert.False(game.ApplyCommand(new BattleResultCommand("west", Attacker, BattleOutcome.Draw, new SectionLoss[0],
                fallenOfficers: fallen)).Accepted);

        Assert.Equal(hash, game.ComputeHash());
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
