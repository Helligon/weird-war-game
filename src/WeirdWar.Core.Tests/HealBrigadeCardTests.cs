using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>CD2-273: the Heal Brigade Card (CRD-001, CRD-010, CRD-025, BRG-041, DEC-134, DLV-013, TEC-008, TEC-019).</summary>
public class HealBrigadeCardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"x-odd\":{\"class\":\"Infantry\",\"spCost\":3,\"healthPerUnit\":1,\"maxUnits\":5,\"health\":5,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"a-inf\":{\"class\":\"Infantry\",\"spCost\":3,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}," +
        "\"d-art\":{\"class\":\"Artillery\",\"spCost\":9,\"healthPerUnit\":1,\"maxUnits\":6,\"health\":6,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":2,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":10,\"height\":6,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[9,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[4,3]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"a-inf\",\"a-inf\",\"a-inf\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"a-inf\",\"a-inf\",\"a-inf\"]}}}}";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"healBrigade\":{\"name\":\"Heal Brigade\",\"pool\":\"Core\",\"cpCost\":2,\"copies\":3,\"healShare\":0.5}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params =
        "P-BRG-06 = 1\nP-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 30\nP-RES-02 = 2\nP-RES-04 = 1\nP-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1" +
        "\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-BRG-08 = 2";

    private static GameState NewGame(ulong seed = 7)
        => StartedGame.New(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));

    private static FactionState Active(GameState g) => g.Factions.Single(f => f.Id == g.ActiveFaction);

    // The own Brigade has three 10-health Sections (maximum 30); 50% is 15.
    private static (GameState, Brigade) Ready(params int[] healths)
    {
        var g = NewGame();
        var f = Active(g);
        f._hand.Clear();
        f._hand.Add("healBrigade");
        f._hand.Add("healBrigade");
        f.Cp = 10;
        var b = g.Brigades.First(x => x.Faction == f.Id);
        for (var i = 0; i < healths.Length; i++) b.Sections[i].Health = healths[i];
        return (g, b);
    }

    private static CommandResult Play(GameState g, string target) => g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, "healBrigade", target));
    private static int[] Healths(Brigade b) => b.Sections.Select(s => s.Health).ToArray();

    private static void Rejected(GameState g, string target, string? mentions = null)
    {
        var hash = g.ComputeHash();
        var log = g.Log.Count;
        var r = Play(g, target);
        Assert.False(r.Accepted);
        if (mentions != null) Assert.Contains(mentions, r.Reason);
        Assert.Equal(hash, g.ComputeHash());
        Assert.Equal(log, g.Log.Count);
    }

    [Fact]
    public void CRD_001_Heal_Brigade_raises_total_health_by_50_percent_of_maximum_rounded_up()
    {
        var (g, b) = Ready(1, 1, 1);                       // 15 of 30 healed, 5 each
        Assert.True(Play(g, b.Id.ToString()).Accepted);
        Assert.Equal(new[] { 6, 6, 6 }, Healths(b));
    }

    [Fact]
    public void CRD_001_the_share_is_rounded_up_for_an_odd_maximum()
    {
        var (g, _) = Ready();                              // maximum 5 + 6 + 6 = 17; 50% = 8.5, rounded up to 9: 3 each
        var b = new Brigade(g.TakeBrigadeId(), g.ActiveFaction!, 5, new HexCoord(5, 5),
            new List<Section> { new Section("x-odd", 1), new Section("d-art", 1), new Section("d-art", 1) });
        g.AddBrigade(b);
        Assert.True(Play(g, b.Id.ToString()).Accepted);
        Assert.Equal(new[] { 4, 4, 4 }, Healths(b));
    }

    [Fact]
    public void CRD_001_the_Card_works_anywhere_not_only_on_an_HQ_or_FOB()
    {
        var (g, b) = Ready(1, 1, 1);
        b.Position = new HexCoord(5, 5);
        Assert.DoesNotContain(g.Locations, l => l.Position.Equals(b.Position));
        Assert.True(Play(g, b.Id.ToString()).Accepted);
        Assert.Equal(new[] { 6, 6, 6 }, Healths(b));
    }

    [Fact]
    public void CRD_001_not_above_full_when_damage_is_less_than_50_percent()
    {
        var (g, b) = Ready(8, 9, 10);                      // 3 damage, 15 healing
        Assert.True(Play(g, b.Id.ToString()).Accepted);
        Assert.Equal(new[] { 10, 10, 10 }, Healths(b));
    }

    [Theory]
    [InlineData(new[] { 7, 7, 7 }, 9, new[] { 10, 10, 10 })]   // 3 below each, healing 9: 3 each
    [InlineData(new[] { 5, 7, 9 }, 4, new[] { 7, 8, 10 })]     // damage 5, 3, 1: 1 each, the leftover to the most damaged
    [InlineData(new[] { 5, 5, 9 }, 4, new[] { 7, 6, 10 })]     // damage 5, 5, 1: the leftover tie goes by Section order
    [InlineData(new[] { 9, 5, 5 }, 9, new[] { 10, 9, 9 })]     // DEC-134: the first uses 1, the unused 2 pass to those with room
    public void BRG_041_DEC_134_healing_is_spread_over_the_Sections(int[] start, int amount, int[] expected)
    {
        var (g, b) = Ready(start);
        BaseRules.Spread(b, SectionTypeTable.Parse(TypesJson), amount);
        Assert.Equal(expected, Healths(b));
    }

    [Fact]
    public void BRG_041_the_Card_gives_the_leftover_to_the_most_damaged_Sections_with_room()
    {
        var (g, b) = Ready(0, 4, 7);                       // damage 10, 6, 3; heal 15: 5, 5, 3, then the unused 2 go one each
        Assert.True(Play(g, b.Id.ToString()).Accepted);
        Assert.Equal(new[] { 6, 10, 10 }, Healths(b));
    }

    [Fact]
    public void BRG_041_the_same_state_gives_the_same_result_and_the_random_generator_is_not_drawn_from()
    {
        var (g1, b1) = Ready(0, 3, 9);
        var (g2, b2) = Ready(0, 3, 9);
        var before = g1.Random.Position;
        Assert.True(Play(g1, b1.Id.ToString()).Accepted);
        Assert.True(Play(g2, b2.Id.ToString()).Accepted);
        Assert.Equal(before, g1.Random.Position);
        Assert.Equal(Healths(b1), Healths(b2));
        Assert.Equal(g1.ComputeHash(), g2.ComputeHash());
    }

    [Fact]
    public void CRD_001_CRD_025_CP_is_spent_and_the_Card_is_discarded_after_the_effect()
    {
        var (g, b) = Ready(1, 1, 1);
        var f = Active(g);
        var discard = f.Discard.Count;
        Assert.True(Play(g, b.Id.ToString()).Accepted);
        Assert.Equal(8, f.Cp);
        Assert.Single(f._hand);
        Assert.Equal(discard + 1, f.Discard.Count);
    }

    [Fact]
    public void CRD_010_an_unknown_id_or_not_a_number_is_rejected_and_nothing_changes()
    {
        var (g, _) = Ready(1, 1, 1);
        Rejected(g, "999", "needs the id");
        Rejected(g, "nowhere", "needs the id");
        Rejected(g, "", "needs the id");
    }

    [Fact]
    public void CRD_010_an_enemy_Brigade_is_rejected_and_nothing_changes()
    {
        var (g, _) = Ready(1, 1, 1);
        var enemy = g.Brigades.First(x => x.Faction != g.ActiveFaction);
        enemy.Sections[0].Health = 1;
        Rejected(g, enemy.Id.ToString(), "needs the id");
        Assert.Equal(1, enemy.Sections[0].Health);
    }

    [Fact]
    public void CRD_010_a_Brigade_at_full_health_is_rejected_and_nothing_changes()
    {
        var (g, b) = Ready(10, 10, 10);
        Rejected(g, b.Id.ToString(), "full health");
    }

    [Fact]
    public void CRD_010_not_enough_CP_is_rejected_and_nothing_changes()
    {
        var (g, b) = Ready(1, 1, 1);
        Active(g).Cp = 1;
        Rejected(g, b.Id.ToString());
    }

    [Fact]
    public void TEC_019_every_Section_health_is_a_whole_number_within_its_maximum_and_the_hash_reflects_it()
    {
        var (g, b) = Ready(1, 2, 3);
        var before = g.ComputeHash();
        Assert.True(Play(g, b.Id.ToString()).Accepted);
        Assert.NotEqual(before, g.ComputeHash());
        Assert.All(b.Sections, s => Assert.InRange(s.Health, 0, 10));
    }

    [Fact]
    public void DLV_013_TEC_008_replaying_the_log_of_a_game_with_a_Heal_Brigade_play_gives_the_same_hash()
    {
        // Seeds are tried until the first player's dealt hand holds the Card, so that nothing is set outside the log.
        var registry = CommandRegistry.CreateDefault();
        for (ulong seed = 1; seed < 50; seed++)
        {
            var g = NewGame(seed);
            if (!Active(g).Hand.Contains("healBrigade")) continue;
            // Health is set directly (nothing damages a Section here), so the replay gets the same set-up before the logged commands.
            var own = g.Brigades.First(x => x.Faction == g.ActiveFaction);
            own.Sections[0].Health = 1;
            Active(g).Cp = 10;
            var start = g.Log.Count;
            Assert.True(Play(g, own.Id.ToString()).Accepted);
            var log = registry.ReadLog(registry.WriteLog(seed, g.Log)).Log;
            var g2 = NewGame(seed);
            g2.Brigades.First(x => x.Id == own.Id).Sections[0].Health = 1;
            Active(g2).Cp = 10;
            foreach (var e in log.Entries.Skip(start)) Assert.True(g2.ApplyCommand(e.Command).Accepted);
            Assert.Equal(g.ComputeHash(), g2.ComputeHash());
            return;
        }
        Assert.Fail("No seed dealt the Card");
    }

    [Fact]
    public void TEC_018_the_healShare_must_be_a_fraction_above_0_and_only_on_the_Heal_Brigade_Card()
    {
        Assert.Throws<CardFormatException>(() => CardTable.Parse("{\"version\":1,\"cards\":{\"healBrigade\":{\"name\":\"H\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1}}}"));
        Assert.Throws<CardFormatException>(() => CardTable.Parse("{\"version\":1,\"cards\":{\"healBrigade\":{\"name\":\"H\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1,\"healShare\":50}}}"));
        Assert.Throws<CardFormatException>(() => CardTable.Parse("{\"version\":1,\"cards\":{\"alpha\":{\"name\":\"A\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1,\"healShare\":0.5}}}"));
    }
}
