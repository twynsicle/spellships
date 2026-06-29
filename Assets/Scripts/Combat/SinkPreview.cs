using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Sandbox-only helper for iterating on the sink feel without the lobby→game netcode. Put it on a
    /// ship in <c>Sandbox.unity</c>, point <see cref="visual"/> at its model node, enter Play, then run
    /// <c>Play Sink</c> from the component's context menu to launch a wreck — it clones the visual so the
    /// ship stays put and you can fire it again and again while tuning the numbers.
    ///
    /// Shares <see cref="SinkLauncher"/> with the real death path (<see cref="DeathEffect"/>), minus the
    /// network despawn, so the motion you tune here is the motion you get in the match.
    /// </summary>
    public sealed class SinkPreview : MonoBehaviour
    {
        [Tooltip("The model node to clone and sink.")]
        [SerializeField] private Transform visual;

        [SerializeField] private float sinkDuration = 3.5f;
        [SerializeField] private float sinkDepth = 6f;
        [SerializeField] private float listRoll = 35f;
        [SerializeField] private float bowPitch = 18f;

        [SerializeField] private GameObject surfaceFxPrefab;
        [SerializeField] private float waterY;

        [ContextMenu("Play Sink")]
        public void Play()
        {
            if (visual == null)
            {
                Debug.LogWarning($"{nameof(SinkPreview)} has no visual assigned; nothing to sink.", this);
                return;
            }

            Vector3 position = visual.position;
            GameObject wreck = Instantiate(visual.gameObject, position, visual.rotation);
            SinkLauncher.Launch(wreck, position, waterY, surfaceFxPrefab,
                sinkDuration, sinkDepth, listRoll, bowPitch);
        }
    }
}
