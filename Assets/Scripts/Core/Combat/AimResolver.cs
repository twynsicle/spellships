using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Maps the center-of-screen crosshair to a world target point on the water
    /// plane, so the arcing artillery (and any future aimed ability) lands where the
    /// player is looking. The ray/plane intersection is a pure function so it can be
    /// unit tested without a Camera or scene.
    /// </summary>
    public static class AimResolver
    {
        /// <summary>
        /// Intersects the ray through the viewport center with the horizontal plane
        /// at <paramref name="groundY"/>. Returns false when there is no camera or
        /// the ray points away from the plane.
        /// </summary>
        public static bool ScreenCenterToGround(Camera camera, out Vector3 point, float groundY = 0f)
        {
            point = Vector3.zero;
            if (camera == null)
            {
                return false;
            }

            Ray ray = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            return RayToGround(ray, groundY, out point);
        }

        /// <summary>
        /// Intersects <paramref name="ray"/> with the plane y = <paramref name="groundY"/>.
        /// Returns false when the ray is parallel to the plane or only meets it
        /// behind the origin.
        /// </summary>
        public static bool RayToGround(Ray ray, float groundY, out Vector3 point)
        {
            point = Vector3.zero;

            float directionY = ray.direction.y;
            if (Mathf.Abs(directionY) < 1e-6f)
            {
                return false; // parallel to the plane
            }

            float distance = (groundY - ray.origin.y) / directionY;
            if (distance < 0f)
            {
                return false; // plane is behind the ray origin
            }

            point = ray.origin + ray.direction * distance;
            return true;
        }
    }
}
