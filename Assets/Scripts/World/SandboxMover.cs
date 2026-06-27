using UnityEngine;

namespace Spellships.World
{
    /// <summary>
    /// Look-dev only: drives this transform around a flat circular loop at a constant speed so wake,
    /// bob and water feel can be evaluated in the Sandbox scene without standing up the full
    /// netcode match flow. Never spawned in the shipping game.
    /// </summary>
    public sealed class SandboxMover : MonoBehaviour
    {
        [Tooltip("Radius of the loop, in world units.")]
        [SerializeField] private float radius = 30f;

        [Tooltip("Travel speed in units/second (drives wake strength).")]
        [SerializeField] private float speed = 6f;

        [Tooltip("World-space XZ centre the loop orbits.")]
        [SerializeField] private Vector2 center = Vector2.zero;

        [Tooltip("Starting angle (radians) so several ships spread around the loop.")]
        [SerializeField] private float startAngle;

        private float angle;

        private void Awake()
        {
            angle = startAngle;
        }

        private void Update()
        {
            if (radius < 0.01f)
            {
                return;
            }

            // Constant ground speed: angular speed = v / r.
            angle += (speed / radius) * Time.deltaTime;

            Vector3 pos = Position(angle);
            Vector3 ahead = Position(angle + 0.01f);
            transform.position = pos;

            Vector3 dir = ahead - pos;
            if (dir.sqrMagnitude > 1e-6f)
            {
                transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            }
        }

        private Vector3 Position(float a)
        {
            return new Vector3(center.x + Mathf.Cos(a) * radius, transform.position.y, center.y + Mathf.Sin(a) * radius);
        }
    }
}
