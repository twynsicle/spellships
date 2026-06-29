using UnityEngine;
using UnityEngine.UIElements;

namespace Spellships.UI
{
    /// <summary>
    /// A health bar drawn with the UI Toolkit vector API (<see cref="Painter2D"/>, the same approach
    /// as <see cref="RadialCooldown"/>): an empty track, a lagging "ghost" trail showing damage just
    /// taken, the live fill, fixed-HP tick separators, and a thin border, with an optional numeric
    /// readout centred over it. Owns its own draw + ghost easing and repaints only when something
    /// visible changes. Reused both for the world-anchored bars (inside an <see cref="OverheadWidget"/>)
    /// and the local player's HUD bar; the caller sets size, colours, and segments.
    /// </summary>
    public sealed class HealthBarElement : VisualElement
    {
        private readonly Label numberLabel;

        private GhostTrailState trail;
        private int segments = 1;

        private Color fillColor = Color.white;
        private Color emptyColor = new Color(0f, 0f, 0f, 0.6f);
        private Color ghostColor = Color.white;
        private Color tickColor = Color.black;
        private Color borderColor = Color.black;

        private string lastNumber;
        private float lastNumberFontSize = float.NaN;

        public HealthBarElement()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("healthbar");
            generateVisualContent += OnGenerateVisualContent;

            numberLabel = new Label { pickingMode = PickingMode.Ignore };
            numberLabel.AddToClassList("healthbar__number");
            numberLabel.style.display = DisplayStyle.None;
            Add(numberLabel);
        }

        /// <summary>Sets the numeric readout's font size; no-op when unchanged (safe to call per frame).</summary>
        public void Configure(float numberFontSize)
        {
            if (numberFontSize == lastNumberFontSize)
            {
                return;
            }

            lastNumberFontSize = numberFontSize;
            numberLabel.style.fontSize = numberFontSize;
        }

        /// <summary>Bar colours; repaints only when one changes.</summary>
        public void SetColors(Color fill, Color empty, Color ghostTrail, Color tick, Color border)
        {
            if (fill == fillColor && empty == emptyColor && ghostTrail == ghostColor
                && tick == tickColor && border == borderColor)
            {
                return;
            }

            fillColor = fill;
            emptyColor = empty;
            ghostColor = ghostTrail;
            tickColor = tick;
            borderColor = border;
            MarkDirtyRepaint();
        }

        /// <summary>Number of fixed-HP tick segments; repaints only when it changes.</summary>
        public void SetSegments(int value)
        {
            value = Mathf.Max(1, value);
            if (value == segments)
            {
                return;
            }

            segments = value;
            MarkDirtyRepaint();
        }

        /// <summary>
        /// Updates the fill toward <paramref name="targetFraction"/> and advances the ghost trail.
        /// The fill snaps to the current value; on a drop the ghost holds at the pre-hit value for
        /// <paramref name="holdSeconds"/> then eases down at <paramref name="easeSpeed"/>.
        /// </summary>
        public void SetHealth(float targetFraction, float dt, float holdSeconds, float easeSpeed)
        {
            GhostTrailState next = GhostTrail.Step(trail, targetFraction, dt, holdSeconds, easeSpeed);

            bool changed = !Mathf.Approximately(trail.Fraction, next.Fraction)
                || !Mathf.Approximately(trail.Ghost, next.Ghost);

            trail = next;

            if (changed)
            {
                MarkDirtyRepaint();
            }
        }

        /// <summary>Shows a numeric readout; rebuilds the string only when it changes.</summary>
        public void SetNumberText(string text)
        {
            if (numberLabel.style.display.value != DisplayStyle.Flex)
            {
                numberLabel.style.display = DisplayStyle.Flex;
            }

            if (text != lastNumber)
            {
                numberLabel.text = text;
                lastNumber = text;
            }
        }

        /// <summary>Hides the numeric readout.</summary>
        public void HideNumber()
        {
            if (numberLabel.style.display.value != DisplayStyle.None)
            {
                numberLabel.style.display = DisplayStyle.None;
                lastNumber = null;
            }
        }

        private void OnGenerateVisualContent(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            float w = rect.width;
            float h = rect.height;
            if (w <= 0f || h <= 0f)
            {
                return;
            }

            Painter2D painter = context.painter2D;

            FillRect(painter, emptyColor, 0f, 0f, w, h);
            if (trail.Ghost > 0f)
            {
                FillRect(painter, ghostColor, 0f, 0f, w * trail.Ghost, h);
            }

            if (trail.Fraction > 0f)
            {
                FillRect(painter, fillColor, 0f, 0f, w * trail.Fraction, h);
            }

            // Tick separators between equal segments (one fewer line than segments).
            for (int i = 1; i < segments; i++)
            {
                float x = w * i / segments;
                FillRect(painter, tickColor, x - 0.5f, 0f, 1f, h);
            }

            painter.strokeColor = borderColor;
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(0.5f, 0.5f));
            painter.LineTo(new Vector2(w - 0.5f, 0.5f));
            painter.LineTo(new Vector2(w - 0.5f, h - 0.5f));
            painter.LineTo(new Vector2(0.5f, h - 0.5f));
            painter.ClosePath();
            painter.Stroke();
        }

        private static void FillRect(Painter2D painter, Color color, float x, float y, float w, float h)
        {
            if (w <= 0f || h <= 0f)
            {
                return;
            }

            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo(new Vector2(x, y));
            painter.LineTo(new Vector2(x + w, y));
            painter.LineTo(new Vector2(x + w, y + h));
            painter.LineTo(new Vector2(x, y + h));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
