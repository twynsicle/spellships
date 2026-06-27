using System.Collections.Generic;
using Spellships.Combat;
using Spellships.Networking;
using Spellships.Session;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spellships.UI
{
    /// <summary>
    /// Drives the post-match Results screen: the two teams stacked as tables of per-actor scores
    /// (enemy ships / creeps / towers destroyed, plus times died). Each team lists its ship rows — real
    /// players (joined to the roster for name + colour) and AI fill ships (named "[AI] {colour}") —
    /// ranked by enemy ships killed (ties broken by towers then creeps), then the team's aggregate
    /// creeps/towers rows and a totals row. The local player's row is highlighted. A winner title sits
    /// on top and a host-only Replay button bottom-right. Reads the replicated
    /// <see cref="SessionManager.Scores"/> + <see cref="SessionManager.Roster"/>; Replay goes through
    /// the server RPC. Lazily acquires the persistent session like <see cref="LobbyController"/>.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class ResultsController : MonoBehaviour
    {
        private UIDocument document;
        private SessionManager session;

        private Label title;
        private VisualElement blueRows;
        private VisualElement redRows;
        private Button replayButton;

        private bool initialized;

        // Reused each rebuild so sorting the ship rows doesn't allocate a list per team per change.
        private readonly List<ScoreEntry> shipScratch = new List<ScoreEntry>();

        private void Awake()
        {
            document = GetComponent<UIDocument>();
        }

        private void OnDisable()
        {
            if (session != null)
            {
                session.Scores.OnListChanged -= HandleScoresChanged;
                session.Roster.OnListChanged -= HandleRosterChanged;
            }

            session = null;
            initialized = false;
        }

        // The UI tree and the persistent session are both ready within a frame or two of the scene
        // load; poll until they are, then wire up once.
        private void Update()
        {
            if (!initialized && document.rootVisualElement != null && SessionManager.Instance != null)
            {
                TryInitialize();
            }
        }

        private void TryInitialize()
        {
            VisualElement root = document.rootVisualElement;
            title = root.Q<Label>("title");
            blueRows = root.Q<VisualElement>("blue-rows");
            redRows = root.Q<VisualElement>("red-rows");
            replayButton = root.Q<Button>("replay");

            if (title == null || blueRows == null || redRows == null || replayButton == null)
            {
                return; // UXML not fully built this frame; retry next frame
            }

            session = SessionManager.Instance;
            if (session == null)
            {
                Debug.LogError("ResultsController: SessionManager.Instance is null; disabling.", this);
                enabled = false;
                return;
            }

            replayButton.clicked += OnReplayClicked;
            session.Scores.OnListChanged += HandleScoresChanged;
            session.Roster.OnListChanged += HandleRosterChanged;

            initialized = true;
            Rebuild();
        }

        private void OnReplayClicked() => session.RequestReplayRpc();

        private void HandleScoresChanged(NetworkListEvent<ScoreEntry> change) => Rebuild();

        private void HandleRosterChanged(NetworkListEvent<PlayerSlot> change) => Rebuild();

        private void Rebuild()
        {
            if (!initialized)
            {
                return;
            }

            ulong localId = NetworkManager.Singleton != null
                ? NetworkManager.Singleton.LocalClientId
                : ulong.MaxValue;

            BuildTeam(Team.Friendly, blueRows, localId);
            BuildTeam(Team.Enemy, redRows, localId);

            Team won = session.MatchWinner;
            title.text = won == Team.Friendly ? "Blue Team Wins" : "Red Team Wins";
            title.style.color = TeamColors.ColorFor(won, 1);

            bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;
            replayButton.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Ship rows (real players + AI fill) ranked by enemy ships killed, then the team's creeps and
        // towers aggregate rows, then a totals row summing the whole team's output.
        private void BuildTeam(Team team, VisualElement container, ulong localId)
        {
            container.Clear();
            NetworkList<ScoreEntry> scores = session.Scores;

            shipScratch.Clear();
            ScoreEntry creeps = default;
            ScoreEntry towers = default;
            bool hasCreeps = false;
            bool hasTowers = false;

            for (int i = 0; i < scores.Count; i++)
            {
                ScoreEntry entry = scores[i];
                if (entry.Team != team)
                {
                    continue;
                }

                switch (entry.Actor)
                {
                    case ScoreActor.Player:
                    case ScoreActor.AiShip:
                        shipScratch.Add(entry);
                        break;
                    case ScoreActor.Creeps:
                        creeps = entry;
                        hasCreeps = true;
                        break;
                    case ScoreActor.Towers:
                        towers = entry;
                        hasTowers = true;
                        break;
                }
            }

            shipScratch.Sort((a, b) =>
                ScoreTally.CompareShipRank(a.Players, a.Towers, a.Creeps, b.Players, b.Towers, b.Creeps));

            int tp = 0, tc = 0, tt = 0, td = 0;
            foreach (ScoreEntry entry in shipScratch)
            {
                bool isLocal = entry.Actor == ScoreActor.Player && entry.ClientId == localId;
                container.Add(ShipRow(entry, isLocal));
                tp += entry.Players;
                tc += entry.Creeps;
                tt += entry.Towers;
                td += entry.Deaths;
            }

            if (hasCreeps)
            {
                container.Add(AutoRow("Creeps", creeps));
                tp += creeps.Players;
                tc += creeps.Creeps;
                tt += creeps.Towers;
            }

            if (hasTowers)
            {
                container.Add(AutoRow("Towers", towers));
                tp += towers.Players;
                tc += towers.Creeps;
                tt += towers.Towers;
            }

            container.Add(TotalRow(tp, tc, tt, td));
        }

        // A ship row: a real player (named from the roster) or an AI fill ship (named "[AI] {colour}").
        private VisualElement ShipRow(ScoreEntry score, bool isLocal)
        {
            VisualElement row = NewRow();

            string name;
            int colorIndex;
            if (score.Actor == ScoreActor.AiShip)
            {
                row.AddToClassList("score-row--ai");
                colorIndex = score.ColorIndex;
                name = "[AI] " + TeamColors.NameFor(score.Team, score.ColorIndex);
            }
            else if (TryFindSlot(score.ClientId, out PlayerSlot slot))
            {
                colorIndex = slot.ColorIndex;
                name = slot.DisplayName.ToString();
            }
            else
            {
                // A player who left mid-match: keep their row for completeness, named by their colour.
                colorIndex = score.ColorIndex;
                name = TeamColors.NameFor(score.Team, score.ColorIndex);
            }

            if (isLocal)
            {
                row.AddToClassList("score-row--you");
                name += "  (you)";
            }

            VisualElement swatch = new VisualElement();
            swatch.AddToClassList("col");
            swatch.AddToClassList("col--swatch");
            swatch.style.backgroundColor = TeamColors.ColorFor(score.Team, colorIndex);
            row.Add(swatch);

            row.Add(NameCol(name));
            AddStats(row, score.Players, score.Creeps, score.Towers, score.Deaths.ToString());
            return row;
        }

        // A team's aggregate creeps / towers line — kills only, so deaths read as a dash. No colour
        // swatch: that's reserved for ship rows, where it identifies a specific ship.
        private VisualElement AutoRow(string label, ScoreEntry score)
        {
            VisualElement row = NewRow();
            row.AddToClassList("score-row--auto");

            VisualElement spacer = new VisualElement();
            spacer.AddToClassList("col");
            spacer.AddToClassList("col--spacer");
            row.Add(spacer);

            row.Add(NameCol(label));
            AddStats(row, score.Players, score.Creeps, score.Towers, "-");
            return row;
        }

        private VisualElement TotalRow(int players, int creeps, int towers, int deaths)
        {
            VisualElement row = NewRow();
            row.AddToClassList("score-row--total");

            VisualElement spacer = new VisualElement();
            spacer.AddToClassList("col");
            spacer.AddToClassList("col--spacer");
            row.Add(spacer);

            row.Add(NameCol("Total"));
            AddStats(row, players, creeps, towers, deaths.ToString());
            return row;
        }

        private static VisualElement NewRow()
        {
            VisualElement row = new VisualElement();
            row.AddToClassList("score-row");
            return row;
        }

        private static Label NameCol(string text)
        {
            Label label = new Label(text);
            label.AddToClassList("col");
            label.AddToClassList("col--name");
            return label;
        }

        private static void AddStats(VisualElement row, int players, int creeps, int towers, string deaths)
        {
            row.Add(StatCol(players.ToString()));
            row.Add(StatCol(creeps.ToString()));
            row.Add(StatCol(towers.ToString()));
            row.Add(StatCol(deaths));
        }

        private static Label StatCol(string text)
        {
            Label label = new Label(text);
            label.AddToClassList("col");
            label.AddToClassList("col--stat");
            return label;
        }

        private bool TryFindSlot(ulong clientId, out PlayerSlot found)
        {
            NetworkList<PlayerSlot> roster = session.Roster;
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i].ClientId == clientId)
                {
                    found = roster[i];
                    return true;
                }
            }

            found = default;
            return false;
        }
    }
}
