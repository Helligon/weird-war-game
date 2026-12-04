using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class DiscardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":6,\"height\":4,\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[5,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string BaseParams = "P-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\nP-BRG-06 = 1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 5\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\n";

    private static ParameterTable Params(int limit = 8) => ParameterTable.Parse(BaseParams + "P-CRD-03 = " + limit);

    private static CardTable TestCards() => CardTable.Load(Path.Combine(AppContext.BaseDirectory, "data", "test-cards.json"));

    private static GameState NewGame(int limit = 8) => StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), Params(limit), TestCards());

    private static FactionState Active(GameState g) => g.Factions.Single(f => f.Id == g.ActiveFaction);

    private static GameState WithHand(int count, int limit = 8)
    {
        var g = NewGame(limit);
        var f = Active(g);
        f._hand.Clear();
        for (var i = 0; i < count; i++) f._hand.Add(i % 2 == 0 ? "alpha" : "bravo");
        f._hand[0] = "gamma";
        f.Cp = 5;
        return g;
    }

    private static CommandResult Discard(GameState g, string card) => g.ApplyCommand(new DiscardCommand(g.ActiveFaction, card));

    private static CommandResult End(GameState g) => g.ApplyCommand(new EndTurnCommand(g.ActiveFaction));

    private static void AssertRejectedUnchanged(GameState g, ICommand command)
    {
        var (hash, log) = (g.ComputeHash(), g.Log.Count);
        Assert.False(g.ApplyCommand(command).Accepted);
        Assert.Equal(hash, g.ComputeHash());
        Assert.Equal(log, g.Log.Count);
    }

    [Fact]
    public void P_CRD_03_the_shipped_hand_limit_is_8()
    {
        Assert.Equal(8, ParameterTable.LoadShipped().GetInt("P-CRD-03"));
    }

    [Fact]
    public void CRD_006_P_CRD_03_a_hand_of_9_discards_the_chosen_card_to_a_hand_of_8_and_the_discard_pile()
    {
        var g = WithHand(9);
        var f = Active(g);
        Assert.Equal("bravo", f.Hand[1]);
        Assert.True(Discard(g, "bravo").Accepted);
        Assert.Equal(8, f.Hand.Count);
        Assert.Equal(new[] { "bravo" }, f.Discard);
        Assert.Equal(1, f.Hand.Count(c => c == "gamma"));
        Assert.Equal(4, f.Hand.Count(c => c == "alpha"));
        Assert.Equal(3, f.Hand.Count(c => c == "bravo"));
    }

    [Fact]
    public void CRD_006_a_hand_of_10_needs_2_discards_to_reach_8()
    {
        var g = WithHand(10);
        var f = Active(g);
        Assert.True(Discard(g, "gamma").Accepted);
        Assert.Equal(9, f.Hand.Count);
        AssertRejectedUnchanged(g, new EndTurnCommand(f.Id));
        Assert.True(Discard(g, "alpha").Accepted);
        Assert.Equal(8, f.Hand.Count);
        Assert.Equal(new[] { "gamma", "alpha" }, f.Discard);
        Assert.True(End(g).Accepted);
    }

    [Fact]
    public void CRD_014_a_full_hand_of_8_still_draws_holds_9_and_must_discard_1()
    {
        var g = NewGame();
        var east = g.Factions.Single(f => f.Id == "east");
        Assert.Equal("west", g.ActiveFaction);
        east._hand.Clear();
        east._hand.AddRange(new[] { "alpha", "alpha", "alpha", "bravo", "bravo", "gamma", "gamma", "gamma" });
        Assert.True(End(g).Accepted);
        Assert.Equal("east", g.ActiveFaction);
        Assert.Equal(9, east.Hand.Count);
        AssertRejectedUnchanged(g, new EndTurnCommand("east"));
        Assert.True(Discard(g, "alpha").Accepted);
        Assert.Equal(8, east.Hand.Count);
        Assert.Equal(new[] { "alpha" }, east.Discard);
    }

    [Fact]
    public void CRD_020_a_hand_over_the_limit_rejects_every_command_but_discard_with_the_state_unchanged()
    {
        var g = WithHand(9);
        var f = Active(g);
        var brigade = g.Brigades.First(b => b.Faction == f.Id);
        AssertRejectedUnchanged(g, new EndTurnCommand(f.Id));
        AssertRejectedUnchanged(g, new PlayCardCommand(f.Id, "alpha"));
        AssertRejectedUnchanged(g, new DistributeSpCommand(f.Id, brigade.Id, 1));
        AssertRejectedUnchanged(g, new AddToTallyCommand(1, f.Id));
        Assert.Equal(9, f.Hand.Count);
    }

    [Theory]
    [InlineData(true)]  // the attacker is over the limit
    [InlineData(false)] // the defender is over the limit
    public void BIN_014_CRD_020_a_hand_over_the_limit_does_not_stop_its_side_settling_the_battle(bool attacker)
    {
        // Interim (BT1-321). Set directly: no command is known to leave a hand over the limit when a battle starts.
        var g = NewGame();
        var mine = g.Brigades.Single(b => b.Faction == g.ActiveFaction);
        var theirs = g.Brigades.Single(b => b.Faction != g.ActiveFaction);
        g.StartBattle(mine.Id, theirs.Id);
        var side = g.Factions.Single(f => f.Id == (attacker ? mine : theirs).Faction);
        side._hand.Clear();
        for (var i = 0; i < 9; i++) side._hand.Add("alpha");

        AssertRejectedUnchanged(g, new DiscardCommand(side.Id, "alpha")); // BIN-014
        foreach (var command in new ICommand[] { new ChooseBattleCommand(theirs.Faction, mine.Id, DefenderChoice.Fight),
            new ReinforceCommand(theirs.Faction, mine.Id, null), new ReinforceCommand(mine.Faction, mine.Id, null) })
        {
            var choice = g.ApplyCommand(command);
            Assert.True(choice.Accepted, choice.Reason);
        }
        var result = g.ApplyCommand(new BattleResultCommand(side.Id, mine.Id, BattleOutcome.Draw, new SectionLoss[0]));
        Assert.True(result.Accepted, result.Reason);
        Assert.Empty(g.Battles);
    }

    [Fact]
    public void CRD_020_once_the_hand_is_back_at_the_limit_other_commands_are_accepted_again()
    {
        var g = WithHand(9);
        var f = Active(g);
        Assert.True(Discard(g, "alpha").Accepted);
        Assert.True(g.ApplyCommand(new PlayCardCommand(f.Id, "alpha")).Accepted);
        Assert.True(End(g).Accepted);
    }

    [Fact]
    public void CRD_006_a_hand_of_8_or_fewer_needs_no_discard_and_a_discard_is_rejected()
    {
        var g = WithHand(8);
        AssertRejectedUnchanged(g, new DiscardCommand(g.ActiveFaction, "alpha"));
        Assert.True(End(g).Accepted);
    }

    [Fact]
    public void CRD_020_discarding_a_card_not_in_hand_is_rejected_with_the_state_unchanged()
    {
        var g = WithHand(9);
        Active(g)._hand.RemoveAll(c => c == "gamma");
        Active(g)._hand.AddRange(new[] { "alpha", "alpha" });
        AssertRejectedUnchanged(g, new DiscardCommand(g.ActiveFaction, "gamma"));
        AssertRejectedUnchanged(g, new DiscardCommand(g.ActiveFaction, "nope"));
    }

    [Fact]
    public void CRD_020_the_other_faction_cannot_discard_for_the_active_faction()
    {
        var g = WithHand(9);
        var other = g.Factions.Single(f => f.Id != g.ActiveFaction).Id;
        AssertRejectedUnchanged(g, new DiscardCommand(other, "alpha"));
    }

    [Fact]
    public void P_CRD_03_with_the_data_changed_to_6_the_limit_is_6()
    {
        var g = WithHand(7, limit: 6);
        var f = Active(g);
        AssertRejectedUnchanged(g, new EndTurnCommand(f.Id));
        Assert.True(Discard(g, "alpha").Accepted);
        Assert.Equal(6, f.Hand.Count);
        AssertRejectedUnchanged(g, new DiscardCommand(f.Id, "bravo"));
        Assert.True(End(g).Accepted);
    }

    [Fact]
    public void DLV_014_a_missing_hand_limit_fails_when_the_game_starts()
    {
        var text = string.Join("\n", BaseParams.Split('\n').Where(l => l.Length > 0));
        Assert.Throws<MissingParameterException>(() =>
            StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(text), TestCards()));
    }

    [Fact]
    public void TEC_021_DLV_013_a_rejected_command_is_not_logged_an_accepted_discard_is_and_replay_gives_the_same_hash()
    {
        var registry = CommandRegistry.CreateDefault();
        var g = WithHand(9);
        var f = Active(g);
        AssertRejectedUnchanged(g, new EndTurnCommand(f.Id));
        var discard = new DiscardCommand(f.Id, "alpha");
        Assert.True(g.ApplyCommand(discard).Accepted);
        Assert.Equal(discard, g.Log.Entries.Single().Command);
        Assert.Equal(discard, registry.ReadCommand(registry.WriteCommand(discard)));
        Assert.Equal("{\"card\":\"alpha\",\"faction\":\"west\",\"type\":\"discard\"}", registry.WriteCommand(discard));
        Assert.Contains("\"type\":\"discard\"", registry.WriteLog(7, g.Log));
    }

    [Fact]
    public void TEC_021_a_log_with_a_discard_replays_from_the_seed_to_the_same_hash()
    {
        // Hand 5, draw 1 per turn: no discard happens by itself, so run turns with limit 5 for the over-limit draw.
        var registry = CommandRegistry.CreateDefault();
        var g = NewGame(limit: 5);
        var f = Active(g);
        Assert.Equal(6, f.Hand.Count);
        Assert.True(Discard(g, f.Hand[2]).Accepted);
        Assert.True(End(g).Accepted);
        var next = Active(g);
        Assert.Equal(7, next.Hand.Count);
        Assert.True(Discard(g, next.Hand[0]).Accepted);
        Assert.True(Discard(g, next.Hand[0]).Accepted);
        Assert.True(End(g).Accepted);

        var run = registry.ReadLog(registry.WriteLog(7, g.Log));
        var replayed = StartedGame.Replay(run.Seed, run.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), Params(5), TestCards());
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
        Assert.Equal(g.Factions.Select(x => string.Join(",", x.Discard)), replayed.Factions.Select(x => string.Join(",", x.Discard)));
    }

    [Fact]
    public void DLV_013_a_discard_command_with_a_bad_field_is_a_read_error()
    {
        var registry = CommandRegistry.CreateDefault();
        Assert.Throws<WeirdWar.Core.Serialization.JsonException>(() => registry.ReadCommand("{\"type\":\"discard\",\"card\":3}"));
        Assert.Throws<WeirdWar.Core.Serialization.JsonException>(() => registry.ReadCommand("{\"type\":\"discard\"}"));
    }
}
