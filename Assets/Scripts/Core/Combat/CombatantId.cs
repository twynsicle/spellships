using System;

namespace Spellships.Combat
{
    /// <summary>
    /// Identifies who gets credit for a kill: a real player, by their network client id. Threaded
    /// through the damage chain by value so a kill is attributed to the player who fired — never a live
    /// object reference, since a projectile outlives its shooter (and fake-null misses destroyed
    /// objects through generics). Creeps, turrets, and inert AI ships deal their damage as
    /// <see cref="None"/>, so their kills credit nobody. Blittable, so it can ride the damage path.
    /// </summary>
    public readonly struct CombatantId : IEquatable<CombatantId>
    {
        /// <summary>Credits nobody (creep / turret / AI / environment kills).</summary>
        public static readonly CombatantId None = default;

        public readonly ulong ClientId;
        public readonly bool IsValid;

        private CombatantId(ulong clientId, bool isValid)
        {
            ClientId = clientId;
            IsValid = isValid;
        }

        /// <summary>A kill credited to the player owning <paramref name="clientId"/>.</summary>
        public static CombatantId Player(ulong clientId) => new CombatantId(clientId, true);

        public bool Equals(CombatantId other) => IsValid == other.IsValid && ClientId == other.ClientId;

        public override bool Equals(object obj) => obj is CombatantId other && Equals(other);

        public override int GetHashCode() => IsValid ? ClientId.GetHashCode() : 0;
    }
}
