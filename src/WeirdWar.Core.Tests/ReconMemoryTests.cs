using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

/// <summary>CD1-231: what a Recon reveal showed is remembered after it ends (FOW-005, FOW-008, FOW-009, FOW-014, FOW-018, FOW-019, FOW-020, DEC-130, DEC-132).</summary>
public class ReconMemoryTests
{
    private const string TypesJson =
        "{\"version\":1,\"sectionTypes\":{" +
        "\"infantry\":{\"class\":\"Infantry\",\"spCost\":10,\"healthPerUnit\":1,\"maxUnits\":10,\"health\":10,\"sight\":1,\"capacityContribution\":35,\"consumptionPerHex\":1,\"attack\":1,\"target\":\"soft\",\"weapon\":\"ordinary\",\"defence\":0}}}";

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
        "P-BRG-01 = min=3 max=5\nP-BRG-06 = 1\nP-BRG-07 = 7\nP-BRG-03 = base=1 step=1\nP-BRG-05 = 3\nP-BRG-09 = 90\nP-RES-05 = 50\nP-RES-06 = 0\nP-RES-01 = 5\nP-RES-02 = 2\nP-RES-04 = 3\nP-RES-07 = 10\n" +
        "P-FOW-03 = hq=3 fob=2 major=2 command=1 supply=1\nP-MAP-02 = minus=1 min=1\nP-SUP-01 = 0.75\nP-SUP-02 = 0.25\nP-SUP-08 = 1\nP-SUP-10 = 2\nP-TRN-02 = 1\nP-MAP-09 = hq=40 fob=20\nP-MAP-11 = 0.10\nP-MAP-12 = 0.10\nP-MAP-01 = 0.5\nP-BOM-01 = fieldgun=5\nP-BOM-03 = hq=2 fieldgun=2\nP-BOM-02 = damage=6 morale=10 fieldgun=4\nP-BOM-05 = 0.25\nP-MAP-07 = 0.25\nP-BOM-04 = 1\nP-BOM-06 = 4\nP-MAP-03 = sp=5 cp=1 cpStep=1\nP-MAP-14 = 1\n" +
        "P-TAG-01 = 4\nP-UPK-01 = 0\nP-UPK-02 = infantry=1 artillery=2 heavy=3 support=1 strange=4 combined=2\nP-UPK-03 = min=0.10 max=0.20\nP-OFF-04 = 3\nP-DEP-02 = 2\nP-BIN-01 = 1\nP-MOR-01 = 50\nP-MOR-07 = 10\nP-CRD-01 = 5\nP-TRN-01 = 1\nP-CRD-02 = 1\nP-CRD-03 = 8";

    private static GameState NewGame(ulong seed = 7)
        => StartedGame.New(seed, MapImporter.Parse(MapJson), SectionTypeTable.Parse(TypesJson), ParameterTable.Parse(Params), CardTable.Parse(CardsJson));

    private static FactionState Of(GameState g, string id) => g.Factions.Single(f => f.Id == id);
    private static HexCoord At(int c, int r) => HexCoord.FromOffset(c, r);
    private static string Target(HexCoord h) { var (c, r) = h.ToOffset(); return c + "," + r; }
    private static readonly HexCoord Mid = At(6, 3);

    private static (GameState g, FactionState f, string enemy) Setup()
    {
        var g = NewGame();
        var f = Of(g, g.ActiveFaction!);
        f._hand.Clear();
        f._hand.AddRange(new[] { "recon", "recon", "alpha" });
        f.Cp = 5;
        return (g, f, g.ActiveFaction == "east" ? "west" : "east");
    }

    private static void Play(GameState g, HexCoord at) => Assert.True(g.ApplyCommand(new PlayCardCommand(g.ActiveFaction, "recon", Target(at))).Accepted);
    private static void EndTurn(GameState g) => Assert.True(g.ApplyCommand(new EndTurnCommand(g.ActiveFaction)).Accepted);
    private static void EndReveal(GameState g) { EndTurn(g); EndTurn(g); Assert.Empty(g.ReconReveals); }

    private static Brigade AddEnemy(GameState g, string faction, HexCoord at)
    {
        var b = new Brigade(g.TakeBrigadeId(), faction, 55, at, new List<Section> { new Section("infantry", 10), new Section("infantry", 7) });
        g.AddBrigade(b);
        return b;
    }

