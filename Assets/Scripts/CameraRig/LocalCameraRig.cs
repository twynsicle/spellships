using UnityEngine;

namespace Spellships.CameraRig
{
    /// <summary>
    /// Owner-side hook that hands the local ship to the scene's
    /// <see cref="ShipAimCamera"/> so the mouse-aimed turret camera follows the
    /// player's own ship. Called only on the local owner from
    /// <see cref="Ship.ShipMovementController"/>.
    /// </summary>
    public class LocalCameraRig : MonoBehaviour
    {
        /// <summary>Targets the scene's aim camera at this ship.</summary>
        public void Activate()
        {
            ShipAimCamera camera = Camera.main != null ? Camera.main.GetComponent<ShipAimCamera>() : null;
            if (camera == null)
            {
                camera = FindFirstObjectByType<ShipAimCamera>();
            }

            if (camera == null)
            {
                Debug.LogWarning("LocalCameraRig: no ShipAimCamera found in the scene.");
                return;
            }

            camera.SetTarget(transform);
        }
    }
}
