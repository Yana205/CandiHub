using PanDulce.Core;
using TMPro;
using UnityEngine;

namespace PanDulce.Runtime
{
    /// <summary>
    /// Teaches the first drop, in one of three ways (Tuning ▸ hintStyle). It never blocks a
    /// tap and fades out on the player's first merge.
    ///
    /// Built by GameRoot when the run starts, so it adds nothing to Main.unity. Lives in stage px.
    /// </summary>
    public sealed class FirstHintView : MonoBehaviour
    {
        const float Mid = 206f;         // centre of the box, stage px
        const float WordsY = 540f;
        const float FadeSec = 0.35f;
        const float GhostSec = 1.8f;

        PastryDatabase db;
        GameObject words, picture;
        SpriteRenderer ghost;
        HintStyle built = HintStyle.None;
        float alpha;

        public void Init(PastryDatabase database)
        {
            db = database;
            string verb = Application.isMobilePlatform ? "Tap" : "Click";

            words = ViewFactory.Node(transform, "Words");
            Outlined(ViewFactory.Label(words.transform, "L1", $"{verb} to drop", 56f, WordsY, 300f, 27f,
                                       Color.white, "Overlay", 45));
            Outlined(ViewFactory.Label(words.transform, "L2", "Match two to merge!", 56f, WordsY + 34f, 300f, 27f,
                                       Color.white, "Overlay", 45));

            picture = ViewFactory.Node(transform, "Picture");
            var p = picture.transform;
            ViewFactory.Panel(p, "Rim", Mid - 93f, 508f, 186f, 84f, 21, Palette.Hex("#e0cba6"), "Overlay", 43);
            ViewFactory.Panel(p, "Face", Mid - 90f, 511f, 180f, 78f, 18, Palette.Hex("#fffaf0"), "Overlay", 44);
            ViewFactory.Label(p, "Text", $"{verb} to drop", Mid - 90f, 528f, 180f, 19f,
                              Palette.Crust, "Overlay", 46);
            ViewFactory.Icon(p, "A", db, 0, Mid - 62f, 563f, 15f, "Overlay", 46);
            ViewFactory.Label(p, "Plus", "+", Mid - 46f, 563f, 24f, 20f, Palette.Crust, "Overlay", 46);
            ViewFactory.Icon(p, "B", db, 0, Mid - 6f, 563f, 15f, "Overlay", 46);
            ViewFactory.Label(p, "Is", "=", Mid + 12f, 563f, 24f, 20f, Palette.Crust, "Overlay", 46);
            ViewFactory.Icon(p, "C", db, 1, Mid + 58f, 561f, 20f, "Overlay", 46);

            ghost = ViewFactory.Icon(transform, "Ghost", db, 0, Mid, WordsY, 20f, "PlayArea", 40);
            Paint(0f);
        }

        static void Outlined(TextMeshPro t)
        {
            t.outlineColor = new Color32(0x6b, 0x4a, 0x2e, 0xff);
            t.outlineWidth = 0.22f;
        }

        /// <summary>Ghost style: a see-through copy falls from <paramref name="from"/> onto the
        /// matching dessert at <paramref name="to"/>, again and again. Both in stage px.</summary>
        public void Sync(HintStyle style, bool visible, float dt, bool hasMatch,
                         Vector2 from, Vector2 to, Sprite sprite, float radius)
        {
            if (visible && style != built) { built = style; alpha = 0f; }
            alpha = Mathf.MoveTowards(alpha, visible ? 1f : 0f, dt / FadeSec);
            Paint(alpha);

            if (built != HintStyle.Ghost || alpha <= 0f || !hasMatch) { ghost.enabled = false; return; }
            float k = Mathf.Repeat(Time.time, GhostSec) / GhostSec;
            float fall = Mathf.Clamp01((k - 0.15f) / 0.5f);
            float y = Mathf.Lerp(from.y, to.y - radius * 1.6f, fall * fall);
            float show = k < 0.15f ? k / 0.15f : k > 0.8f ? (1f - k) / 0.2f : 1f;
            ghost.enabled = true;
            ghost.sprite = sprite;
            ghost.color = new Color(1f, 1f, 1f, 0.6f * show * alpha);
            ghost.transform.localPosition = StageCoords.Stage(to.x, y);
            ViewFactory.SetIcon(ghost, radius);
        }

        void Paint(float a)
        {
            Fade(words, built == HintStyle.Words ? a : 0f);
            Fade(picture, built == HintStyle.Picture ? a : 0f);
        }

        static void Fade(GameObject go, float a)
        {
            if (go.activeSelf != a > 0f) go.SetActive(a > 0f);
            if (a <= 0f) return;
            foreach (var s in go.GetComponentsInChildren<SpriteRenderer>()) s.color = Palette.WithAlpha(s.color, a);
            foreach (var t in go.GetComponentsInChildren<TextMeshPro>()) t.alpha = a;
        }
    }
}
