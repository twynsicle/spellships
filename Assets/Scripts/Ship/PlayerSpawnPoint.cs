using System.Collections.Generic;
using Spellships.Combat;
using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>
    /// Scene marker for where a team's ships start (next to that team's base). The server looks one up
    /// by team via <see cref="ForTeam"/> when spawning the roster, then fans ships out sideways by their
    /// spawn slot so they don't overlap.
    /// </summary>
    public class PlayerSpawnPoint : MonoBehaviour
    {
        [Tooltip("Which team spawns at this marker.")]
        [SerializeField] private Team team;

        [Tooltip("Sideways spacing between ships spawning at this point.")]
        [SerializeField] private float perPlayerSpacing = 4f;

        // One marker per team, populated as markers enable in the loaded Game scene.
        private static readonly Dictionary<Team, PlayerSpawnPoint> byTeam =
            new Dictionary<Team, PlayerSpawnPoint>();

        /// <summary>The marker for a team, or null if the scene has none.</summary>
        public static PlayerSpawnPoint ForTeam(Team team)
        {
            return byTeam.TryGetValue(team, out PlayerSpawnPoint point) ? point : null;
        }

        // Static map survives "Enter Play Mode" with domain reload off; clear it each play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            byTeam.Clear();
        }

        private void OnEnable()
        {
            byTeam[team] = this;
        }

        private void OnDisable()
        {
            if (byTeam.TryGetValue(team, out PlayerSpawnPoint point) && point == this)
            {
                byTeam.Remove(team);
            }
        }

        /// <summary>
        /// Spawn pose for a given compact spawn slot, fanned out sideways so ships don't overlap. The
        /// caller passes a dense slot (0, 1, 2, …) — the seat's index within its team, not the raw NGO
        /// client id (which is monotonic and never reused).
        /// </summary>
        public void GetSpawnPose(int slot, out Vector3 position, out Quaternion rotation)
        {
            position = transform.position + transform.right * (perPlayerSpacing * slot);
            rotation = transform.rotation;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = team == Team.Friendly ? Color.cyan : Color.red;
            Gizmos.DrawWireSphere(transform.position, 1f);
            Gizmos.DrawRay(transform.position, transform.forward * 3f);
        }
    }
}
