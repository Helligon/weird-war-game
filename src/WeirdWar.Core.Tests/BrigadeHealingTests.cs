using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Serialization;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>Brigade healing on a friendly HQ or FOB (MAP-039, BRG-041, TRN-005). Nothing damages a Brigade in the campaign yet except desertion, so tests set Section health directly. Three infantry Sections of 10 health: 30 in total.</summary>
public class BrigadeHealingTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":10,\"height\":4,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[9,1],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,2],\"faction\":\"west\"}," +
        "{\"id\":\"supply-1\",\"type\":\"supply\",\"at\":[2,1]}," +
        "{\"id\":\"supply-2\",\"type\":\"supply\",\"at\":[5,1]}," +
        "{\"id\":\"supply-3\",\"type\":\"supply\",\"at\":[7,1]}," +
        "{\"id\":\"supply-4\",\"type\":\"supply\",\"at\":[0,0]}," +
        "{\"id\":\"command-1\",\"type\":\"command\",\"at\":[3,3]}," +
        "{\"id\":\"major-1\",\"type\":\"major\",\"at\":[7,3]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string Params = "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 5\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-FOW-03 = hq=3 fob=4 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=2 cpStep=3\nP-MAP-14 = 7\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10";

    private static GameState NewGame(string parameters = Params)
        => StartedGame.New(7, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(parameters));

    private static string WithHealing(string fraction) => Params.Replace("P-MAP-12 = 0.10", "P-MAP-12 = " + fraction);
    private static LocationState Loc(GameState g, string id) => g.Locations.Single(l => l.Id == id);
    private static string Other(string f) => f == "east" ? "west" : "east";
    private static Brigade Of(GameState g, string f) => g.Brigades.Single(b => b.Faction == f);
    private static int[] Healths(Brigade b) => b.Sections.Select(s => s.Health).ToArray();
    private static void SetHealths(Brigade b, params int[] healths) { for (var i = 0; i < healths.Length; i++) b.Sections[i].Health = healths[i]; }
    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);
    private static string RandomLine(GameState g) => g.CanonicalText().Split('\n').Single(l => l.StartsWith("random=", StringComparison.Ordinal));

    /// <summary>A game whose next turn is the returned Faction's, with that Faction's Brigade set to the given Section health.</summary>
    private static (GameState Game, Brigade Brigade) Next(string parameters, params int[] healths)
    {
        var g = NewGame(parameters);
        var b = Of(g, Other(g.ActiveFaction!));
        SetHealths(b, healths);
        return (g, b);
    }

    private static LocationState MakeFob(GameState g, string faction, string id)
    {
        var l = Loc(g, id);
        l.Owner = faction;
        var f = g.Factions.Single(x => x.Id == faction);
        f.Reserve = 50; f.Cp = 20;
        var active = g.ActiveFaction;
        g.ActiveFaction = faction;
        Assert.True(g.ApplyCommand(new UpgradeFobCommand(faction, id)).Accepted);
        g.ActiveFaction = active;
        return l;
    }

    [Fact]
    public void MAP_039_a_damaged_brigade_on_its_own_hq_gains_P_MAP_12_of_its_maximum_health_rounded_up_when_its_turn_begins()
    {
        var (g, b) = Next(WithHealing("0.11"), 1, 1, 1);   // 0.11 x 30 = 3.3, rounded up to 4: 1 each, the leftover to the first
        Assert.Equal(Loc(g, "hq-" + b.Faction).Position, b.Position);
        EndTurn(g);
        Assert.Equal(b.Faction, g.ActiveFaction);
        Assert.Equal(new[] { 3, 2, 2 }, Healths(b));
    }

    [Fact]
    public void MAP_039_a_brigade_on_its_own_fob_heals_including_an_FOB_made_by_upgrading_an_ST()
    {
        var (g, b) = Next(Params, 4, 4, 4);                // 10% of 30 = 3
        var fob = MakeFob(g, b.Faction, "supply-1");   // MakeFob upgrades the ST (MAP-009)
        b.Position = fob.Position;
        EndTurn(g);
        Assert.Equal(new[] { 5, 5, 5 }, Healths(b));
    }

    [Fact]
    public void MAP_039_TRN_005_an_enemy_brigade_on_the_active_factions_own_HQ_or_FOB_does_not_heal_at_that_factions_turn_start()
    {
        foreach (var onFob in new[] { false, true })
        {
            var (g, own) = Next(Params, 5, 5, 5);               // own: the Faction whose turn begins next
            var enemy = Of(g, Other(own.Faction));
            SetHealths(enemy, 5, 5, 5);
            var spot = onFob ? MakeFob(g, own.Faction, "supply-1") : Loc(g, "hq-" + own.Faction);
            own.Position = HexCoord.FromOffset(4, 3);           // its own Brigade is elsewhere, so the enemy is alone on the base
            enemy.Position = spot.Position;
            EndTurn(g);
            Assert.Equal(own.Faction, g.ActiveFaction);
            Assert.Equal(new[] { 5, 5, 5 }, Healths(enemy));
            Assert.Equal(new[] { 5, 5, 5 }, Healths(own));
        }
    }

    [Fact]
    public void MAP_039_a_share_below_1_heals_1()
    {
        var (g, b) = Next(WithHealing("0.01"), 5, 5, 5);   // 0.01 x 30 = 0.3
        EndTurn(g);
        Assert.Equal(new[] { 6, 5, 5 }, Healths(b));
    }

    [Fact]
    public void MAP_039_a_brigade_on_an_enemy_or_neutral_location_or_on_no_location_does_not_heal()
    {
        foreach (var where in new[] { "enemy-hq", "neutral-st", "enemy-st", "empty" })
        {
            var (g, b) = Next(Params, 5, 5, 5);
            switch (where)
            {
                case "enemy-hq": b.Position = Loc(g, "hq-" + Other(b.Faction)).Position; break;
                case "neutral-st": b.Position = Loc(g, "supply-1").Position; break;
                case "enemy-st": Loc(g, "supply-1").Owner = Other(b.Faction); b.Position = Loc(g, "supply-1").Position; break;
                default: b.Position = HexCoord.FromOffset(4, 3); break;
            }
            EndTurn(g);
            Assert.Equal(new[] { 5, 5, 5 }, Healths(b));
        }
        // An FOB of the enemy under the Brigade does not heal it either.
        var (g2, b2) = Next(Params, 5, 5, 5);
        var enemyFob = MakeFob(g2, Other(b2.Faction), "supply-1");
        b2.Position = enemyFob.Position;
        EndTurn(g2);
        Assert.Equal(new[] { 5, 5, 5 }, Healths(b2));
    }

    [Fact]
    public void MAP_039_a_brigade_at_full_health_on_a_friendly_base_changes_nothing()
    {
        var (g, b) = Next(Params, 10, 10, 10);
        EndTurn(g);
        Assert.Equal(new[] { 10, 10, 10 }, Healths(b));
        Assert.DoesNotContain("infantry:11", g.CanonicalText());
    }

    [Fact]
    public void MAP_039_TRN_005_a_capture_completes_before_healing_and_healing_uses_the_owner_at_that_time()
    {
        // A capture can only complete on an ST, which has no health and is not a base, so the capturing Brigade gains nothing from it.
        var (g, b) = Next(Params, 5, 5, 5);
        var st = Loc(g, "supply-1");
        st.Owner = Other(b.Faction);
        st.Capturing = b.Faction; st.CapturingBrigade = b.Id;
        b.Position = st.Position;
        EndTurn(g);
        Assert.Equal(b.Faction, st.Owner);
        Assert.Equal(new[] { 5, 5, 5 }, Healths(b));
        // An HQ or FOB is judged by its owner when the turn begins: here it is the enemy's, so no healing.
        var (g2, b2) = Next(Params, 5, 5, 5);
        Loc(g2, "hq-" + b2.Faction).Owner = Other(b2.Faction);
        EndTurn(g2);
        Assert.Equal(new[] { 5, 5, 5 }, Healths(b2));
    }

    [Fact]
    public void MAP_039_TRN_005_the_faction_not_taking_its_turn_does_not_heal()
    {
        var g = NewGame();
        var active = g.ActiveFaction!;
        var waiting = Of(g, Other(active));
        var mover = Of(g, active);
        SetHealths(waiting, 5, 5, 5);
        SetHealths(mover, 5, 5, 5);
        EndTurn(g);                                         // the other Faction's turn begins: only its Brigade heals
        Assert.Equal(new[] { 6, 6, 6 }, Healths(waiting));   // 10% of 30 = 3, 1 each
        Assert.Equal(new[] { 5, 5, 5 }, Healths(mover));
    }

    [Theory]
    [InlineData("0.30", new[] { 7, 7, 7 }, new[] { 10, 10, 10 })]     // 9 = 3 each
    [InlineData("0.13", new[] { 5, 7, 9 }, new[] { 7, 8, 10 })]       // 4: 1 each, the leftover to the most damaged (damage 5)
    [InlineData("0.13", new[] { 7, 5, 9 }, new[] { 8, 7, 10 })]       // 4: 1 each gives 8,6,10; the leftover goes to the most damaged (the second), not the first
    [InlineData("0.13", new[] { 7, 7, 7 }, new[] { 9, 8, 8 })]        // tie: the leftover to the earlier Section
    [InlineData("0.30", new[] { 9, 5, 5 }, new[] { 10, 9, 9 })]       // 9, share 3: the first takes 1, the unused 2 pass to the other two
    [InlineData("0.30", new[] { 8, 10, 9 }, new[] { 10, 10, 10 })]    // more than the total damage: all full, none above
    public void BRG_041_healing_is_spread_evenly_the_leftover_to_the_most_damaged_and_none_is_wasted(string fraction, int[] before, int[] after)
    {
        var (g, b) = Next(WithHealing(fraction), before);
        EndTurn(g);
        Assert.Equal(after, Healths(b));
    }

    [Fact]
    public void BRG_041_no_healing_is_wasted_while_any_section_has_room_and_the_total_gained_is_the_amount()
    {
        var (g, b) = Next(WithHealing("0.30"), 9, 5, 5);
        var total = Healths(b).Sum();
        EndTurn(g);
        Assert.Equal(total + 9, Healths(b).Sum());
    }

    [Fact]
    public void BRG_041_the_same_state_heals_the_same_way_and_the_random_generator_is_not_drawn()
    {
        var (g1, b1) = Next(WithHealing("0.13"), 5, 7, 9);
        var (g2, b2) = Next(WithHealing("0.13"), 5, 7, 9);
        var randomBefore = RandomLine(g1);
        EndTurn(g1); EndTurn(g2);
        Assert.Equal(Healths(b1), Healths(b2));
        Assert.Equal(g1.ComputeHash(), g2.ComputeHash());
        Assert.Equal(randomBefore, RandomLine(g1));
    }

    [Fact]
    public void BRG_041_TEC_019_section_health_stays_a_whole_number_and_the_hash_reflects_the_healing()
    {
        var (g, b) = Next(WithHealing("0.13"), 5, 7, 9);
        var before = g.ComputeHash();
        EndTurn(g);
        Assert.Contains("sections=infantry:7,infantry:8,infantry:10 ", g.CanonicalText());
        Assert.NotEqual(before, g.ComputeHash());
        var (g2, b2) = Next(WithHealing("0.13"), 5, 7, 9);
        EndTurn(g2);
        b2.Sections[0].Health = 6;
        Assert.NotEqual(g.ComputeHash(), g2.ComputeHash());
    }

    [Fact]
    public void MAP_039_DLV_014_a_changed_P_MAP_12_changes_the_healing()
    {
        var (g, b) = Next(WithHealing("0.20"), 1, 1, 1);   // 6 = 2 each
        EndTurn(g);
        Assert.Equal(new[] { 3, 3, 3 }, Healths(b));
    }

    [Theory]
    [InlineData("P-MAP-12 = 0.10\n", "", typeof(MissingParameterException))]
    [InlineData("P-MAP-12 = 0.10", "P-MAP-12 = 0", typeof(ParameterFormatException))]
    [InlineData("P-MAP-12 = 0.10", "P-MAP-12 = 1.5", typeof(ParameterFormatException))]
    [InlineData("P-MAP-12 = 0.10", "P-MAP-12 = abc", typeof(ParameterFormatException))]
    public void DLV_014_a_missing_or_bad_P_MAP_12_fails_at_game_start(string from, string to, Type expected)
    {
        Assert.Contains(from, Params);
        var ex = Record.Exception(() => NewGame(Params.Replace(from, to)));
        Assert.NotNull(ex);
        Assert.Equal(expected, ex!.GetType());
    }
}
