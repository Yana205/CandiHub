using System.Collections.Generic;
using UnityEngine;

namespace PanDulce.Core
{
    /// <summary>How the first drop is taught. Values are saved in Tuning.asset.</summary>
    public enum HintStyle { None = 0, Words = 1, Picture = 2, Ghost = 3 }

    /// <summary>What the player gets when the box fills up. Saved in Tuning.asset.</summary>
    public enum HelperStyle
    {
        Original = 0,       // the two bottom buttons the game shipped with
        SaleReward = 1,     // no buttons: every third sale clears the small desserts
        TwoIcons = 2,       // two big picture buttons, both paid with coins
        WhenNeeded = 3      // one big button that only shows up when the box is nearly full
    }

    /// <summary>
    /// The first-drop hint: up until the player's first merge, then gone for the session.
    /// "Play again" does not bring it back — by then they know.
    /// </summary>
    public sealed class FirstHint
    {
        public bool Learned { get; private set; }
        public bool Visible(HintStyle style) => style != HintStyle.None && !Learned;
        public void OnMerge() => Learned = true;
        public void ShowAgain() => Learned = false;
    }

    public enum BoxLevel { Calm, Near, Over }

    /// <summary>
    /// Says how full the box is in words a player can use. Calm shows nothing at all; Near is
    /// the early warning; Over is the countdown, and agrees with TopOutWatch to the frame
    /// because it reads that watch rather than keeping a second clock.
    /// </summary>
    public sealed class BoxWarning
    {
        /// <summary>Near starts when a settled dessert is this close under the line, sim px.</summary>
        public const float NearPx = 40f;

        /// <summary>How long Near lingers, so a wobbling pile cannot make it flicker.</summary>
        public const float LingerSec = 0.8f;

        float lastNearAt = -999f;

        public BoxLevel Level { get; private set; }
        public int SecondsLeft { get; private set; }

        public void Tick(IReadOnlyList<Body> bodies, float now, ISimConfig cfg, TopOutWatch watch)
        {
            if (!cfg.TopOut) { Level = BoxLevel.Calm; return; }

            for (int i = 0; i < bodies.Count; i++)
                if (TopOutWatch.Settled(bodies[i], now)
                    && TopOutWatch.Top(bodies[i], cfg) < cfg.TopOutLine + NearPx)
                { lastNearAt = now; break; }

            SecondsLeft = Mathf.Max(1, Mathf.CeilToInt(cfg.TopOutGrace - watch.DangerT));
            Level = watch.Blinking ? BoxLevel.Over
                  : now - lastNearAt < LingerSec ? BoxLevel.Near : BoxLevel.Calm;
        }

        public void Reset() { lastNearAt = -999f; Level = BoxLevel.Calm; }
    }

    /// <summary>Counts sales toward the free tidy-up of HelperStyle.SaleReward.</summary>
    public sealed class SaleStreak
    {
        public const int Need = 3;
        public int Count { get; private set; }

        /// <summary>True on the sale that fills the card; the card then starts over.</summary>
        public bool AddSale()
        {
            if (++Count < Need) return false;
            Count = 0;
            return true;
        }

        public void Reset() => Count = 0;
    }

    /// <summary>
    /// The number on the coin chip. The purse is paid at once, so nothing can be lost, but the
    /// chip only counts a coin when the drawn coin lands on it. That is what makes "I sold it"
    /// and "I got paid" read as one event.
    /// </summary>
    public sealed class CoinTicker
    {
        public const int MaxCoins = 6;
        public int InAir { get; private set; }
        public int Shown(int purse) => Mathf.Max(0, purse - InAir);
        public void Launch(int amount) => InAir += Mathf.Max(0, amount);
        public void Land(int amount) => InAir = Mathf.Max(0, InAir - amount);
        public void Reset() => InAir = 0;

        /// <summary>How many coins to draw, and what coin i is worth. Always sums to amount.</summary>
        public static int CoinCount(int amount) => Mathf.Clamp(amount, 0, MaxCoins);
        public static int CoinValue(int amount, int i)
        {
            int n = CoinCount(amount);
            return n == 0 ? 0 : amount / n + (i < amount % n ? 1 : 0);
        }
    }
}
