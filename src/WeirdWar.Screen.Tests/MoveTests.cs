using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class MoveTests
{
    private const string SelectHint = "CLICK ONE OF YOUR BRIGADES TO SELECT IT";

    private static CampaignSession Start() => new CampaignSession(DemoGame.Start());

    private static ViewOwnBrigade Own(CampaignSession s, int number) =>
        s.State.FogOfWar!.ViewFor(s.State, s.State.ActiveFaction!).OwnBrigades.Single(b => b.Number == number);

    private static void Click(CampaignSession s, (int Column, int Row) hex)
    {
        var (x, y) = HexLayout.Centre(hex.Column, hex.Row);
        s.Scroll.CentreOn((x, y));
        float px = x - s.Scroll.X, py = ScreenLayout.PanelY + y - s.Scroll.Y;
        s.PointerDown(px, py);
        s.PointerUp(px, py);
    }

    private static void Select(CampaignSession s, int number) => Click(s, Own(s, number).Position.ToOffset());

    private static HashSet<(int, int)> Offsets(IEnumerable<ReachedHex> hexes) => hexes.Select(h => h.Hex.ToOffset()).ToHashSet();

    private static BrigadeReach ReachOf(CampaignSession s, int number) =>
        Reach.Of(s.State, s.State.ActiveFaction!, Own(s, number).Id);

    [Fact]
    public void SCR_015_SCR_001_the_outlined_hexes_are_the_cores_moves_less_the_own_hex()
    {
        var s = Start();
        var own = Own(s, 1);
        var reach = ReachOf(s, 1);
        // The core offers an out-and-back order to the own hex.
        Assert.Contains(reach.Moves, m => m.Hex == own.Position);

        Select(s, 1);

        Assert.Equal(Offsets(reach.Moves.Where(m => m.Hex != own.Position)), s.MoveHexes.ToHashSet());
        Assert.DoesNotContain(own.Position.ToOffset(), s.MoveHexes);
    }

    [Fact]
    public void SCR_015_nothing_is_outlined_without_a_selection()
    {
        Assert.Empty(Start().MoveHexes);
    }

    [Fact]
    public void SCR_015_clicking_the_selected_brigades_own_hex_sends_nothing()
    {
        var s = Start();
        Select(s, 1);
        var log = s.State.Log.Count;

        Select(s, 1);

        Assert.Equal(log, s.State.Log.Count);
        Assert.Equal("1ST INFANTRY", s.Panel!.Title);
    }

    [Fact]
    public void SCR_006_clicking_an_outlined_hex_sends_the_move_with_its_path_and_redraws_from_the_core()
    {
        var s = Start();
        Select(s, 1);
        var own = Own(s, 1);
        var target = ReachOf(s, 1).Moves.Where(m => m.Hex != own.Position).OrderByDescending(m => m.Path.Count).First();
        var revision = s.Revision;

        Click(s, target.Hex.ToOffset());

        Assert.Equal(new MoveBrigadeCommand("east", own.Id, target.Path), s.State.Log.Entries.Last().Command);
        Assert.Equal(target.Hex.ToOffset(), s.SelectedHex);
        Assert.Contains(s.Map().Brigades, b => (b.Column, b.Row) == target.Hex.ToOffset());
        Assert.Equal(Offsets(ReachOf(s, 1).Moves.Where(m => m.Hex != target.Hex)), s.MoveHexes.ToHashSet());
        Assert.NotEqual(revision, s.Revision);
    }

    [Fact]
    public void SCR_001_a_hex_the_core_does_not_offer_sends_nothing_and_leaves_a_next_step()
    {
        var s = Start();
        Select(s, 1);
        var log = s.State.Log.Count;
        var nowhere = s.Map().Hexes.First(h => h.Terrain == TerrainType.Sea);

        Click(s, (nowhere.Column, nowhere.Row));

        Assert.Equal(log, s.State.Log.Count);
        Assert.Null(s.Panel);
        Assert.Equal(SelectHint, s.BottomLine);
    }

    [Fact]
    public void SCR_007_an_attack_hex_is_marked_red_not_gold_and_clicking_it_starts_a_battle()
    {
        var s = new CampaignSession(Situations.Build("contact"));
        var number = s.State.FogOfWar!.ViewFor(s.State, s.State.ActiveFaction!).OwnBrigades
            .First(b => Reach.Of(s.State, s.State.ActiveFaction!, b.Id).Attacks.Count > 0).Number;
        var attack = ReachOf(s, number).Attacks[0].Hex.ToOffset();
        Select(s, number);
        var log = s.State.Log.Count;

        Assert.DoesNotContain(attack, s.MoveHexes);
        Assert.Contains(attack, s.TargetHexes);
        Click(s, attack);

        Assert.Equal(log + 1, s.State.Log.Count);
        Assert.Single(s.State.Battles);
    }

    [Fact]
    public void SCR_012_with_nothing_wrong_the_bottom_bar_says_what_to_do()
    {
        var s = Start();
        Assert.Equal(SelectHint, s.BottomLine);

        Select(s, 1);

        Assert.Equal("GOLD OUTLINE: WHERE 1ST INFANTRY CAN MOVE", s.BottomLine);
    }

    [Fact]
    public void SCR_012_a_brigade_with_nowhere_to_go_says_so()
    {
        var s = Start();
        Select(s, 1);
        // Moved until the core offers it nowhere.
        for (var i = 0; i < 100 && s.MoveHexes.Count > 0; i++) Click(s, s.MoveHexes[0]);

        Assert.Empty(s.MoveHexes);
        Assert.Equal("1ST INFANTRY CANNOT MOVE NOW. CLICK ANOTHER BRIGADE", s.BottomLine);
    }

    [Fact]
    public void SCR_012_a_refused_command_shows_the_cores_reason_until_the_next_click()
    {
        var s = Start();
        var command = new MoveBrigadeCommand("east", Own(s, 1).Id, new[] { HexCoord.FromOffset(15, 5) });
        var reason = command.Validate(s.State)!;
        var revision = s.Revision;

        Assert.False(s.Send(command));

        Assert.Equal(ScreenText.Refusal(s.State, "east", reason), s.BottomLine);
        Assert.NotEqual(revision, s.Revision);
        Select(s, 1);
        Assert.StartsWith("GOLD OUTLINE", s.BottomLine);
    }

    [Fact]
    public void SCR_012_a_refusal_does_not_carry_over_to_the_next_turn()
    {
        var s = Start();
        Assert.False(s.Send(new MoveBrigadeCommand("east", 999, Array.Empty<HexCoord>())));

        Assert.True(s.Send(new EndTurnCommand("east")));
        s.Sync();

        Assert.Equal(SelectHint, s.BottomLine);
    }

    [Fact]
    public void SCR_016_the_turn_passing_clears_a_selection()
    {
        var s = Start();
        Select(s, 1);

        s.Send(new EndTurnCommand("east"));
        s.Sync();
        Assert.Null(s.Panel);
        s.Send(new EndTurnCommand("west"));
        s.Sync();

        Assert.Null(s.Panel);
        Assert.Null(s.SelectedHex);
    }

    [Fact]
    public void SCR_003_a_selected_brigade_that_is_gone_is_no_longer_selected()
    {
        var s = Start();
        Select(s, 2);
        // East's 2nd Brigade gives all its Sections away and is disbanded.
        foreach (var command in new ICommand[]
        {
            Move(1, (4, 5), (3, 4), (2, 4)),
            new TransferSectionCommand("east", 2, 0, 1),
            Move(3, (2, 7), (2, 6)),
            new TransferSectionCommand("east", 2, 0, 3),
            new TransferSectionCommand("east", 2, 0, 3),
        })
            Assert.True(s.Send(command));

        Assert.Null(s.Panel);
        Assert.Null(s.SelectedHex);
        Assert.Empty(s.MoveHexes);
        Assert.Equal(SelectHint, s.BottomLine);

        static ICommand Move(int brigade, params (int Column, int Row)[] path) =>
            new MoveBrigadeCommand("east", brigade, path.Select(p => HexCoord.FromOffset(p.Column, p.Row)));
    }

    [Fact]
    public void SCR_015_the_reach_is_outlined_round_its_outer_edge_only_with_a_faint_tint()
    {
        var s = Start();
        Select(s, 1);
        var own = s.SelectedHex!.Value;
        var plain = MapPainter.Paint(s.Map(), own);

        var painted = MapPainter.Paint(s.Map(), s.SelectedHex, s.MoveHexes);

        var reachable = s.MoveHexes.ToHashSet();
        var area = reachable.Append(own).ToHashSet();
        var (outer, between) = (0, 0);
        foreach (var hex in s.Map().Hexes)
        {
            var (c, r) = (hex.Column, hex.Row);
            var (cx, cy) = HexLayout.Centre(c, r);
            var up = r - 1 + (c & 1);
            // A point in the outline block on each of the six edges, and the hex across it. The slanted edges are
            // sampled in the block just past a quarter of the height, above and below the middle.
            const int block = MapPainter.Block, halfHeight = HexLayout.Height / 2;
            const int slant = HexLayout.Height / 4 + 1;
            const int side = HexLayout.Width * 3 / 8;
            var edges = new[]
            {
                (X: cx, Y: cy - halfHeight, Next: (c, r - 1)),
                (X: cx, Y: cy + halfHeight - block, Next: (c, r + 1)),
                (X: cx - side, Y: cy - slant, Next: (c - 1, up)),
                (X: cx + side - block, Y: cy - slant, Next: (c + 1, up)),
                (X: cx - side, Y: cy + slant - block, Next: (c - 1, up + 1)),
                (X: cx + side - block, Y: cy + slant - block, Next: (c + 1, up + 1)),
            };
            foreach (var edge in edges)
            {
                if (area.Contains((c, r)) && !area.Contains(edge.Next))
                {
                    Assert.Equal(MapPainter.ReachEdge, painted.At(edge.X, edge.Y));
                    outer++;
                    continue;
                }
                Assert.NotEqual(MapPainter.ReachEdge, painted.At(edge.X, edge.Y));
                if (area.Contains((c, r))) between++;
            }
            // DEC-162: two blocks where the line runs, then the hex's own fill.
            if (area.Contains((c, r)) && !area.Contains((c, r - 1)))
                Assert.Equal(MapPainter.ReachEdge, painted.At(cx, cy - halfHeight + block));
            Assert.NotEqual(MapPainter.ReachEdge, painted.At(cx, cy - halfHeight + 2 * block));
            var inner = (X: cx - side + 3 * block, Y: cy);
            var lift = Brightness(painted.At(inner.X, inner.Y)) - Brightness(plain.At(inner.X, inner.Y));
            if (reachable.Contains((c, r))) Assert.InRange(lift, 1, 30);
            else Assert.Equal(0, lift);
        }

        Assert.True(outer > 0 && between > 0);
        Assert.True(Brightness(MapPainter.ReachEdge) < Brightness(MapPainter.ReachGold));

        static int Brightness(int rgb) => (rgb >> 16) + ((rgb >> 8) & 255) + (rgb & 255);
    }

    [Theory]
    [InlineData("start", 1)]
    [InlineData("contact", 1)]
    public void SCR_015_each_hex_the_brigade_can_move_to_has_a_gold_centre_dot_and_no_other(string situation, int number)
    {
        var s = new CampaignSession(Situations.Build(situation));
        Select(s, number);
        var reachable = s.MoveHexes.ToHashSet();
        Assert.NotEmpty(reachable);

        var painted = MapPainter.Paint(s.Map(), s.SelectedHex, s.MoveHexes, s.TargetHexes);

        foreach (var hex in s.Map().Hexes)
        {
            var (cx, cy) = HexLayout.Centre(hex.Column, hex.Row);
            var dot = painted.At(cx, cy) == MapPainter.ReachGold;
            Assert.Equal(reachable.Contains((hex.Column, hex.Row)), dot);
        }
    }
}
