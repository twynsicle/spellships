using UnityEngine;

namespace Spellships.UI
{
    /// <summary>
    /// Remembers the local player's lobby choices (name, team, colour) across app restarts via
    /// PlayerPrefs. These are only the *preferred* values the client sends when it enters the lobby;
    /// the server still validates them and resolves colour uniqueness, so the stored colour may not be
    /// the one actually granted. Unset values use sentinel defaults (empty name, -1 team/colour).
    /// </summary>
    public static class LocalPlayerPrefs
    {
        private const string NameKey = "spellships.name";
        private const string TeamKey = "spellships.team";
        private const string ColorKey = "spellships.colorIndex";

        public static bool HasName => PlayerPrefs.HasKey(NameKey);

        public static string Name
        {
            get => PlayerPrefs.GetString(NameKey, string.Empty);
            set => PlayerPrefs.SetString(NameKey, value);
        }

        /// <summary>Preferred team as the <c>Team</c> enum's int value, or -1 if unset.</summary>
        public static int Team
        {
            get => PlayerPrefs.GetInt(TeamKey, -1);
            set => PlayerPrefs.SetInt(TeamKey, value);
        }

        /// <summary>Preferred colour index, or -1 if unset.</summary>
        public static int ColorIndex
        {
            get => PlayerPrefs.GetInt(ColorKey, -1);
            set => PlayerPrefs.SetInt(ColorKey, value);
        }
    }
}
