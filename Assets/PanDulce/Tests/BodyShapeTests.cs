using NUnit.Framework;
using PanDulce.Core;
using UnityEngine;

namespace PanDulce.Tests
{
    /// <summary>Flat mochi, tall purin: the oval shapes and how the box treats them.</summary>
    public class BodyShapeTests
    {
        static readonly Vector2 Flat = new Vector2(1.3f, 0.6f);

        static SimConfigData Cfg(Vector2 shape)
        {
            var c = new SimConfigData { startingBodies = 0, floorSag = 0f, centerPull = 0f, idleMergeSec = 999f, mergeTouchSec = 999f };
            c.tierShape = new[] { shape, shape, shape, shape, shape };
            return c;
        }

        static MergeSim Settle(SimConfigData c, float seconds, params float[] xs)
        {
            var sim = new MergeSim(c, new System.Random(3));
            sim.Bodies.Clear();
            for (int i = 0; i < xs.Length; i++)
            {
                Body b = sim.MakeBody(xs[i], c.floorY - 60f - 70f * i, 2, 1f);
                b.rot = 0f; b.vrot = 0f;
            }
            for (int i = 0; i < seconds * 60f; i++) sim.Tick(1f / 60f);
            return sim;
        }

        [Test]
        public void RoundShape_IsThePlainRadiusInEveryDirection()
        {
            var b = new Body { rot = 0.7f };
            Assert.That(BodyShape.Edge(b, 30f, Vector2.one, 0.6f, 0.8f), Is.EqualTo(30f));
            Assert.That(BodyShape.HalfWidth(b, 30f, Vector2.one), Is.EqualTo(30f));
            Assert.That(BodyShape.HalfHeight(b, 30f, Vector2.one), Is.EqualTo(30f));
        }

        [Test]
        public void FlatShape_ReachesWideAndLow_AndSwapsWhenTurnedOnItsSide()
        {
            var b = new Body { rot = 0f };
            Assert.That(BodyShape.Edge(b, 10f, Flat, 1f, 0f), Is.EqualTo(13f).Within(0.01f));
            Assert.That(BodyShape.Edge(b, 10f, Flat, 0f, 1f), Is.EqualTo(6f).Within(0.01f));
            b.rot = Mathf.PI / 2f;
            Assert.That(BodyShape.HalfWidth(b, 10f, Flat), Is.EqualTo(6f).Within(0.01f));
            Assert.That(BodyShape.HalfHeight(b, 10f, Flat), Is.EqualTo(13f).Within(0.01f));
        }

        [Test]
        public void FlatDessert_RestsOnItsFlatSide()
        {
            var c = Cfg(Flat);
            var sim = Settle(c, 3f, 180f);
            float r = TierTable.EffectiveRadius(2, c);
            Assert.That(sim.Bodies[0].y, Is.EqualTo(c.floorY - r * Flat.y).Within(1f));
        }

        [Test]
        public void TippedDessert_TurnsItselfUpright()
        {
            var c = Cfg(Flat);
            var sim = Settle(c, 0f, 180f);
            sim.Bodies[0].rot = 1.4f;
            for (int i = 0; i < 180; i++) sim.Tick(1f / 60f);
            Assert.That(Mathf.Abs(sim.Bodies[0].rot), Is.LessThan(0.1f));
        }

        [Test]
        public void FlatDesserts_StackCloserThanCircles()
        {
            var flat = Cfg(Flat);
            var sim = Settle(flat, 4f, 180f, 180f);
            float gap = Mathf.Abs(sim.Bodies[0].y - sim.Bodies[1].y);
            float r = TierTable.EffectiveRadius(2, flat);
            Assert.That(gap, Is.EqualTo(2f * r * Flat.y).Within(3f));
        }

        [Test]
        public void Walls_StopTheWideEdge()
        {
            var c = Cfg(Flat);
            var sim = Settle(c, 2f, c.wallLeft + 1f);
            float r = TierTable.EffectiveRadius(2, c);
            Assert.That(sim.Bodies[0].x, Is.GreaterThanOrEqualTo(c.wallLeft + r * Flat.x - 1f));
        }

        [Test]
        public void TopOut_JudgesTheRealTop()
        {
            var c = Cfg(Flat);
            c.topOutEdge = 1f;
            var b = new Body { tier = 2, spawnT = 1f, y = 100f };
            Assert.That(TopOutWatch.Top(b, c),
                        Is.EqualTo(100f - TierTable.EffectiveRadius(2, c) * Flat.y).Within(0.01f));
        }
    }
}
