using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Simulation;
using WeirdWar.Screen;
using WeirdWar.Unity.Editor;

namespace WeirdWar.Unity.Tests
{
    public sealed class CampaignScreenTests
    {
        [Test]
        public void TEC_016_the_editor_loads_the_core_dll_and_the_demo_game_finds_its_data()
        {
            StringAssert.EndsWith("WeirdWar.Core.dll", typeof(DemoGame).Assembly.Location);
            Assert.AreEqual("east", DemoGame.Start().ActiveFaction);
        }

        [Test]
        public void SCR_001_the_screen_shows_whose_turn_the_core_says_it_is()
        {
            var root = new VisualElement();

            CampaignScreen.Show(root, new CampaignSession(DemoGame.Start()));

            Assert.AreEqual("EAST'S TURN", root.Q<Label>(CampaignScreen.TurnLabelName).text);
        }

        [Test]
        public void SCR_007_SCR_008_a_battle_shows_the_defenders_banner_and_choices_and_no_auto_resolve()
        {
            var state = Situations.Build("contact");
            var attacker = state.Brigades.First(b => b.Faction == "east" && Reach.Of(state, "east", b.Id).Attacks.Count > 0);
            var path = Reach.Of(state, "east", attacker.Id).Attacks[0].Path;
            Assert.IsTrue(state.ApplyCommand(new MoveBrigadeCommand("east", attacker.Id, path)).Accepted);
            var root = new VisualElement();

            CampaignScreen.Show(root, new CampaignSession(state));

            Assert.AreEqual("WEST CHOOSES", root.Q<Label>(CampaignScreen.TurnLabelName).text);
            Assert.IsNotNull(root.Q(CampaignScreen.BannerName));
            Assert.IsNotNull(root.Q<Button>(CampaignScreen.FightName));
            Assert.IsNotNull(root.Q<Button>(CampaignScreen.RetreatName));
            Assert.IsNotNull(root.Q<Button>(CampaignScreen.OfferName));
        }

        [Test]
        public void BIN_004_SCR_007_an_offered_battle_shows_the_attacker_accept_and_insist()
        {
            var session = new CampaignSession(Situations.Build("contact"));
            var attacker = session.State.Brigades.First(b => b.Faction == "east" && Reach.Of(session.State, "east", b.Id).Attacks.Count > 0);
            var path = Reach.Of(session.State, "east", attacker.Id).Attacks[0].Path;
            Assert.IsTrue(session.Send(new MoveBrigadeCommand("east", attacker.Id, path)));
            Assert.IsTrue(session.OfferAutoResolve());
            Assert.IsTrue(session.Reinforce(session.Battle.Reinforcements.Count - 1));
            var root = new VisualElement();

            CampaignScreen.Show(root, session);

            Assert.IsNotNull(root.Q<Button>(CampaignScreen.AcceptName));
            Assert.IsNotNull(root.Q<Button>(CampaignScreen.InsistName));
            Assert.IsNull(root.Q<Button>(CampaignScreen.OfferName));
        }

        [Test]
        public void BIN_023_SCR_007_an_auto_resolve_shows_its_summary_with_continue()
        {
            var session = new CampaignSession(Situations.Build("contact"));
            var attacker = session.State.Brigades.First(b => b.Faction == "east" && Reach.Of(session.State, "east", b.Id).Attacks.Count > 0);
            var path = Reach.Of(session.State, "east", attacker.Id).Attacks[0].Path;
            Assert.IsTrue(session.Send(new MoveBrigadeCommand("east", attacker.Id, path)));
            Assert.IsTrue(session.OfferAutoResolve());
            Assert.IsTrue(session.Reinforce(session.Battle.Reinforcements.Count - 1));
            Assert.IsTrue(session.AnswerOffer(true));
            Assert.IsTrue(session.Reinforce(session.Battle.Reinforcements.Count - 1));
            var root = new VisualElement();

            CampaignScreen.Show(root, session);

            Assert.IsNotNull(root.Q(CampaignScreen.SummaryName));
            Assert.IsNotNull(root.Q<Button>(CampaignScreen.SummaryContinueName));
            Assert.IsNull(root.Q(CampaignScreen.ResultName));

            session.DismissSummary();
            CampaignScreen.Show(root, session);

            Assert.IsNull(root.Q(CampaignScreen.SummaryName));
        }

