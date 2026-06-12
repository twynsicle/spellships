using UnityEngine;

namespace Spellships.CameraRig
{
    /// <summary>
    /// Third-person orbit camera that the mouse aims like a turret, independent of
    /// the ship's heading. The mouse orbits the camera around the ship — left/right
    /// swings the view (and the center crosshair) around, up/down tilts the aim
    /// between the horizon and nearly top-down (mouse up aims up by default). The
    /// hull steers separately with WASD, and abilities aim at where the crosshair
    /// meets the water, so you point with the mouse and drive with the keyboard.
    ///
    /// The camera always looks at a point just above the ship, so the hull stays in
    /// frame at every pitch; the screen-center ray continues past that point to the
    /// water ahead, which is the ability aim point. Lives on the Main Camera and
    /// drives its transform directly each LateUpdate (the CinemachineBrain is
    /// disabled so it doesn't fight this). Activated for the local player only, via
    /// <see cref="LocalCameraRig"/>.
    /// </summary>
    public sealed class ShipAimCamera : MonoBehaviour
    {
        [Header("Framing")]
        [Tooltip("Distance the camera orbits from the ship (zoom).")]
        [SerializeField] private float distance = 13f;

        [Tooltip("Height of the look point above the ship; higher drops the hull " +
            "lower in frame.")]
        [SerializeField] private float pivotHeight = 2.5f;

        [Header("Pitch (vertical aim)")]
        [Tooltip("Starting tilt in degrees (0 = level with the horizon; positive looks down).")]
        [SerializeField] private float startPitch = 0f;

        [Tooltip("Highest the crosshair can look (negative = above the horizon, into " +
            "the sky). Aiming above the water just means ground-targeted abilities " +
            "won't fire there.")]
        [SerializeField] private float minPitch = -80f;

        [Tooltip("Lowest the crosshair can look (near straight down).")]
        [SerializeField] private float maxPitch = 80f;

        [Tooltip("Floor on camera height so it never dips below the waterline when " +
            "aiming up.")]
        [SerializeField] private float minCameraHeight = 1f;

        [Header("Mouse")]
        [Tooltip("Degrees of rotation per unit of mouse movement.")]
        [SerializeField] private float sensitivity = 0.1f;

        [Tooltip("Invert vertical aim. Off (default) = mouse up aims up, toward the horizon.")]
        [SerializeField] private bool invertVertical = false;

        [Tooltip("Lock + hide the hardware cursor while aiming (turret feel).")]
        [SerializeField] private bool lockCursor = true;

        private Transform target;
        private InputSystem_Actions actions;
        private float yaw;
        private float pitch;
        private int settleFrames;

        private void Awake()
        {
            // Stay dormant until the local player wires us up via SetTarget.
            enabled = false;
        }

        /// <summary>Point the camera at this ship and start orbiting (owner only).</summary>
        public void SetTarget(Transform shipTransform)
        {
            target = shipTransform;
            if (target != null)
            {
                yaw = target.eulerAngles.y; // start looking the way the ship faces
                pitch = startPitch;
            }

            enabled = target != null;
        }

        private void OnEnable()
        {
            actions ??= new InputSystem_Actions();
            actions.Player.Enable();

            // Discard the first few mouse-delta samples: locking the cursor warps it
            // to screen center, which the Input System reports as a large spurious
            // delta. Without this, that spike knocks the camera off startPitch on
            // spawn (it spawned tilted down at the ship instead of level).
            settleFrames = 3;

            if (lockCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void OnDisable()
        {
            actions?.Player.Disable();

            if (lockCursor)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void OnDestroy()
        {
            actions?.Dispose();
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            Vector2 look = actions.Player.Look.ReadValue<Vector2>();

            // Swallow the cursor-lock warp spike (see OnEnable) so spawn holds startPitch.
            if (settleFrames > 0)
            {
                settleFrames--;
                look = Vector2.zero;
            }

            yaw += look.x * sensitivity;
            // Mouse up aims up (lower pitch tilts the view toward and past the horizon);
            // invertVertical swaps that.
            float pitchDelta = (invertVertical ? look.y : -look.y) * sensitivity;
            pitch = Mathf.Clamp(pitch + pitchDelta, minPitch, maxPitch);

            // Orbit around a point just above the ship and look straight at it, so the
            // hull is always framed. The screen-center ray carries on past that point
            // down to the water ahead — that's where abilities aim.
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = target.position + Vector3.up * pivotHeight;
            Vector3 position = pivot - rotation * Vector3.forward * distance;

            // Aiming up swings the camera down/back; keep it above the waterline.
            if (position.y < minCameraHeight)
            {
                position.y = minCameraHeight;
            }

            transform.SetPositionAndRotation(position, rotation);
        }
    }
}
