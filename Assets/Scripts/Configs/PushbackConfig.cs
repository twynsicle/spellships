using UnityEngine;

namespace Spellships.Configs
{
    /// <summary>
    /// Tuning for the soft force that keeps a ship in the water: how far onto the bank
    /// it may stray before the push begins, how sharply the push grows, and its cap.
    /// </summary>
    [CreateAssetMenu(fileName = "PushbackConfig", menuName = "Spellships/Pushback Config")]
    public class PushbackConfig : ScriptableObject
    {
        [Tooltip("Metres past the water's edge before any push-back begins (a little overlap onto the sand is allowed).")]
        public float startDistance = 0.5f;

        [Tooltip("How sharply the restoring acceleration grows per metre the ship climbs the bank.")]
        public float forceGain = 40f;

        [Tooltip("Maximum restoring acceleration. Keep it above the ship's forward force so a ship can't out-thrust the bank.")]
        public float maxForce = 60f;
    }
}