        [Test]
        public void SCR_007_a_fought_battle_shows_the_result_form_with_both_sides_and_confirm_only_with_an_outcome()
        {
            var session = new CampaignSession(Situations.Build("contact"), typedResult: true);
            var attacker = session.State.Brigades.First(b => b.Faction == "east" && Reach.Of(session.State, "east", b.Id).Attacks.Count > 0);
            var path = Reach.Of(session.State, "east", attacker.Id).Attacks[0].Path;
            Assert.IsTrue(session.Send(new MoveBrigadeCommand("east", attacker.Id, path)));
            Assert.IsTrue(session.Fight());
            Assert.IsTrue(session.Reinforce(session.Battle.Reinforcements.Count - 1));
            Assert.IsTrue(session.Reinforce(session.Battle.Reinforcements.Count - 1));
            var root = new VisualElement();

            CampaignScreen.Show(root, session);

            Assert.IsNotNull(root.Q(CampaignScreen.ResultName));
            Assert.IsNotNull(root.Q<Button>(CampaignScreen.ResultMoreName + "-0-0"));
            Assert.IsNotNull(root.Q<Button>(CampaignScreen.ResultMoreName + "-2-0"));
            Assert.IsNull(root.Q<Button>(CampaignScreen.ResultConfirmName));
            Assert.IsNull(root.Q<Button>(CampaignScreen.RestartName));

            session.PickOutcome(0);
            CampaignScreen.Show(root, session);
            Assert.IsNotNull(root.Q<Button>(CampaignScreen.ResultConfirmName));
        }

        [Test]
        public void BIN_029_SCR_007_a_fought_battle_asks_which_side_to_play_and_shows_no_result_form()
        {
            var session = new CampaignSession(Situations.Build("contact"));
            var attacker = session.State.Brigades.First(b => b.Faction == "east" && Reach.Of(session.State, "east", b.Id).Attacks.Count > 0);
            Assert.IsTrue(session.Send(new MoveBrigadeCommand("east", attacker.Id, Reach.Of(session.State, "east", attacker.Id).Attacks[0].Path)));
            Assert.IsTrue(session.Fight());
            Assert.IsTrue(session.Reinforce(session.Battle.Reinforcements.Count - 1));
            Assert.IsTrue(session.Reinforce(session.Battle.Reinforcements.Count - 1));
            var root = new VisualElement();

            CampaignScreen.Show(root, session);

            Assert.IsNotNull(root.Q(CampaignScreen.SideChoiceName));
            Assert.IsNotNull(root.Q<Button>(CampaignScreen.SideName + "-0"));
            Assert.IsNotNull(root.Q<Button>(CampaignScreen.SideName + "-1"));
            Assert.IsNull(root.Q(CampaignScreen.ResultName));
        }

        [TestCase(2880, 1864, 32)]
        [TestCase(3440, 1440, 32)]
        [TestCase(1920, 1080, 24)]
        public void SCR_017_the_screen_fills_the_window_with_text_at_a_sharp_size_on_whole_pixels(int width, int height, int text)
        {
            var session = new CampaignSession(Situations.Build("contact"));
            session.Resize(width, height);
            Select(session, 2, 5);
            var root = new VisualElement();

            CampaignScreen.Show(root, session);

            Assert.AreEqual((float)width, root.style.width.value.value);
            Assert.AreEqual((float)height, root.style.height.value.value);
            Assert.AreEqual((float)text, root.style.fontSize.value.value);
            var side = root.Q(CampaignScreen.SidePanelName);
            Assert.AreEqual(width, side.style.left.value.value + side.style.width.value.value);
            // A button is a box, so it stays where the layout has it and is not moved as text is.
            Assert.AreEqual(0f, root.Q(CampaignScreen.EndTurnName).style.top.value.value);
            var bar = root.Q(CampaignScreen.BottomBarName);
            Assert.AreEqual(height, bar.style.top.value.value + bar.style.height.value.value);
            Assert.AreEqual(Mathf.Round(session.Size.MapWidth * session.Size.Scale), root.Q(CampaignScreen.MapName).style.width.value.value);
            foreach (var label in root.Query<TextElement>().ToList())
            {
                if (label.style.fontSize.keyword != StyleKeyword.Null)
                    Assert.AreEqual((float)text, label.style.fontSize.value.value, label.text);
                Assert.AreEqual(0f, label.style.left.value.value % 1, label.text);
                Assert.AreEqual(0f, label.style.top.value.value % 1, label.text);
                if (label.style.width.keyword != StyleKeyword.Null && label.style.unityTextAlign.value == TextAnchor.UpperCenter)
                    Assert.AreEqual(0f, (label.style.width.value.value - TextWrap.WidthOf(label.text, text)) % 2, label.text);
            }
        }

