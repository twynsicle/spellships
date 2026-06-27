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
    /// (players / creeps / towers destroyed), each with player rows joined to the roster for name +
    /// colour, the team's aggregate creeps/towers rows, and a totals row. The local player's row is
    /// highlighted. A winner title sits on top and a host-only Replay button bottom-right. Reads the
    /// replicated <see cref="SessionManager.Scores"/> + <see cref="SessionManager.Roster"/> and goes
    /// back to the lobby through the server RPC. Lazily acquires the persistent session like
    /// <see cref="LobbyController"/>.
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

        // Player rows first (joined to the roster for name + colour), then the team's creeps and towers
        // aggregate rows, then a totals row summing the whole team's output.
        private void BuildTeam(Team team, VisualElement container, ulong localId)
        {
            container.Clear();
            NetworkList<ScoreEntry> scores = session.Scores;

            int tp = 0, tc = 0, tt = 0;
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
                        if (TryFindSlot(entry.ClientId, out PlayerSlot slot))
                        {
                            container.Add(PlayerRow(slot, entry, entry.ClientId == localId));
                            tp += entry.Players;
                            tc += entry.Creeps;
                            tt += entry.Towers;
                        }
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

            if (hasCreeps)
            {
                container.Add(AutoRow("Creeps", team, creeps));
                tp += creeps.Players;
                tc += creeps.Creeps;
                tt += creeps.Towers;
            }

            if (hasTowers)
            {
                container.Add(AutoRow("Towers", team, towers));
                tp += towers.Players;
                tc += towers.Creeps;
                tt += towers.Towers;
            }

            container.Add(TotalRow(tp, tc, tt));
        }

        private VisualElement PlayerRow(PlayerSlot slot, ScoreEntry score, bool isLocal)
        {
            VisualElement row = NewRow();
            if (isLocal)
            {
                row.AddToClassList("score-row--you");
            }

            VisualElement swatch = new VisualElement();
            swatch.AddToClassList("col");
            swatch.AddToClassList("col--swatch");
            swatch.style.backgroundColor = TeamColors.ColorFor(slot.Team, slot.ColorIndex);
            row.Add(swatch);

            string name = slot.DisplayName.ToString();
            row.Add(NameCol(isLocal ? name + "  (you)" : name));
            AddStats(row, score.Players, score.Creeps, score.Towers);
            return row;
        }

        // A team's aggregate creeps / towers line.
        private VisualElement AutoRow(string label, Team team, ScoreEntry score)
        {
            VisualElement row = NewRow();
            row.AddToClassList("score-row--auto");

            VisualElement swatch = new VisualElement();
            swatch.AddToClassList("col");
            swatch.AddToClassList("col--swatch");
            swatch.style.backgroundColor = TeamColors.ColorFor(team, 1);
            row.Add(swatch);

            row.Add(NameCol(label));
            AddStats(row, score.Players, score.Creeps, score.Towers);
            return row;
        }

        private VisualElement TotalRow(int players, int creeps, int towers)
        {
            VisualElement row = NewRow();
            row.AddToClassList("score-row--total");

            VisualElement spacer = new VisualElement();
            spacer.AddToClassList("col");
            spacer.AddToClassList("col--spacer");
            row.Add(spacer);

            row.Add(NameCol("Total"));
            AddStats(row, players, creeps, towers);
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

        private static void AddStats(VisualElement row, int players, int creeps, int towers)
        {
            row.Add(StatCol(players));
            row.Add(StatCol(creeps));
            row.Add(StatCol(towers));
        }

        private static Label StatCol(int value)
        {
            Label label = new Label(value.ToString());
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
