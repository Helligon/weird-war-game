using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using WeirdWar.Core.Simulation;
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
