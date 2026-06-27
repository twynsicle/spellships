using Spellships.Combat;
using Spellships.Networking;
using Spellships.Session;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spellships.UI
{
    /// <summary>
    /// Drives the post-match Results screen: per-team columns of player scores (players / creeps /
    /// towers destroyed) with team totals, a winner title, and a host-only Replay button back to the
    /// lobby. Reads the replicated <see cref="SessionManager.Scores"/> + <see cref="SessionManager.Roster"/>
    /// (AI seats aren't scored, so only real players show); Replay goes through the server RPC. Lazily
    /// acquires the persistent session like <see cref="LobbyController"/>.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class ResultsController : MonoBehaviour
    {
        private UIDocument document;
        private SessionManager session;

        private Label title;
        private Label blueTotal;
        private Label redTotal;
        private VisualElement blueList;
        private VisualElement redList;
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
            blueTotal = root.Q<Label>("blue-total");
            redTotal = root.Q<Label>("red-total");
            blueList = root.Q<VisualElement>("blue-list");
            redList = root.Q<VisualElement>("red-list");
            replayButton = root.Q<Button>("replay");

            if (title == null || blueTotal == null || redTotal == null || blueList == null
                || redList == null || replayButton == null)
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

        private void HandleScoresChanged(NetworkListEvent<PlayerScoreEntry> change) => Rebuild();

        private void HandleRosterChanged(NetworkListEvent<PlayerSlot> change) => Rebuild();

        private void Rebuild()
        {
            if (!initialized)
            {
                return;
            }

            blueList.Clear();
            redList.Clear();

            int bp = 0, bc = 0, bt = 0;
            int rp = 0, rc = 0, rt = 0;
            NetworkList<PlayerSlot> roster = session.Roster;
            for (int i = 0; i < roster.Count; i++)
            {
                PlayerSlot slot = roster[i];
                PlayerScoreEntry score = FindScore(slot.ClientId);
                if (slot.Team == Team.Friendly)
                {
                    blueList.Add(MakeRow(slot, score));
                    bp += score.Players;
                    bc += score.Creeps;
                    bt += score.Towers;
                }
                else
                {
                    redList.Add(MakeRow(slot, score));
                    rp += score.Players;
                    rc += score.Creeps;
                    rt += score.Towers;
                }
            }

            blueTotal.text = TotalText(bp, bc, bt);
            redTotal.text = TotalText(rp, rc, rt);

            Team won = session.MatchWinner;
            title.text = won == Team.Friendly ? "Blue Team Wins" : "Red Team Wins";
            title.style.color = TeamColors.ColorFor(won, 1);

            bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;
            replayButton.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private PlayerScoreEntry FindScore(ulong clientId)
        {
            NetworkList<PlayerScoreEntry> scores = session.Scores;
            for (int i = 0; i < scores.Count; i++)
            {
                if (scores[i].ClientId == clientId)
                {
                    return scores[i];
                }
            }

            return new PlayerScoreEntry { ClientId = clientId };
        }

        private VisualElement MakeRow(PlayerSlot slot, PlayerScoreEntry score)
        {
            VisualElement row = new VisualElement();
            row.AddToClassList("score-row");

            VisualElement swatch = new VisualElement();
            swatch.AddToClassList("score-row__swatch");
            swatch.style.backgroundColor = TeamColors.ColorFor(slot.Team, slot.ColorIndex);
            row.Add(swatch);

            Label name = new Label(slot.DisplayName.ToString());
            name.AddToClassList("score-row__name");
            row.Add(name);

            Label stats = new Label($"P {score.Players}   C {score.Creeps}   T {score.Towers}");
            stats.AddToClassList("score-row__stats");
            row.Add(stats);

            return row;
        }

        // Same P/C/T vocabulary as the per-player rows, so the column reads consistently.
        private static string TotalText(int players, int creeps, int towers)
        {
            return $"Total   P {players}   C {creeps}   T {towers}";
        }
    }
}
