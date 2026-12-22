using TMPro;
using UnityEngine;

namespace PanDulce.Runtime
{
    /// <summary>
    /// Top HUD — stage (0,0) 430 × 56 (§8.2).
    ///
    /// The centre carries the "Sweet Bakery" title per the mock; score lives on the run-end card.
    ///
    /// The generated brown panel and its border are gone (2026-08-09, Yana's call): they
    /// covered the noren and the 菓子パン sign, which is the shop's real signage. In their
    /// place the drawn slab from the skin hangs off the frame's top-left, and the chips are
    /// drawings too, so each widget carries its own fill instead of borrowing the bar's.
    /// </summary>
    public sealed class TopBarView : GeneratedView
    {
        /// <summary>
        /// Chip band, in stage px. Authored placement (Lital, 2026-08-08): both plates and
        /// both figures centre on local y -0.281, so the plate top is that centre less half
        /// its height and the labels sit straight on it.
        /// </summary>
        const float ChipH = 38f;
        const float ChipMidY = 28.1f;
        const float ChipY = ChipMidY - ChipH * 0.5f;

        /// <summary>
        /// The slab, in stage px. Authored by hand in the scene (Lital, 2026-08-09) and read
        /// back from there: deliberately larger than the 446 × 965 an iPhone 15 shows, and
        /// hung past the frame's top-left, so the drawing runs off every edge instead of
        /// ending in a seam. Only the bottom edge is pinned — it stays on the 56 px bar line,
        /// which is what the chips and the title are placed against.
        /// </summary>
        const float BarX = -46.21f;
        const float BarY = -74.48f;
        const float BarW = 501.7f;
        const float BarH = 130.49f;

        /// <summary>Border band, kept for the no-art fallback. Sits on the slab's bottom edge.</summary>
        const float BorderY = 52f;
        const float BorderH = 4f;

        TextMeshPro customersLabel, coinsLabel;
        int shownServed = -1, shownCoins = -1;

        protected override void Build()
        {
            shownServed = -1;
            shownCoins = -1;
            var t = Content;

            // The drawn slab already carries its own bottom edge, so it replaces both the
            // generated gradient and the BottomBorder strip that used to sit on top of it.
            Sprite barArt = skin != null ? skin.TopBar : null;
            ViewFactory.Rect(t, "Background",
                             barArt != null ? barArt : Shapes.VerticalGradient(64, 1f, 0.89f),
                             BarX, BarY, BarW, BarH,
                             barArt != null ? Color.white : Palette.BarTop, "Overlay", 0);
            if (barArt == null)
                ViewFactory.Rect(t, "BottomBorder", Shapes.White, BarX, BorderY,
                                 BarW, BorderH, Palette.BarBorder, "Overlay", 1);

            // Both chips are drawings of an icon plus a number pill, so they are sized to the
            // art's own aspect (28 px tall would squash the panda) and the label is pushed
            // into the pill. The drawn icon now says "customers" and "coins", so the labels
            // carry the bare figure — a "Customers: n" caption would run over the face.
            Sprite customersArt = skin != null ? skin.CustomersChip : null;
            ViewFactory.Plate(t, "CustomersChip", customersArt,
                              10f, ChipY, 104f, ChipH, 10, ChipTint(customersArt), "Overlay", 2);
            customersLabel = ViewFactory.Label(t, "CustomersLabel", "0",
                                               50f, ChipMidY, 58f, 15f, ChipInk(customersArt), "Overlay", 3);

            // Sweet Bakery — 22px 800 cream with a 2px dark drop (§8.2)
            ViewFactory.Label(t, "TitleShadow", "Sweet Bakery", 115f, 32f, 200f, 22f,
                              Palette.Hex("#6f4a2c"), "Overlay", 2);
            ViewFactory.Label(t, "Title", "Sweet Bakery", 115f, 30f, 200f, 22f,
                              Palette.Cream, "Overlay", 3);
            // The next-dessert preview lives on the play-area plaque only (NextPlaqueView).

            // Coin chip on the right — serves pay in, the clearance boost draws out.
            Sprite coinArt = skin != null ? skin.CoinChip : null;
            coinChip = ViewFactory.Plate(t, "CoinChip", coinArt,
                              316f, ChipY, 104f, ChipH, 10, ChipTint(coinArt), "Overlay", 2);
            coinsLabel = ViewFactory.Label(t, "CoinsLabel", "0",
                                           356f, ChipMidY, 60f, 15f, ChipInk(coinArt), "Overlay", 3);
            if (coinChip != null) chipScaleHome = coinChip.transform.localScale;
            if (coinsLabel != null) coinsScaleHome = coinsLabel.transform.localScale;
        }

        /// <summary>Untinted when the drawing carries its own colour, else the flat chip fill.</summary>
        static Color ChipTint(Sprite art) => art != null ? Color.white : Palette.ChipFill;

        /// <summary>The art's pill is cream, so the figure has to darken to stay legible.</summary>
        static Color ChipInk(Sprite art) => art != null ? Palette.Crust : Palette.Cream;

        const float BumpSec = 0.3f;
        SpriteRenderer coinChip;
        Vector3 chipScaleHome = Vector3.one, coinsScaleHome = Vector3.one;
        float bumpAt = -1f;

        /// <summary>World position of the drawn coin, where flying coins should land.</summary>
        public Vector3 CoinWorldPosition
            => coinChip == null ? transform.position
             : coinChip.transform.TransformPoint(new Vector3(-coinChip.size.x * 0.36f, 0f, 0f));

        /// <summary>A coin arrived: the chip and its number hop once.</summary>
        public void BumpCoins() => bumpAt = Time.time;

        void Bump()
        {
            if (bumpAt < 0f) return;
            float k = (Time.time - bumpAt) / BumpSec;
            float s = k >= 1f ? 1f : 1f + 0.22f * Mathf.Sin(k * Mathf.PI);
            if (k >= 1f) bumpAt = -1f;
            if (coinChip != null) coinChip.transform.localScale = chipScaleHome * s;
            if (coinsLabel != null) coinsLabel.transform.localScale = coinsScaleHome * s;
        }

        public void Sync(int served, int coins)
        {
            if (!IsBuilt) return;
            Bump();
            if (served != shownServed && customersLabel != null)
            { shownServed = served; customersLabel.text = served.ToString(); }
            if (coins != shownCoins && coinsLabel != null)
            { shownCoins = coins; coinsLabel.text = coins.ToString(); }   // the art is the coin
        }
    }
}
