using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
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
        public void FOW_011_the_scene_draws_every_Unit_and_Officer_of_both_sides()
        {
            var session = Show(SkirmishSession.Start);

            Assert.AreEqual(session.Figures.Count(f => !f.Officer), Drawn(SkirmishScreen.UnitName));
            Assert.AreEqual(2, Drawn(SkirmishScreen.OfficerName));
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
    }
}
