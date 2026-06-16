using UnityEngine;

namespace Spellships.World
{
    /// <summary>
    /// Scene-placed holder that builds the <see cref="ChannelField"/> from the map once
    /// and exposes it to ships. Ships spawn from a prefab and so cannot serialize a
    /// scene reference to this object, so it is reached through a static instance. The
    /// instance is cleared on subsystem registration because static state survives
    /// "Enter Play Mode" when domain reload is disabled (see SpawnSlotAllocator).
    /// </summary>
    public sealed class ChannelFieldAuthority : MonoBehaviour
    {
        [SerializeField] private MapLayout map;

        public static ChannelFieldAuthority Instance { get; private set; }

        public ChannelField Field { get; private set; }
        public MapLayout Map => map;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (map == null)
            {
                Debug.LogError($"{nameof(ChannelFieldAuthority)} on '{name}' has no MapLayout; channel push-back is disabled.", this);
                enabled = false;
                return;
            }

            Field = new ChannelField(map);
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
