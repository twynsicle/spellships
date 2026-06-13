namespace Spellships.Combat
{
    /// <summary>
    /// Pure damage-mitigation math. Kept separate from <see cref="HealthMath"/> and
    /// free of engine types so the shield's "halve incoming damage" rule can be unit
    /// tested directly. Applied in <see cref="Health.TakeDamage"/> — the single
    /// server-side damage chokepoint — before clamping.
    /// </summary>
    public static class ShieldMath
    {
        /// <summary>
        /// Reduces <paramref name="amount"/> by <paramref name="multiplier"/>
        /// (e.g. 0.5 halves it, 1 leaves it unchanged). A negative multiplier is
        /// treated as 0 so mitigation can never heal.
        /// </summary>
        public static float Reduce(float amount, float multiplier)
        {
            if (multiplier < 0f)
            {
                multiplier = 0f;
            }

            return amount * multiplier;
        }
    }
}
