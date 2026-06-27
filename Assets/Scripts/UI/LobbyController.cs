using Spellships.Combat;
using Spellships.Networking;
using Spellships.Session;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spellships.UI
{
    /// <summary>
    /// Drives the lobby screen: shows the replicated roster as two team columns and lets the local
    /// player set their name, team, and a colour that's unique within the team (taken swatches grey
    /// out). The host gets a Start button. All changes go through <see cref="SessionManager"/> server
    /// RPCs; the UI only ever reads the roster and rebuilds on change. Choices are mirrored to
    /// <see cref="LocalPlayerPrefs"/> so they survive an app restart.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class LobbyController : MonoBehaviour
    {
        private UIDocument document;
        private SessionManager session;

        private TextField nameField;
        private Button joinBlue;
        private Button joinRed;
        private Button readyButton;
        private Button startButton;
        private VisualElement swatches;
        private VisualElement blueList;
        private VisualElement redList;
        private readonly Button[] swatchButtons = new Button[TeamColors.PaletteSize];

        private bool initialized;
        private bool prefsSent;

        private void Awake()
        {
            document = GetComponent<UIDocument>();
        }

        private void OnDisable()
        {
            if (session != null)
            {
                session.Roster.OnListChanged -= HandleRosterChanged;
            }

            session = null;
            initialized = false;
            prefsSent = false;
        }

        // The lobby UI and the persistent SessionManager are both ready within a frame or two of the
        // scene load; poll until they are, then wire up once.
        private void Update()
        {
            if (initialized || document.rootVisualElement == null || SessionManager.Instance == null)
            {
                return;
            }

            TryInitialize();
        }

        private void TryInitialize()
        {
            VisualElement root = document.rootVisualElement;
            nameField = root.Q<TextField>("name-field");
            joinBlue = root.Q<Button>("join-blue");
            joinRed = root.Q<Button>("join-red");
            readyButton = root.Q<Button>("ready");
            startButton = root.Q<Button>("start");
            swatches = root.Q<VisualElement>("swatches");
            blueList = root.Q<VisualElement>("blue-list");
            redList = root.Q<VisualElement>("red-list");

            if (nameField == null || joinBlue == null || joinRed == null || readyButton == null
                || startButton == null || swatches == null || blueList == null || redList == null)
            {
                // UXML not fully built this frame; retry next frame.
                return;
            }

            session = SessionManager.Instance;
            if (session == null)
            {
                Debug.LogError("LobbyController: SessionManager.Instance is null; disabling.", this);
                enabled = false;
                return;
            }

            BuildSwatches();
            nameField.RegisterCallback<FocusOutEvent>(_ => SubmitName(nameField.value));
            joinBlue.clicked += () => RequestTeam(Team.Friendly);
            joinRed.clicked += () => RequestTeam(Team.Enemy);
            readyButton.clicked += ToggleReady;
            startButton.clicked += () => session.StartGameRpc();

            session.Roster.OnListChanged += HandleRosterChanged;

            initialized = true;
            Rebuild();
        }

        private void BuildSwatches()
        {
            swatches.Clear();
            for (int i = 0; i < swatchButtons.Length; i++)
            {
                int index = i;
                Button button = new Button(() => RequestColor(index));
                button.AddToClassList("swatch");
                swatchButtons[i] = button;
                swatches.Add(button);
            }
        }

        private void HandleRosterChanged(NetworkListEvent<PlayerSlot> change) => Rebuild();

        private void Rebuild()
        {
            if (!initialized)
            {
                return;
            }

            blueList.Clear();
            redList.Clear();

            bool haveMine = TryGetMySlot(out PlayerSlot mine);
            NetworkList<PlayerSlot> roster = session.Roster;
            int friendlyCount = 0;
            int enemyCount = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                PlayerSlot slot = roster[i];
                if (slot.Team == Team.Friendly)
                {
                    friendlyCount++;
                }
                else
                {
                    enemyCount++;
                }

                VisualElement row = MakeRow(slot);
                (slot.Team == Team.Friendly ? blueList : redList).Add(row);
            }

            Team myTeam = haveMine ? mine.Team : Team.Friendly;
            for (int i = 0; i < swatchButtons.Length; i++)
            {
                Button button = swatchButtons[i];
                button.style.backgroundColor = TeamColors.ColorFor(myTeam, i);
                bool takenByOther = IsColorTakenByOther(myTeam, i, mine.ClientId, haveMine);
                button.SetEnabled(!takenByOther);
                button.EnableInClassList("swatch--taken", takenByOther);
                button.EnableInClassList("swatch--selected", haveMine && mine.ColorIndex == i);
            }

            // Grey out a team you can't join because it's already full (one player per colour).
            joinBlue.SetEnabled(RosterMath.TeamHasRoom(friendlyCount, TeamColors.PaletteSize));
            joinRed.SetEnabled(RosterMath.TeamHasRoom(enemyCount, TeamColors.PaletteSize));

            // Don't overwrite the field while the player is typing in it.
            bool typing = nameField.focusController != null
                && nameField.focusController.focusedElement == nameField;
            if (haveMine && !typing)
            {
                nameField.SetValueWithoutNotify(mine.DisplayName.ToString());
            }

            readyButton.text = haveMine && mine.IsReady ? "Unready" : "Ready";
            bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;
            startButton.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;

            if (!prefsSent && haveMine)
            {
                prefsSent = true;
                SendPersistedPrefs();
            }
        }

        private VisualElement MakeRow(PlayerSlot slot)
        {
            VisualElement row = new VisualElement();
            row.AddToClassList("roster-row");

            VisualElement swatch = new VisualElement();
            swatch.AddToClassList("roster-row__swatch");
            swatch.style.backgroundColor = TeamColors.ColorFor(slot.Team, slot.ColorIndex);
            row.Add(swatch);

            Label name = new Label(slot.DisplayName.ToString());
            name.AddToClassList("roster-row__name");
            row.Add(name);

            if (slot.IsReady)
            {
                Label ready = new Label("READY");
                ready.AddToClassList("roster-row__ready");
                row.Add(ready);
            }

            return row;
        }

        // --- Requests to the server ---

        private void RequestTeam(Team team)
        {
            LocalPlayerPrefs.Team = (int)team;
            session.RequestTeamRpc(team);
        }

        private void RequestColor(int index)
        {
            LocalPlayerPrefs.ColorIndex = index;
            session.RequestColorRpc(index);
        }

        private void ToggleReady()
        {
            if (TryGetMySlot(out PlayerSlot mine))
            {
                session.RequestReadyRpc(!mine.IsReady);
            }
        }

        private void SubmitName(string raw)
        {
            string value = PlayerName.Sanitize(raw);
            if (string.IsNullOrEmpty(value))
            {
                // Blank isn't a valid name; restore the field to the current one and don't send.
                if (TryGetMySlot(out PlayerSlot mine))
                {
                    nameField.SetValueWithoutNotify(mine.DisplayName.ToString());
                }

                return;
            }

            LocalPlayerPrefs.Name = value;
            session.RequestNameRpc(value);
        }

        private void SendPersistedPrefs()
        {
            if (LocalPlayerPrefs.Team >= 0)
            {
                session.RequestTeamRpc((Team)LocalPlayerPrefs.Team);
            }

            if (LocalPlayerPrefs.ColorIndex >= 0)
            {
                session.RequestColorRpc(LocalPlayerPrefs.ColorIndex);
            }

            if (LocalPlayerPrefs.HasName && !string.IsNullOrEmpty(LocalPlayerPrefs.Name))
            {
                SubmitName(LocalPlayerPrefs.Name);
            }
        }

        // --- Roster reads ---

        private bool TryGetMySlot(out PlayerSlot result)
        {
            ulong me = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : ulong.MaxValue;
            NetworkList<PlayerSlot> roster = session.Roster;
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i].ClientId == me)
                {
                    result = roster[i];
                    return true;
                }
            }

            result = default;
            return false;
        }

        private bool IsColorTakenByOther(Team team, int colorIndex, ulong myClientId, bool haveMine)
        {
            NetworkList<PlayerSlot> roster = session.Roster;
            for (int i = 0; i < roster.Count; i++)
            {
                PlayerSlot slot = roster[i];
                bool isMe = haveMine && slot.ClientId == myClientId;
                if (slot.Team == team && slot.ColorIndex == colorIndex && !isMe)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
