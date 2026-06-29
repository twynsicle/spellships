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
    /// Draws the overhead widgets (nameplate + health bar) above every live combatant except the
    /// local player, as a screen-space UI Toolkit overlay layered into the HUD panel. Mirrors the
    /// minimap's loop in <see cref="HudController"/>: hide all, walk
    /// <see cref="MatchController.Combatants"/>, project each world point to the screen, pool one
    /// <see cref="OverheadWidget"/> per combatant, and prune destroyed ones.
    ///
    /// Per entity: other players' ships always show a **nameplate** in that player's palette colour
    /// (independent of health — a full-health enemy still shows their name); the **health bar** shows
    /// only when damaged (hidden at full and pre-spawn), tinted by allegiance relative to the local
    /// player, with tick segments and a lagging ghost trail; outposts add a numeric readout. The
    /// **local player's** own health is shown in the HUD (<see cref="HudController"/>), not here.
    /// Presentation only — it reads the already-replicated <see cref="Health.Current"/>.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class WorldHealthBarsController : MonoBehaviour
    {
        [Tooltip("Sizing, colours, tick density, ghost timing, and fade range for the overhead widgets.")]
        [SerializeField] private OverheadWidgetConfig config;

        private UIDocument document;
        private VisualElement overlay;
        private Camera mainCamera;

        private readonly Dictionary<Combatant, OverheadWidget> widgets = new Dictionary<Combatant, OverheadWidget>();
        // GetComponent once per ship, like the minimap: the per-frame loop reads the cached agent
        // (AI flag + colour index) without a per-frame GetComponent.
        private readonly Dictionary<Combatant, ShipAgent> shipAgents = new Dictionary<Combatant, ShipAgent>();
        // Resolved player names by combatant; the roster may arrive a frame or two late on a client,
        // so cache only once a non-empty name is found.
        private readonly Dictionary<Combatant, string> shipNames = new Dictionary<Combatant, string>();
        // Local-space offset of each entity's visual centre from its transform pivot, computed once.
        private readonly Dictionary<Combatant, Vector3> visualOffsets = new Dictionary<Combatant, Vector3>();
        private readonly List<Combatant> stale = new List<Combatant>();

        private Combatant localShipCombatant;

        private void Awake()
        {
            document = GetComponent<UIDocument>();
        }

        private void OnEnable()
        {
            // Fail loud once if the config is unassigned rather than NRE'ing every frame.
            RequireReference.Missing(this, config);
        }

        private void Update()
        {
            if (config == null || !EnsureOverlay())
            {
                return;
            }

            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            if (mainCamera == null)
            {
                return;
            }

            AcquireLocalShip();
            Team localTeam = LocalTeam();
            float dt = Time.deltaTime;
            float screenW = Screen.width;
            float screenH = Screen.height;

            foreach (KeyValuePair<Combatant, OverheadWidget> entry in widgets)
            {
                entry.Value.style.display = DisplayStyle.None;
            }

            IReadOnlyList<Combatant> combatants = MatchController.Combatants;
            for (int i = 0; i < combatants.Count; i++)
            {
                Combatant combatant = combatants[i];
                if (combatant == null || combatant == localShipCombatant)
                {
                    continue;
                }

                Health health = combatant.Health;
                if (health == null)
                {
                    continue;
                }

                ShipAgent agent = AgentFor(combatant);
                bool isShip = combatant.Kind == CombatantKind.Ship;

                float current = health.Current.Value;
                float max = health.Max;
                // Important structures (outposts/towers) stay visible even at full; everything else hides
                // at full to cut clutter. All hide once dead/before their health has synced.
                bool showHealth = config.AlwaysShowsHealth(combatant.Kind)
                    ? current > 0f && max > 0f
                    : !HealthBarMath.ShouldHide(current, max);

                // A widget is only worth showing if it carries a name (ships) and/or a bar this frame.
                if (!isShip && !showHealth)
                {
                    continue;
                }

                // Anchor over the entity's visual centre — its transform pivot can sit well off-centre
                // (the ship's is ~1.2m toward the stern), which would skew the widget to one side.
                Vector3 offset = VisualOffsetFor(combatant);
                Transform t = combatant.transform;
                Vector3 anchor = t.TransformPoint(new Vector3(offset.x, 0f, offset.z));
                anchor.y = t.position.y + config.HeightFor(combatant.Kind);
                Vector3 screenPoint = mainCamera.WorldToScreenPoint(anchor);
                if (!WorldOverlayProjection.IsVisible(screenPoint, screenW, screenH, config.screenMargin))
                {
                    continue;
                }

                OverheadWidget widget = GetOrCreateWidget(combatant);
                widget.style.display = DisplayStyle.Flex;
                widget.ApplyLayout(config);

                // WorldToScreenPoint is bottom-left origin (y up); the UI Toolkit panel is top-left
                // origin (y down). ScreenToPanel handles panel scaling but NOT this flip, so flip Y
                // into top-left screen space before mapping — otherwise widgets sit mirrored vertically.
                Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(overlay.panel, new Vector2(screenPoint.x, screenH - screenPoint.y));
                widget.style.left = panelPos.x;
                widget.style.top = panelPos.y;

                float distance = screenPoint.z;
                widget.style.opacity = WorldOverlayProjection.DistanceAlpha(distance, config.fadeStartDistance, config.fadeEndDistance);
                float scale = WorldOverlayProjection.DistanceScale(distance, config.fadeStartDistance, config.fadeEndDistance, config.nearScale, config.farScale);
                widget.style.scale = new Scale(new Vector3(scale, scale, 1f));

                UpdateName(combatant, widget, agent);
                UpdateHealth(combatant, widget, localTeam, current, max, showHealth, dt);
            }

            PruneDestroyed();
        }

        private bool EnsureOverlay()
        {
            if (overlay != null)
            {
                return true;
            }

            VisualElement root = document.rootVisualElement;
            if (root == null)
            {
                return false;
            }

            overlay = root.Q<VisualElement>("world-overlay");
            return overlay != null;
        }

        private OverheadWidget GetOrCreateWidget(Combatant combatant)
        {
            if (widgets.TryGetValue(combatant, out OverheadWidget existing))
            {
                return existing;
            }

            OverheadWidget widget = new OverheadWidget();
            overlay.Add(widget);
            widgets[combatant] = widget;
            return widget;
        }

        private ShipAgent AgentFor(Combatant combatant)
        {
            if (combatant.Kind != CombatantKind.Ship)
            {
                return null;
            }

            if (shipAgents.TryGetValue(combatant, out ShipAgent cached))
            {
                return cached;
            }

            ShipAgent agent = combatant.GetComponent<ShipAgent>();
            shipAgents[combatant] = agent;
            return agent;
        }

        // Local-space offset of the entity's visual centre from its transform pivot, computed once
        // (renderers can sit well off the pivot — the ship hull is centred ~1.2m forward of it). Cached
        // so the per-frame loop just transforms it back to world space.
        private Vector3 VisualOffsetFor(Combatant combatant)
        {
            if (visualOffsets.TryGetValue(combatant, out Vector3 cached))
            {
                return cached;
            }

            Vector3 offset = Vector3.zero;
            Renderer[] renderers = combatant.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }

                offset = combatant.transform.InverseTransformPoint(bounds.center);
            }

            visualOffsets[combatant] = offset;
            return offset;
        }

        // Ships show a nameplate in the player's palette colour: real players by name, AI fill labelled
        // by colour (e.g. "[AI] Orange"). Non-ships have no name. Resolved once and cached.
        private void UpdateName(Combatant combatant, OverheadWidget widget, ShipAgent agent)
        {
            if (combatant.Kind != CombatantKind.Ship)
            {
                widget.HideName();
                return;
            }

            string name = ResolveName(combatant, agent);
            if (string.IsNullOrEmpty(name))
            {
                widget.HideName();
                return;
            }

            int colorIndex = agent != null ? agent.ColorIndex : 0;
            widget.SetName(name, TeamColors.ColorFor(combatant.Team.Value, colorIndex));
        }

        private void UpdateHealth(Combatant combatant, OverheadWidget widget, Team localTeam,
            float current, float max, bool showHealth, float dt)
        {
            if (!showHealth)
            {
                widget.HideHealth();
                return;
            }

            float fraction = HealthBarMath.Fraction(current, max);
            bool ally = combatant.Team.Value == localTeam;
            widget.ShowHealth(
                ally ? config.allyFill : config.enemyFill, config.emptyColor, config.ghostColor,
                config.tickColor, config.borderColor,
                HealthBarMath.SegmentCount(max, config.hpPerSegment, config.maxSegments),
                fraction, dt, config.ghostHoldSeconds, config.ghostEaseSpeed);

            if (config.ShowsNumber(combatant.Kind))
            {
                widget.SetNumber(Mathf.CeilToInt(current));
            }
            else
            {
                widget.HideNumber();
            }
        }

        // Resolved once and cached: AI fill from its colour, real players from the roster (which may
        // sync a frame or two late on a client, so cache only once a non-empty name is found).
        private string ResolveName(Combatant combatant, ShipAgent agent)
        {
            if (shipNames.TryGetValue(combatant, out string cached) && !string.IsNullOrEmpty(cached))
            {
                return cached;
            }

            string name = agent != null && agent.IsAi
                ? TeamColors.AiName(combatant.Team.Value, agent.ColorIndex)
                : LookupRosterName(combatant);

            if (!string.IsNullOrEmpty(name))
            {
                shipNames[combatant] = name;
            }

            return name;
        }

        private string LookupRosterName(Combatant combatant)
        {
            SessionManager session = SessionManager.Instance;
            if (session == null)
            {
                return null;
            }

            NetworkList<PlayerSlot> roster = session.Roster;
            ulong owner = combatant.OwnerClientId;
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i].ClientId == owner)
                {
                    return roster[i].DisplayName.ToString();
                }
            }

            return null;
        }

        private void PruneDestroyed()
        {
            stale.Clear();
            foreach (KeyValuePair<Combatant, OverheadWidget> entry in widgets)
            {
                if (entry.Key == null)
                {
                    stale.Add(entry.Key);
                }
            }

            for (int i = 0; i < stale.Count; i++)
            {
                if (widgets.TryGetValue(stale[i], out OverheadWidget widget))
                {
                    widget.RemoveFromHierarchy();
                    widgets.Remove(stale[i]);
                }

                shipAgents.Remove(stale[i]);
                shipNames.Remove(stale[i]);
                visualOffsets.Remove(stale[i]);
            }
        }

        private void AcquireLocalShip()
        {
            if (localShipCombatant != null)
            {
                return;
            }

            // On the host every server-spawned AI ship is also "owned" locally, so ownership alone
            // isn't enough — the local player's ship is the owned one that isn't an AI seat.
            foreach (ShipMovementController ship in FindObjectsByType<ShipMovementController>(FindObjectsSortMode.None))
            {
                ShipAgent agent = ship.GetComponent<ShipAgent>();
                if (ship.IsOwner && (agent == null || !agent.IsAi))
                {
                    localShipCombatant = ship.GetComponent<Combatant>();
                    return;
                }
            }
        }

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
    }
}
