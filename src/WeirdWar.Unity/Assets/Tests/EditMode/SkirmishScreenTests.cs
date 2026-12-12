using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;
using WeirdWar.Screen;

namespace WeirdWar.Unity.Tests
{
    public sealed class SkirmishScreenTests
    {
        private GameObject host;
        private VisualElement root;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("skirmish", typeof(Camera));
            root = new VisualElement();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(host);

        private SkirmishSession Show(string situation)
        {
            var session = SkirmishSession.Load(situation);
            host.AddComponent<SkirmishScreen>().Show(session, host.GetComponent<Camera>(), root);
            return session;
        }

        private int Drawn(string name) => host.GetComponentsInChildren<Transform>().Count(t => t.name == name);

        [Test]
        public void BMP_007_the_ST_is_drawn_and_named_off_the_battlefield_and_SCR_007_Continue_comes_with_the_result()
        {
            var loaded = SkirmishSession.Load(SkirmishSession.Over);
            var session = new SkirmishSession(loaded.Runner, loaded.OwnSide, "SUPPLY ST");

            host.AddComponent<SkirmishScreen>().Fight(session, host.GetComponent<Camera>(), root, false, () => { });

            var map = session.State.Map;
            var drawn = host.GetComponentsInChildren<Transform>().Single(t => t.name == SkirmishScreen.BackdropObjectName);
            var ground = GroundRect.Between(map.Min, map.Max);
            // The shipped skirmish is fought west to east, so it stands north of the ground.
            Assert.Greater(drawn.localPosition.z - drawn.localScale.z / 2, ground.Y + ground.Depth / 2);
            Assert.AreEqual("SUPPLY ST", root.Q<Label>(SkirmishScreen.BackdropLabelName).text);
            Assert.IsNotNull(root.Q<Button>(SkirmishScreen.ContinueName));
        }

        [Test]
        public void DEP_001_DEP_009_a_campaign_battle_shows_the_zone_and_the_finish_button_until_finished()
        {
            var campaign = new CampaignSession(Situations.Build("contact"));
            var attacker = campaign.State.Brigades.First(b => b.Faction == "east" && Reach.Of(campaign.State, "east", b.Id).Attacks.Count > 0);
            Assert.IsTrue(campaign.Send(new MoveBrigadeCommand("east", attacker.Id, Reach.Of(campaign.State, "east", attacker.Id).Attacks[0].Path)));
            Assert.IsTrue(campaign.Fight());
            Assert.IsTrue(campaign.Reinforce(campaign.Battle.Reinforcements.Count - 1));
            Assert.IsTrue(campaign.Reinforce(campaign.Battle.Reinforcements.Count - 1));
            Assert.IsTrue(campaign.PlaySide(1));
            var screen = host.AddComponent<SkirmishScreen>();

            screen.Fight(campaign.Fighting, host.GetComponent<Camera>(), root, false, () => { });

            var zone = host.GetComponentsInChildren<Transform>().Single(t => t.name == SkirmishScreen.ZoneName);
            Assert.AreEqual(screen.Tactical.Zone.Value.X, zone.localPosition.x);
            Assert.IsNotNull(root.Q<Button>(SkirmishScreen.DeployFinishName));
            Assert.IsNull(root.Q(SkirmishScreen.OrdersName));
            Assert.IsNull(root.Q(SkirmishScreen.TimeName));

            screen.Tactical.FinishDeploying();
            screen.Draw();

            Assert.IsFalse(zone.gameObject.activeSelf);
            Assert.IsNull(root.Q(SkirmishScreen.DeployName));
        }

