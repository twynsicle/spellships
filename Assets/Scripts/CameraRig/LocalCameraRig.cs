using Unity.Cinemachine;
using UnityEngine;

namespace Spellships.CameraRig
{
    /// <summary>
    /// Points the scene's Cinemachine camera at this ship. Called only on the
    /// local owner so each player's camera follows their own ship.
    /// </summary>
    public class LocalCameraRig : MonoBehaviour
    {
        /// <summary>Makes the scene camera follow and look at this ship (3rd-person).</summary>
        public void Activate()
        {
            CinemachineCamera camera = FindFirstObjectByType<CinemachineCamera>();
            if (camera == null)
            {
                Debug.LogWarning("LocalCameraRig: no CinemachineCamera found in the scene.");
                return;
            }

            camera.Follow = transform;
            camera.LookAt = transform;
        }
    }
}
