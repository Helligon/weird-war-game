using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>The data behind the event log (SCR-013, FOW-001) and refusal text for the screen (SCR-012).</summary>
public class EventLogTests
{
    private const string Types =
        "{\"version\":1,\"sectionTypes\":{\"inf\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string Map =
        "{\"version\":1,\"width\":14,\"height\":3,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[13,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,1],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[7,0]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"inf\",\"inf\",\"inf\"]}},\"west\":{\"brigade\":{\"sections\":[\"inf\",\"inf\",\"inf\"]}}}}";

    private const string Cards =
        "{\"version\":1,\"cards\":{\"sabotage\":{\"name\":\"Sabotage\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1},\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=2 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 20\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\n" +
        "P-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-RES-07 = 10";

    private static HexCoord At(int column, int row = 1) => HexCoord.FromOffset(column, row);

    private static GameState NewGame(CardTable? cards = null)
    {
        var map = MapImporter.Parse(Map);
        var types = SectionTypeTable.Parse(Types);
        var p = ParameterTable.Parse(Params);
        return cards == null ? StartedGame.New(7, map, types, p) : StartedGame.New(7, map, types, p, cards);
    }

    private static Brigade Of(GameState g, string faction) => g.Brigades.First(b => b.Faction == faction);
    private static string Other(string faction) => faction == "east" ? "west" : "east";
    private static void Apply(GameState g, ICommand c) { var r = g.ApplyCommand(c); Assert.True(r.Accepted, r.Reason); }
    private static void EndTurn(GameState g) => Apply(g, new EndTurnCommand(g.ActiveFaction));
    private static IReadOnlyList<EventEntry> Events(GameState g, string faction) => g.FogOfWar!.ViewFor(g, faction).Events;

    private static string Text(IEnumerable<EventEntry> events) => string.Join("\n", events.Select(e =>
        $"{e.Turn} {e.Action} {e.CommandType} {e.CardId} {e.Brigade?.Id} {e.LocationId} {e.Hex} " + string.Join("; ", e.Results.Select(r =>
            $"{r.Kind} {r.Brigade?.Id} {r.Brigade?.Number} {r.Brigade?.Title} {r.SectionTypeId} {r.LocationId} {r.From} {r.To} {r.Amount}"))));

    private static void AllOwn(GameState g, string faction)
    {
        var own = g.Brigades.Where(b => b.Faction == faction).Select(b => b.Id).ToHashSet();
        foreach (var e in Events(g, faction))
        {
            if (e.Brigade != null) Assert.Contains(e.Brigade.Id, own);
            foreach (var r in e.Results)
            {
                if (r.Brigade != null) Assert.Contains(r.Brigade.Id, own);
                if (r.LocationId != null) Assert.Equal("hq-" + faction, r.LocationId);
            }
        }
    }

    [Fact]
    public void SCR_013_each_log_holds_only_its_own_actions_and_results()
    {
        var g = NewGame();
        var first = g.ActiveFaction!;
        var second = Other(first);
        var step = first == "west" ? 1 : -1;
        var from = Of(g, first).Position;
        var to = At(from.ToOffset().Column + step);
        Apply(g, new MoveBrigadeCommand(first, Of(g, first).Id, new[] { to }));

        var entry = Assert.Single(Events(g, first));
        Assert.Equal(EventAction.Own, entry.Action);
        Assert.Equal("moveBrigade", entry.CommandType);
        var moved = entry.Results.Single(r => r.Kind == EventResultKind.BrigadeMoved);
        Assert.Equal((from, to), (moved.From!.Value, moved.To!.Value));
        Assert.Empty(Events(g, second));

        EndTurn(g);
        Apply(g, new MoveBrigadeCommand(second, Of(g, second).Id, new[] { At(Of(g, second).Position.ToOffset().Column - step) }));

        Assert.Single(Events(g, second), e => e.CommandType == "moveBrigade");
        Assert.Single(Events(g, first), e => e.CommandType == "moveBrigade");
        AllOwn(g, first);
        AllOwn(g, second);
    }