    private static IEnumerable<ViewLocation> Locs(GameState g, string f) => g.FogOfWar!.ViewFor(g, f).Locations;

    [Fact]
    public void FOW_005_FOW_009_an_ST_Recon_showed_is_still_listed_with_its_owner_after_the_reveal_ends()
    {
        var (g, f, enemy) = Setup();
        var st = g.Locations.Single(l => l.Id == "far-" + enemy);
        st.Owner = enemy;
        Assert.DoesNotContain(Locs(g, f.Id), l => l.Id == st.Id);
        Play(g, st.Position);
        EndReveal(g);
        var shown = Locs(g, f.Id).Single(l => l.Id == st.Id);
        Assert.Equal((enemy, false), (shown.Owner, shown.InSightNow));
        Assert.DoesNotContain(st.Position, g.FogOfWar!.VisibleHexes(g, f.Id));
    }

    [Fact]
    public void FOW_009_FOW_014_an_upgrade_after_the_reveal_ends_stays_hidden_so_the_type_and_owner_are_as_Recon_showed_them()
    {
        var (g, f, enemy) = Setup();
        var st = g.Locations.Single(l => l.Id == "far-" + enemy);
        st.Owner = enemy;
        Play(g, st.Position);
        EndReveal(g);
        st.Upgraded = true; st.Owner = null;
        var shown = Locs(g, f.Id).Single(l => l.Id == st.Id);
        Assert.Equal((enemy, LocationType.Command), (shown.Owner, shown.Type));
    }

    [Fact]
    public void FOW_008_FOW_018_a_Brigade_Recon_showed_keeps_its_label_after_the_reveal_and_after_it_is_identified()
    {
        var (g, f, enemy) = Setup();
        var first = AddEnemy(g, enemy, Mid);
        Play(g, Mid);
        var label = g.FogOfWar!.ViewFor(g, f.Id).EnemyBrigades.Single().Label;
        Assert.Equal(enemy + " 1", label);
        EndReveal(g);
        Assert.Equal(label, g.FogOfWar.ViewFor(g, f.Id).EnemyBrigades.Single().Label);
        // Identified later: the label is unchanged.
        first.Position = g.Brigades.Single(b => b.Faction == f.Id).Position.Neighbours().First(g.Map!.Contains);
        g.UpdateKnowledge(f.Id);
        var view = g.FogOfWar.ViewFor(g, f.Id).EnemyBrigades.Single();
        Assert.True(view.InIdentifyingRange);
        Assert.Equal(label, view.Label);
    }

    [Fact]
    public void FOW_008_FOW_020_a_Brigade_Recon_showed_is_listed_at_the_hex_Recon_showed_it_until_it_is_spotted_elsewhere()
    {
        var (g, f, enemy) = Setup();
        var b = AddEnemy(g, enemy, Mid);
        Play(g, Mid);
        EndReveal(g);
        b.Position = At(10, 3); // moves out of sight
        g.UpdateKnowledge(f.Id);
        Assert.Equal(Mid, g.FogOfWar!.ViewFor(g, f.Id).EnemyBrigades.Single().Position);
        // Spotted elsewhere (a new Recon): listed there only.
        Play(g, At(10, 3));
        Assert.Equal(At(10, 3), g.FogOfWar.ViewFor(g, f.Id).EnemyBrigades.Single().Position);
    }

    [Fact]
    public void FOW_008_DEC_132_a_Brigade_Recon_showed_clears_once_the_viewer_sees_the_hex_empty()
    {
        var (g, f, enemy) = Setup();
        var b = AddEnemy(g, enemy, Mid);
        Play(g, Mid);
        b.Position = At(10, 3); // leaves while the reveal lasts: the revealed hex is seen empty
        g.UpdateKnowledge(f.Id);
        Assert.Null(g.FogOfWar!.ViewFor(g, f.Id).EnemyBrigades.Single().Position);
    }

