namespace Spellships.Combat
{
    /// <summary>
    /// Which side a unit fights for. Weapons only target units on the opposing
    /// team. MOBA-style: the friendly base sits at the bottom of the map (-Z),
    /// the enemy base at the top (+Z).
    /// </summary>
    public enum Team
    {
        Friendly,
        Enemy,
    }
}