    [Fact]
    public void SCR_013_desertion_on_End_turn_is_in_that_sides_log()
    {
        var g = NewGame();
        var side = g.ActiveFaction!;
        var b = Of(g, side);
        b.SP = 0;
        b.Position = At(6);

        EndTurn(g);

        var entry = Events(g, side).Single(e => e.CommandType == "endTurn");
        var losses = entry.Results.Where(r => r.Kind == EventResultKind.SectionHealthChanged).ToList();
        Assert.Equal(3, losses.Count);
        Assert.All(losses, r => { Assert.Equal(b.Id, r.Brigade!.Id); Assert.True(r.Amount < 0); });
        Assert.DoesNotContain(Events(g, Other(side)), e => e.Results.Any(r => r.Kind == EventResultKind.SectionHealthChanged));
    }

    [Fact]
    public void SCR_013_FOW_001_a_move_halted_by_an_unseen_enemy_says_nothing_of_it()
    {
        // The same walk in two games: one halted before an unseen enemy at column 6, one simply ordered to the halt hex.
        GameState Run(bool halted)
        {
            var g = NewGame();
            g.ActiveFaction = "west";
            Of(g, "west").Position = At(4);
            if (halted) Of(g, "east").Position = At(6);
            Apply(g, new MoveBrigadeCommand("west", Of(g, "west").Id, halted ? new[] { At(5), At(6) } : new[] { At(5) }));
            return g;
        }

        var halted = Run(true);
        Assert.Equal(At(5), Of(halted, "west").Position);
        Assert.Equal(Text(Events(Run(false), "west")), Text(Events(halted, "west")));
        Assert.Empty(Events(halted, "east"));
    }

    [Fact]
    public void SCR_013_FOW_001_enemy_shelling_is_logged_without_the_shooter()
    {
        var g = NewGame();
        g.ActiveFaction = "west";
        var east = Of(g, "east");
        east.Position = At(3);

        Apply(g, new BombardCommand("west", "hq-west", At(3)));

        var entry = Assert.Single(Events(g, "east"));
        Assert.Equal(EventAction.EnemyShelling, entry.Action);
        Assert.Equal(At(3), entry.Hex);
        Assert.Null(entry.CommandType);
        Assert.Null(entry.LocationId);
        Assert.Null(entry.Brigade);
        Assert.Contains(entry.Results, r => r.Kind == EventResultKind.SectionHealthChanged && r.Brigade!.Id == east.Id);
        Assert.Contains(entry.Results, r => r.Kind == EventResultKind.MoraleChanged && r.Amount == -10);
        Assert.DoesNotContain("hq-west", Text(Events(g, "east")));
        // The shooter's log holds its own shot and cost, nothing of the damage done.
        var mine = Assert.Single(Events(g, "west"));
        Assert.Equal(EventResultKind.ReserveChanged, Assert.Single(mine.Results).Kind);
    }

    [Fact]
    public void SCR_013_an_enemy_base_attack_is_logged_on_the_attacked_Brigade()
    {
        var g = NewGame();
        g.ActiveFaction = "west";
        var east = Of(g, "east");
        east.Position = At(1);

        Apply(g, new BaseAttackCommand("west", "hq-west", east.Id));

        var entry = Assert.Single(Events(g, "east"));
        Assert.Equal(EventAction.EnemyBaseAttack, entry.Action);
        Assert.Equal(east.Id, entry.Brigade!.Id);
        Assert.Null(entry.LocationId);
        Assert.NotEmpty(entry.Results);
    }

