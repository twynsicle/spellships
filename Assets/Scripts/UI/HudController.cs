using System.Collections.Generic;
using Spellships.Combat;
using Spellships.Configs;
using Spellships.Ship;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spellships.UI
{
    /// <summary>
    /// Drives the UI Toolkit HUD for the local player: the speed readout + bar, the
    /// five ability slots (auto-attack + 1-4) with their radial cooldown sweeps, and
    /// the blip minimap. Finds the locally owned ship by ownership and reads its
    /// replicated state each frame. Built to avoid per-frame allocation: UI elements
    /// and blips are created once and reused, and dynamic text is only reassigned
    /// when its integer value changes.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class HudController : MonoBehaviour
    {
        [Header("Minimap")]
        [Tooltip("World-space half-extent (center to edge) the square minimap covers.")]
        [SerializeField] private float mapHalfExtent = 60f;

        [Tooltip("World XZ the minimap is centered on.")]
        [SerializeField] private Vector2 mapCenter = Vector2.zero;

        private static readonly Color FriendlyColor = new Color(0.30f, 0.85f, 0.40f);
        private static readonly Color EnemyColor = new Color(0.90f, 0.30f, 0.30f);
        private static readonly Color ActiveOverlay = new Color(0.25f, 0.55f, 1f, 0.55f);
        private static readonly Color CoolingOverlay = new Color(0f, 0f, 0f, 0.62f);

        private UIDocument document;
        private VisualElement minimap;
        private VisualElement crosshair;
        private Label speedValue;
        private VisualElement speedFill;
        private Camera mainCamera;
        private bool built;

        private readonly AbilitySlot[] abilitySlots = new AbilitySlot[AbilityController.SlotCount];
        private readonly Dictionary<Combatant, VisualElement> blips = new Dictionary<Combatant, VisualElement>();
        private readonly List<Combatant> staleBlips = new List<Combatant>();

        private ShipMovementController localShip;
        private AbilityController localAbilities;
        private bool labelsBound;
        private int lastSpeedText = int.MinValue;

        private sealed class AbilitySlot
        {
            public Label Key;
            public Label Timer;
            public RadialCooldown Cooldown;

            // Last whole-second value written to Timer (-1 = blank), so the text is
            // only reassigned on a change rather than ToString()'d every frame.
            public int LastTimerSeconds = -1;
        }

        private void Awake()
        {
            document = GetComponent<UIDocument>();
        }

        private void Update()
        {
            if (!EnsureBuilt())
            {
                return;
            }

            if (!AcquireLocalShip())
            {
                return;
            }

            BindAbilityLabels();
            UpdateSpeed();
            UpdateAbilities();
            UpdateMinimap();
            UpdateCrosshair();
        }

        private bool EnsureBuilt()
        {
            if (built)
            {
                return true;
            }

            VisualElement root = document != null ? document.rootVisualElement : null;
            if (root == null)
            {
                return false; // UIDocument hasn't instantiated the tree yet
            }

            minimap = root.Q<VisualElement>("minimap");
            crosshair = root.Q<VisualElement>("crosshair");
            speedValue = root.Q<Label>("speed-value");
            speedFill = root.Q<VisualElement>("speed-fill");

            VisualElement abilityBar = root.Q<VisualElement>("ability-bar");
            if (abilityBar != null)
            {
                BuildAbilitySlots(abilityBar);
            }

            built = true;
            return true;
        }

        private void BuildAbilitySlots(VisualElement abilityBar)
        {
            abilityBar.Clear();
            for (int i = 0; i < abilitySlots.Length; i++)
            {
                var slotElement = new VisualElement { pickingMode = PickingMode.Ignore };
                slotElement.AddToClassList("ability-slot");

                var key = new Label(i == 0 ? "•" : i.ToString()) { pickingMode = PickingMode.Ignore };
                key.AddToClassList("ability-slot__key");

                var cooldown = new RadialCooldown();
                cooldown.AddToClassList("ability-slot__cooldown");

                var timer = new Label(string.Empty) { pickingMode = PickingMode.Ignore };
                timer.AddToClassList("ability-slot__timer");

                slotElement.Add(key);
                slotElement.Add(cooldown);
                slotElement.Add(timer);
                abilityBar.Add(slotElement);

                abilitySlots[i] = new AbilitySlot { Key = key, Timer = timer, Cooldown = cooldown };
            }
        }

        private bool AcquireLocalShip()
        {
            if (localShip != null)
            {
                return true;
            }

            localShip = FindLocalShip();
            if (localShip == null)
            {
                return false;
            }

            localAbilities = localShip.GetComponent<AbilityController>();
            labelsBound = false;
            return true;
        }

        private void BindAbilityLabels()
        {
            if (labelsBound || localAbilities == null)
            {
                return;
            }

            for (int slot = 1; slot < abilitySlots.Length; slot++)
            {
                AbilityConfig config = localAbilities.GetConfig(slot);
                if (config != null && !string.IsNullOrEmpty(config.keyLabel))
                {
                    abilitySlots[slot].Key.text = config.keyLabel;
                }
            }

            labelsBound = true;
        }

        private void UpdateSpeed()
        {
            if (speedValue == null)
            {
                return;
            }

            float current = localShip.CurrentSpeed;
            float max = localShip.MaxSpeed;

            int rounded = Mathf.RoundToInt(current);
            if (rounded != lastSpeedText)
            {
                speedValue.text = rounded.ToString();
                lastSpeedText = rounded;
            }

            if (speedFill != null)
            {
                float percent = max > 0f ? Mathf.Clamp01(current / max) * 100f : 0f;
                speedFill.style.width = Length.Percent(percent);
            }
        }

        private void UpdateAbilities()
        {
            if (localAbilities == null || !localAbilities.TimersReady)
            {
                return;
            }

            double now = NetworkManager.Singleton != null ? NetworkManager.Singleton.ServerTime.Time : 0d;

            for (int slot = 0; slot < abilitySlots.Length; slot++)
            {
                AbilityTimer timer = localAbilities.GetTimer(slot);
                AbilitySlot ui = abilitySlots[slot];

                ui.Cooldown.Fraction = timer.Fraction(now);
                ui.Cooldown.OverlayColor = timer.Phase == AbilityPhase.Active ? ActiveOverlay : CoolingOverlay;

                float remaining = timer.Remaining(now);
                int seconds = remaining > 0.05f ? Mathf.CeilToInt(remaining) : 0;
                if (seconds != ui.LastTimerSeconds)
                {
                    ui.Timer.text = seconds > 0 ? seconds.ToString() : string.Empty;
                    ui.LastTimerSeconds = seconds;
                }
            }
        }

        private void UpdateCrosshair()
        {
            if (crosshair == null)
            {
                return;
            }

            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            // Full strength when the crosshair is over the water (artillery can fire
            // there); dimmed when it's aimed at the sky/horizon and won't.
            bool onWater = mainCamera != null && AimResolver.ScreenCenterToGround(mainCamera, out _);
            crosshair.style.opacity = onWater ? 1f : 0.3f;
        }

        private void UpdateMinimap()
        {
            if (minimap == null)
            {
                return;
            }

            // Hide every blip; visible ones are re-shown as we walk the registry.
            foreach (KeyValuePair<Combatant, VisualElement> entry in blips)
            {
                entry.Value.style.display = DisplayStyle.None;
            }

            IReadOnlyList<Combatant> combatants = CombatantRegistry.Combatants;
            for (int i = 0; i < combatants.Count; i++)
            {
                Combatant combatant = combatants[i];
                if (combatant == null)
                {
                    continue;
                }

                if (!MinimapProjection.TryProject(combatant.transform.position, mapCenter, mapHalfExtent, out Vector2 normalized))
                {
                    continue; // off the mapped area — leave hidden
                }

                VisualElement blip = GetOrCreateBlip(combatant);
                blip.style.display = DisplayStyle.Flex;
                blip.style.left = Length.Percent(normalized.x * 100f);
                blip.style.top = Length.Percent((1f - normalized.y) * 100f); // +Z is up on screen
                blip.style.backgroundColor = combatant.Team.Value == Team.Friendly ? FriendlyColor : EnemyColor;

                float size = SizeForKind(combatant.Kind);
                blip.style.width = size;
                blip.style.height = size;
            }

            PruneDestroyedBlips();
        }

        private VisualElement GetOrCreateBlip(Combatant combatant)
        {
            if (blips.TryGetValue(combatant, out VisualElement existing))
            {
                return existing;
            }

            var blip = new VisualElement { pickingMode = PickingMode.Ignore };
            blip.AddToClassList("minimap__blip");
            blip.style.position = Position.Absolute;
            blip.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
            minimap.Add(blip);
            blips[combatant] = blip;
            return blip;
        }

        private void PruneDestroyedBlips()
        {
            staleBlips.Clear();
            foreach (KeyValuePair<Combatant, VisualElement> entry in blips)
            {
                if (entry.Key == null)
                {
                    staleBlips.Add(entry.Key);
                }
            }

            for (int i = 0; i < staleBlips.Count; i++)
            {
                if (blips.TryGetValue(staleBlips[i], out VisualElement blip))
                {
                    blip.RemoveFromHierarchy();
                    blips.Remove(staleBlips[i]);
                }
            }
        }

        private static float SizeForKind(CombatantKind kind)
        {
            switch (kind)
            {
                case CombatantKind.Structure:
                    return 11f;
                case CombatantKind.Ship:
                    return 8f;
                default:
                    return 5f;
            }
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
