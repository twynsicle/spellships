namespace Spellships.Enemies
{
    /// <summary>
    /// Emits spawn pulses in bursts: <c>groupSize</c> pulses spaced <c>pulseInterval</c>
    /// apart, then a longer <c>groupGap</c> before the next group begins. So instead of a
    /// steady trickle, creeps arrive as periodic waves. The first pulse fires on the first
    /// tick. Pure C# (no Unity types) so it can be unit tested directly.
    /// </summary>
    public sealed class SpawnGroupTimer
    {
        private readonly int groupSize;
        private readonly float pulseInterval;
        private readonly float groupGap;
        private float countdown;
        private int pulsesLeft;

        public SpawnGroupTimer(int groupSize, float pulseInterval, float groupGap)
        {
            this.groupSize = groupSize < 1 ? 1 : groupSize;
            this.pulseInterval = pulseInterval < 0f ? 0f : pulseInterval;
            this.groupGap = groupGap < 0f ? 0f : groupGap;
            countdown = 0f; // first pulse fires on the first tick
            pulsesLeft = 0;
        }

        /// <summary>
        /// Advances by <paramref name="deltaTime"/> seconds. Returns <c>true</c> at most once
        /// per call when a pulse should spawn: <c>groupSize</c> times spaced
        /// <c>pulseInterval</c> apart, then a <c>groupGap</c> pause before the next group.
        /// </summary>
        public bool Tick(float deltaTime)
        {
            countdown -= deltaTime;
            if (countdown > 0f)
            {
                return false;
            }

            if (pulsesLeft <= 0)
            {
                pulsesLeft = groupSize; // begin a fresh group
            }

            pulsesLeft--;
            countdown = pulsesLeft > 0 ? pulseInterval : groupGap;
            return true;
        }
    }
}