    [Fact]
    public void SCR_013_enemy_sabotage_is_logged_on_the_sabotaged_location()
    {
        var g = NewGame(CardTable.Parse(Cards));
        g.ActiveFaction = "west";
        var west = g.Factions.Single(f => f.Id == "west");
        west._hand.Clear();
        west._hand.Add("sabotage");
        g.Locations.Single(l => l.Id == "supply-1").Owner = "east";
        Of(g, "west").Position = At(6, 0);

        Apply(g, new PlayCardCommand("west", "sabotage", "supply-1"));

        var entry = Assert.Single(Events(g, "east"));
        Assert.Equal(EventAction.EnemySabotage, entry.Action);
        Assert.Equal("supply-1", entry.LocationId);
        Assert.Null(entry.CardId);
        Assert.Null(entry.CardName);
        Assert.Equal(EventResultKind.IncomeSabotaged, Assert.Single(entry.Results).Kind);
        Assert.Equal("sabotage", Assert.Single(Events(g, "west")).CardId);
    }

    [Fact]
    public void SCR_013_an_enemy_attack_is_logged_for_the_defender()
    {
        var g = NewGame();
        g.ActiveFaction = "west";
        Of(g, "west").Position = At(5);
        Of(g, "east").Position = At(6);

        Apply(g, new MoveBrigadeCommand("west", Of(g, "west").Id, new[] { At(6) }));

        var entry = Assert.Single(Events(g, "east"));
        Assert.Equal(EventAction.EnemyAttack, entry.Action);
        var battle = Assert.Single(entry.Results);
        Assert.Equal(EventResultKind.BattleStarted, battle.Kind);
        Assert.Equal(Of(g, "east").Id, battle.Brigade!.Id);
    }

    [Fact]
    public void SCR_013_TEC_021_a_rejected_command_adds_no_entry()
    {
        var g = NewGame();
        var side = g.ActiveFaction!;

        Assert.False(g.ApplyCommand(new MoveBrigadeCommand(side, 99, new[] { At(5) })).Accepted);

        Assert.Empty(Events(g, side));
        Assert.Empty(Events(g, Other(side)));
    }

    [Fact]
    public void SCR_013_a_replayed_save_gives_the_same_log()
    {
        var map = MapImporter.Parse(Map);
        var types = SectionTypeTable.Parse(Types);
        var p = ParameterTable.Parse(Params);
        var g = new GameState(7, map, types, p);
        foreach (var f in new[] { "east", "west" })
        {
            Apply(g, new RollBrigadeCommand(f, "hq-" + f, 3));
            Apply(g, new ConfirmBrigadeCommand(f));
        }
        EndTurn(g);
        EndTurn(g);
        var registry = CommandRegistry.CreateDefault();
        var loaded = registry.LoadSave(registry.WriteSave(g, "test"), map, types, p);

        Assert.NotEmpty(Events(g, "east"));
        Assert.Equal(Text(Events(g, "east")), Text(Events(loaded, "east")));
        Assert.Equal(Text(Events(g, "west")), Text(Events(loaded, "west")));
    }

    [Theory]
    [InlineData("Hex x is not in view (BOM-007)", "Hex x is not in view")]
    [InlineData("Hex x is impassable river (TRN-023, TRN-024)", "Hex x is impassable river")]
    [InlineData("The game is over; it is a draw (MAP-004, DEC-136)", "The game is over; it is a draw")]
    [InlineData("It has no gun (BOM-008, P-BOM-01)", "It has no gun (P-BOM-01)")]
    [InlineData("It costs 2 SP (P-TRN-02) now (TRN-036).", "It costs 2 SP (P-TRN-02) now.")]
    public void SCR_012_rule_ids_are_removed_and_the_rest_kept(string reason, string expected)
        => Assert.Equal(expected, ScreenText.Refusal(NewGame(), "west", reason));

