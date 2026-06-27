using Spellships.Combat;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Spellships.World
{
    /// <summary>
    /// Server-spawns one turret per <see cref="MapLayout.turrets"/> site when the
    /// server starts, so the layout asset stays the single source of truth for turret
    /// placement. Spawning dynamically (rather than placing many copies in the scene)
    /// also sidesteps the duplicate in-scene NetworkObject hash that identical scene
    /// prefab instances would otherwise collide on at StartHost.
    /// </summary>
    public sealed class TurretPlacer : MonoBehaviour
    {
        [SerializeField] private MapLayout map;

        [Tooltip("Turret prefab (NetworkObject + Combatant/Health + WeaponController). Must be in the NetworkPrefabs list.")]
        [SerializeField] private GameObject turretPrefab;

        private bool spawned;

        private void Start()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null)
            {
                return;
            }

            if (manager.IsServer)
            {
                SpawnTurrets();
            }
            else
            {
                manager.OnServerStarted += SpawnTurrets;
            }
        }

        private void OnDestroy()
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnServerStarted -= SpawnTurrets;
            }
        }

        private void SpawnTurrets()
        {
            // Guard against a second server start re-spawning the whole set.
            if (spawned)
            {
                return;
            }

            if (RequireReference.Missing(this, map) || RequireReference.Missing(this, turretPrefab))
            {
                return;
            }

            if (map.turrets == null)
            {
                return;
            }

            var field = new ChannelField(map);
            for (int i = 0; i < map.turrets.Length; i++)
            {
                TurretSite site = map.turrets[i];
                float y = field.HeightAt(site.position);
                Vector3 position = new Vector3(site.position.x, y, site.position.y);

                GameObject turret = Instantiate(turretPrefab, position, Quaternion.identity);
                turret.GetComponent<Combatant>().InitialTeam = site.team;
                // Keep the turret in the Game scene (this placer lives there) so it unloads with it on
                // the transition to Results. These spawn at scene load, before the Game scene is made
                // active, so Instantiate would otherwise drop them in Bootstrap; move + destroyWithScene.
                SceneManager.MoveGameObjectToScene(turret, gameObject.scene);
                turret.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
            }

            spawned = true;
        }
    }
}