        [Test]
        public void SCR_022_SCR_017_the_hovered_name_is_placed_in_window_pixels_with_even_margins()
        {
            var session = new CampaignSession(DemoGame.Start());
            session.Resize(2880, 1864);
            var root = new VisualElement();
            CampaignScreen.Show(root, session);
            var brigade = session.Map().Brigades[0];
            var (cx, cy) = HexLayout.Centre(brigade.Column, brigade.Row);
            session.Scroll.CentreOn((cx, cy));
            var (x, y) = (cx - session.Scroll.X, ScreenLayout.PanelY + cy - session.Scroll.Y);

            CampaignScreen.ShowNameHover(root, session, x, y);

            var box = root.Q(CampaignScreen.NameHoverName);
            var label = box.Q<Label>();
            Assert.AreEqual(Mathf.Round(session.HoverAt(x, y).X * 2.25f), box.style.left.value.value);
            Assert.AreEqual(32f, label.style.fontSize.value.value);
            var spare = box.style.width.value.value - 2 * box.style.borderLeftWidth.value - label.style.right.value.value
                - TextWrap.WidthOf(label.text, 32);
            Assert.GreaterOrEqual(spare, 0f);
            Assert.AreEqual(0f, spare % 2);
        }

        [Test]
        public void SCR_017_the_map_picture_and_its_scroll_are_scaled_by_a_decimal_amount()
        {
            var session = new CampaignSession(DemoGame.Start());
            session.Resize(2880, 1864);
            var root = new VisualElement();

            CampaignScreen.Show(root, session);

            var picture = root.Q(CampaignScreen.MapPictureName);
            var (width, _) = HexLayout.MapSize(session.State.Map.Width, session.State.Map.Height);
            Assert.AreEqual(Mathf.Round(width * 2.25f), picture.style.width.value.value, 1);
            Assert.AreEqual(-Mathf.Round(session.Scroll.Y * 2.25f), picture.style.top.value.value);
        }

        [Test]
        public void SCR_017_the_screen_uses_the_silkscreen_font_unsmoothed()
        {
            var root = new VisualElement();

            CampaignScreen.Show(root, new CampaignSession(DemoGame.Start()));

            var font = root.style.unityFontDefinition.value.fontAsset;
            Assert.AreEqual("Silkscreen", font.faceInfo.familyName);
            Assert.AreEqual(FilterMode.Point, font.atlasTexture.filterMode);
        }

        [Test]
        public void SCR_010_the_top_bar_shows_what_the_view_reports_and_an_end_turn_button()
        {
            var state = DemoGame.Start();
            var text = TopBarText.For(state.FogOfWar.ViewFor(state, state.ActiveFaction));
            var root = new VisualElement();

            CampaignScreen.Show(root, new CampaignSession(state));

            var top = root.Q(CampaignScreen.TopBarName);
            Assert.AreEqual(text.Sp, top.Q<Label>(CampaignScreen.SpLabelName).text);
            Assert.AreEqual(text.Upkeep, top.Q<Label>(CampaignScreen.UpkeepLabelName).text);
            Assert.AreEqual(text.Cp, top.Q<Label>(CampaignScreen.CpLabelName).text);
            Assert.AreEqual("END TURN", root.Q(CampaignScreen.EndTurnName).Q<Label>().text);
        }

        [Test]
        public void SCR_011_the_map_is_on_the_left_and_the_side_panel_has_its_three_places()
        {
            var root = new VisualElement();

            CampaignScreen.Show(root, new CampaignSession(DemoGame.Start()));

            var side = root.Q(CampaignScreen.SidePanelName);
            Assert.AreEqual(0f, root.Q(CampaignScreen.MapName).style.left.value.value);
            Assert.AreEqual((float)ScreenLayout.PanelX, side.style.left.value.value);
            Assert.NotNull(side.Q(CampaignScreen.SelectionName));
            Assert.NotNull(side.Q(CampaignScreen.ActionsName));
            Assert.NotNull(side.Q(CampaignScreen.HandName));
            Assert.NotNull(root.Q(CampaignScreen.BottomBarName));
        }

        [Test]
        public void SCR_001_the_map_picture_is_the_painted_model_the_right_way_up()
        {
            var state = DemoGame.Start();
            var image = MapPainter.Paint(MapModel.For(state));
            var root = new VisualElement();

            CampaignScreen.Show(root, new CampaignSession(state));

            var texture = root.Q(CampaignScreen.MapPictureName).style.backgroundImage.value.texture;
            Assert.AreEqual(new Vector2Int(image.Width, image.Height), new Vector2Int(texture.width, texture.height));
            Assert.AreEqual(FilterMode.Point, texture.filterMode);
            // A point whose mirrored row differs, so that an upside-down picture fails.
            var (x, y) = Enumerable.Range(0, image.Width * image.Height)
                .Select(i => (X: i % image.Width, Y: i / image.Width))
                .First(p => image.At(p.X, p.Y) != image.At(p.X, image.Height - 1 - p.Y));
            // Texture rows count from the bottom.
            Color32 seen = texture.GetPixel(x, texture.height - 1 - y);
            var expected = image.At(x, y);
            Assert.AreEqual(expected, (seen.r << 16) | (seen.g << 8) | seen.b);
        }