        [Test]
        public void DEP_001_the_deploy_panel_says_the_battle_waits_and_to_press_finish_deploying()
        {
            var campaign = new CampaignSession(Situations.Build("contact"));
            var attacker = campaign.State.Brigades.First(b => b.Faction == "east" && Reach.Of(campaign.State, "east", b.Id).Attacks.Count > 0);
            Assert.IsTrue(campaign.Send(new MoveBrigadeCommand("east", attacker.Id, Reach.Of(campaign.State, "east", attacker.Id).Attacks[0].Path)));
            Assert.IsTrue(campaign.Fight());
            Assert.IsTrue(campaign.Reinforce(campaign.Battle.Reinforcements.Count - 1));
            Assert.IsTrue(campaign.Reinforce(campaign.Battle.Reinforcements.Count - 1));
            Assert.IsTrue(campaign.PlaySide(1));
            var screen = host.AddComponent<SkirmishScreen>();

            screen.Fight(campaign.Fighting, host.GetComponent<Camera>(), root, false, () => { });

            var text = root.Q<Label>(SkirmishScreen.DeployTextName).text;
            StringAssert.Contains("battle waits", text);
            StringAssert.Contains("FINISH DEPLOYING", text);
            var button = root.Q<Button>(SkirmishScreen.DeployFinishName);
            Assert.Greater(button.style.fontSize.value.value, root.Q<Label>(SkirmishScreen.DeployTextName).style.fontSize.value.value);
        }

        [Test]
        public void FOW_011_the_scene_draws_every_Unit_and_Officer_of_both_sides()
        {
            var session = Show(SkirmishSession.Start);

            Assert.AreEqual(session.Figures.Count(f => !f.Officer), Drawn(SkirmishScreen.UnitName));
            Assert.AreEqual(3, Drawn(SkirmishScreen.OfficerName));
            Assert.AreEqual(2, Drawn(SkirmishScreen.EdgeName));
            Assert.Greater(Drawn(SkirmishScreen.LowCoverName), 0);
            Assert.Greater(Drawn(SkirmishScreen.TallCoverName), 0);
            Assert.IsNotNull(Resources.Load<Shader>("Shaders/Greybox"));
        }

        [Test]
        public void FOW_011_Units_and_Officers_are_drawn_over_the_cover()
        {
            Show(SkirmishSession.Start);

            var renderers = host.GetComponentsInChildren<MeshRenderer>();
            var figures = renderers.Where(r => r.name == "body" || r.name == "mark").ToList();
            var cover = renderers.Where(r => r.name == SkirmishScreen.TallCoverName).ToList();

            Assert.IsNotEmpty(figures);
            Assert.IsTrue(figures.All(f => f.sharedMaterial.renderQueue > cover[0].sharedMaterial.renderQueue
                && f.sharedMaterial.GetFloat("_ZTest") == (float)UnityEngine.Rendering.CompareFunction.Always));
        }

        [Test]
        public void CMD_027_Units_and_Officers_are_drawn_at_their_size_standing_on_the_ground()
        {
            var session = Show(SkirmishSession.Start);
            var bodies = host.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "body").ToList();

            foreach (var body in bodies)
            {
                var officer = body.transform.parent.name == SkirmishScreen.OfficerName;
                // From the mesh itself: the built-in one is not the size its name suggests.
                var mesh = body.GetComponent<MeshFilter>().sharedMesh.bounds;
                var size = Vector3.Scale(mesh.size, body.transform.lossyScale);
                Assert.AreEqual(session.UnitRadius * 2, size.x, 0.01f);
                Assert.AreEqual(session.UnitRadius * 2, size.z, 0.01f);
                Assert.AreEqual(officer ? BattleView.OfficerHeight : BattleView.UnitHeight, size.y, 0.01f);
                Assert.AreEqual(0, body.transform.localPosition.y + mesh.min.y * body.transform.localScale.y, 0.01f);
            }
        }

        [Test]
        public void CMD_027_the_scene_has_one_label_for_each_Section_and_Officer()
        {
            var session = Show(SkirmishSession.Start);

            var shown = root.Query<Label>(className: SkirmishScreen.LabelClass).ToList();

            CollectionAssert.AreEquivalent(session.Labels.Select(l => l.Text).ToList(), shown.Select(l => l.text).ToList());
            Assert.IsNull(root.Q(SkirmishScreen.ResultName));
        }

