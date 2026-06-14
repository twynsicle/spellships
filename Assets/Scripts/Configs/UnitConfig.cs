using UnityEngine;

namespace Spellships.Configs
{
    /// <summary>
    /// Tuning for a lane-marching AD unit — currently just its travel speed. When the unit
    /// stops to fight is no longer tuned here: it halts whenever its weapon has a target in
    /// range, so the creep's <c>WeaponConfig.range</c> is the single knob for engagement.
    /// </summary>
    [CreateAssetMenu(fileName = "UnitConfig", menuName = "Spellships/Unit Config")]
    public class UnitConfig : ScriptableObject
    {
        [Tooltip("Lane travel speed in units/second.")]
        public float moveSpeed = 4f;
    }
}
