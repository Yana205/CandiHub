using PanDulce.Core;
using TMPro;
using UnityEngine;

namespace PanDulce.Runtime
{
    public enum HelperTap { None, Shake, Toss }

    /// <summary>
    /// The three replacements for the two flat bottom buttons (Tuning ▸ helperStyle):
    ///   SaleReward — a stamp card, no buttons at all.
    ///   TwoIcons   — two big round picture buttons, priced in coins.
    ///   WhenNeeded — one big button that slides in only while the box is nearly full.
    /// Lives in stage px, drawn over the bar's slab.
    /// </summary>
    public sealed class HelperView : MonoBehaviour
    {
        const float IconR = 36f, IconY = 806f, ShakeX = 126f, TossX = 304f;
        const float NeedW = 300f, NeedH = 66f, NeedX = 65f, NeedY = 748f;

        sealed class IconButton
        {
            public Transform root;
            public SpriteRenderer face, rim;
            public SpriteRenderer[] art;
            public TextMeshPro price;
            public string shownPrice;
        }

        GameObject card, icons, need;
        readonly SpriteRenderer[] stamps = new SpriteRenderer[SaleStreak.Need];
        IconButton shake, toss;
        SpriteRenderer needFace;
        TextMeshPro needPrice;
        string shownNeed;
        float needK, denyAt = -1f, stampAt = -1f;
        HelperTap denied;

        public void Init(PastryDatabase db, UiSkin skin)
        {
            Sprite coin = skin != null && skin.Coin != null ? skin.Coin : Shapes.Circle(32);

            card = ViewFactory.Node(transform, "StampCard");
            ViewFactory.Label(card.transform, "Text", "3 sales = clear small ones", 18f, 856f, 236f, 20f,
                              Palette.Cream, "Overlay", 40);
            for (int i = 0; i < stamps.Length; i++)
            {
                float x = 286f + i * 46f;
                ViewFactory.Rect(card.transform, $"Slot_{i}", Shapes.Circle(64), x - 19f, 837f, 38f, 38f,
                                 Palette.DarkCrust, "Overlay", 40);
                stamps[i] = ViewFactory.Rect(card.transform, $"Stamp_{i}", coin, x - 17f, 839f, 34f, 34f,
                                             Color.white, "Overlay", 41);
            }

            icons = ViewFactory.Node(transform, "Icons");
            shake = MakeIcon("Shake", "Shake", ShakeX, coin, db, false);
            toss = MakeIcon("Toss", "Clear small", TossX, coin, db, true);

            need = ViewFactory.Node(transform, "Need");
            var n = need.transform;
            ViewFactory.Panel(n, "Shadow", 0f, 5f, NeedW, NeedH, 22, Palette.DarkCrust, "Overlay", 50);
            needFace = ViewFactory.Panel(n, "Face", 0f, 0f, NeedW, NeedH, 22, Palette.Hex("#5c7a32"), "Overlay", 51);
            ViewFactory.Icon(n, "Mochi", db, 0, 36f, 36f, 17f, "Overlay", 52);
            ViewFactory.Icon(n, "Purin", db, 1, 66f, 32f, 19f, "Overlay", 53);
            ViewFactory.Label(n, "Text", "Clear small ones", 88f, 33f, 136f, 20f, Color.white, "Overlay", 52);
            ViewFactory.Rect(n, "Coin", coin, 228f, 20f, 26f, 26f, Color.white, "Overlay", 52);
            needPrice = ViewFactory.Label(n, "Price", "", 254f, 33f, 40f, 20f, Color.white, "Overlay", 52);
            need.SetActive(false);
        }

        IconButton MakeIcon(string name, string caption, float cx, Sprite coin, PastryDatabase db, bool minis)
        {
            var b = new IconButton { root = ViewFactory.NodeTransform(icons.transform, name, cx, IconY) };
            var t = b.root;
            b.rim = ViewFactory.Rect(t, "Rim", Shapes.Circle(160), -IconR - 4f, -IconR - 4f,
                                     IconR * 2f + 8f, IconR * 2f + 8f, Palette.DarkCrust, "Overlay", 40);
            b.face = ViewFactory.Rect(t, "Face", Shapes.Circle(160), -IconR, -IconR, IconR * 2f, IconR * 2f,
                                      Palette.Hex("#fffaf0"), "Overlay", 41);
            if (minis)
                b.art = new[]
                {
                    ViewFactory.Icon(t, "Mochi", db, 0, -12f, 6f, 14f, "Overlay", 42),
                    ViewFactory.Icon(t, "Purin", db, 1, 11f, -4f, 17f, "Overlay", 43),
                };
            else
                b.art = new[]
                {
                    ViewFactory.Icon(t, "Donut", db, 3, 0f, 0f, 20f, "Overlay", 42),
                    ViewFactory.Rect(t, "L", Shapes.Panel(2), -30f, -9f, 4f, 18f, Palette.Crust, "Overlay", 42, 14f),
                    ViewFactory.Rect(t, "R", Shapes.Panel(2), 26f, -9f, 4f, 18f, Palette.Crust, "Overlay", 42, -14f),
                };
            ViewFactory.Label(t, "Caption", caption, -70f, 59f, 140f, 18f, Palette.Cream, "Overlay", 42);
            ViewFactory.Panel(t, "PricePlate", 14f, -47f, 62f, 26f, 13, Palette.DarkCrust, "Overlay", 44);
            ViewFactory.Rect(t, "PriceCoin", coin, 16f, -45f, 22f, 22f, Color.white, "Overlay", 45);
            b.price = ViewFactory.Label(t, "Price", "", 36f, -34f, 38f, 15f, Color.white, "Overlay", 45);
            return b;
        }