        [Test]
        public void VIC_001_a_decided_battle_shows_its_result_and_only_the_labels_still_due()
        {
            var session = Show(SkirmishSession.Over);

            Assert.AreEqual(session.Result, root.Q<Label>(SkirmishScreen.ResultName).text);
            Assert.AreEqual(session.Labels.Count, root.Query<Label>(className: SkirmishScreen.LabelClass).ToList().Count);
        }

        [Test]
        public void TEC_020_PCH_010_simulated_keys_and_mouse_drive_the_players_Officer()
        {
            var session = Show(SkirmishSession.Start);
            var screen = host.GetComponent<SkirmishScreen>();
            screen.Choose(session.Choices[0].OfficerId);
            // The fixture swaps in a clean Input System with only these devices, and puts the real one back.
            var system = new InputTestFixture();
            system.Setup();
            try
            {
                var keys = InputSystem.AddDevice<Keyboard>();
                var mouse = InputSystem.AddDevice<Mouse>();
                system.Press(keys.wKey);
                system.Press(keys.leftShiftKey);
                system.Set(mouse.delta, new Vector2(100, 0));
                screen.Play(0.1);

                var officer = screen.Controls.Officer;
                Assert.IsNotNull(officer.Heading);
                Assert.IsTrue(officer.IsSprinting);
                Assert.IsTrue(session.State.Log.Any(e => e.Command is OfficerAimCommand));

                system.Release(keys.wKey);
                system.Release(keys.leftShiftKey);
                system.Set(mouse.delta, Vector2.zero);
                system.Press(mouse.leftButton);
                screen.Play(0.1);

                Assert.IsNull(officer.Heading);
                Assert.AreEqual(1, session.State.Log.Count(e => e.Command is OfficerFireCommand));

                system.Press(keys.escapeKey);
                screen.Play(0.1);

                Assert.IsFalse(screen.Controls.Captured);
            }
            finally
            {
                system.TearDown();
            }
        }

        [Test]
        public void PCH_002_a_button_for_each_Officer_shows_until_one_is_chosen()
        {
            var session = Show(SkirmishSession.Start);
            var screen = host.GetComponent<SkirmishScreen>();

            var buttons = root.Query<Button>().ToList();
            CollectionAssert.AreEqual(session.Choices.Select(c => c.Name + ": " + c.Sections).ToList(),
                buttons.Select(b => b.text).ToList());
            Assert.IsTrue(host.GetComponent<Camera>().orthographic);
            screen.Play(1);
            Assert.AreEqual(0, session.State.Step);

            screen.Choose(session.Choices[0].OfficerId);

            Assert.IsNull(root.Q(SkirmishScreen.PickerName));
            Assert.IsFalse(host.GetComponent<Camera>().orthographic);
        }

        [Test]
        public void CMD_001_PCH_011_Tab_sweeps_to_the_paused_tactical_view_and_back()
        {
            var session = Show(SkirmishSession.Start);
            var screen = host.GetComponent<SkirmishScreen>();
            screen.Choose(session.Choices[0].OfficerId);
            var camera = host.GetComponent<Camera>();
            var behind = camera.transform.position;
            // CMD-029: the ready indicator is third person's only.
            screen.Draw();
            Assert.IsNotNull(root.Q(SkirmishScreen.ReadyName));
            var system = new InputTestFixture();
            system.Setup();
            try
            {
                var keys = InputSystem.AddDevice<Keyboard>();
                system.Press(keys.tabKey);
                screen.Play(0.1);
                system.Release(keys.tabKey);
                screen.Play(1);
                screen.Draw();

                Assert.IsTrue(screen.Tactical.IsOpen);
                Assert.Less(Vector3.Distance(Vector3.down, camera.transform.forward), 0.01f);
                // The own edge, west, is at the bottom.
                Assert.Less(Vector3.Distance(Vector3.right, camera.transform.up), 0.01f);
                Assert.AreEqual(0, Drawn(SkirmishScreen.AimName));
                Assert.IsNull(root.Q(SkirmishScreen.ReadyName));
                Assert.AreEqual(0, session.State.Step);

                system.Press(keys.tabKey);
                screen.Play(0.1);
                system.Release(keys.tabKey);
                screen.Play(1);
                screen.Draw();

                Assert.IsFalse(screen.Tactical.Active);
                Assert.IsNotNull(root.Q(SkirmishScreen.ReadyName));
                Assert.Less(Vector3.Distance(behind, camera.transform.position), 0.01f);
                screen.Play(0.1);
                Assert.Greater(session.State.Step, 0);
            }
            finally
            {
                system.TearDown();
            }
        }