        [Test]
        public void SCR_018_each_flag_in_the_view_is_named_and_no_other()
        {
            var state = DemoGame.Start();
            var model = MapModel.For(state);
            var root = new VisualElement();

            CampaignScreen.Show(root, new CampaignSession(state));

            var names = root.Q(CampaignScreen.MapName).Query<Label>(className: CampaignScreen.FlagLabelClass).ToList();
            CollectionAssert.AreEqual(model.Flags.Select(f => f.Name).ToList(), names.Select(l => l.text).ToList());
        }

        [Test]
        public void SCR_020_each_brigade_in_the_view_has_its_label_on_the_map()
        {
            var state = Situations.Build("contact");
            var root = new VisualElement();

            CampaignScreen.Show(root, new CampaignSession(state));

            CollectionAssert.AreEqual(MapModel.For(state).Brigades.Select(b => b.Label).ToList(), BrigadeLabels(root));
        }

        [Test]
        public void SCR_014_every_redraw_keeps_the_reveal_until_it_is_toggled_off()
        {
            var session = new CampaignSession(DemoGame.Start());
            var root = new VisualElement();
            var revealed = MapModel.For(session.State, true).Brigades.Count;

            session.ToggleReveal();
            CampaignScreen.Show(root, session);
            Assert.AreEqual(revealed, BrigadeLabels(root).Count);

            // A redraw for another reason: a selection.
            Select(session, 4, 6);
            CampaignScreen.Show(root, session);
            Assert.AreEqual(revealed, BrigadeLabels(root).Count);

            session.ToggleReveal();
            CampaignScreen.Show(root, session);
            Assert.AreEqual(MapModel.For(session.State).Brigades.Count, BrigadeLabels(root).Count);
        }

        [Test]
        public void SCR_003_SCR_022_a_selected_brigade_fills_the_side_panel()
        {
            var session = new CampaignSession(DemoGame.Start());
            var root = new VisualElement();
            Select(session, 4, 6);
            var panel = session.Panel;

            CampaignScreen.Show(root, session);

            var selection = root.Q(CampaignScreen.SelectionName);
            Assert.AreEqual("1ST INFANTRY", selection.Q<Label>(CampaignScreen.BrigadeTitleName).text);
            Assert.AreEqual(panel.SupplyLine, selection.Q<Label>(CampaignScreen.SupplyLineName).text);
            CollectionAssert.AreEqual(panel.Sections.Select(r => r.Name).ToList(),
                selection.Query<Label>(className: CampaignScreen.SectionNameClass).ToList().Select(l => l.text).ToList());
            CollectionAssert.AreEqual(panel.Sections.Select(r => r.HealthText).ToList(),
                selection.Query<Label>(className: CampaignScreen.SectionHealthClass).ToList().Select(l => l.text).ToList());
            Assert.AreEqual(panel.Sections.Sum(r => r.Health),
                selection.Query(className: CampaignScreen.HealthSegmentClass).ToList().Count);
            Assert.AreEqual(panel.Sections.Sum(r => r.MaxHealth - r.Health),
                selection.Query(className: CampaignScreen.MissingSegmentClass).ToList().Count);
        }

        [Test]
        public void SCR_012_SCR_015_the_bottom_bar_says_what_the_session_says()
        {
            var session = new CampaignSession(DemoGame.Start());
            var root = new VisualElement();
            Select(session, 4, 6);

            CampaignScreen.Show(root, session);

            var line = root.Q(CampaignScreen.BottomBarName).Q<Label>(CampaignScreen.BottomLineName);
            Assert.AreEqual("GOLD OUTLINE: WHERE 1ST INFANTRY CAN MOVE", line.text);
        }

