using System;
using System.Collections.Generic;
using System.Globalization;
using MelonLoader;

namespace CombustorChallenges
{
    public static class ModConfig
    {
        private static MelonPreferences_Category _category;
        public static MelonPreferences_Entry<string> BackendUrl;
        public static MelonPreferences_Entry<string> DisplayName;
        public static MelonPreferences_Entry<int> PollSeconds;
        public static MelonPreferences_Entry<bool> UploadCatalog;
        public static MelonPreferences_Entry<bool> Verbose;
        public static MelonPreferences_Entry<string> ToggleKey;

        public static void Initialize()
        {
            _category = MelonPreferences.CreateCategory("CombustorChallenges", "Combustor Challenges");
            BackendUrl = _category.CreateEntry(
                "BackendUrl",
                "http://127.0.0.1:8000",
                description: "URL of the Combustor Challenges backend (no trailing slash).");
            DisplayName = _category.CreateEntry(
                "DisplayName",
                "",
                description: "Name shown to administrators. Empty uses the Windows user name.");
            PollSeconds = _category.CreateEntry(
                "PollSeconds",
                30,
                description: "How often the mod refreshes the active challenge (5-300).");
            UploadCatalog = _category.CreateEntry(
                "UploadCatalog",
                true,
                description: "Send the game catalog to the backend once per session.");
            Verbose = _category.CreateEntry(
                "Verbose",
                false,
                description: "Log HTTP and rule details.");
            ToggleKey = _category.CreateEntry(
                "ToggleKey",
                "F7",
                description: "Key that opens the challenges panel.");
        }

        public static string BaseUrl
        {
            get
            {
                string value = BackendUrl?.Value ?? "http://127.0.0.1:8000";
                return value.Trim().TrimEnd('/');
            }
        }

        public static string PlayerName
        {
            get
            {
                string value = DisplayName?.Value ?? "";
                if (string.IsNullOrWhiteSpace(value))
                {
                    value = Environment.UserName;
                }
                return value.Trim();
            }
        }

        public static int PollIntervalSeconds
        {
            get
            {
                int value = PollSeconds?.Value ?? 30;
                if (value < 5) value = 5;
                if (value > 300) value = 300;
                return value;
            }
        }

        public static UnityEngine.KeyCode Toggle
        {
            get
            {
                string raw = ToggleKey?.Value ?? "F7";
                if (Enum.TryParse(raw, true, out UnityEngine.KeyCode key))
                {
                    return key;
                }
                return UnityEngine.KeyCode.F7;
            }
        }

        public static string Describe()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "backend={0} player={1} poll={2}s",
                BaseUrl,
                PlayerName,
                PollIntervalSeconds);
        }
    }
}
