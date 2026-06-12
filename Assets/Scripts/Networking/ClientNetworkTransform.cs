using Unity.Netcode.Components;
using UnityEngine;

namespace Spellships.Networking
{
    /// <summary>
    /// An owner-authoritative <see cref="NetworkTransform"/>: the owning client
    /// (not the server) is the source of truth for this object's transform. Used
    /// on the player ship so movement has zero input latency. The standard NGO
    /// pattern is to subclass NetworkTransform and flip authority off the server.
    ///
    /// Server-spawned objects (enemies, projectiles) keep the regular
    /// server-authoritative NetworkTransform instead.
    /// </summary>
    [DisallowMultipleComponent]
    public class ClientNetworkTransform : NetworkTransform
    {
        protected override bool OnIsServerAuthoritative()
        {
            return false;
        }
    }
}