        [Test]
        public void SCR_016_zooming_doubles_the_map_picture_and_leaves_the_bars_panel_and_text_size()
        {
            var session = new CampaignSession(DemoGame.Start());
            var root = new VisualElement();
            CampaignScreen.Show(root, session);
            var before = root.Q(CampaignScreen.MapPictureName).style.width.value.value;
            var first = root.Query<Label>(className: CampaignScreen.BrigadeLabelClass).First();
            var (left, top) = (first.style.left.value.value, first.style.top.value.value);

            session.ZoomTo(2);
            CampaignScreen.Show(root, session);

            var picture = root.Q(CampaignScreen.MapPictureName);
            Assert.AreEqual(2 * before, picture.style.width.value.value);
            Assert.AreEqual(FilterMode.Point, picture.style.backgroundImage.value.texture.filterMode);
            var label = root.Query<Label>(className: CampaignScreen.BrigadeLabelClass).First();
            Assert.AreEqual((float)MapLabels.TextSize, label.style.fontSize.value.value);
            // The label's middle and top are twice as far from the picture's corner.
            Assert.AreEqual(2 * (left + HexLayout.Width / 2) - HexLayout.Width, label.style.left.value.value);
            Assert.AreEqual(2 * top, label.style.top.value.value);
            Assert.AreEqual(0f, root.Q(CampaignScreen.MapName).style.left.value.value);
            Assert.AreEqual((float)ScreenLayout.PanelX, root.Q(CampaignScreen.SidePanelName).style.left.value.value);
        }

        [Test]
        public void SCR_016_scrolling_moves_the_map_picture_and_nothing_else()
        {
            var session = new CampaignSession(DemoGame.Start());
            var root = new VisualElement();
            CampaignScreen.Show(root, session);
            var picture = root.Q(CampaignScreen.MapPictureName);
            Assert.AreEqual(-session.Scroll.Y, picture.style.top.value.value);

            session.Arrows(1, -1, 0.1f);
            CampaignScreen.Scroll(picture, session);

            Assert.AreEqual(-session.Scroll.X, picture.style.left.value.value);
            Assert.AreEqual(-session.Scroll.Y, picture.style.top.value.value);
            Assert.AreEqual(0f, root.Q(CampaignScreen.MapName).style.left.value.value);
            Assert.AreEqual((float)ScreenLayout.PanelX, root.Q(CampaignScreen.SidePanelName).style.left.value.value);
        }

        [Test]
        public void SCR_011_SCR_013_the_hand_shows_each_card_with_its_cost_and_the_log_is_under_it()
        {
            var session = new CampaignSession(Situations.Build("few-turns"));
            var root = new VisualElement();

            CampaignScreen.Show(root, session);

            var cards = root.Q(CampaignScreen.HandName).Query(className: CampaignScreen.CardClass).ToList();
            Assert.AreEqual(session.Hand.Count, cards.Count);
            for (var i = 0; i < cards.Count; i++)
            {
                var words = cards[i].Query<Label>().ToList().Select(l => l.text).ToList();
                CollectionAssert.Contains(words, session.Hand[i].Name.ToUpperInvariant());
                CollectionAssert.Contains(words, session.Hand[i].CpCost + " CP");
            }
            var lines = root.Q(CampaignScreen.LogName).Query<Label>(className: CampaignScreen.LogLineClass).ToList();
            Assert.IsNotEmpty(lines);
            CollectionAssert.AreEqual(session.Log(284).Take(lines.Count).ToList(), lines.Select(l => l.text).ToList());
        }

        [Test]
        public void SCR_006_every_card_in_hand_is_a_button_to_play_or_discard_it()
        {
            var root = new VisualElement();

            var session = new CampaignSession(DemoGame.Start());
            CampaignScreen.Show(root, session);
            Assert.AreEqual(session.Hand.Count, root.Q(CampaignScreen.HandName).Query<Button>().ToList().Count);

            var over = new CampaignSession(Situations.Build("few-turns"));
            CampaignScreen.Show(root, over);
            Assert.AreEqual(over.Hand.Count, root.Q(CampaignScreen.HandName).Query<Button>().ToList().Count);
            Assert.NotNull(root.Q<Button>(CampaignScreen.EndTurnName));
        }

        [Test]
        public void SCR_012_end_turn_does_not_look_live_once_the_game_is_won()
        {
            var live = new VisualElement();
            var won = new VisualElement();

            CampaignScreen.Show(live, new CampaignSession(Situations.Build("start")));
            CampaignScreen.Show(won, new CampaignSession(Situations.Build("won")));

            Assert.AreNotEqual(live.Q<Label>(CampaignScreen.EndTurnTextName).style.color.value,
                won.Q<Label>(CampaignScreen.EndTurnTextName).style.color.value);
        }

