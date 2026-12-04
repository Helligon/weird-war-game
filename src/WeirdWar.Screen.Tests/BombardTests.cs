using WeirdWar.Core;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class BombardTests
{
    private static readonly (int Column, int Row) EastHq = (2, 6);

    private static void Click(CampaignSession s, (int Column, int Row) hex)
    {
        var (x, y) = HexLayout.Centre(hex.Column, hex.Row);
        s.Scroll.CentreOn((x, y));
        float px = x - s.Scroll.X, py = ScreenLayout.PanelY + y - s.Scroll.Y;
        s.PointerDown(px, py);
        s.PointerUp(px, py);
    }

    private static ViewOwnBrigade Own(CampaignSession s, int number) =>
        s.State.FogOfWar!.ViewFor(s.State, s.State.ActiveFaction!).OwnBrigades.Single(b => b.Number == number);

    private static void Select(CampaignSession s, int number) => Click(s, Own(s, number).Position.ToOffset());

    /// <summary>East to move, with a west Brigade in sight and range of east's HQ.</summary>
    private static CampaignSession Spotted() => new CampaignSession(Situations.Build("spotted"));

    private static HashSet<(int, int)> HqTargets(CampaignSession s) =>
        Targets.Bombardment(s.State, "east", "hq-east").Select(h => h.ToOffset()).ToHashSet();

    /// <summary>The demo map with one east Brigade of the given Sections.</summary>
    private static CampaignSession Custom(params string[] sections)
    {
        var parameters = ParameterTable.LoadShippedDemo();
        var map = MapImporter.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "demo-map.json")), parameters);
        var scenario = Scenario.Parse("{\"version\":1,\"brigades\":[{\"faction\":\"east\",\"at\":[4,6],\"sections\":["
            + string.Join(",", sections.Select(x => "\"" + x + "\"")) + "]},"
            + "{\"faction\":\"west\",\"at\":[15,5],\"sections\":[\"riflemen\"]}]}");
        return new CampaignSession(scenario.Start(DemoGame.Seed, map, SectionTypeTable.LoadShipped(), parameters,
            cards: CardTable.LoadShipped()));
    }

    [Theory]
    [InlineData("field-gun", "field-gun", "medic")]      // Artillery
    [InlineData("field-gun", "medic", "sappers")]        // Support
    [InlineData("field-gun", "riflemen", "medic")]       // Combined
    [InlineData("field-gun", "riflemen", "riflemen")]    // Infantry
    public void SCR_005_a_brigade_with_an_artillery_section_has_the_button(string first, string second, string third)
    {
        var s = Custom(first, second, third);
        Select(s, 1);

        Assert.NotNull(s.Panel);
        Assert.True(s.CanBombard);
    }

    [Theory]
    [InlineData("riflemen", "riflemen", "snipers")]
    [InlineData("heavy-infantry", "heavy-infantry", "shotgunners")]
    [InlineData("riflemen", "medic", "heavy-infantry")]
    [InlineData("medic", "medic", "sappers")]
    public void SCR_005_a_brigade_with_no_artillery_section_has_no_button(string first, string second, string third)
    {
        var s = Custom(first, second, third);
        Select(s, 1);

        Assert.NotNull(s.Panel);
        Assert.False(s.CanBombard);
    }

    [Fact]
    public void SCR_005_the_own_hq_can_be_selected_and_has_the_button()
    {
        var s = new CampaignSession(DemoGame.Start());
        Assert.False(s.CanBombard);

        Click(s, EastHq);

        Assert.True(s.HqSelected);
        Assert.Null(s.Panel);
        Assert.Equal(EastHq, s.SelectedHex);
        Assert.True(s.CanBombard);
        Assert.Empty(s.MoveHexes);
        Assert.Equal("YOUR HQ: PRESS BOMBARD, OR CLICK A BRIGADE", s.BottomLine);
    }

    [Fact]
    public void SCR_005_a_fob_has_no_button()
    {
        var s = new CampaignSession(DemoGame.Start());
        // East takes a Command territory for CP, then turns pass until it can place a New FOB Card.
        Select(s, 1);
        Click(s, (6, 2));
        CardTarget? place = null;
        for (var turn = 0; turn < 200 && place == null; turn++)
        {
            while (s.MustDiscard) Assert.True(s.Discard(s.Hand.First(c => c.Id != "newFob").Id));
            if (s.State.ActiveFaction == "east" && s.Hand.Any(c => c.Id == "newFob"))
                place = CardTargets.Of(s.State, "east", "newFob").Targets.FirstOrDefault();
            if (place != null) break;
            Assert.True(s.EndTurn());
        }
        Assert.NotNull(place);
        Assert.True(s.Send(place!.Command));
        var fob = s.State.Locations.Single(l => l.Type == LocationType.Fob && l.Owner == "east").Position;
        Assert.DoesNotContain(s.State.Brigades, b => b.Position == fob);

        Click(s, fob.ToOffset());

        Assert.False(s.HqSelected);
        Assert.False(s.CanBombard);
    }

    [Fact]
    public void SCR_005_an_hq_under_a_brigade_is_reached_by_a_second_click()
    {
        var s = new CampaignSession(DemoGame.Start());
        Assert.True(s.Send(new MoveBrigadeCommand("east", Own(s, 2).Id, new[] { HexCoord.FromOffset(EastHq.Column, EastHq.Row) })));

        Click(s, EastHq);
        Assert.NotNull(s.Panel);
        Click(s, EastHq);

        Assert.True(s.HqSelected);
        Click(s, EastHq);
        Assert.NotNull(s.Panel);
    }

    [Fact]
    public void SCR_005_SCR_001_pressing_bombard_marks_the_cores_targets_in_place_of_the_moves()
    {
        var s = Spotted();
        Click(s, EastHq);
        Assert.Empty(s.TargetHexes);
        var revision = s.Revision;

        s.Bombard();

        Assert.True(s.Targeting);
        Assert.NotEmpty(s.TargetHexes);
        Assert.Equal(HqTargets(s), s.TargetHexes.ToHashSet());
        Assert.Empty(s.MoveHexes);
        Assert.Equal("CLICK A RED HEX TO SHELL IT, OR PRESS CANCEL", s.BottomLine);
        Assert.NotEqual(revision, s.Revision);
    }

    [Fact]
    public void SCR_005_clicking_a_marked_hex_sends_the_bombard_command_of_the_hq()
    {
        var s = Spotted();
        Click(s, EastHq);
        s.Bombard();
        var (column, row) = s.TargetHexes[0];

        Click(s, (column, row));

        Assert.Equal(new BombardCommand("east", "hq-east", HexCoord.FromOffset(column, row)), s.State.Log.Entries.Last().Command);
        Assert.False(s.Targeting);
        Assert.Empty(s.TargetHexes);
        Assert.True(s.HqSelected);
    }

    [Fact]
    public void SCR_005_clicking_a_marked_hex_sends_the_bombard_command_of_the_brigade()
    {
        var s = new CampaignSession(Situations.Build("gun-target"));
        Select(s, 2);
        var id = Own(s, 2).Id;
        s.Bombard();
        Assert.Equal(Targets.Bombardment(s.State, "east", id).Select(h => h.ToOffset()).ToHashSet(), s.TargetHexes.ToHashSet());
        var (column, row) = s.TargetHexes[0];

        Click(s, (column, row));

        Assert.Equal(new BombardCommand("east", null, HexCoord.FromOffset(column, row), id), s.State.Log.Entries.Last().Command);
        Assert.False(s.Targeting);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SCR_005_backing_out_leaves_the_state_unchanged(bool byButton)
    {
        var s = Spotted();
        Click(s, EastHq);
        s.Bombard();
        var hash = s.State.ComputeHash();
        var log = s.State.Log.Count;
        var revision = s.Revision;

        // The button again, or the key.
        if (byButton) s.Bombard();
        else s.CancelTargeting();

        Assert.False(s.Targeting);
        Assert.True(s.HqSelected);
        Assert.Equal(hash, s.State.ComputeHash());
        Assert.Equal(log, s.State.Log.Count);
        Assert.NotEqual(revision, s.Revision);
    }

    [Fact]
    public void SCR_005_clicking_an_unmarked_hex_backs_out_and_sends_nothing()
    {
        var s = Spotted();
        Click(s, EastHq);
        s.Bombard();
        var hash = s.State.ComputeHash();

        Click(s, Own(s, 1).Position.ToOffset());

        Assert.False(s.Targeting);
        Assert.True(s.HqSelected);
        Assert.Equal(hash, s.State.ComputeHash());
    }

    [Fact]
    public void SCR_012_BOM_029_with_no_target_the_bottom_bar_says_what_is_needed()
    {
        var s = new CampaignSession(DemoGame.Start());
        Select(s, 2);
        var revision = s.Revision;

        s.Bombard();

        Assert.False(s.Targeting);
        Assert.Equal("NO TARGET: NO ENEMY IN SIGHT THAT 2ND SUPPORT CAN SHELL", s.BottomLine);
        Assert.NotEqual(revision, s.Revision);
        // Not from the selected Brigade, for which the HQ's hex is a move.
        s = new CampaignSession(DemoGame.Start());
        Click(s, EastHq);
        s.Bombard();
        Assert.Equal("NO TARGET: NO ENEMY IN SIGHT THAT YOUR HQ CAN SHELL", s.BottomLine);
    }

    [Fact]
    public void SCR_012_a_shooter_that_cannot_fire_says_why_without_rule_ids()
    {
        var s = Spotted();
        Click(s, EastHq);
        s.Bombard();
        Click(s, s.TargetHexes[0]);
        var revision = s.Revision;

        s.Bombard();

        Assert.False(s.Targeting);
        Assert.Equal("Your HQ is still reloading (P-BOM-04)", s.BottomLine);
        Assert.NotEqual(revision, s.Revision);
    }

    [Fact]
    public void SCR_012_a_refused_bombard_command_shows_the_cores_reason_without_rule_ids()
    {
        var s = Spotted();
        var command = new BombardCommand("east", "hq-east", HexCoord.FromOffset(19, 11));

        Assert.False(s.Send(command));

        Assert.Equal(ScreenText.Refusal(s.State, "east", command.Validate(s.State)!), s.BottomLine);
        Assert.DoesNotContain("BOM-0", s.BottomLine);
    }

    [Fact]
    public void SCR_005_the_turn_passing_ends_targeting()
    {
        var s = Spotted();
        Click(s, EastHq);
        s.Bombard();

        s.EndTurn();

        Assert.False(s.Targeting);
        Assert.False(s.HqSelected);
        Assert.Empty(s.TargetHexes);
    }

    [Fact]
    public void SCR_005_a_game_played_with_screen_actions_alone_damages_an_enemy()
    {
        var s = new CampaignSession(DemoGame.Start());
        void Move(int number, (int Column, int Row) to)
        {
            Select(s, number);
            Click(s, to);
            Assert.Equal(to, Own(s, number).Position.ToOffset());
        }
        void End()
        {
            if (s.MustDiscard) Assert.True(s.Discard(s.Hand[0].Id));
            Assert.True(s.EndTurn());
        }

        Move(1, (6, 2));
        End();
        Move(1, (9, 7));
        End();
        End();
        Move(1, (5, 5));
        End();

        var enemy = s.State.Brigades.Single(b => b.Faction == "west" && b.Position == HexCoord.FromOffset(5, 5));
        var before = enemy.Sections.Sum(x => x.Health);
        Click(s, EastHq);
        s.Bombard();
        Click(s, (5, 5));

        Assert.True(enemy.Sections.Sum(x => x.Health) < before);
        Assert.IsType<BombardCommand>(s.State.Log.Entries.Last().Command);
    }

    [Fact]
    public void SCR_005_each_target_hex_has_a_red_outline_and_tint()
    {
        var s = Spotted();
        Click(s, EastHq);
        s.Bombard();
        var plain = MapPainter.Paint(s.Map());

        var painted = MapPainter.Paint(s.Map(), null, null, s.TargetHexes);

        foreach (var (column, row) in s.TargetHexes)
        {
            var (cx, cy) = HexLayout.Centre(column, row);
            Assert.Equal(MapPainter.TargetRed, painted.At(cx, cy - HexLayout.Height / 2));
            Assert.NotEqual(plain.At(cx - 36, cy), painted.At(cx - 36, cy));
        }
    }
}
