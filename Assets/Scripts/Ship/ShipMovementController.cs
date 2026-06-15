using Spellships.CameraRig;
using Spellships.Configs;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Tank/boat steering for the player ship. The owning client drives its own
    /// Rigidbody locally and an owner-authoritative ClientNetworkTransform
    /// replicates the result to everyone else (zero input latency, no
    /// reconciliation). Combat and spawning stay server-authoritative elsewhere.
    ///
    /// TODO(server-auth): to move to server-authoritative movement later, send
    /// input to the server via a ServerRpc, simulate there, and swap the ship's
    /// ClientNetworkTransform back to a server-authoritative NetworkTransform.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ShipMovementController : NetworkBehaviour
    {
        [SerializeField] private ShipConfig config;

        private Rigidbody body;
        private AbilityController abilities;
        private ShipInputReader input;
        private ShipInputState currentInput;

        /// <summary>Current speed in units/second (for HUD display).</summary>
        public float CurrentSpeed => body != null ? body.linearVelocity.magnitude : 0f;

        /// <summary>Speed cap from the config (for HUD display).</summary>
        public float MaxSpeed => config != null ? config.maxSpeed : 0f;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            abilities = GetComponent<AbilityController>();
        }

        public override void OnNetworkSpawn()
        {
            if (RequireReference.Missing(this, config))
            {
                return;
            }

            body.linearDamping = config.linearDamping;
            body.angularDamping = config.angularDamping;

            if (IsOwner)
            {
                input = new ShipInputReader();
                GetComponent<LocalCameraRig>()?.Activate();
            }
            else
            {
                // Non-owners are driven by the replicated transform, not local physics.
                body.isKinematic = true;
            }
        }

        public override void OnNetworkDespawn()
        {
            input?.Dispose();
            input = null;
        }

        private void Update()
        {
            if (IsOwner && input != null)
            {
                currentInput = input.Read();
            }
        }

        private void FixedUpdate()
        {
            if (!IsOwner)
            {
                return;
            }

            // Forward throttle (W) pushes harder than reverse (S).
            float thrust = currentInput.Throttle >= 0f
                ? currentInput.Throttle * config.forwardForce
                : currentInput.Throttle * config.reverseForce;
            body.AddForce(transform.forward * thrust, ForceMode.Acceleration);

            // A/D yaw the ship about its up axis.
            body.AddTorque(transform.up * (currentInput.Turn * config.turnTorque), ForceMode.Acceleration);

            // Keel grip: resist sideways skid so the hull tracks its heading instead of
            // sliding like a puck. Frame-rate independent; applied before the speed clamp
            // below so the cap still bounds the gripped velocity.
            body.linearVelocity = KeelMath.ApplyGrip(
                body.linearVelocity, transform.forward, config.lateralGrip, config.forwardDrag, Time.fixedDeltaTime);

            // The speed-boost ability raises the cap while active (server-decided,
            // replicated to the owner); without it the multiplier is 1.
            float speedMultiplier = abilities != null ? abilities.CurrentSpeedMultiplier : 1f;
            body.linearVelocity = Vector3.ClampMagnitude(body.linearVelocity, config.maxSpeed * speedMultiplier);
        }
    }
}