        [Test]
        public void SCR_010_UPK_012_deserting_brigades_are_named_beside_the_upkeep_figure()
        {
            var state = Situations.Build("desertion");
            var root = new VisualElement();

            CampaignScreen.Show(root, new CampaignSession(state));

            var view = state.FogOfWar.ViewFor(state, state.ActiveFaction);
            Assert.AreEqual(TopBarText.Desertion(view, state.BrigadeTitles),
                root.Q(CampaignScreen.TopBarName).Q<Label>(CampaignScreen.DesertionName).text);
        }

        [Test]
        public void SCR_024_the_hand_heading_shows_the_count_and_limit()
        {
            var session = new CampaignSession(DemoGame.Start());
            var root = new VisualElement();

            CampaignScreen.Show(root, session);

            Assert.AreEqual(HandLayout.Heading(session.Hand.Count, session.HandLimit, session.MustDiscard),
                root.Q<Label>(CampaignScreen.CardHeadingName).text);
        }

        [Test]
        public void SCR_022_the_full_name_shows_over_a_brigade_and_goes_when_the_pointer_leaves()
        {
            var session = new CampaignSession(DemoGame.Start());
            var root = new VisualElement();
            CampaignScreen.Show(root, session);
            var brigade = session.Map().Brigades[0];
            var (cx, cy) = HexLayout.Centre(brigade.Column, brigade.Row);
            session.Scroll.CentreOn((cx, cy));
            var hover = root.Q(CampaignScreen.NameHoverName);
            Assert.AreEqual(DisplayStyle.None, hover.style.display.value);

            CampaignScreen.ShowNameHover(root, session, cx - session.Scroll.X, ScreenLayout.PanelY + cy - session.Scroll.Y);
            Assert.AreEqual(DisplayStyle.Flex, hover.style.display.value);
            Assert.AreEqual(brigade.FullName, hover.Q<Label>().text);

            CampaignScreen.ShowNameHover(root, session, ScreenLayout.PanelX + 5, 300);
            Assert.AreEqual(DisplayStyle.None, hover.style.display.value);
        }

        [Test]
        public void SCR_025_the_sp_picture_is_hidden_until_shown_and_goes_again()
        {
            var root = new VisualElement();
            CampaignScreen.Show(root, new CampaignSession(DemoGame.Start()));
            var picture = root.Q(CampaignScreen.SpPictureName);
            Assert.AreEqual(DisplayStyle.None, picture.style.display.value);

            CampaignScreen.ShowSpPicture(root, true);
            Assert.AreEqual(DisplayStyle.Flex, picture.style.display.value);

            CampaignScreen.ShowSpPicture(root, false);
            Assert.AreEqual(DisplayStyle.None, picture.style.display.value);
        }

        // A command the core refuses with a reason too long for one line.
        private sealed class LongRefusal : ICommand
        {
            public string Type => "longRefusal";
            public string Issuer => "east";
            public TurnPhase? RequiredPhase => null;
            public string Validate(GameState state) => string.Join(" ", Enumerable.Repeat("WORDS", 60));
            public void Apply(GameState state) { }
            public System.Collections.Generic.Dictionary<string, object> ToJson() =>
                new System.Collections.Generic.Dictionary<string, object>();
        }

        [Test]
        public void SCR_012_a_long_refusal_is_drawn_on_two_lines_above_which_the_log_ends()
        {
            var session = new CampaignSession(DemoGame.Start());
            var root = new VisualElement();
            session.Send(new LongRefusal());

            CampaignScreen.Show(root, session);

            var bar = root.Q(CampaignScreen.BottomBarName);
            Assert.AreEqual((float)session.BottomBarHeight, bar.style.height.value.value);
            Assert.AreEqual((float)(ScreenLayout.Height - session.BottomBarHeight), bar.style.top.value.value);
            StringAssert.Contains("\n", bar.Q<Label>(CampaignScreen.BottomLineName).text);
            var log = root.Q(CampaignScreen.LogName);
            Assert.LessOrEqual(ScreenLayout.PanelY + 2 + log.style.top.value.value + log.style.height.value.value,
                bar.style.top.value.value);
        }

        [Test]
        public void SCR_006_the_Card_follow_up_forms_are_drawn_in_the_side_panel()
        {
            var guns = new CampaignSession(Situations.Build("big-guns"));
            guns.ClickCard("bigGuns");
            var root = new VisualElement();
            CampaignScreen.Show(root, guns);
            Assert.IsNotNull(root.Q(CampaignScreen.BigGunsName));
            Assert.IsNull(root.Q(CampaignScreen.PlayName));
            for (var i = 0; i < 3; i++) guns.AddSection("medic");
            CampaignScreen.Show(root, guns);
            Assert.IsNotNull(root.Q(CampaignScreen.PlayName));
            Assert.IsNotNull(root.Q(CampaignScreen.GunPickedName + "-2"));

            var draw = new CampaignSession(Situations.Build("random-brigade"));
            draw.ClickCard("randomBrigade");
            Assert.IsTrue(draw.ConfirmAction());
            CampaignScreen.Show(root, draw);
            Assert.IsNotNull(root.Q(CampaignScreen.FormPlaceName));
            Assert.IsNotNull(root.Q(CampaignScreen.FormConfirmName));
        }

