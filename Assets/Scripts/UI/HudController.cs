using System.Collections.Generic;
using Spellships.Combat;
using Spellships.Configs;
using Spellships.Match;
using Spellships.Networking;
using Spellships.Session;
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
        [Tooltip("World-space half-extents (center to edge: X, Z). Set to half the world size so " +
            "the minimap frame matches the map's shape rather than forcing a square.")]
        [SerializeField] private Vector2 mapHalfExtent = new Vector2(150f, 180f);

        [Tooltip("World XZ the minimap is centered on.")]
        [SerializeField] private Vector2 mapCenter = Vector2.zero;

        [Tooltip("Baked top-down terrain image drawn behind the blips (run Spellships/Bake Minimap).")]
        [SerializeField] private Texture2D minimapTerrain;

        [Header("Abilities")]
        [Tooltip("Icon for slot 0 (the auto-attack), which has no AbilityConfig of its own. Slots 1-4 " +
            "take their icon from the ship's ability loadout.")]
        [SerializeField] private Texture2D autoAttackIcon;

        [Header("Self health")]
        [Tooltip("Shared health-bar config (the same asset assigned to WorldHealthBarsController) — " +
            "colours, tick density, and ghost timing for the local player's HUD health bar.")]
        [SerializeField] private OverheadWidgetConfig healthBarConfig;

        // Player ships are boat markers; creeps/structures are dots sized by kind. The local
        // ship's element is large to give its (faint) camera cone room; the boat itself is
        // size-capped in MinimapShipMarker so it stays small inside it.
        private const float ShipMarkerSize = 22f;
        private const float LocalShipMarkerSize = 52f;

        private static readonly Color FriendlyColor = TeamPalette.Friendly;
        private static readonly Color EnemyColor = TeamPalette.Enemy;
        // Creeps/towers/outposts recede behind the bright ships: same hue, lightened toward white.
        private static readonly Color FriendlyPale = Pale(TeamPalette.Friendly);
        private static readonly Color EnemyPale = Pale(TeamPalette.Enemy);
        private static readonly Color ActiveOverlay = new Color(0.35f, 0.68f, 1f, 0.72f);
        private static readonly Color CoolingOverlay = new Color(0.02f, 0.04f, 0.07f, 0.8f);

        private UIDocument document;
        private VisualElement minimap;
        private VisualElement crosshair;
        private Label speedValue;
        private VisualElement speedFill;
        private HealthBarElement selfHealthBar;
        // Last ceil'd HP/max written to the self-bar's number text (int.MinValue = not yet shown), so the
        // "current / max" string is only formatted on a change rather than rebuilt every frame.
        private int lastSelfHpText = int.MinValue;
        private int lastSelfMaxText = int.MinValue;
        private Camera mainCamera;
        private bool built;

        private VisualElement matchBanner;
        private Label matchBannerTitle;
        private Label matchBannerSubtitle;
        private bool? lastBannerWon;

        private readonly AbilitySlot[] abilitySlots = new AbilitySlot[AbilityController.SlotCount];
        private readonly Dictionary<Combatant, VisualElement> blips = new Dictionary<Combatant, VisualElement>();
        // A ship marker's colour comes from its ShipAgent; cache it per ship (GetComponent once) so the
        // per-frame minimap loop can read the now-current replicated colour without a per-frame GetComponent.
        private readonly Dictionary<Combatant, ShipAgent> shipAgents = new Dictionary<Combatant, ShipAgent>();
        private readonly List<Combatant> staleBlips = new List<Combatant>();

        private ShipMovementController localShip;
        private AbilityController localAbilities;
        private Combatant localShipCombatant;
        private bool labelsBound;
        private int lastSpeedText = int.MinValue;

        private VisualElement respawnOverlay;
        private RadialCooldown respawnCooldown;
        private Label respawnSeconds;
        // Whether the local player has had a ship at least once (so we never flash "respawning" before
        // their first spawn), plus the running client-side respawn countdown while their ship is dead.
        private bool wasAlive;
        private bool respawnActive;
        private float respawnEndTime;
        private float respawnTotal;
        private int lastRespawnSeconds = int.MinValue;

        private sealed class AbilitySlot
        {
            public Label Key;
            public Label Timer;
            public RadialCooldown Cooldown;
            public VisualElement Icon;

            // True once an ability icon is shown, so the key glyph stays hidden (the icon, not the key,
            // sits under the cooldown sweep).
            public bool HasIcon;

            // Last whole-second value written to Timer (-1 = blank), so the text is
            // only reassigned on a change rather than ToString()'d every frame.
            public int LastTimerSeconds = -1;
        }

        private void Awake()
        {
            document = GetComponent<UIDocument>();
        }

        private void OnEnable()
        {
            // Fail loud once if the shared health-bar config is unassigned rather than silently
            // skipping the self-health bar (build + per-frame paths guard on it) and NRE-ing nowhere.
            RequireReference.Missing(this, healthBarConfig);
        }

        private void Update()
        {
            if (!EnsureBuilt())
            {
                return;
            }

            UpdateMatchBanner();

            bool alive = AcquireLocalShip();
            UpdateRespawnOverlay(alive);
            if (!alive)
            {
                return;
            }

            BindAbilityLabels();
            UpdateSpeed();
            UpdateSelfHealth();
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
            if (minimap != null && minimapTerrain != null)
            {
                // Baked top-down terrain backdrop; blips/markers are children drawn over it. Set
                // once — re-creating the StyleBackground each frame would allocate. The image and
                // the panel share the world's aspect, so the default fill registers 1:1 with blip percents.
                minimap.style.backgroundImage = new StyleBackground(minimapTerrain);
            }

            crosshair = root.Q<VisualElement>("crosshair");
            speedValue = root.Q<Label>("speed-value");
            speedFill = root.Q<VisualElement>("speed-fill");

            matchBanner = root.Q<VisualElement>("match-banner");
            matchBannerTitle = root.Q<Label>("match-banner-title");
            matchBannerSubtitle = root.Q<Label>("match-banner-subtitle");

            respawnOverlay = root.Q<VisualElement>("respawn-overlay");
            respawnSeconds = root.Q<Label>("respawn-seconds");
            VisualElement respawnRing = root.Q<VisualElement>("respawn-ring");
            if (respawnRing != null)
            {
                // Inserted at 0 so the pie draws behind the seconds label; a depleting wedge like the
                // ability cooldowns, so the radial reads consistently across the HUD.
                respawnCooldown = new RadialCooldown();
                respawnCooldown.AddToClassList("respawn-ring__cooldown");
                respawnCooldown.OverlayColor = new Color(0.30f, 0.55f, 0.95f, 0.55f);
                respawnRing.Insert(0, respawnCooldown);
            }

            VisualElement abilityBar = root.Q<VisualElement>("ability-bar");
            if (abilityBar != null)
            {
                BuildAbilitySlots(abilityBar);
            }

            VisualElement selfHealthTrack = root.Q<VisualElement>("self-health-track");
            if (selfHealthTrack != null && healthBarConfig != null)
            {
                // Reuse the world bar's renderer (fill/ghost/ticks/number) stretched to fill the HUD
                // track, so the self-bar shares the exact look of the overhead bars.
                selfHealthBar = new HealthBarElement();
                selfHealthBar.style.width = Length.Percent(100f);
                selfHealthBar.style.height = Length.Percent(100f);
                // Colours and font come from the config and never change at runtime, so set them once
                // here; UpdateSelfHealth only pushes the genuinely per-frame fill/ghost/number.
                selfHealthBar.Configure(healthBarConfig.numberFontSize);
                selfHealthBar.SetColors(healthBarConfig.allyFill, healthBarConfig.emptyColor,
                    healthBarConfig.ghostColor, healthBarConfig.tickColor, healthBarConfig.borderColor);
                selfHealthTrack.Add(selfHealthBar);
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

                // Icon sits at the back; the cooldown sweep darkens it and the timer draws on top.
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("ability-slot__icon");

                var key = new Label(i == 0 ? "•" : i.ToString()) { pickingMode = PickingMode.Ignore };
                key.AddToClassList("ability-slot__key");

                var cooldown = new RadialCooldown();
                cooldown.AddToClassList("ability-slot__cooldown");

                var timer = new Label(string.Empty) { pickingMode = PickingMode.Ignore };
                timer.AddToClassList("ability-slot__timer");

                slotElement.Add(icon);
                slotElement.Add(key);
                slotElement.Add(cooldown);
                slotElement.Add(timer);
                abilityBar.Add(slotElement);

                abilitySlots[i] = new AbilitySlot { Key = key, Timer = timer, Cooldown = cooldown, Icon = icon };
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
            localShipCombatant = localShip.GetComponent<Combatant>();
            labelsBound = false;
            return true;
        }

        private void BindAbilityLabels()
        {
            if (labelsBound || localAbilities == null)
            {
                return;
            }

            // Slot 0 is the auto-attack (no AbilityConfig); the rest take their icon from the loadout.
            ApplySlotIcon(abilitySlots[0], autoAttackIcon);

            for (int slot = 1; slot < abilitySlots.Length; slot++)
            {
                AbilityConfig config = localAbilities.GetConfig(slot);
                if (config != null && !string.IsNullOrEmpty(config.keyLabel))
                {
                    abilitySlots[slot].Key.text = config.keyLabel;
                }

                ApplySlotIcon(abilitySlots[slot], config != null ? config.icon : null);
            }

            labelsBound = true;
        }

        // Show the ability's icon in the slot (hiding the key glyph) when one is configured; otherwise
        // clear any prior icon and fall back to the key label. Order-independent, so re-binding a slot to
        // a different (or icon-less) loadout doesn't leave a stale icon or a wrongly-hidden key behind.
        private static void ApplySlotIcon(AbilitySlot slot, Texture2D icon)
        {
            slot.HasIcon = icon != null;
            if (slot.HasIcon)
            {
                slot.Icon.style.backgroundImage = new StyleBackground(icon);
                slot.Key.style.display = DisplayStyle.None;
            }
            else
            {
                slot.Icon.style.backgroundImage = StyleKeyword.None;
                slot.Key.style.display = DisplayStyle.Flex;
            }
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

        // The local player's own health, always shown (even at full) with a numeric value, unlike the
        // overhead bars. Reuses the same renderer + config as the world bars; always ally-tinted.
        private void UpdateSelfHealth()
        {
            if (selfHealthBar == null || healthBarConfig == null || localShipCombatant == null)
            {
                return;
            }

            Health health = localShipCombatant.Health;
            if (health == null)
            {
                return;
            }

            float current = health.Current.Value;
            float max = health.Max;
            selfHealthBar.SetSegments(HealthBarMath.SegmentCount(max, healthBarConfig.hpPerSegment, healthBarConfig.maxSegments));
            selfHealthBar.SetHealth(HealthBarMath.Fraction(current, max), Time.deltaTime,
                healthBarConfig.ghostHoldSeconds, healthBarConfig.ghostEaseSpeed);

            int hp = Mathf.CeilToInt(current);
            int maxHp = Mathf.CeilToInt(max);
            if (hp != lastSelfHpText || maxHp != lastSelfMaxText)
            {
                selfHealthBar.SetNumberText($"{hp} / {maxHp}");
                lastSelfHpText = hp;
                lastSelfMaxText = maxHp;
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
                    // With an icon the icon stays put under the sweep; without one, the key glyph yields
                    // to the countdown so the two numbers never stack.
                    if (!ui.HasIcon)
                    {
                        ui.Key.style.display = seconds > 0 ? DisplayStyle.None : DisplayStyle.Flex;
                    }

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

        // Show a Victory/Defeat banner while the match is over, from the local player's point of view
        // (their team may be Enemy, not Friendly). Writes only on a change.
        private void UpdateMatchBanner()
        {
            if (matchBanner == null)
            {
                return;
            }

            MatchController match = MatchController.Instance;
            bool ended = match != null && match.Phase == MatchPhase.Ended;
            if (!ended)
            {
                if (lastBannerWon.HasValue)
                {
                    matchBanner.style.display = DisplayStyle.None;
                    lastBannerWon = null;
                }

                return;
            }

            bool won = match.Winner == LocalTeam();
            if (lastBannerWon == won)
            {
                return;
            }

            lastBannerWon = won;
            matchBanner.style.display = DisplayStyle.Flex;
            if (matchBannerTitle != null)
            {
                matchBannerTitle.text = won ? "Victory" : "Defeat";
                matchBannerTitle.style.color = won ? FriendlyColor : EnemyColor;
            }

            if (matchBannerSubtitle != null)
            {
                matchBannerSubtitle.text = "Loading results…";
            }
        }

        // While the local player's ship is dead mid-match, show a centered radial counting down to its
        // respawn. Driven entirely client-side: the owned ship despawns on death (so AcquireLocalShip
        // goes null) and a fresh one spawns when the server respawns the seat, which ends the countdown.
        // The delay is a plain config value, identical on every peer, so nothing needs replicating.
        private void UpdateRespawnOverlay(bool alive)
        {
            if (respawnOverlay == null)
            {
                return;
            }

            if (alive)
            {
                wasAlive = true;
                HideRespawn();
                return;
            }

            // Nothing before the player's first ship ever spawns, or once the match is no longer running
            // (the Victory/Defeat banner owns the screen then).
            MatchController match = MatchController.Instance;
            bool inMatch = match != null && match.Phase == MatchPhase.InProgress;
            if (!wasAlive || !inMatch)
            {
                HideRespawn();
                return;
            }

            if (!respawnActive)
            {
                respawnTotal = Mathf.Max(0.01f, match.RespawnDelay);
                respawnEndTime = Time.time + respawnTotal;
                respawnActive = true;
                respawnOverlay.style.display = DisplayStyle.Flex;
                lastRespawnSeconds = int.MinValue;
            }

            float remaining = Mathf.Max(0f, respawnEndTime - Time.time);
            if (respawnCooldown != null)
            {
                respawnCooldown.Fraction = remaining / respawnTotal;
            }

            int seconds = Mathf.CeilToInt(remaining);
            if (seconds != lastRespawnSeconds && respawnSeconds != null)
            {
                respawnSeconds.text = seconds.ToString();
                lastRespawnSeconds = seconds;
            }
        }

        private void HideRespawn()
        {
            if (!respawnActive)
            {
                return;
            }

            respawnActive = false;
            respawnOverlay.style.display = DisplayStyle.None;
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

            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            float cameraYaw = CameraYaw();
            // Orient the minimap so the local player's base is always at the bottom: rotate it 180° for
            // the Enemy team (whose base sits at the far +Z end) so every player "attacks upward". Blip
            // colours stay each ship's true colour so allies are told apart, not flattened to one blue.
            bool flip = LocalTeam() == Team.Enemy;
            float headingOffset = flip ? 180f : 0f;

            IReadOnlyList<Combatant> combatants = MatchController.Combatants;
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

                if (flip)
                {
                    normalized = new Vector2(1f - normalized.x, 1f - normalized.y);
                }

                VisualElement blip = GetOrCreateBlip(combatant);
                blip.style.display = DisplayStyle.Flex;
                blip.style.left = Length.Percent(normalized.x * 100f);
                blip.style.top = Length.Percent((1f - normalized.y) * 100f); // +Z is up on screen

                if (blip is MinimapShipMarker marker)
                {
                    // Player ship: a boat in the player's own colour (so allies are told apart),
                    // pointing its heading; the local ship also shows a camera cone.
                    bool isLocal = combatant == localShipCombatant;
                    float markerSize = isLocal ? LocalShipMarkerSize : ShipMarkerSize;
                    marker.style.width = markerSize;
                    marker.style.height = markerSize;
                    marker.FillColor = ShipMarkerColor(combatant);
                    marker.SetHeading(combatant.transform.eulerAngles.y + headingOffset);
                    marker.SetCamera(cameraYaw + headingOffset, isLocal);
                }
                else
                {
                    // Creeps/towers/outposts: paler dots in their true team colour so player ships stand out.
                    blip.style.backgroundColor = combatant.Team.Value == Team.Friendly ? FriendlyPale : EnemyPale;
                    float size = SizeForKind(combatant.Kind);
                    blip.style.width = size;
                    blip.style.height = size;
                }
            }

            PruneDestroyedBlips();
        }

        // Where the turret camera looks, as a world yaw (0 = +Z), to orient the local ship's cone.
        private float CameraYaw()
        {
            if (mainCamera == null)
            {
                return 0f;
            }

            Vector3 forward = mainCamera.transform.forward;
            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        private VisualElement GetOrCreateBlip(Combatant combatant)
        {
            if (blips.TryGetValue(combatant, out VisualElement existing))
            {
                return existing;
            }

            // A combatant's Kind never changes, so the element type stays valid across reuse:
            // ships get a facing boat marker, everything else a plain dot.
            VisualElement blip;
            if (combatant.Kind == CombatantKind.Ship)
            {
                blip = new MinimapShipMarker();
                // Cache the agent once; its replicated colour may not have arrived yet on a client, so
                // the marker colour is (re)read each frame in UpdateMinimap rather than frozen here.
                shipAgents[combatant] = combatant.GetComponent<ShipAgent>();
            }
            else
            {
                blip = new VisualElement { pickingMode = PickingMode.Ignore };
                blip.AddToClassList("minimap__blip");
            }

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

                shipAgents.Remove(staleBlips[i]);
            }
        }

        private static float SizeForKind(CombatantKind kind)
        {
            switch (kind)
            {
                case CombatantKind.Structure:
                    return 11f; // outpost
                case CombatantKind.Turret:
                    return 7f;
                default:
                    return 5f; // creep
            }
        }

        // A paler tint of a team colour for non-ship blips: same hue, lightened toward white.
        private static Color Pale(Color color)
        {
            return Color.Lerp(color, Color.white, 0.45f);
        }

        // A ship's true minimap colour: its own per-player palette colour, so allies are distinguishable.
        // Reads the cached ShipAgent and the live replicated Team/colour each frame — those values can
        // land a frame or two after the blip is first created on a remote client.
        private Color ShipMarkerColor(Combatant combatant)
        {
            ShipAgent agent = shipAgents.TryGetValue(combatant, out ShipAgent cached) ? cached : null;
            return TeamColors.ColorFor(combatant.Team.Value, agent != null ? agent.ColorIndex : 0);
        }

        // The local player's team, so the banner and minimap read from their point of view rather than
        // assuming Friendly. The lobby roster is the stable source (it survives even if the ship is gone);
        // fall back to the owned ship's team.
        private Team LocalTeam()
        {
            SessionManager session = SessionManager.Instance;
            NetworkManager nm = NetworkManager.Singleton;
            if (session != null && nm != null)
            {
                ulong me = nm.LocalClientId;
                NetworkList<PlayerSlot> roster = session.Roster;
                for (int i = 0; i < roster.Count; i++)
                {
                    if (roster[i].ClientId == me)
                    {
                        return roster[i].Team;
                    }
                }
            }

            return localShipCombatant != null ? localShipCombatant.Team.Value : Team.Friendly;
        }

        private static ShipMovementController FindLocalShip()
        {
            // On the host every server-spawned AI ship is also "owned" by the local client, so ownership
            // alone isn't enough — the local player's ship is the owned one that isn't an AI seat.
            foreach (var ship in FindObjectsByType<ShipMovementController>(FindObjectsSortMode.None))
            {
                ShipAgent agent = ship.GetComponent<ShipAgent>();
                if (ship.IsOwner && (agent == null || !agent.IsAi))
                {
                    return ship;
                }
            }

            return null;
        }
    }
}