        [Test]
        public void CMD_013_CMD_005_the_mouse_and_keys_order_the_selected_Section_which_is_drawn()
        {
            var session = Show(SkirmishSession.Start);
            var screen = host.GetComponent<SkirmishScreen>();
            screen.Choose(session.Choices[0].OfficerId);
            var section = session.State.Sides[session.OwnSide].Brigades[0].Sections[0];
            var camera = host.GetComponent<Camera>();
            var system = new InputTestFixture();
            system.Setup();
            try
            {
                var keys = InputSystem.AddDevice<Keyboard>();
                var mouse = InputSystem.AddDevice<Mouse>();
                system.Press(keys.tabKey);
                screen.Play(0.1);
                system.Release(keys.tabKey);
                screen.Play(1);
                screen.Draw();
                Assert.IsNull(root.Q(SkirmishScreen.OrdersName));
                Assert.IsTrue(screen.Tactical.Select(section.Id));

                var ground = camera.WorldToViewportPoint(new Vector3(-20, 0, 5));
                system.Set(mouse.position, new Vector2(ground.x * camera.pixelWidth, ground.y * camera.pixelHeight));
                system.Press(mouse.leftButton);
                screen.Play(0.1);
                system.Release(mouse.leftButton);
                screen.Draw();

                Assert.AreEqual(1, section.Waypoints.Count);
                Assert.AreEqual(1, Drawn(SkirmishScreen.RouteName));
                Assert.AreEqual(1, Drawn(SkirmishScreen.WaypointName));
                CollectionAssert.AreEqual(new[] { "order-Stop", "order-ClearWaypoints", "order-FallBack", "order-TargetGround", "order-Protect" },
                    root.Q(SkirmishScreen.OrdersName).Query<Button>().ToList().Select(b => b.name).ToList());

                foreach (var key in new[] { keys.xKey, keys.cKey, keys.fKey })
                {
                    system.Press(key);
                    screen.Play(0.1);
                    system.Release(key);
                }

                Assert.IsTrue(session.State.Log.Any(e => e.Command is StopCommand));
                Assert.IsTrue(session.State.Log.Any(e => e.Command is ClearWaypointsCommand));
                Assert.IsTrue(session.State.Log.Any(e => e.Command is FallBackCommand));

                system.Release(mouse.rightButton);
                var enemy = session.State.Sides[1 - session.OwnSide].Brigades[0].Sections[0];
                var unit = enemy.UnitPositions[0];
                var at = camera.WorldToViewportPoint(new Vector3(SkirmishSession.Metres(unit.X),
                    BattleView.UnitHeight / 2, SkirmishSession.Metres(unit.Y)));
                Assert.AreEqual(0, Drawn(SkirmishScreen.TargetName));
                system.Set(mouse.position, new Vector2(at.x * camera.pixelWidth, at.y * camera.pixelHeight));
                system.Press(mouse.leftButton);
                screen.Play(0.1);
                system.Release(mouse.leftButton);
                screen.Draw();

                Assert.IsTrue(session.State.Log.Any(e => e.Command is TargetCommand));
                Assert.AreEqual(1, Drawn(SkirmishScreen.TargetName));

                foreach (var (key, order) in new[] { (keys.gKey, TacticalOrder.TargetGround), (keys.pKey, TacticalOrder.Protect) })
                {
                    system.Press(key);
                    screen.Play(0.1);
                    system.Release(key);
                    Assert.AreEqual(order, screen.Tactical.Awaiting);
                }

                system.Press(mouse.rightButton);
                screen.Play(0.1);
                screen.Draw();

                Assert.IsNull(screen.Tactical.SelectedSectionId);
                Assert.IsNull(root.Q(SkirmishScreen.OrdersName));
            }
            finally
            {
                system.TearDown();
            }
        }

