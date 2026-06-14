using UnityEngine;
using UnityEngine.UIElements;

namespace Spellships.UI
{
    /// <summary>
    /// A minimap marker for a ship: a little boat that points the way the ship faces and —
    /// for the local player's ship — a translucent wedge over the bow showing where the camera
    /// is looking. Drawn with the vector API (<see cref="Painter2D"/>, like
    /// <see cref="RadialCooldown"/>) so the shapes stay crisp at any size; the boat and the cone
    /// are painted at their own angles in a single pass rather than via nested element rotations.
    /// Repaints only when an angle or colour actually changes, so a fleet of these costs nothing
    /// per frame while ships hold course.
    /// </summary>
    public sealed class MinimapShipMarker : VisualElement
    {
        private const float ConeHalfAngleDeg = 34f;
        // Caps the hull size so enlarging the element (for a bigger cone) doesn't bloat the boat.
        private const float MaxBoatHalf = 9f;
        private static readonly Color ConeColor = new Color(1f, 1f, 1f, 0.14f);
        private static readonly Color OutlineColor = new Color(1f, 1f, 1f, 0.85f);

        private float headingDeg;
        private float cameraDeg;
        private bool showCamera;
        private Color fill = Color.white;

        public MinimapShipMarker()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;
        }

        /// <summary>Bright team colour of the boat icon.</summary>
        public Color FillColor
        {
            set
            {
                if (value != fill)
                {
                    fill = value;
                    MarkDirtyRepaint();
                }
            }
        }

        /// <summary>Ship heading in world degrees (Unity Y-rotation).</summary>
        public void SetHeading(float yawDegrees)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(headingDeg, yawDegrees)) > 0.5f)
            {
                headingDeg = yawDegrees;
                MarkDirtyRepaint();
            }
        }

        /// <summary>The camera-facing wedge (local ship only). Pass <paramref name="show"/> = false to hide it.</summary>
        public void SetCamera(float yawDegrees, bool show)
        {
            // Half a degree of slack so the orbit camera's micro-jitter doesn't re-tessellate.
            if (show != showCamera || (show && Mathf.Abs(Mathf.DeltaAngle(cameraDeg, yawDegrees)) > 0.5f))
            {
                cameraDeg = yawDegrees;
                showCamera = show;
                MarkDirtyRepaint();
            }
        }

        private void OnGenerateVisualContent(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            float halfSize = Mathf.Min(rect.width, rect.height) * 0.5f;
            if (halfSize <= 0f)
            {
                return;
            }

            Vector2 center = rect.center;
            Painter2D painter = context.painter2D;

            // Cone first, under the boat (it's translucent, so the boat still reads on top).
            if (showCamera)
            {
                DrawCone(painter, center, halfSize - 1f);
            }

            DrawBoat(painter, center, halfSize);
        }

        private void DrawCone(Painter2D painter, Vector2 center, float radius)
        {
            float mid = cameraDeg - 90f; // world yaw -> Painter2D angle (0 = +X/right, +90 = down)
            painter.fillColor = ConeColor;
            painter.BeginPath();
            painter.MoveTo(center);
            painter.Arc(
                center,
                radius,
                new Angle(mid - ConeHalfAngleDeg, AngleUnit.Degree),
                new Angle(mid + ConeHalfAngleDeg, AngleUnit.Degree));
            painter.ClosePath();
            painter.Fill();
        }

        private void DrawBoat(Painter2D painter, Vector2 center, float halfSize)
        {
            Vector2 fwd = Direction(headingDeg);
            Vector2 side = new Vector2(-fwd.y, fwd.x);
            float length = Mathf.Min(halfSize, MaxBoatHalf);
            float beam = length * 0.55f;

            // A hull outline: pointed bow, widest amidships, narrower stern — traced one side then back.
            Vector2 bow = center + fwd * length;
            Vector2 midLeft = center - side * beam;
            Vector2 sternLeft = center - fwd * (length * 0.7f) - side * (beam * 0.6f);
            Vector2 sternRight = center - fwd * (length * 0.7f) + side * (beam * 0.6f);
            Vector2 midRight = center + side * beam;

            painter.fillColor = fill;
            // A pale outline so a friendly (blue) boat still reads against the blue water channels.
            painter.strokeColor = OutlineColor;
            painter.lineWidth = 1.5f;
            painter.lineJoin = LineJoin.Round;
            painter.BeginPath();
            painter.MoveTo(bow);
            painter.LineTo(midLeft);
            painter.LineTo(sternLeft);
            painter.LineTo(sternRight);
            painter.LineTo(midRight);
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();
        }

        // Minimap up = +Z (north); UI +Y is down, so a world yaw maps to (sin, -cos).
        private static Vector2 Direction(float yawDegrees)
        {
            float r = yawDegrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(r), -Mathf.Cos(r));
        }
    }
}
