using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kvartal.Duel.Tests
{
    public sealed class DuelTests
    {
        [Test]
        public void SingleSceneHasOnlyDuelInput()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Kvartal/StandingDuel/StandingDuel.unity",
                OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                Assert.AreEqual(1, roots.Length);
                Assert.IsNotNull(roots[0].GetComponent<DuelScene>());
                Assert.IsNull(roots[0].GetComponentInChildren<Kvartal.Core.Player.Adapter.PlayerAdapter>(true));
                Assert.IsNotNull(Resources.Load<Kvartal.DemoReactions.SwatProfile>("D2Swat"));
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [TestCase(Drill.Reach, Result.Clean)]
        [TestCase(Drill.Early, Result.Block)]
        [TestCase(Drill.Late, Result.Clean)]
        [TestCase(Drill.Far, Result.Miss)]
        [TestCase(Drill.Wrong, Result.Clean)]
        [TestCase(Drill.Ribs, Result.Block)]
        [TestCase(Drill.Glance, Result.Glance)]
        public void FirstContactIsUniqueBothWays(Drill kind, Result expected)
        {
            foreach (bool mirror in new[] { false, true })
            {
                var t = new Trial(kind, mirror);
                var b = new Bout(null, t.Distance, t.Seed);
                int count = 0;
                b.Event += e => {
                    if (e.Cue != Cue.Contact && e.Cue != Cue.Miss) return;
                    count++;
                    Assert.AreEqual(expected, e.Impact.Result);
                    Assert.AreEqual(mirror ? 1 : 0, e.Actor);
                };
                while (b.Tick < t.Duration) t.Play(b);
                Assert.AreEqual(1, count);
            }
        }

        [Test]
        public void SupportLossAndTwoResets()
        {
            var t = new Trial(Drill.Collapse);
            var b = new Bout(null, t.Distance);
            for (int i = 0; i < 2; i++)
            {
                while (b.Tick < t.Duration) t.Play(b);
                Assert.IsTrue(b.Rival.Down);
                Assert.Greater(b.Rival.Health, 0);
                b.Reset(t.Distance);
                Assert.That(b.Player.Free && b.Rival.Free && b.Rival.Balance == 1);
                Assert.AreEqual(0, b.Player.Fatigue + b.Player.High + b.Rival.Low);
            }
        }
    }
}
