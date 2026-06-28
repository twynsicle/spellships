// Editor-only: this is dev tooling for the HudSandbox scene, never part of a player build.
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spellships.UI
{
    /// <summary>
    /// Preview-only helper for the standalone <c>HudSandbox</c> scene: fills the HUD with
    /// representative dummy data (ability slots, a speed reading, the minimap backdrop) so the
    /// layout can be viewed and iterated without running the netcode match flow. It is NOT part of
    /// the live game — in a real match the HUD is driven by <see cref="HudController"/>. This lives
    /// only on the preview scene's HUD object. Runs in edit mode too (<see cref="ExecuteAlways"/>),
    /// so simply opening HudSandbox shows the populated HUD in the Game view without entering play.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(UIDocument))]
    public sealed class HudPreviewPopulator : MonoBehaviour
    {
        [Tooltip("Baked top-down minimap image drawn behind the dummy blips.")]
        [SerializeField] private Texture2D minimapTerrain;

        [Tooltip("Dummy speed readout, in knots.")]
        [SerializeField] private int speedKnots = 14;

        [Range(0f, 1f)]
        [Tooltip("How full the speed bar reads.")]
        [SerializeField] private float speedFraction = 0.62f;

        // Auto-attack dot, then abilities 1-4 — mirrors HudController's slot layout.
        private static readonly string[] SlotKeys = { "•", "1", "2", "3", "4" };

        private UIDocument document;

        private void OnEnable()
        {
            document = GetComponent<UIDocument>();
        }

        // The runtime panel can be (re)built at any time (e.g. after a UXML/USS reimport), which clears
        // our dummy children; rebuild whenever the ability bar comes back empty. Preview-only, so the
        // per-frame queries here are deliberately not optimised the way the live HUD is.
        private void Update()
        {
            VisualElement root = document != null ? document.rootVisualElement : null;
            VisualElement bar = root != null ? root.Q<VisualElement>("ability-bar") : null;
            if (bar == null)
            {
                return;
            }

            if (bar.childCount == 0)
            {
                // Representative overlay colours, matching HudController.
                var cooling = new Color(0.02f, 0.04f, 0.07f, 0.8f);
                var active = new Color(0.35f, 0.68f, 1f, 0.72f);
                // Representative icon per slot so HudSandbox mirrors the live HUD (auto-attack + 4 abilities).
                string[] iconNames = { "Icon_AutoAttack", "Icon_Artillery", "Icon_SpeedBoost", "Icon_Shield", "Icon_Pulse" };
                for (int i = 0; i < SlotKeys.Length; i++)
                {
                    var slot = new VisualElement { pickingMode = PickingMode.Ignore };
                    slot.AddToClassList("ability-slot");

                    var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("ability-slot__icon");
                    var iconTex = i < iconNames.Length
                        ? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Icons/" + iconNames[i] + ".png")
                        : null;
                    bool hasIcon = iconTex != null;
                    if (hasIcon)
                    {
                        icon.style.backgroundImage = new StyleBackground(iconTex);
                    }

                    slot.Add(icon);

                    var key = new Label(SlotKeys[i]) { pickingMode = PickingMode.Ignore };
                    key.AddToClassList("ability-slot__key");
                    if (hasIcon)
                    {
                        key.style.display = DisplayStyle.None;
                    }

                    slot.Add(key);

                    // Simulate a couple of slots mid-cooldown / mid-effect so the radial styling is visible
                    // here without running a live match (the live HUD drives these from AbilityController).
                    bool cool = i == 2;
                    bool act = i == 3;
                    if (cool || act)
                    {
                        var radial = new RadialCooldown();
                        radial.AddToClassList("ability-slot__cooldown");
                        radial.OverlayColor = cool ? cooling : active;
                        radial.Fraction = cool ? 0.62f : 0.4f;
                        slot.Add(radial);

                        var timer = new Label(cool ? "3" : "5") { pickingMode = PickingMode.Ignore };
                        timer.AddToClassList("ability-slot__timer");
                        slot.Add(timer);

                        key.style.display = DisplayStyle.None; // the countdown owns the slot
                    }

                    bar.Add(slot);
                }
            }

            var speedValue = root.Q<Label>("speed-value");
            if (speedValue != null)
            {
                speedValue.text = speedKnots.ToString();
            }

            var speedFill = root.Q<VisualElement>("speed-fill");
            if (speedFill != null)
            {
                speedFill.style.width = Length.Percent(Mathf.Clamp01(speedFraction) * 100f);
            }

            var minimap = root.Q<VisualElement>("minimap");
            if (minimap != null && minimapTerrain != null && minimap.style.backgroundImage.value.texture == null)
            {
                minimap.style.backgroundImage = new StyleBackground(minimapTerrain);
            }
        }
    }
}
#endif
