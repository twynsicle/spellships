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
            float radius = Mathf.Min(rect.width, rect.height) * 0.5f;
            if (radius <= 0f)
            {
                return;
            }

            Vector2 center = rect.center;
            const float startDegrees = -90f; // top of the circle
            float endDegrees = startDegrees + 360f * fraction;

            Painter2D painter = context.painter2D;
            painter.fillColor = overlayColor;
            painter.BeginPath();
            painter.MoveTo(center);
            painter.Arc(
                center,
                radius,
                new Angle(startDegrees, AngleUnit.Degree),
                new Angle(endDegrees, AngleUnit.Degree));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
