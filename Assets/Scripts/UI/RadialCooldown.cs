using UnityEngine;
using UnityEngine.UIElements;

namespace Spellships.UI
{
    /// <summary>
    /// A circular "pie wedge" overlay that darkens an ability icon for the portion
    /// of its cooldown (or active effect) still remaining, sweeping away clockwise
    /// from the top as time elapses. Drawn with the UI Toolkit vector API
    /// (<see cref="Painter2D"/>) in <c>generateVisualContent</c> — the idiomatic
    /// Unity 6 way to render a radial fill without a texture. Repaints only when the
    /// fraction or color actually changes, so it costs nothing while idle.
    /// </summary>
    public sealed class RadialCooldown : VisualElement
    {
        private float fraction;
        private Color overlayColor = new Color(0f, 0f, 0f, 0.6f);

        public RadialCooldown()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;
        }

        /// <summary>Portion of the circle to cover, 0 (ready) to 1 (full).</summary>
        public float Fraction
        {
            get => fraction;
            set
            {
                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(clamped, fraction))
                {
                    return;
                }

                fraction = clamped;
                MarkDirtyRepaint();
            }
        }

        /// <summary>Tint of the overlay wedge (e.g. blue while an effect is active).</summary>
        public Color OverlayColor
        {
            get => overlayColor;
            set
            {
                if (value == overlayColor)
                {
                    return;
                }

                overlayColor = value;
                MarkDirtyRepaint();
            }
        }

        private void OnGenerateVisualContent(MeshGenerationContext context)
        {
            if (fraction <= 0f)
            {
                return;
            }

            Rect rect = contentRect;
            float hx = rect.width * 0.5f;
            float hy = rect.height * 0.5f;
            if (hx <= 0f || hy <= 0f)
            {
                return;
            }

            Vector2 center = rect.center;
            float sweep = 360f * fraction;
            // Angle (clockwise from the top, in this y-down space) of the top-right corner; the four
            // corners sit at this and its reflections. Tracing the path along the rect's edge — not a
            // circle's — makes the sweep a square clock-wipe that fills the whole icon, corners included.
            float cornerA = Mathf.Atan2(hx, hy) * Mathf.Rad2Deg;
            float[] corners = { cornerA, 180f - cornerA, 180f + cornerA, 360f - cornerA };

            Painter2D painter = context.painter2D;
            painter.fillColor = overlayColor;
            painter.BeginPath();
            painter.MoveTo(center);
            painter.LineTo(EdgePoint(center, hx, hy, 0f)); // start at top-centre
            for (int i = 0; i < corners.Length; i++)
            {
                if (corners[i] < sweep)
                {
                    painter.LineTo(EdgePoint(center, hx, hy, corners[i]));
                }
            }

            painter.LineTo(EdgePoint(center, hx, hy, sweep));
            painter.ClosePath();
            painter.Fill();
        }

        // Point where a ray from the rect centre, at angle aDeg clockwise from straight up, meets the
        // rect's edge (y-down space, so "up" is -y).
        private static Vector2 EdgePoint(Vector2 center, float hx, float hy, float aDeg)
        {
            float rad = aDeg * Mathf.Deg2Rad;
            float dx = Mathf.Sin(rad);
            float dy = -Mathf.Cos(rad);
            float t = float.MaxValue;
            if (Mathf.Abs(dx) > 1e-5f)
            {
                t = Mathf.Min(t, hx / Mathf.Abs(dx));
            }

            if (Mathf.Abs(dy) > 1e-5f)
            {
                t = Mathf.Min(t, hy / Mathf.Abs(dy));
            }

            return new Vector2(center.x + dx * t, center.y + dy * t);
        }
    }
}
