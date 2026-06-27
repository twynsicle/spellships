using System;
using Unity.Netcode;

namespace Spellships.Networking
{
    /// <summary>
    /// One player's match score, replicated in a <see cref="SessionManager"/> NetworkList. Blittable +
    /// <see cref="IEquatable{T}"/> so it can ride the list and raise precise change events. One entry
    /// per real player (keyed by <see cref="ClientId"/>); inert AI never deals damage, so it never
    /// scores and has no entry.
    /// </summary>
    public struct PlayerScoreEntry : INetworkSerializable, IEquatable<PlayerScoreEntry>
    {
        public ulong ClientId;
        public int Players;
        public int Creeps;
        public int Towers;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Players);
            serializer.SerializeValue(ref Creeps);
            serializer.SerializeValue(ref Towers);
        }

        public bool Equals(PlayerScoreEntry other) =>
            ClientId == other.ClientId && Players == other.Players
            && Creeps == other.Creeps && Towers == other.Towers;

        public override bool Equals(object obj) => obj is PlayerScoreEntry other && Equals(other);

        public override int GetHashCode() => ClientId.GetHashCode();
    }
}
