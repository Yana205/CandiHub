using PanDulce.Core;
using TMPro;
using UnityEngine;

namespace PanDulce.Runtime
{
    /// <summary>
    /// Replaces the always-on red dashes. Nothing shows while there is room. When the pile gets
    /// close, a sign says what is wrong; once a dessert sticks out, it counts down. The line sits
    /// on the box's own back edge, so "out of the box" is something the player can see.
    /// Lives under ShakeRoot, in sim px.
    /// </summary>
    public sealed class BoxWarningView : MonoBehaviour
    {
        SpriteRenderer line, glow, rim, plate;
        TextMeshPro label;
        BoxLevel shown;
        int shownSec = -1;
        float alpha;

        public void Init()
        {
            line = ViewFactory.Panel(transform, "Line", 0f, 0f, 100f, 6f, 3, Color.white, "PlayArea", 44);
            glow = ViewFactory.Rect(transform, "Glow", Shapes.VerticalAlphaGradient(64, 1f, 0f),
                                    0f, 0f, 100f, 60f, Color.white, "PlayArea", 14);
            rim = ViewFactory.Panel(transform, "Rim", 0f, 0f, 100f, 38f, 17, Color.white, "PlayArea", 45);
            plate = ViewFactory.Panel(transform, "Plate", 0f, 0f, 100f, 32f, 14, Color.white, "PlayArea", 46);
            label = ViewFactory.Label(transform, "Label", "", 0f, 0f, 260f, 20f, Color.white, "PlayArea", 47);
            Paint();
        }

        public void Sync(BoxLevel level, int secondsLeft, float lineY, float left, float right, float dt)
        {
            bool on = level != BoxLevel.Calm;
            alpha = Mathf.MoveTowards(alpha, on ? 1f : 0f, dt / 0.25f);

            if (on && (level != shown || secondsLeft != shownSec))
            {
                shown = level;
                shownSec = secondsLeft;
                bool over = level == BoxLevel.Over;
                label.text = over ? $"Too full! {secondsLeft}" : "Box is almost full";
                label.color = over ? Color.white : Palette.DarkCrust;
                plate.color = over ? Palette.Danger : Palette.Hex("#fffaf0");
                rim.color = over ? Color.white : Palette.AmberDeep;
                line.color = glow.color = over ? Palette.Danger : Palette.AmberDeep;
            }

            float mid = (left + right) * 0.5f, w = shown == BoxLevel.Over ? 150f : 188f;
            ViewFactory.Place(line, left, lineY - 3f, right - left, 6f);
            ViewFactory.Place(glow, left, lineY, right - left, 60f);
            ViewFactory.Place(rim, mid - w * 0.5f - 3f, lineY - 19f, w + 6f, 38f);
            ViewFactory.Place(plate, mid - w * 0.5f, lineY - 16f, w, 32f);
            ViewFactory.Place(label, mid - 130f, lineY, 260f);
            Paint();
        }

        void Paint()
        {
            float beat = shown == BoxLevel.Over ? 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.time * 6f)) : 1f;
            Set(line, alpha * beat); Set(glow, alpha * beat * 0.45f); Set(rim, alpha); Set(plate, alpha);
            label.alpha = alpha;
            bool on = alpha > 0f;
            line.enabled = glow.enabled = rim.enabled = plate.enabled = label.enabled = on;
        }

        static void Set(SpriteRenderer s, float a) => s.color = Palette.WithAlpha(s.color, a);
    }
}