        [Test]
        public void CMD_018_CMD_026_a_selected_Officer_is_offered_every_order_and_its_waypoints_and_target_line_are_drawn()
        {
            var session = Show(SkirmishSession.Start);
            var screen = host.GetComponent<SkirmishScreen>();
            screen.Choose(session.Choices[0].OfficerId);
            var officer = session.State.Sides[session.OwnSide].Brigades.Select(b => b.Officer).Single(o => !o.IsPlayerControlled);
            screen.Tactical.Update(new OfficerInput { SwitchView = true }, 0, 1);
            screen.Tactical.Update(default, 1, 1);
            Assert.IsTrue(screen.Tactical.SelectOfficer(officer.Id));
            screen.Draw();
            var panel = root.Q(SkirmishScreen.OrdersName);

            var offered = System.Enum.GetValues(typeof(TacticalOrder)).Cast<TacticalOrder>()
                .Select(o => SkirmishScreen.OrderName + o).ToArray();
            CollectionAssert.AreEqual(offered, panel.Query<Button>().ToList()
                .Where(b => b.style.display != DisplayStyle.None).Select(b => b.name).ToArray());
            StringAssert.Contains("target", panel.Q<Label>(SkirmishScreen.HelpName).text);
            var enemy = session.State.Sides[1 - session.OwnSide].Brigades[0].Sections[0];
            Assert.IsTrue(session.State.ApplyCommand(new OfficerTargetCommand(officer.Id, enemy.Id)).Accepted);
            screen.Draw();
            Assert.AreEqual(1, Drawn(SkirmishScreen.TargetName));

            screen.Tactical.Give(TacticalOrder.FallBack);
            screen.Draw();

            Assert.AreEqual(1, Drawn(SkirmishScreen.RouteName));
            Assert.AreEqual(1, Drawn(SkirmishScreen.WaypointName));
            StringAssert.Contains("Falling back", panel.Q<Label>(SkirmishScreen.OrderTextName).text);

            Assert.IsTrue(screen.Tactical.Select(session.State.Sides[session.OwnSide].Brigades[0].Sections[0].Id));
            screen.Draw();
            CollectionAssert.AreEqual(offered, panel.Query<Button>().ToList()
                .Where(b => b.style.display != DisplayStyle.None).Select(b => b.name).ToArray());
        }

        [Test]
        public void CMD_002_the_tactical_view_says_whether_time_is_running_and_has_a_button_for_it()
        {
            var session = Show(SkirmishSession.Start);
            var screen = host.GetComponent<SkirmishScreen>();
            screen.Choose(session.Choices[0].OfficerId);
            Assert.IsNull(root.Q(SkirmishScreen.TimeName));
            screen.Tactical.Update(new OfficerInput { SwitchView = true }, 0, 1);
            screen.Tactical.Update(default, 1, 1);
            screen.Draw();

            Assert.AreEqual("PAUSED", root.Q<Label>(SkirmishScreen.TimeTextName).text);
            Assert.AreEqual("Resume (Space)", root.Q<Button>(SkirmishScreen.TimeButtonName).text);
            screen.Tactical.ToggleTime();
            screen.Draw();

            Assert.AreEqual("TIME RUNNING", root.Q<Label>(SkirmishScreen.TimeTextName).text);
            Assert.AreEqual("Pause (Space)", root.Q<Button>(SkirmishScreen.TimeButtonName).text);
        }

