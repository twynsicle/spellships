namespace Spellships.Enemies
{
    /// <summary>
    /// Counts elapsed time and reports when a fixed interval has passed. Leftover
    /// time carries over so the cadence stays accurate across variable frame
    /// rates. Pure C# (no Unity types) so it can be unit tested directly.
    /// </summary>
    public class SpawnTimer
    {
        private readonly float interval;
        private float elapsed;

        public SpawnTimer(float interval)
        {
            this.interval = interval;
        }

        /// <summary>
        /// Advances the timer by <paramref name="deltaTime"/> seconds. Returns
        /// <c>true</c> at most once per call when a full interval has elapsed.
        /// </summary>
        public bool Tick(float deltaTime)
        {
            if (interval <= 0f)
            {
                return true;
            }

            elapsed += deltaTime;
            if (elapsed < interval)
            {
                return false;
            }

            elapsed -= interval;
            return true;
        }
    }
}
