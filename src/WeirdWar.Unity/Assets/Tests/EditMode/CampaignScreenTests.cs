using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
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

            CampaignScreen.Show(root, DemoGame.Start());

            Assert.AreEqual("EAST'S TURN", root.Q<Label>(CampaignScreen.TurnLabelName).text);
        }

        [Test]
        public void SCR_017_the_frame_is_1280x720_with_point_filtering()
        {
            var texture = PixelStyle.CreateFrameTexture();

            Assert.AreEqual(new Vector2Int(1280, 720), new Vector2Int(texture.width, texture.height));
            Assert.AreEqual(FilterMode.Point, texture.filterMode);
            Object.DestroyImmediate(texture);
        }

        [Test]
        public void SCR_017_the_screen_uses_the_silkscreen_font_unsmoothed()
        {
            var root = new VisualElement();

            CampaignScreen.Show(root, DemoGame.Start());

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

            CampaignScreen.Show(root, state);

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

            CampaignScreen.Show(root, DemoGame.Start());

            var side = root.Q(CampaignScreen.SidePanelName);
            Assert.AreEqual(0f, root.Q(CampaignScreen.MapName).style.left.value.value);
            Assert.AreEqual((float)ScreenLayout.PanelX, side.style.left.value.value);
            Assert.NotNull(side.Q(CampaignScreen.SelectionName));
            Assert.NotNull(side.Q(CampaignScreen.ActionsName));
            Assert.NotNull(side.Q(CampaignScreen.HandName));
            Assert.NotNull(root.Q(CampaignScreen.BottomBarName));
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
