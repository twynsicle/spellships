using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// One broadside cannon: a yaw-traversing turret that the <see cref="WeaponController"/>
    /// points at a target, plus the barrel muzzle a shot leaves from. This is a pure visual
    /// actuator with no networking of its own — it runs on every peer so remote players see
    /// the turrets swing, while the server alone decides when a shot is actually fired.
    ///
    /// Aiming is yaw-only and clamped to a firing arc centred on the ship's beam (the
    /// perpendicular to its heading) on whichever side the turret is mounted, so a cannon
    /// can sweep its broadside but never bear on the bow or stern — the ship must present a
    /// flank to bring guns to bear. Side (port/starboard) is inferred once from the turret's
    /// position relative to the hull, so the same component drops onto either rail.
    /// </summary>
    public sealed class CannonMount : MonoBehaviour
    {
        [Tooltip("The turret transform that yaws to aim. Rotated about the ship's up axis.")]
        [SerializeField] private Transform turret;

        [Tooltip("Empty at the barrel mouth: a shot's spawn point and the muzzle-flash anchor. " +
            "Its forward is the firing direction. Must be a child of the turret so it tracks the swing.")]
        [SerializeField] private Transform muzzle;

        [Tooltip("Half the total firing arc, in degrees, measured from the beam. 65 => a 130 deg " +
            "broadside sweep with a blind cone over the bow and stern.")]
        [SerializeField] private float arcHalfAngle = 65f;

        [Tooltip("How fast the turret traverses toward its target, in degrees per second.")]
        [SerializeField] private float traverseSpeed = 150f;

        [Tooltip("How fast the turret swings back to rest (abeam) when it has no target.")]
        [SerializeField] private float restReturnSpeed = 70f;

        private Transform shipRoot;
        // +1 = starboard (ship's right), -1 = port. The mount's rest heading and arc centre.
        private float sideSign = 1f;

        /// <summary>World point a shot leaves from (the barrel mouth).</summary>
        public Vector3 MuzzlePosition => muzzle != null ? muzzle.position : AimTransform.position;

        /// <summary>World firing direction — the lever from the turret pivot to the barrel mouth,
        /// kept horizontal. This is the actual way the gun points (so the shot, the flash, and the
        /// visible barrel all agree), regardless of how the muzzle empty's own axes were authored.</summary>
        public Vector3 MuzzleDirection
        {
            get
            {
                if (muzzle != null && turret != null)
                {
                    Vector3 lever = muzzle.position - turret.position;
                    lever.y = 0f;
                    if (lever.sqrMagnitude > 1e-6f)
                    {
                        return lever.normalized;
                    }
                }

                Vector3 f = AimTransform.forward;
                f.y = 0f;
                return f.sqrMagnitude > 1e-6f ? f.normalized : ShipRight();
            }
        }

        private Transform AimTransform => turret != null ? turret : transform;

        private void Awake()
        {
            Combatant combatant = GetComponentInParent<Combatant>();
            shipRoot = combatant != null ? combatant.transform : transform.root;

            // Which rail this cannon sits on, from its offset along the hull's right axis. Decided
            // once at spawn; the hull is rigid so the side never changes.
            Vector3 toMount = AimTransform.position - shipRoot.position;
            sideSign = Vector3.Dot(toMount, shipRoot.right) >= 0f ? 1f : -1f;
        }

        /// <summary>The beam direction this mount fires across — the ship's right for a starboard
        /// gun, its left for a port gun. Also the centre of the firing arc and the rest heading.</summary>
        public Vector3 BeamCenter()
        {
            Vector3 right = ShipRight();
            return sideSign >= 0f ? right : -right;
        }

        /// <summary>True when <paramref name="worldPos"/> lies within this mount's firing arc.</summary>
        public bool InArc(Vector3 worldPos)
        {
            Vector3 to = worldPos - AimTransform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 1e-4f)
            {
                return false;
            }

            return Vector3.Angle(BeamCenter(), to.normalized) <= arcHalfAngle;
        }

        /// <summary>Traverse one step toward <paramref name="worldPos"/> (clamped to the arc) and
        /// return the remaining aim error in degrees, so the caller can gate firing on alignment.</summary>
        public float TrackToward(Vector3 worldPos, float deltaTime)
        {
            Vector3 to = worldPos - AimTransform.position;
            to.y = 0f;
            Vector3 desired = ClampToArc(to.sqrMagnitude > 1e-6f ? to.normalized : BeamCenter());
            return RotateYawToward(desired, traverseSpeed, deltaTime);
        }

        /// <summary>Swing back toward the rest heading (abeam) when there's nothing to shoot.</summary>
        public void ReturnToRest(float deltaTime)
        {
            RotateYawToward(BeamCenter(), restReturnSpeed, deltaTime);
        }

        /// <summary>Snap the turret straight to its rest heading (abeam) instantly. Called at spawn so
        /// guns start perpendicular to the hull instead of in their scattered authored poses.</summary>
        public void SnapToRest()
        {
            RotateYawToward(BeamCenter(), float.MaxValue, 1f);
        }

        private Vector3 ShipRight()
        {
            Vector3 right = shipRoot != null ? shipRoot.right : transform.right;
            right.y = 0f;
            return right.sqrMagnitude > 1e-6f ? right.normalized : Vector3.right;
        }

        // Clamp a desired horizontal heading to within the arc of the beam centre.
        private Vector3 ClampToArc(Vector3 desired)
        {
            Vector3 center = BeamCenter();
            float angle = Vector3.SignedAngle(center, desired, Vector3.up);
            angle = Mathf.Clamp(angle, -arcHalfAngle, arcHalfAngle);
            return Quaternion.AngleAxis(angle, Vector3.up) * center;
        }

        // Rotate the turret about the ship's up axis to bring the muzzle's heading toward the
        // desired one, capped by speed*dt. Returns the post-step aim error (degrees).
        private float RotateYawToward(Vector3 desired, float speed, float deltaTime)
        {
            Vector3 current = MuzzleDirection;
            float full = Vector3.SignedAngle(current, desired, Vector3.up);
            float step = Mathf.Clamp(full, -speed * deltaTime, speed * deltaTime);
            if (turret != null && Mathf.Abs(step) > 1e-5f)
            {
                turret.Rotate(Vector3.up, step, Space.World);
            }

            return Mathf.Abs(full) - Mathf.Abs(step);
        }
    }
}