    [Fact]
    public void FOW_008_FOW_012_DEC_132_a_never_identified_Brigade_Recon_showed_has_label_faction_and_hex_only_once_the_reveal_ends()
    {
        var (g, f, enemy) = Setup();
        AddEnemy(g, enemy, Mid);
        Play(g, Mid);
        Assert.Equal(2, g.FogOfWar!.ViewFor(g, f.Id).EnemyBrigades.Single().SectionCount); // in view: spotted, count shown
        EndReveal(g);
        var v = g.FogOfWar.ViewFor(g, f.Id).EnemyBrigades.Single();
        Assert.Equal((enemy, Mid, enemy + " 1"), (v.Faction, v.Position, v.Label));
        Assert.Null(v.SectionCount);
        Assert.Null(v.Sections);
        Assert.Null(v.Title);
        Assert.Null(v.Name);
        Assert.Empty(f.IdentifiedBrigades);
    }

    [Fact]
    public void FOW_008_FOW_019_an_identified_Brigade_Recon_shows_elsewhere_keeps_its_last_seen_values_and_gets_the_Recon_hex()
    {
        var (g, f, enemy) = Setup();
        var own = g.Brigades.Single(b => b.Faction == f.Id);
        var b = AddEnemy(g, enemy, own.Position.Neighbours().First(g.Map!.Contains));
        g.UpdateKnowledge(f.Id);
        Assert.True(f.IdentifiedBrigades.ContainsKey(b.Id));
        var kept = f.IdentifiedBrigades[b.Id].Select(s => (s.TypeId, s.Health)).ToList();
        var name = g.FogOfWar!.ViewFor(g, f.Id).EnemyBrigades.Single().Name;
        b.Position = Mid;
        Play(g, Mid);
        EndReveal(g);
        var v = g.FogOfWar.ViewFor(g, f.Id).EnemyBrigades.Single();
        Assert.Equal(Mid, v.Position);
        Assert.Equal(kept, f.IdentifiedBrigades[b.Id].Select(s => (s.TypeId, s.Health)).ToList());
        Assert.Equal(kept, v.Sections!.Select(s => (s.TypeId, s.Health)).ToList());
        Assert.Equal(kept.Count, v.SectionCount);
        Assert.Equal(name, v.Name);
        Assert.Equal(Mid, f.LastKnownHexes[b.Id]);
    }

    [Fact]
    public void Recon_MUL_014_a_Recon_changes_no_other_Factions_record()
    {
        // The opponent's record after the same turns with and without the Recon: only the player's own record may differ.
        string Opponent(bool recon)
        {
            var (g, f, enemy) = Setup();
            // The Recon shows the player's own Brigade and far ST, which the opponent has never seen, so a leak would show in its record.
            var far = g.Locations.Single(l => l.Id == "far-" + f.Id);
            far.Owner = f.Id;
            AddEnemy(g, f.Id, Mid);
            if (recon) { Play(g, Mid); Play(g, far.Position); }
            EndReveal(g);
            var other = Of(g, enemy);
            return string.Join("|", other.KnownLocations.OrderBy(k => k.Key).Select(k => k.Key + k.Value.Owner + k.Value.Type))
                + "#" + string.Join("|", other.EnemyLabels.Select(l => l.Key + l.Value.ToString()))
                + "#" + string.Join("|", other.LastKnownHexes.Select(l => l.Key + l.Value.ToString()))
                + "#" + string.Join("|", other.IdentifiedBrigades.Keys);
        }
        Assert.Equal(Opponent(false), Opponent(true));
    }

    [Fact]
    public void TEC_019_running_the_same_Recon_setup_twice_gives_the_same_remembered_locations_and_Brigades_and_hash()
    {
        string Run()
        {
            var (g, f, enemy) = Setup();
            g.Locations.Single(l => l.Id == "far-" + enemy).Owner = enemy;
            AddEnemy(g, enemy, Mid);
            Play(g, Mid);
            Play(g, g.Locations.Single(l => l.Id == "far-" + enemy).Position);
            EndReveal(g);
            return string.Join("|", f.KnownLocations.OrderBy(k => k.Key).Select(k => k.Key + k.Value.Owner + k.Value.Type))
                + "#" + string.Join("|", f.EnemyLabels.Select(l => l.Key + l.Value.ToString()))
                + "#" + string.Join("|", f.LastKnownHexes.Select(l => l.Key + l.Value.ToString())) + "#" + g.ComputeHash();
        }
        Assert.Equal(Run(), Run());
    }
}