        public void Sync(HelperStyle style, int streak, int coins, int shakeCost, int tossCost,
                         bool hasSmall, bool hasAny, BoxLevel level, float dt)
        {
            Show(card, style == HelperStyle.SaleReward);
            Show(icons, style == HelperStyle.TwoIcons);

            if (style == HelperStyle.SaleReward)
            {
                // The full card is held for a beat, or the third stamp would never be seen.
                bool full = stampAt >= 0f && Time.time - stampAt < 0.9f;
                for (int i = 0; i < stamps.Length; i++)
                {
                    stamps[i].enabled = full || i < streak;
                    float pop = full ? 1f + 0.18f * Mathf.Sin((Time.time - stampAt) * 14f) : 1f;
                    stamps[i].transform.localScale = Vector3.one * pop;
                }
            }

            if (style == HelperStyle.TwoIcons)
            {
                Paint(shake, HelperTap.Shake, coins, shakeCost, hasAny, level);
                Paint(toss, HelperTap.Toss, coins, tossCost, hasSmall, level);
            }

            bool wanted = style == HelperStyle.WhenNeeded && level != BoxLevel.Calm && hasSmall;
            needK = Mathf.MoveTowards(needK, wanted ? 1f : 0f, dt / 0.25f);
            Show(need, needK > 0f);
            if (needK <= 0f) return;
            bool canPay = coins >= tossCost;
            string price = canPay ? tossCost.ToString() : $"{coins}/{tossCost}";
            if (price != shownNeed) { shownNeed = price; needPrice.text = price; }
            needFace.color = canPay ? Palette.Hex("#5c7a32") : Palette.Hex("#8c7b6c");
            float e = 1f - (1f - needK) * (1f - needK);
            float beat = canPay ? 1f + 0.03f * Mathf.Sin(Time.time * 6f) : 1f;
            need.transform.localScale = Vector3.one * beat;
            need.transform.localPosition = StageCoords.Stage(
                NeedX - NeedW * (beat - 1f) * 0.5f + Wiggle(HelperTap.Toss), NeedY + 160f * (1f - e));
        }

        void Paint(IconButton b, HelperTap which, int coins, int cost, bool useful, BoxLevel level)
        {
            bool ready = useful && coins >= cost;
            string price = coins >= cost ? cost.ToString() : $"{coins}/{cost}";
            if (price != b.shownPrice) { b.shownPrice = price; b.price.text = price; }
            b.face.color = ready ? Palette.Hex("#fffaf0") : Palette.Hex("#d3c0a8");
            b.rim.color = ready ? Palette.Amber : Palette.DarkCrust;
            foreach (var s in b.art) if (s != null) s.color = Palette.WithAlpha(s.color, ready ? 1f : 0.7f);
            // Only asks for attention when it would actually help.
            float beat = ready && level != BoxLevel.Calm ? 1f + 0.08f * Mathf.Abs(Mathf.Sin(Time.time * 5f)) : 1f;
            b.root.localScale = Vector3.one * beat;
            b.root.localPosition = StageCoords.Stage((which == HelperTap.Shake ? ShakeX : TossX) + Wiggle(which), IconY);
        }

        float Wiggle(HelperTap which)
        {
            if (denyAt < 0f || denied != which) return 0f;
            float k = (Time.time - denyAt) / 0.35f;
            if (k >= 1f) { denyAt = -1f; return 0f; }
            return Mathf.Sin(k * Mathf.PI * 4f) * (1f - k) * 6f;
        }

        public void Deny(HelperTap which) { denied = which; denyAt = Time.time; }
        public void CardFull() => stampAt = Time.time;

        /// <summary>Which helper a stage-px tap lands on. Anything it returns eats the tap.</summary>
        public HelperTap Hit(HelperStyle style, Vector2 stage)
        {
            if (style == HelperStyle.TwoIcons)
            {
                if (In(stage, ShakeX)) return HelperTap.Shake;
                if (In(stage, TossX)) return HelperTap.Toss;
            }
            if (style == HelperStyle.WhenNeeded && needK > 0.5f
                && new Rect(NeedX, NeedY, NeedW, NeedH + 5f).Contains(stage)) return HelperTap.Toss;
            return HelperTap.None;
        }

        static bool In(Vector2 p, float cx)
            => new Rect(cx - IconR - 10f, IconY - IconR - 10f, IconR * 2f + 20f, 880f - IconY + IconR + 10f).Contains(p);

        static void Show(GameObject go, bool on) { if (go.activeSelf != on) go.SetActive(on); }
    }
}