        private static void Select(CampaignSession session, int column, int row)
        {
            var (x, y) = HexLayout.Centre(column, row);
            session.PointerDown(x - session.Scroll.X, ScreenLayout.PanelY + y - session.Scroll.Y);
            session.PointerUp(x - session.Scroll.X, ScreenLayout.PanelY + y - session.Scroll.Y);
        }

        [Test]
        public void SCR_022_the_label_widths_are_those_of_the_font()
        {
            const string characters = " .-0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            var font = PixelStyle.Font;
            font.TryAddCharacters(characters);

            foreach (var c in characters)
                Assert.AreEqual(MapLabels.Advance(c) * ScreenLayout.FontGrid / 1000f,
                    font.characterLookupTable[c].glyph.metrics.horizontalAdvance, 0.01f, "'" + c + "'");
        }

        [Test]
        public void SCR_017_SCR_022_all_text_on_screen_is_at_a_size_the_font_is_sharp_at()
        {
            var session = new CampaignSession(Situations.Build("contact"));
            var root = new VisualElement();
            Select(session, 2, 5);
            CampaignScreen.Show(root, session);
            var texts = root.Query<TextElement>().ToList();

            Assert.IsNotEmpty(root.Query<Label>(className: CampaignScreen.BrigadeLabelClass).ToList());
            Assert.IsNotEmpty(root.Query<Label>(className: CampaignScreen.LogLineClass).ToList());
            // A label with no size of its own takes the root's.
            Assert.AreEqual(ScreenLayout.PanelTextSize, root.style.fontSize.value.value);
            foreach (var text in texts)
                if (text.style.fontSize.keyword != StyleKeyword.Null)
                    Assert.AreEqual(ScreenLayout.PanelTextSize, text.style.fontSize.value.value, text.text);
        }

        private static System.Collections.Generic.List<string> BrigadeLabels(VisualElement root) =>
            root.Query<Label>(className: CampaignScreen.BrigadeLabelClass).ToList().Select(l => l.text).ToList();

        [Test]
        public void SCR_005_the_bombard_button_shows_only_for_a_shooter_and_reads_cancel_while_targeting()
        {
            var session = new CampaignSession(Situations.Build("spotted"));
            var root = new VisualElement();
            CampaignScreen.Show(root, session);
            Assert.IsNull(root.Q(CampaignScreen.BombardName));

            var (x, y) = HexLayout.Centre(2, 6);
            session.Scroll.CentreOn((x, y));
            session.PointerDown(x - session.Scroll.X, ScreenLayout.PanelY + y - session.Scroll.Y);
            session.PointerUp(x - session.Scroll.X, ScreenLayout.PanelY + y - session.Scroll.Y);
            CampaignScreen.Show(root, session);

            Assert.AreEqual("BOMBARD", root.Q(CampaignScreen.BombardName).Q<Label>().parent.Query<Label>().Last().text);
            Assert.AreEqual("HQ", root.Q<Label>(CampaignScreen.BaseTitleName).text);

            session.Bombard();
            CampaignScreen.Show(root, session);

            Assert.AreEqual("CANCEL", root.Q(CampaignScreen.BombardName).Query<Label>().Last().text);
        }

        [Test]
        public void SCR_004_a_base_shows_its_health_and_an_attack_button_only_for_an_own_one_with_a_target()
        {
            var session = new CampaignSession(Situations.Build("base-attack"));
            var root = new VisualElement();
            Select(session, 2, 6);
            CampaignScreen.Show(root, session);

            Assert.AreEqual(session.Base.HealthText, root.Q<Label>(CampaignScreen.BaseHealthName).text);
            Assert.AreEqual("ATTACK", root.Q(CampaignScreen.AttackName).Query<Label>().Last().text);

            session.Attack();
            CampaignScreen.Show(root, session);

            Assert.AreEqual("CANCEL", root.Q(CampaignScreen.AttackName).Query<Label>().Last().text);

            session = new CampaignSession(Situations.Build("enemy-hq"));
            var (x, y) = HexLayout.Centre(17, 5);
            session.Scroll.CentreOn((x, y));
            Select(session, 17, 5);
            CampaignScreen.Show(root, session);

            Assert.AreEqual("ENEMY HQ", root.Q<Label>(CampaignScreen.BaseTitleName).text);
            Assert.AreEqual(session.Base.HealthText, root.Q<Label>(CampaignScreen.BaseHealthName).text);
            Assert.IsNull(root.Q(CampaignScreen.AttackName));
            Assert.IsNull(root.Q(CampaignScreen.BombardName));
        }

