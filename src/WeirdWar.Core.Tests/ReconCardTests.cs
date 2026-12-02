using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class ReconCardTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1}}}";

    private const string MapJson =
        "{\"version\":1,\"width\":12,\"height\":8,\"terrain\":{},\"factions\":[\"east\",\"west\"],\"locations\":[" +
        "{\"id\":\"hq-east\",\"type\":\"hq\",\"at\":[11,7],\"faction\":\"east\"}," +
        "{\"id\":\"hq-west\",\"type\":\"hq\",\"at\":[0,0],\"faction\":\"west\"}," +
        "{\"id\":\"far-west\",\"type\":\"command\",\"at\":[11,0]},{\"id\":\"far-east\",\"type\":\"command\",\"at\":[0,7]}]," +
        "\"setup\":{\"east\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}," +
        "\"west\":{\"brigade\":{\"sections\":[\"infantry\",\"infantry\",\"infantry\"]}}}}";

    private const string CardsJson =
        "{\"version\":1,\"cards\":{" +
        "\"recon\":{\"name\":\"Recon\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":1}," +
        "\"alpha\":{\"name\":\"Alpha\",\"pool\":\"Core\",\"cpCost\":1,\"copies\":9}}}";

    private const string Params =
        "P-BRG-01 = min=3 max=5\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-BRG-06 = 1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\n" +
        "P-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\n" +
        "P-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8\nP-RES-07 = 10";

    private static GameState NewGame(ulong seed = 7)
        => StartedGame.New(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));

    private static FactionState Of(GameState g, string id) => g.Factions.Single(f => f.Id == id);
    private static FactionState Active(GameState g) => Of(g, g.ActiveFaction!);
    private static string Enemy(GameState g) => g.ActiveFaction == "east" ? "west" : "east";
    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private static string Target(HexCoord h) { var (c, r) = h.ToOffset(); return c + "," + r; }

    private static (GameState g, FactionState f, string enemy) Setup(int cp = 5)
    {
        var g = NewGame();
        var f = Active(g);
        f._hand.Clear();
        f._hand.AddRange(new[] { "recon", "recon", "alpha" });
        f.Cp = cp;
        return (g, f, Enemy(g));
    }

    private static CommandResult Play(GameState g, string target, string? faction = null)
        => g.ApplyCommand(new PlayCardCommand(faction ?? g.ActiveFaction, "recon", target));

    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);

    private static IEnumerable<HexCoord> Area(HexCoord centre) => new[] { centre }.Concat(centre.Neighbours());

    private static Brigade AddEnemy(GameState g, string faction, HexCoord at)
    {
        var b = new Brigade(g.TakeBrigadeId(), faction, 55, at, new List<Section> { new Section("infantry", 10), new Section("infantry", 7) });
        g.AddBrigade(b);
        return b;
    }

    // The middle of the map: out of both HQs' sight (radius 3) and of both starting Brigades' sight.
    private static readonly HexCoord Mid = At(6, 3);

    [Fact]
    public void FOW_005_the_chosen_hex_and_all_six_neighbours_come_into_the_players_view()
    {
        var (g, f, _) = Setup();
        var before = g.FogOfWar!.VisibleHexes(g, f.Id);
        Assert.Equal(7, Area(Mid).Count());
        Assert.All(Area(Mid), h => Assert.DoesNotContain(h, before));

        Assert.True(Play(g, Target(Mid)).Accepted);

        var after = g.FogOfWar.VisibleHexes(g, f.Id);
        Assert.All(Area(Mid), h => Assert.Contains(h, after));
        Assert.Equal(before.Count + 7, after.Count);
        Assert.Equal(4, f.Cp);
        Assert.Contains("recon", f.Discard);
    }

    [Fact]
    public void FOW_005_a_neighbour_off_the_map_is_skipped_and_a_corner_hex_can_be_chosen()
    {
        var (g, f, _) = Setup();
        var corner = At(11, 0); // far-west, out of sight of a Faction that does not hold it
        Assert.True(Play(g, Target(corner)).Accepted);
        var visible = g.FogOfWar!.VisibleHexes(g, f.Id);
        Assert.All(visible, h => Assert.True(g.Map!.Contains(h)));
        Assert.All(Area(corner).Where(g.Map!.Contains), h => Assert.Contains(h, visible));
    }

    [Fact]
    public void FOW_005_any_hex_on_the_map_may_be_chosen_with_no_range_limit_and_no_need_to_be_in_view()
    {
        var (g, f, enemy) = Setup();
        var hq = g.Locations.Single(l => l.Id == "hq-" + enemy).Position;
        Assert.DoesNotContain(hq, g.FogOfWar!.VisibleHexes(g, f.Id));
        Assert.True(Play(g, Target(hq)).Accepted);
        Assert.Contains(hq, g.FogOfWar.VisibleHexes(g, f.Id));
    }

    [Fact]
    public void FOW_005_FOW_012_an_enemy_Brigade_on_the_chosen_hex_or_a_neighbour_is_shown_as_spotted_with_Faction_hex_and_Section_count()
    {
        var (g, f, enemy) = Setup();
        var onCentre = AddEnemy(g, enemy, Mid);
        var onNeighbour = AddEnemy(g, enemy, Mid.Neighbours()[2]);
        var outside = AddEnemy(g, enemy, At(9, 3));
        Assert.Empty(g.FogOfWar!.ViewFor(g, f.Id).EnemyBrigades);

        Assert.True(Play(g, Target(Mid)).Accepted);

        var shown = g.FogOfWar.ViewFor(g, f.Id).EnemyBrigades;
        Assert.Equal(2, shown.Count);
        Assert.All(shown, b => { Assert.Equal(enemy, b.Faction); Assert.Equal(2, b.SectionCount); });
        Assert.Equal(new[] { onCentre.Position, onNeighbour.Position }.OrderBy(h => h.Q).ThenBy(h => h.R), shown.Select(b => b.Position!.Value).OrderBy(h => h.Q).ThenBy(h => h.R));
        Assert.DoesNotContain(shown, b => b.Position.Equals(outside.Position));
    }

    [Fact]
    public void FOW_012_FOW_017_a_Recon_hex_gives_the_spotted_level_only_never_Sections_SP_or_title()
    {
        var (g, f, enemy) = Setup();
        AddEnemy(g, enemy, Mid);
        var own = g.Locations.Single(l => l.Id == "hq-" + f.Id);
        var near = AddEnemy(g, enemy, own.Position.Neighbours().First(g.Map!.Contains));
        Assert.True(Play(g, Target(Mid)).Accepted);
        // A Recon hex gives the spotted level: Faction, hex, Section count and label. No Sections, title or name, never SP or id.
        var spotted = g.FogOfWar!.ViewFor(g, f.Id).EnemyBrigades.Single(b => b.Position!.Value.Equals(Mid));
        Assert.Null(spotted.Sections);
        Assert.Null(spotted.Title);
        Assert.Null(spotted.Name);
        Assert.False(spotted.InIdentifyingRange);
        Assert.False(spotted.IsEnemy);
        Assert.DoesNotContain(typeof(ViewEnemyBrigade).GetProperties(), p => p.Name == "SP" || p.Name == "Id");
        // It shows the same Faction and count as a Brigade in view of an own location.
        var viaRecon = spotted;
        var viaSight = g.FogOfWar.ViewFor(g, f.Id).EnemyBrigades.Single(b => b.Position.Equals(near.Position));
        Assert.Equal((viaSight.Faction, viaSight.SectionCount), (viaRecon.Faction, viaRecon.SectionCount));
    }

    [Fact]
    public void FOW_005_FOW_003_an_enemy_ST_FOB_or_HQ_on_a_revealed_hex_is_shown_while_the_reveal_lasts()
    {
        var (g, f, enemy) = Setup();
        var st = g.Locations.Single(l => l.Id == "far-" + enemy);
        st.Owner = enemy;
        var fob = g.Locations.Single(l => l.Id == "far-" + f.Id);
        fob.Owner = enemy; fob.Upgraded = true;
        var hq = g.Locations.Single(l => l.Id == "hq-" + enemy);
        Assert.DoesNotContain(g.FogOfWar!.ViewFor(g, f.Id).Locations, l => l.Id != "hq-" + f.Id);

        foreach (var l in new[] { st, fob, hq })
        {
            Active(g).Cp = 5;
            Active(g)._hand.Add("recon");
            Assert.True(Play(g, Target(l.Position)).Accepted);
            var shown = g.FogOfWar.ViewFor(g, f.Id).Locations.Single(v => v.Id == l.Id);
            Assert.Equal((l.Position, l.Owner, l.Type, true), (shown.Position, shown.Owner, shown.Type, shown.InSightNow));
        }
        Assert.Equal(LocationType.Fob, g.Locations.Single(l => l.Id == fob.Id).Type);
    }

    [Fact]
    public void FOW_005_the_reveal_is_the_players_only_the_opponents_view_is_unchanged()
    {
        var (g, f, enemy) = Setup();
        // Hexes the opponent cannot see: the middle of the map with the player's Brigade on it, and the player's own far ST.
        var far = g.Locations.Single(l => l.Id == "far-" + f.Id);
        far.Owner = f.Id;
        AddEnemy(g, f.Id, Mid);
        var hidden = Area(Mid).Concat(Area(far.Position)).Where(g.Map!.Contains).ToList();
        var sightBefore = g.FogOfWar!.VisibleHexes(g, enemy).ToList();
        Assert.All(hidden, h => Assert.DoesNotContain(h, sightBefore));
        Assert.True(Play(g, Target(Mid)).Accepted);
        Assert.True(Play(g, Target(far.Position)).Accepted);
        Assert.Contains(Mid, g.FogOfWar.VisibleHexes(g, f.Id));
        var sightAfter = g.FogOfWar.VisibleHexes(g, enemy);
        Assert.Equal(sightBefore, sightAfter);
        Assert.All(hidden, h => Assert.DoesNotContain(h, sightAfter));
        var view = g.FogOfWar.ViewFor(g, enemy);
        Assert.DoesNotContain(view.Locations, l => l.Id == far.Id);
        Assert.Empty(view.EnemyBrigades);
    }

    [Fact]
    public void FOW_008_the_reveal_lasts_the_rest_of_this_turn_and_through_the_enemys_next_turn_then_ends()
    {
        var (g, f, enemy) = Setup();
        AddEnemy(g, enemy, Mid);
        Assert.True(Play(g, Target(Mid)).Accepted);
        Assert.Contains(Mid, g.FogOfWar!.VisibleHexes(g, f.Id));
        Assert.Single(g.ReconReveals);

        EndTurn(g); // the player's turn ends: the reveal stays through the enemy's next turn
        Assert.Equal(enemy, g.ActiveFaction);
        Assert.Contains(Mid, g.FogOfWar.VisibleHexes(g, f.Id));
        Assert.Single(g.FogOfWar.ViewFor(g, f.Id).EnemyBrigades);
        Assert.Single(g.ReconReveals);

        EndTurn(g); // the enemy's turn ends: the reveal is gone
        Assert.Equal(f.Id, g.ActiveFaction);
        Assert.Empty(g.ReconReveals);
        Assert.DoesNotContain(Mid, g.FogOfWar.VisibleHexes(g, f.Id));
        Assert.Empty(g.FogOfWar.ViewFor(g, f.Id).EnemyBrigades);
        Assert.DoesNotContain("recon=", g.CanonicalText());
    }

    [Fact]
    public void FOW_008_two_Recons_played_in_different_turns_each_end_on_their_own_turn()
    {
        var (g, first, second) = Setup();
        var secondHex = At(3, 4);
        var firstHex = At(8, 3);
        Assert.True(Play(g, Target(firstHex)).Accepted);      // turn 1, lasts to the end of turn 2
        EndTurn(g);
        var other = Active(g);
        other._hand.Add("recon"); other.Cp = 5;
        Assert.True(Play(g, Target(secondHex)).Accepted);     // turn 2, lasts to the end of turn 3
        Assert.Equal(2, g.ReconReveals.Count);
        Assert.Contains(firstHex, g.FogOfWar!.VisibleHexes(g, first.Id));
        Assert.Contains(secondHex, g.FogOfWar.VisibleHexes(g, second));

        EndTurn(g);                                           // end of turn 2: only the first ends
        Assert.Equal(second, Assert.Single(g.ReconReveals).Faction);
        Assert.DoesNotContain(firstHex, g.FogOfWar.VisibleHexes(g, first.Id));
        Assert.Contains(secondHex, g.FogOfWar.VisibleHexes(g, second));

        EndTurn(g);                                           // end of turn 3: the second ends
        Assert.Empty(g.ReconReveals);
        Assert.DoesNotContain(secondHex, g.FogOfWar.VisibleHexes(g, second));
    }

    [Fact]
    public void FOW_008_two_Recons_played_in_the_same_turn_both_last_and_both_end_together()
    {
        var (g, f, _) = Setup();
        Assert.True(Play(g, Target(At(6, 3))).Accepted);
        Assert.True(Play(g, Target(At(3, 4))).Accepted);
        Assert.Equal(2, g.ReconReveals.Count);
        EndTurn(g);
        Assert.Equal(2, g.ReconReveals.Count);
        EndTurn(g);
        Assert.Empty(g.ReconReveals);
    }

    [Fact]
    public void FOW_009_Q_75_nothing_seen_only_through_Recon_is_remembered_so_it_is_hidden_again_when_the_reveal_ends()
    {
        // Open question Q-75 (whether a Recon sighting is remembered). The Story: shown while the reveal lasts, nothing written to sightings.
        var (g, f, enemy) = Setup();
        var st = g.Locations.Single(l => l.Id == "far-" + enemy);
        st.Owner = enemy;
        Assert.True(Play(g, Target(st.Position)).Accepted);
        Assert.Contains(g.FogOfWar!.ViewFor(g, f.Id).Locations, l => l.Id == st.Id);
        Assert.False(f.KnownLocations.ContainsKey(st.Id));
        EndTurn(g);
        Assert.False(f.KnownLocations.ContainsKey(st.Id));
        EndTurn(g);
        Assert.DoesNotContain(g.FogOfWar.ViewFor(g, f.Id).Locations, l => l.Id == st.Id);
    }

    [Fact]
    public void CRD_001_Recon_with_not_enough_CP_is_rejected_and_no_hex_is_revealed()
    {
        var (g, f, _) = Setup(cp: 0);
        var hash = g.ComputeHash();
        var result = Play(g, Target(Mid));
        Assert.False(result.Accepted);
        Assert.Equal(hash, g.ComputeHash());
        Assert.Empty(g.ReconReveals);
        Assert.DoesNotContain(Mid, g.FogOfWar!.VisibleHexes(g, f.Id));
        Assert.Contains("recon", f.Hand);
    }

    [Theory]
    [InlineData("")]
    [InlineData("6")]
    [InlineData("6,3,1")]
    [InlineData("a,b")]
    [InlineData("-1,3")]
    [InlineData("12,3")]
    [InlineData("6,8")]
    [InlineData("6, 3")]
    public void FOW_005_a_target_that_is_not_a_hex_on_the_map_is_rejected_and_changes_nothing(string target)
    {
        var (g, f, _) = Setup();
        var hash = g.ComputeHash();
        Assert.False(Play(g, target).Accepted);
        Assert.Equal(hash, g.ComputeHash());
        Assert.Equal(5, f.Cp);
        Assert.Contains("recon", f.Hand);
    }

    [Fact]
    public void CRD_008_DEC_121_Recon_is_accepted_while_a_battle_is_pending()
    {
        // The campaign state holds pending battles only (TRN-008); a battle in progress is played on the battle map, where this command cannot be sent.
        var (g, _, enemy) = Setup();
        var a = AddEnemy(g, enemy, At(5, 3));
        var b = AddEnemy(g, Active(g).Id, At(6, 3));
        g.StartBattle(a.Id, b.Id);
        Assert.Single(g.Battles);
        Assert.True(Play(g, Target(Mid)).Accepted);
    }

    [Fact]
    public void CRD_008_Recon_is_played_in_the_Actions_phase_only()
    {
        var (g, _, _) = Setup();
        Assert.Equal(TurnPhase.Actions, new PlayCardCommand(g.ActiveFaction, "recon", "6,3").RequiredPhase);
        Assert.False(g.ApplyCommand(new PlayCardCommand(Enemy(g), "recon", "6,3")).Accepted); // not the enemy's turn
    }

    [Fact]
    public void FOW_005_the_reveal_is_in_the_hash_only_while_it_lasts()
    {
        var (g, f, _) = Setup();
        var before = g.ComputeHash();
        Assert.DoesNotContain("recon=", g.CanonicalText());
        Assert.True(Play(g, "6,3").Accepted);
        var (c, r) = Mid.ToOffset();
        Assert.Contains("recon=" + f.Id + " at=" + c + "," + r + " until=2\n", g.CanonicalText());
        Assert.NotEqual(before, g.ComputeHash());
    }

    [Fact]
    public void FOW_005_FOW_008_DLV_013_TEC_008_replay_from_the_command_log_gives_the_same_hash_including_the_reveals()
    {
        var registry = CommandRegistry.CreateDefault();
        GameState g = null!;
        ulong seed;
        for (seed = 1; seed < 500; seed++)
        {
            g = NewGame(seed);
            if (Active(g).Hand.Contains("recon") && Active(g).Cp >= 1) break;
        }
        var f = Active(g);
        Assert.Contains("recon", f.Hand);
        Assert.True(g.ApplyCommand(new PlayCardCommand(f.Id, "recon", "6,3")).Accepted);
        Assert.Contains("recon=", g.CanonicalText());
        var mid = registry.ReadLog(registry.WriteLog(seed, g.Log));
        var midReplay = StartedGame.Replay(seed, mid.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));
        Assert.Equal(g.ComputeHash(), midReplay.ComputeHash()); // with the reveal still on
        EndTurn(g);
        EndTurn(g);
        Assert.DoesNotContain("recon=", g.CanonicalText());
        var run = registry.ReadLog(registry.WriteLog(seed, g.Log));
        var replayed = StartedGame.Replay(seed, run.Log, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));
        Assert.Equal(g.ComputeHash(), replayed.ComputeHash());
    }

    [Fact]
    public void CRD_010_the_shipped_Card_data_has_Recon_with_an_effect()
    {
        Assert.True(CardTable.LoadShipped().TryGet("recon", out var card));
        Assert.Equal("Recon", card.Name);
        Assert.NotNull(card.Effect);
    }
}
