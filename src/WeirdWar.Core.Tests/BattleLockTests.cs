using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleLockTests
{
    // West attacks from (0,0) at east on (0,1). Brigade 3 (west) is next to the attacker, Brigade 4 (east) next to the defender.
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":4,\"height\":10," +
        "\"factions\":[\"east\",\"west\"]," +
        "\"locations\":[{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[3,9],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}]," +
        "\"setup\":{" +
        "\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private const int Defender = 1, Attacker = 2, WestFriend = 3, EastFriend = 4; // map setup: east is Brigade 1, west is 2

    /// <summary>A command with no battle mark, standing for one added later.</summary>
    private sealed class LaterCommand : ICommand
    {
        public LaterCommand(string faction) { Issuer = faction; }
        public string Type => "later";
        public string Issuer { get; }
        public TurnPhase? RequiredPhase => null;
        public string? Validate(GameState state) => null;
        public void Apply(GameState state) { }
        public Dictionary<string, object?> ToJson() => new();
    }

    private static GameState NewGame()
    {
        var game = StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params));
        game.Brigades.Single(b => b.Id == Defender).Position = At(0, 1);
        foreach (var (id, faction, at) in new[] { (WestFriend, "west", At(1, 0)), (EastFriend, "east", At(0, 2)) })
            ((List<Brigade>)game.Brigades).Add(new Brigade(id, faction, 90, at, new List<Section> { new Section("infantry", 10), new Section("infantry", 10), new Section("infantry", 10) }));
        Assert.Equal("west", game.ActiveFaction);
        return game;
    }

    private static GameState Battle()
    {
        var game = NewGame();
        Accept(game, new MoveBrigadeCommand("west", Attacker, new[] { At(0, 1) }));
        Assert.Single(game.Battles);
        return game;
    }

    private static void Accept(GameState game, ICommand command)
    {
        var result = game.ApplyCommand(command);
        Assert.True(result.Accepted, result.Reason);
    }

    /// <summary>Makes every battle choice, with no reinforcements, so the result may follow (BIN-005).</summary>
    private static void Choose(GameState game)
    {
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight));
        Accept(game, new ReinforceCommand("east", Attacker, null));
        Accept(game, new ReinforceCommand("west", Attacker, null));
    }

    private static void Locked(GameState game, ICommand command)
    {
        var text = game.CanonicalText();
        var logged = game.Log.Count;
        var result = game.ApplyCommand(command);
        Assert.False(result.Accepted, command.Type);
        Assert.Contains("BIN-014", result.Reason);
        Assert.Equal(text, game.CanonicalText());
        Assert.Equal(logged, game.Log.Count);
    }

    private static BattleResultCommand Result(string faction) => new(faction, Attacker, BattleOutcome.Draw, new SectionLoss[0]);

    /// <summary>One of every registered command that is not a battle command, from both sides.</summary>
    private static IEnumerable<ICommand> Others()
    {
        foreach (var f in new[] { "west", "east" })
        {
            yield return new MoveBrigadeCommand(f, WestFriend, new[] { At(2, 0) });
            yield return new DistributeSpCommand(f, WestFriend, 1);
            yield return new TransferSectionCommand(f, WestFriend, 0, Attacker);
            yield return new UpgradeFobCommand(f, "hq-west");
            yield return new PlayCardCommand(f, "recon", "1,1");
            yield return new DiscardCommand(f, "recon");
            yield return new RollBrigadeCommand(f, "hq-west", 3);
            yield return new RerollBrigadeCommand(f);
            yield return new ConfirmBrigadeCommand(f);
            yield return new BombardCommand(f, "hq-west", At(0, 1));
            yield return new BaseAttackCommand(f, "hq-west", Defender);
            yield return new AddToTallyCommand(1, f);
            yield return new RollIntoTallyCommand(6, f);
            yield return new LaterCommand(f);
        }
    }

    [Fact]
    public void BIN_014_every_command_that_is_not_the_battles_choice_or_result_is_rejected_and_nothing_changes()
    {
        var game = Battle();
        foreach (var command in Others()) Locked(game, command);
    }

    [Fact]
    public void BIN_014_the_turn_cannot_be_ended_while_a_battle_is_unsettled()
    {
        var game = Battle();
        Locked(game, new EndTurnCommand("west"));
        Locked(game, new EndTurnCommand("east"));
    }

    [Fact]
    public void BIN_014_a_command_not_marked_as_a_battle_command_is_locked_out_by_default()
    {
        Accept(NewGame(), new LaterCommand("west"));
        Locked(Battle(), new LaterCommand("west"));
    }

    [Theory]
    [InlineData("west")]
    [InlineData("east")]
    public void BIN_014_BIN_017_the_reinforcement_choices_and_the_result_are_accepted(string resultFrom)
    {
        var game = Battle();
        Accept(game, new ChooseBattleCommand("east", Attacker, DefenderChoice.Fight));
        Accept(game, new ReinforceCommand("east", Attacker, EastFriend));
        Accept(game, new ReinforceCommand("west", Attacker, WestFriend));
        Locked(game, new EndTurnCommand("west")); // the choices do not settle the battle
        Accept(game, Result(resultFrom));
        Assert.Empty(game.Battles);
    }

    [Fact]
    public void BIN_014_other_commands_are_accepted_again_once_the_battle_is_settled()
    {
        var game = Battle();
        Choose(game);
        Accept(game, Result("east"));

        Accept(game, new LaterCommand("west"));
        Accept(game, new TransferSectionCommand("west", WestFriend, 0, Attacker));
        Accept(game, new EndTurnCommand("west"));
    }

    [Fact]
    public void BIN_014_TEC_008_a_log_with_a_battle_replays_to_the_same_hash()
    {
        var first = Battle();
        Choose(first);
        Locked(first, new EndTurnCommand("west"));
        Accept(first, Result("west"));
        Accept(first, new EndTurnCommand("west"));
        var registry = CommandRegistry.CreateDefault();
        var log = registry.ReadLog(registry.WriteLog(first.Seed, first.Log)).Log;

        // The extra Brigades are placed directly, so replay onto the same set-up rather than a bare new game.
        var second = NewGame();
        foreach (var entry in log.Entries) Accept(second, entry.Command);

        Assert.Equal(first.ComputeHash(), second.ComputeHash());
    }
}
