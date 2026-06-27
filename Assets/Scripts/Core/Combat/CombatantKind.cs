namespace Spellships.Combat
{
    /// <summary>
    /// How a combatant participates in the battle. Drives minimap blip styling, the outpost's per-team
    /// unit cap (which counts only <see cref="Unit"/>s), target selection (creeps deliberately skip
    /// <see cref="Turret"/>s, so a tower is its own kind, distinct from the outpost
    /// <see cref="Structure"/>), and post-match kill categorisation. Append-only: the values are
    /// serialized by index on prefabs/scene objects.
    /// </summary>
    public enum CombatantKind
    {
        Ship,
        Unit,
        Structure,
        Turret
    }
}
