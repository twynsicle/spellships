using Spellships.Configs;
using Spellships.World;
using Unity.Netcode;
using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Keeps a ship in the water with a soft restoring force instead of a hard wall: as
    /// the hull strays up a sandy bank it is pushed back toward the channel, growing
    /// stronger the further it climbs, so a ship can graze the shore but never wedge on
    /// it. Runs only on the controlling owner — mirroring <see cref="ShipMovementController"/>,
    /// non-owners are kinematic and replicate the owner's result — and reads the shared
    /// <see cref="ChannelField"/> so the push and the visible shoreline always agree.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ChannelPushback : NetworkBehaviour
    {
        [SerializeField] private PushbackConfig config;

        private Rigidbody body;
        private ChannelField field;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
        }

        public override void OnNetworkSpawn()
        {
            if (RequireReference.Missing(this, config))
            {
                return;
            }

            // Only the authority that simulates this ship needs to apply the force.
            if (!IsOwner)
            {
                enabled = false;
                return;
            }

            field = ChannelFieldAuthority.Instance != null ? ChannelFieldAuthority.Instance.Field : null;
            if (field == null)
            {
                Debug.LogError($"{nameof(ChannelPushback)} found no {nameof(ChannelFieldAuthority)}; this ship won't be kept in the channel.", this);
                enabled = false;
            }
        }

        private void FixedUpdate()
        {
            if (field == null)
            {
                return;
            }

            Vector3 position = body.position;
            float signed = field.Sample(new Vector2(position.x, position.z), out Vector2 towardCenter);
            float magnitude = PushbackMath.Force(signed, config.startDistance, config.forceGain, config.maxForce);
            if (magnitude <= 0f)
            {
                return;
            }

            // Acceleration mode (mass-independent), matching the ship's own thrust, and
            // bounded afterwards by ShipMovementController's velocity clamp.
            body.AddForce(new Vector3(towardCenter.x, 0f, towardCenter.y) * magnitude, ForceMode.Acceleration);
        }
    }
}