        [Test]
        public void SCR_006_the_form_shows_the_rolled_sections_their_costs_and_its_buttons()
        {
            var session = new CampaignSession(DemoGame.Start());
            var root = new VisualElement();
            Select(session, 2, 6);
            CampaignScreen.Show(root, session);
            Assert.NotNull(root.Q<Button>(CampaignScreen.FormButtonName));

            session.OpenForm();
            CampaignScreen.Show(root, session);

            Assert.NotNull(root.Q<Button>(CampaignScreen.FormCountName + "-3"));
            Assert.NotNull(root.Q<Button>(CampaignScreen.FormRollName));
            Assert.IsNull(root.Q(CampaignScreen.HandName));

            session.Roll();
            CampaignScreen.Show(root, session);

            Assert.NotNull(root.Q<Button>(CampaignScreen.FormHoldName + "-2"));
            Assert.AreEqual(session.Form.CostText, root.Q<Label>(CampaignScreen.FormCostName).text);
            Assert.NotNull(root.Q<Button>(CampaignScreen.FormRerollName));
            Assert.NotNull(root.Q<Button>(CampaignScreen.FormOfficerName));
            Assert.NotNull(root.Q<Button>(CampaignScreen.FormConfirmName));

            session.CloseForm();
            CampaignScreen.Show(root, session);

            Assert.IsNull(root.Q(CampaignScreen.FormName));
            Assert.AreEqual("FORMING", root.Q(CampaignScreen.FormButtonName).Query<Label>().Last().text);
        }

        [Test]
        public void SCR_006_resupply_shows_the_amount_with_its_buttons()
        {
            var session = new CampaignSession(Situations.Build("resupply"));
            var root = new VisualElement();
            Select(session, 2, 5);
            CampaignScreen.Show(root, session);
            Assert.NotNull(root.Q<Button>(CampaignScreen.ResupplyName));

            session.OpenResupply();
            CampaignScreen.Show(root, session);

            Assert.AreEqual(session.CardAction.Amount + " SP", root.Q<Label>(CampaignScreen.AmountName).text);
            Assert.NotNull(root.Q<Button>(CampaignScreen.AmountLessName));
            Assert.NotNull(root.Q<Button>(CampaignScreen.AmountMoreName));
            Assert.NotNull(root.Q<Button>(CampaignScreen.PlayName));
            Assert.NotNull(root.Q<Button>(CampaignScreen.CancelName));
            Assert.IsNull(root.Q(CampaignScreen.HandName));
        }

        [Test]
        public void SCR_009_a_finished_game_shows_who_won_and_offers_restart()
        {
            var session = new CampaignSession(Situations.Build("won"));
            var root = new VisualElement();

            CampaignScreen.Show(root, session);

            var box = root.Q(CampaignScreen.GameOverName);
            Assert.AreEqual("EAST WINS", box.Q<Label>(CampaignScreen.GameOverTitleName).text);
            Assert.NotNull(box.Q<Button>(CampaignScreen.RestartName));

            CampaignScreen.Show(root, session.Restart());

            Assert.IsNull(root.Q(CampaignScreen.GameOverName));
        }

        [Test]
        public void SCR_001_the_built_scene_holds_the_screen_with_a_ui_toolkit_panel()
        {
            EditorSceneManager.OpenScene(MacBuild.Scene);

            var screen = Object.FindFirstObjectByType<CampaignScreen>();

            Assert.NotNull(screen);
            var panel = screen.GetComponent<UIDocument>().panelSettings;
            Assert.NotNull(panel);
            Assert.NotNull(panel.themeStyleSheet);
            Assert.AreEqual(new Vector2Int(1280, 720), panel.referenceResolution);
        }

        [Test]
        public void SCR_002_the_player_is_set_to_start_full_screen_on_the_mono_backend()
        {
            Assert.AreEqual(FullScreenMode.FullScreenWindow, PlayerSettings.fullScreenMode);
            Assert.IsTrue(PlayerSettings.defaultIsNativeResolution);
            Assert.AreEqual(ScriptingImplementation.Mono2x,
                PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone));
        }
    }
}
