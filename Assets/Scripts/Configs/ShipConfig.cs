using UnityEngine;

namespace Spellships.Configs
{
    /// <summary>
    /// Tuning values for a ship's movement and durability. Create assets via
    /// Assets > Create > Spellships > Ship Config and assign one to a ship.
    /// </summary>
    [CreateAssetMenu(fileName = "ShipConfig", menuName = "Spellships/Ship Config")]
    public class ShipConfig : ScriptableObject
    {
        [Header("Movement")]
        [Tooltip("Force applied when throttling forward (W).")]
        public float forwardForce = 25f;

        [Tooltip("Force applied when reversing (S).")]
        public float reverseForce = 12f;

        [Tooltip("Torque applied when turning (A/D).")]
        public float turnTorque = 8f;

        [Tooltip("Speed cap the ship's velocity is clamped to.")]
        public float maxSpeed = 10f;

        [Header("Physics damping")]
        [Tooltip("Rigidbody linear damping; higher values slow the ship sooner.")]
        public float linearDamping = 1.5f;

        [Tooltip("Rigidbody angular damping; higher values stop turning sooner.")]
        public float angularDamping = 3f;

        [Header("Durability")]
        [Tooltip("Maximum (and starting) health of the ship.")]
        public float maxHealth = 100f;
    }
}
