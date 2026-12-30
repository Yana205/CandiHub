using System.Collections.Generic;
using NUnit.Framework;
using PanDulce.Core;

namespace PanDulce.Tests
{
    /// <summary>The first hint, the box warning, the stamp card and the coin counter.</summary>
    public class PlayerHelpTests
    {
        const float Dt = 1f / 60f;

        static SimConfigData Box() => new SimConfigData
        {
            topOut = true, topOutLine = 0f, topOutEdge = 1f, topOutGrace = 2.2f, sizeScale = 1f
        };

        static Body Resting(float top, int tier, ISimConfig cfg)
        {
            var b = new Body(); b.Reset(); b.tier = tier;
            b.y = top + TierTable.EffectiveRadius(tier, cfg);
            return b;
        }

        [TestCase(HintStyle.Words)]
        [TestCase(HintStyle.Picture)]
        [TestCase(HintStyle.Ghost)]
        public void Hint_ShowsUntilTheFirstMerge_ThenStaysGone(HintStyle style)
        {
            var hint = new FirstHint();
            Assert.That(hint.Visible(style), Is.True);
            hint.OnMerge();
            Assert.That(hint.Visible(style), Is.False);
        }

        [Test]
        public void Hint_None_NeverShows() => Assert.That(new FirstHint().Visible(HintStyle.None), Is.False);

        [Test]
        public void Hint_IsStillUpAfterADropThatMissed_AndGoesOnARealMerge()
        {
            var cfg = new SimConfigData { startingBodies = 0, startDiscovered = 1, sizeScale = 1f };
            var sim = new MergeSim(cfg, new System.Random(1));
            var hint = new FirstHint();
            sim.Merged += (t, p, n) => hint.OnMerge();
            sim.Drop(60f, true);
            for (int i = 0; i < 90; i++) sim.Tick(Dt);
            Assert.That(hint.Visible(HintStyle.Picture), Is.True);
            sim.Drop(sim.Bodies[0].x, true);
            for (int i = 0; i < 240; i++) sim.Tick(Dt);
            Assert.That(hint.Visible(HintStyle.Picture), Is.False);
        }

        [Test]
        public void Warning_IsCalm_ThenNear_ThenCountsDownToTheEndOfTheRun()
        {
            var cfg = Box();
            var watch = new TopOutWatch();
            var warn = new BoxWarning();
            var body = Resting(100f, 0, cfg);
            var pile = new List<Body> { body };

            watch.Tick(Dt, pile, 10f, cfg); warn.Tick(pile, 10f, cfg, watch);
            Assert.That(warn.Level, Is.EqualTo(BoxLevel.Calm));

            body.y -= 80f;      // top edge at 20: under the line, inside NearPx
            watch.Tick(Dt, pile, 11f, cfg); warn.Tick(pile, 11f, cfg, watch);
            Assert.That(warn.Level, Is.EqualTo(BoxLevel.Near));

            body.y -= 40f;      // sticking out
            var seen = new List<int>();
            float now = 12f;
            bool ended = false;
            while (!ended && now < 20f)
            {
                ended = watch.Tick(Dt, pile, now, cfg);
                warn.Tick(pile, now, cfg, watch);
                if (warn.Level == BoxLevel.Over && (seen.Count == 0 || seen[seen.Count - 1] != warn.SecondsLeft))
                    seen.Add(warn.SecondsLeft);
                now += Dt;
            }
            Assert.That(ended, Is.True);
            Assert.That(seen, Is.EqualTo(new[] { 2, 1 }));
        }

        [Test]
        public void Warning_IgnoresADessertThatIsStillFalling()
        {
            var cfg = Box();
            var falling = Resting(-50f, 0, cfg);
            falling.vy = 400f;
            var pile = new List<Body> { falling };
            var watch = new TopOutWatch();
            var warn = new BoxWarning();
            watch.Tick(Dt, pile, 10f, cfg); warn.Tick(pile, 10f, cfg, watch);
            Assert.That(warn.Level, Is.EqualTo(BoxLevel.Calm));
        }

        [Test]
        public void EdgeRule_JudgesEveryDessertByItsTop_WhateverItsSize()
        {
            var cfg = Box();
            for (int t = 0; t < TierTable.Count; t++)
                Assert.That(TopOutWatch.Top(Resting(5f, t, cfg), cfg), Is.EqualTo(5f).Within(0.01f));
        }

        [Test]
        public void StampCard_PaysOnEveryThirdSale()
        {
            var card = new SaleStreak();
            var paid = new List<bool>();
            for (int i = 0; i < 7; i++) paid.Add(card.AddSale());
            Assert.That(paid, Is.EqualTo(new[] { false, false, true, false, false, true, false }));
            Assert.That(card.Count, Is.EqualTo(1));
        }

        [Test]
        public void Coins_TheChipCatchesUpExactly_ForEverySalePrice()
        {
            for (int pay = 0; pay <= 60; pay++)
            {
                var ticker = new CoinTicker();
                int purse = 100 + pay;
                ticker.Launch(pay);
                Assert.That(ticker.Shown(purse), Is.EqualTo(100), "nothing counted before a coin lands");
                for (int i = 0; i < CoinTicker.CoinCount(pay); i++)
                {
                    Assert.That(CoinTicker.CoinValue(pay, i), Is.GreaterThan(0));
                    ticker.Land(CoinTicker.CoinValue(pay, i));
                }
                Assert.That(ticker.Shown(purse), Is.EqualTo(purse), $"pay {pay}");
            }
        }

        [Test]
        public void DropY_IsWhereTheDessertStarts()
        {
            var cfg = new SimConfigData { startingBodies = 0, dropY = -82f };
            var sim = new MergeSim(cfg, new System.Random(1));
            sim.Drop(200f, true);
            Assert.That(sim.Bodies[0].y, Is.EqualTo(-82f));
        }
    }
}