        [Test]
        public void PCH_001_the_camera_sits_behind_the_players_Officer_with_an_aim_line()
        {
            var session = Show(SkirmishSession.Start);
            var screen = host.GetComponent<SkirmishScreen>();
            screen.Choose(session.Choices[1].OfficerId);
            var pose = screen.Controls.Camera.Value;
            var camera = host.GetComponent<Camera>();

            Assert.IsFalse(camera.orthographic);
            Assert.Less(Vector3.Distance(new Vector3(pose.X, pose.Height, pose.Y), camera.transform.position), 0.01f);
            Assert.AreEqual(1, Drawn(SkirmishScreen.AimName));
        }

        [Test]
        public void CMD_028_a_shot_draws_a_tracer_and_a_hit_marker_once_each_even_when_drawn_twice()
        {
            var session = Show(SkirmishSession.Shooting);
            var screen = host.GetComponent<SkirmishScreen>();
            var shown = session.Tracers.Shown(session.State);
            var lines = shown.Count(t => t.LineShown);
            var marks = shown.Count(t => t.MarkerShown);
            Assert.Greater(marks, 0);

            screen.Draw();
            screen.Draw();

            var active = host.GetComponentsInChildren<Transform>().Where(t => t.gameObject.activeSelf);
            Assert.AreEqual(lines, active.Count(t => t.name == SkirmishScreen.TracerName));
            Assert.AreEqual(marks, active.Count(t => t.name == SkirmishScreen.HitMarkerName));
        }

        private int ActiveFigures() => host.GetComponentsInChildren<Transform>()
            .Count(t => t.gameObject.activeSelf && (t.name == SkirmishScreen.UnitName || t.name == SkirmishScreen.OfficerName));

        [Test]
        public void PCH_015_tall_cover_hides_enemy_figures_and_labels_in_third_person_and_the_tactical_view_shows_all()
        {
            var session = Show(SkirmishSession.Start);
            var screen = host.GetComponent<SkirmishScreen>();
            // The second Officer looks east along the tall block at x -44, y 10 to 16.
            screen.Choose(session.Choices[1].OfficerId);
            screen.Draw();
            var eye = host.GetComponent<Camera>().transform.position;
            var all = session.Figures;
            var hidden = all.Where(f => !f.Own && CoverSight.TallCoverBetween(session.State.Map,
                At(eye.x, eye.z), At(f.X, f.Y))).ToList();

            Assert.Greater(hidden.Count, 0);
            Assert.AreEqual(all.Count - hidden.Count, ActiveFigures());
            var hiddenLabels = session.Labels.Where(l => !FigureSight.Shown(session.State.Map, (eye.x, eye.z), l.X, l.Y, l.Own)).ToList();
            Assert.Greater(hiddenLabels.Count, 0);
            foreach (var label in session.Labels)
                Assert.AreEqual(hiddenLabels.Contains(label) ? DisplayStyle.None : DisplayStyle.Flex,
                    root.Q(label.Key).style.display.value, label.Key);

            // Sweeping to the tactical view and back never hides anything on the way.
            screen.Tactical.Update(new OfficerInput { SwitchView = true }, 0, 1);
            screen.Tactical.Update(default, 0.1, 1);
            screen.Draw();
            Assert.IsTrue(screen.Tactical.Active);
            Assert.AreEqual(all.Count, ActiveFigures());
        }

        private static WeirdWar.Core.Battle.FixedVector2 At(float x, float y) => new WeirdWar.Core.Battle.FixedVector2(
            WeirdWar.Core.Battle.Fixed.FromRaw((long)(x * WeirdWar.Core.Battle.Fixed.One.Raw)),
            WeirdWar.Core.Battle.Fixed.FromRaw((long)(y * WeirdWar.Core.Battle.Fixed.One.Raw)));
    }
}
