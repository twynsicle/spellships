using System;
using Spellships.Combat;
using Unity.Collections;
using Unity.Netcode;

namespace Spellships.Networking
{
    /// <summary>
    /// One seat in the lobby roster, replicated in a <see cref="SessionManager"/> NetworkList. Blittable
    /// (a <see cref="FixedString32Bytes"/> name, not a managed string) so it can ride a NetworkList, and
    /// <see cref="IEquatable{T}"/> so the list raises precise change events. The roster holds only real
    /// players (AI fill seats are computed at match start, not stored here); <see cref="IsAI"/> is carried
    /// for the score table, which does include AI.
    /// </summary>
    public struct PlayerSlot : INetworkSerializable, IEquatable<PlayerSlot>
    {
        public ulong ClientId;
        public FixedString32Bytes DisplayName;
        public Team Team;
        public int ColorIndex;
        public bool IsReady;
        public bool IsAI;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref DisplayName);
            serializer.SerializeValue(ref Team);
            serializer.SerializeValue(ref ColorIndex);
            serializer.SerializeValue(ref IsReady);
            serializer.SerializeValue(ref IsAI);
        }

        public bool Equals(PlayerSlot other)
        {
            return ClientId == other.ClientId
                && DisplayName.Equals(other.DisplayName)
                && Team == other.Team
                && ColorIndex == other.ColorIndex
                && IsReady == other.IsReady
                && IsAI == other.IsAI;
        }

        public override bool Equals(object obj) => obj is PlayerSlot other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(ClientId, DisplayName, Team, ColorIndex, IsReady, IsAI);
    }
}
