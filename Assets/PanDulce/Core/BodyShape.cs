using UnityEngine;

namespace PanDulce.Core
{
    /// <summary>
    /// The oval a dessert collides with: a squat mochi, a tall purin. Its half-width and
    /// half-height are ISimConfig.TierShape × the dessert's radius, so (1, 1) is the plain
    /// circle and every answer here is then exactly that radius.
    ///
    /// Contacts still run along the line between the two centres. That is exact for matching
    /// desserts standing the same way up, and a pixel or two generous for mixed pairs — a
    /// good trade for a solver this small.
    /// </summary>
    public static class BodyShape
    {
        /// <summary>How strongly an oval dessert turns itself upright, per second. Without it
        /// a flat mochi could end up balanced on its edge.</summary>
        public const float RightingRate = 4f;

        public static bool IsRound(Vector2 shape) => Mathf.Abs(shape.x - shape.y) < 0.001f;

        /// <summary>Distance from the centre to the edge in direction (nx, ny), a unit vector.</summary>
        public static float Edge(Body b, float r, Vector2 shape, float nx, float ny)
        {
            if (IsRound(shape)) return r * shape.x;
            float cos = Mathf.Cos(b.rot), sin = Mathf.Sin(b.rot);
            float lx = (nx * cos + ny * sin) / shape.x, ly = (ny * cos - nx * sin) / shape.y;
            return r / Mathf.Sqrt(lx * lx + ly * ly);
        }

        /// <summary>Half the width it takes up at its current tilt — what a wall meets.</summary>
        public static float HalfWidth(Body b, float r, Vector2 shape)
        {
            if (IsRound(shape)) return r * shape.x;
            float x = shape.x * Mathf.Cos(b.rot), y = shape.y * Mathf.Sin(b.rot);
            return r * Mathf.Sqrt(x * x + y * y);
        }

        /// <summary>Half the height it takes up at its current tilt — what the floor meets.</summary>
        public static float HalfHeight(Body b, float r, Vector2 shape)
        {
            if (IsRound(shape)) return r * shape.y;
            float x = shape.x * Mathf.Sin(b.rot), y = shape.y * Mathf.Cos(b.rot);
            return r * Mathf.Sqrt(x * x + y * y);
        }
    }
}
