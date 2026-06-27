using System;

namespace Spellships.Combat
{
    /// <summary>What kind of attacker dealt a hit, for kill attribution.</summary>
    public enum AttackerKind : byte
    {
        /// <summary>No attributable attacker (inert AI ships, environment, self) — credits nobody.</summary>
        None,
        /// <summary>A real player, identified by <see cref="CombatantId.ClientId"/>.</summary>
        Player,
        /// <summary>An AD unit (creep); credited to its team's creep tally.</summary>
        Creep,
        /// <summary>A defensive turret; credited to its team's tower tally.</summary>
        Tower
    }

    /// <summary>
    /// Identifies who gets credit for a kill, threaded through the damage chain by value so a kill is
    /// attributed to whoever fired the shot — never a live object reference, since a projectile outlives
    /// its shooter (and fake-null misses destroyed objects through generics). A real player carries their
    /// network <see cref="ClientId"/>; creeps and turrets carry only their <see cref="Team"/>, so their
    /// kills credit that team's aggregate creep/tower tally. Inert AI ships and the environment deal
    /// damage as <see cref="None"/> and credit nobody. Blittable, so it can ride the damage path.
    /// </summary>
    public readonly struct CombatantId : IEquatable<CombatantId>
    {
        /// <summary>Credits nobody (inert AI / environment / self).</summary>
        public static readonly CombatantId None = default;

        /// <summary>What kind of attacker this is; <see cref="AttackerKind.None"/> credits nobody.</summary>
        public readonly AttackerKind Kind;

        /// <summary>The owning player's client id; meaningful only when <see cref="Kind"/> is Player.</summary>
        public readonly ulong ClientId;

        /// <summary>The attacker's team (set for players, creeps, and towers alike).</summary>
        public readonly Team Team;

        private CombatantId(AttackerKind kind, ulong clientId, Team team)
        {
            Kind = kind;
            ClientId = clientId;
            Team = team;
        }

        /// <summary>True when this credits a scoreboard row (i.e. not <see cref="None"/>).</summary>
        public bool IsValid => Kind != AttackerKind.None;

        /// <summary>A kill credited to the player owning <paramref name="clientId"/> on <paramref name="team"/>.</summary>
        public static CombatantId Player(ulong clientId, Team team) => new CombatantId(AttackerKind.Player, clientId, team);

        /// <summary>A kill credited to <paramref name="team"/>'s creeps.</summary>
        public static CombatantId Creep(Team team) => new CombatantId(AttackerKind.Creep, 0, team);

        /// <summary>A kill credited to <paramref name="team"/>'s towers.</summary>
        public static CombatantId Tower(Team team) => new CombatantId(AttackerKind.Tower, 0, team);

        public bool Equals(CombatantId other) => Kind == other.Kind && ClientId == other.ClientId && Team == other.Team;

        public override bool Equals(object obj) => obj is CombatantId other && Equals(other);

        public override int GetHashCode()
        {
            int hash = (int)Kind;
            hash = (hash * 397) ^ ClientId.GetHashCode();
            hash = (hash * 397) ^ (int)Team;
            return hash;
        }
    }
}
