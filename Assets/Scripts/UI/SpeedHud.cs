using Spellships.Ship;
using UnityEngine;
using UnityEngine.UI;

namespace Spellships.UI
{
    /// <summary>
    /// Bottom-left HUD readout of the local ship's speed. Finds the locally
    /// owned ship once it spawns (player ships spawn after the scene loads).
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class SpeedHud : MonoBehaviour
    {
        private Text label;
        private ShipMovementController localShip;

        private void Awake()
        {
            label = GetComponent<Text>();
            label.text = string.Empty;
        }

        private void Update()
        {
            if (localShip == null)
            {
                localShip = FindLocalShip();
                if (localShip == null)
                {
                    return;
                }
            }

            label.text = $"Speed: {localShip.CurrentSpeed:0.0} / {localShip.MaxSpeed:0}\n" +
                "Hold W/S to throttle, A/D to turn";
        }

        private static ShipMovementController FindLocalShip()
        {
            foreach (var ship in FindObjectsByType<ShipMovementController>(FindObjectsSortMode.None))
            {
                if (ship.IsOwner)
                {
                    return ship;
                }
            }

            return null;
        }
    }
}