    [Fact]
    public void SCR_012_SCR_020_own_Brigades_are_named_as_the_screen_names_them()
    {
        var g = NewGame();
        var id = Of(g, "west").Id;

        Assert.Equal("1ST INF has already bombarded this turn", ScreenText.Refusal(g, "west", $"Brigade {id} has already bombarded this turn (BOM-023)"));
        Assert.Equal("Hex x is held by 1ST INF", ScreenText.Refusal(g, "west", $"Hex x is held by Brigade {id}"));
        Assert.Equal("1ST INF and that Brigade are not on adjacent hexes", ScreenText.Refusal(g, "west", $"Brigades {id} and 99 are not on adjacent hexes (BRG-017)"));
    }

    [Fact]
    public void SCR_012_FOW_021_an_enemy_and_an_unknown_Brigade_read_the_same()
    {
        var g = NewGame();
        foreach (var id in new[] { Of(g, "east").Id, 99 })
        {
            // The viewer is west, so hq-west is its own.
            Assert.Equal("There is no such Brigade", ScreenText.Refusal(g, "west", $"There is no Brigade {id}"));
            Assert.Equal("There is no such enemy Brigade adjacent to your HQ", ScreenText.Refusal(g, "west", $"There is no enemy Brigade {id} adjacent to hq-west (MAP-036)"));
            Assert.Equal("There is no pending battle attacked by that Brigade", ScreenText.Refusal(g, "west", $"There is no pending battle attacked by Brigade {id}"));
            Assert.Equal("That Brigade is not in this battle", ScreenText.Refusal(g, "west", $"Brigade {id} is not in this battle"));
        }
    }

    [Fact]
    public void SCR_013_TEC_008_a_replayed_save_gives_the_same_log_after_a_move_a_shell_and_a_battle()
    {
        var map = MapImporter.Parse(Map);
        var types = SectionTypeTable.Parse(Types);
        var p = ParameterTable.Parse(Params);
        var g = new GameState(7, map, types, p);
        foreach (var f in new[] { "east", "west" })
        {
            Apply(g, new RollBrigadeCommand(f, "hq-" + f, 3));
            Apply(g, new ConfirmBrigadeCommand(f));
        }
        // West walks towards the east HQ until the HQ shells it, then east's Brigade closes and attacks it.
        void Walk(string side, int column)
        {
            while (g.ActiveFaction != side) EndTurn(g);
            var mover = Of(g, side);
            var from = mover.Position.ToOffset().Column;
            var step = column > from ? 1 : -1;
            Apply(g, new MoveBrigadeCommand(side, mover.Id, Enumerable.Range(1, Math.Abs(column - from)).Select(i => At(from + i * step)).ToArray()));
        }
        for (var column = 1; column <= 11; column++) { Walk("west", column); EndTurn(g); }
        while (g.ActiveFaction != "east") EndTurn(g);
        Apply(g, new BombardCommand("east", "hq-east", At(11)));
        var attacker = Of(g, "east");
        var defender = Of(g, "west");
        Apply(g, new MoveBrigadeCommand("east", attacker.Id, Enumerable.Range(0, attacker.Position.ToOffset().Column - 11)
            .Select(i => At(attacker.Position.ToOffset().Column - 1 - i)).ToArray()));
        Apply(g, new ChooseBattleCommand("west", attacker.Id, DefenderChoice.Fight));
        Apply(g, new ReinforceCommand("west", attacker.Id, null));
        Apply(g, new ReinforceCommand("east", attacker.Id, null));
        Apply(g, new BattleResultCommand("east", attacker.Id, BattleOutcome.DefenderWins, new[] { new SectionLoss(defender.Id, 0, 2) }));

        var registry = CommandRegistry.CreateDefault();
        var loaded = registry.LoadSave(registry.WriteSave(g, "test"), map, types, p);

        Assert.Contains(Events(g, "west"), e => e.Action == EventAction.EnemyShelling);
        Assert.Contains(Events(g, "west"), e => e.Results.Any(r => r.Kind == EventResultKind.BattleWon));
        Assert.Equal(Text(Events(g, "east")), Text(Events(loaded, "east")));
        Assert.Equal(Text(Events(g, "west")), Text(Events(loaded, "west")));
    }
}
