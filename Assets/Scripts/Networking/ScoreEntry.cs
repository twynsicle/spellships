using System;
using Spellships.Combat;
using Spellships.Session;
using Unity.Netcode;

namespace Spellships.Networking
{
    /// <summary>
    /// One row of the replicated match scoreboard in a <see cref="SessionManager"/> NetworkList. An
    /// actor is a ship — a real player (keyed by <see cref="ClientId"/>) or an AI fill ship (keyed by
    /// <see cref="Team"/> + <see cref="ColorIndex"/>) — or a whole team's creeps or towers. Ship rows
    /// carry kills (players/creeps/towers destroyed) and <see cref="Deaths"/>; the creeps/towers rows
    /// carry only kills. Every kill and ship death in the match lands in exactly one row. Blittable +
    /// <see cref="IEquatable{T}"/> so it can ride the list and raise precise change events.
    /// </summary>
    public struct ScoreEntry : INetworkSerializable, IEquatable<ScoreEntry>
    {
        public ScoreActor Actor;
        public ulong ClientId;
        public Team Team;
        public int ColorIndex;
        public int Players;
        public int Creeps;
        public int Towers;
        public int Deaths;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Actor);
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Team);
            serializer.SerializeValue(ref ColorIndex);
            serializer.SerializeValue(ref Players);
            serializer.SerializeValue(ref Creeps);
            serializer.SerializeValue(ref Towers);
            serializer.SerializeValue(ref Deaths);
        }

        public bool Equals(ScoreEntry other) =>
            Actor == other.Actor && ClientId == other.ClientId && Team == other.Team
            && ColorIndex == other.ColorIndex && Players == other.Players && Creeps == other.Creeps
            && Towers == other.Towers && Deaths == other.Deaths;

        public override bool Equals(object obj) => obj is ScoreEntry other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Actor, ClientId, Team, ColorIndex, Players, Creeps, Towers, Deaths);
    }
}
