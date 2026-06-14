using UnityEngine;

namespace Spellships.Configs
{
    /// <summary>
    /// Tuning for a lane-marching AD unit: how fast it advances and how close an enemy
    /// ship must be before it stops to fight instead of pushing on.
    /// </summary>
    [CreateAssetMenu(fileName = "UnitConfig", menuName = "Spellships/Unit Config")]
    public class UnitConfig : ScriptableObject
    {
        [Tooltip("Lane travel speed in units/second.")]
        public float moveSpeed = 4f;

        [Tooltip("An enemy ship within this range makes the unit halt and fire instead of " +
            "advancing. The unit's weapon still shoots other targets while marching.")]
        public float haltRange = 14f;
    }
}
