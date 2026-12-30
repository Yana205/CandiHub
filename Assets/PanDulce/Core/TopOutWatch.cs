using System.Collections.Generic;
using UnityEngine;

namespace PanDulce.Core
{
    /// <summary>
    /// The fail state, ported from Docs/web-reference/js/game.js checkTopOut() — with one
    /// deviation: a body is over the line when its CENTER crosses, not its top edge. The
    /// reference's edge check assumed the bowl world's headroom (sizeScale 1.3, sagging
    /// floor); in the v2 flat box a Mochi resting on a Roll Cake poked 11px over and ended
    /// a two-dessert run mid-aim. The center check scales the slack with the dessert —
    /// half of it must show past the line before the clock starts.
    ///
    /// The three filters below are what make this fair rather than infuriating: a pastry
    /// that is still growing in, freshly born, or moving fast cannot end the run. Only a
    /// body that has *settled* above the line counts, and the timer drains at 2× when the
    /// pile drops back — so a brief spike is survivable.
    /// </summary>
    public sealed class TopOutWatch
    {
        public const float SettledAge = 1.2f;      // a body younger than this is ignored
        public const float SettledSpeed = 90f;     // |vy| above this means it is still moving

        /// <summary>How long the pile has been over the line, in seconds.</summary>
        public float DangerT { get; private set; }

        /// <summary>True once the line has been crossed long enough to blink the warning.</summary>
        public bool Blinking => DangerT > 0.25f;

        /// <summary>Fraction of the grace period elapsed, 0→1. For UI.</summary>
        public float DangerFraction(float grace) => grace <= 0f ? 0f : Mathf.Clamp01(DangerT / grace);

        /// <summary>Grown in, old enough and slow enough to be blamed for a full box.</summary>
        public static bool Settled(Body b, float now)
            => !b.dead && b.spawnT >= 1f && now - b.bornAt >= SettledAge
               && Mathf.Abs(b.vy) <= SettledSpeed;

        /// <summary>The height that is judged against the line — see ISimConfig.TopOutEdge.</summary>
        public static float Top(Body b, ISimConfig cfg)
            => b.y - BodyShape.HalfHeight(b, TierTable.Er(b, cfg), cfg.TierShape(b.tier)) * cfg.TopOutEdge;

        /// <summary>Advances the watch. Returns true on the frame the run should end.</summary>
        public bool Tick(float dt, IReadOnlyList<Body> bodies, float now, ISimConfig cfg)
        {
            if (!cfg.TopOut) { DangerT = 0f; return false; }

            float line = cfg.TopOutLine;
            bool over = false;

            for (int i = 0; i < bodies.Count; i++)
            {
                Body b = bodies[i];
                if (Settled(b, now) && Top(b, cfg) < line) { over = true; break; }
            }

            if (over)
            {
                DangerT += dt;
                if (DangerT > cfg.TopOutGrace) return true;
            }
            else
            {
                DangerT = Mathf.Max(0f, DangerT - dt * 2f);
            }

            return false;
        }

        public void Reset() => DangerT = 0f;
    }
}
