using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Pure yaw-arc geometry for a broadside cannon: which flank it sits on, the beam it fires
    /// across, whether a target lies inside its arc, and the clamped/speed-capped aim heading.
    /// All directions are horizontal (xz-plane) and rotation is about <see cref="Vector3.up"/>.
    /// Kept free of MonoBehaviour/Transform state so it unit tests without a scene;
    /// <see cref="CannonMount"/> is the thin Transform actuator over this.
    /// </summary>
    public static class CannonArcMath
    {
        /// <summary>+1 = starboard (the mount sits on the ship's right), -1 = port. Decided once
        /// from the mount's offset along the hull's right axis; the hull is rigid so it never changes.</summary>
        public static float SideSign(Vector3 offsetFromHull, Vector3 shipRight)
        {
            return Vector3.Dot(offsetFromHull, shipRight) >= 0f ? 1f : -1f;
        }

        /// <summary>The beam this mount fires across — the arc centre and rest heading: the ship's
        /// right for a starboard gun, its left for a port gun. Horizontal and normalized.</summary>
        public static Vector3 BeamCenter(Vector3 shipRight, float sideSign)
        {
            Vector3 right = Horizontal(shipRight, Vector3.right);
            return sideSign >= 0f ? right : -right;
        }

        /// <summary>True when <paramref name="toTarget"/> falls within <paramref name="arcHalfAngle"/>
        /// degrees of the beam centre. False for a degenerate (zero-length / vertical) direction.</summary>
        public static bool InArc(Vector3 beamCenter, Vector3 toTarget, float arcHalfAngle)
        {
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 1e-4f)
            {
                return false;
            }

            return Vector3.Angle(beamCenter, toTarget.normalized) <= arcHalfAngle;
        }

        /// <summary>Clamp a desired horizontal heading to within <paramref name="arcHalfAngle"/> of
        /// the beam centre, so a turret can sweep its broadside but never bear past the arc edge.</summary>
        public static Vector3 ClampToArc(Vector3 beamCenter, Vector3 desired, float arcHalfAngle)
        {
            float angle = Vector3.SignedAngle(beamCenter, desired, Vector3.up);
            angle = Mathf.Clamp(angle, -arcHalfAngle, arcHalfAngle);
            return Quaternion.AngleAxis(angle, Vector3.up) * beamCenter;
        }

        /// <summary>One speed-capped yaw step from <paramref name="current"/> toward
        /// <paramref name="desired"/>: returns the signed degrees to rotate about up, and via
        /// <paramref name="remainingError"/> the aim error left after the step (so the caller can
        /// gate firing on alignment). <paramref name="maxStepDeg"/> is speed*deltaTime.</summary>
        public static float YawStep(Vector3 current, Vector3 desired, float maxStepDeg, out float remainingError)
        {
            float full = Vector3.SignedAngle(current, desired, Vector3.up);
            float step = Mathf.Clamp(full, -maxStepDeg, maxStepDeg);
            remainingError = Mathf.Abs(full) - Mathf.Abs(step);
            return step;
        }

        private static Vector3 Horizontal(Vector3 v, Vector3 fallback)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : fallback;
        }
    }
}
