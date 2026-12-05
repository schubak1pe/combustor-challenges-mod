using System;
using System.IO;
using System.Text;
using MelonLoader.Utils;
using Newtonsoft.Json;

namespace CombustorChallenges
{
    /// <summary>Device-bound player identity and token, stored next to the game.</summary>
    public sealed class PlayerIdentity
    {
        [JsonProperty("install_id")] public string InstallId = "";
        [JsonProperty("display_name")] public string DisplayName = "";
        [JsonProperty("token")] public string Token = "";

        private static string FilePath
        {
            get
            {
                return Path.Combine(
                    MelonEnvironment.GameRootDirectory,
                    "UserData",
                    "CombustorChallenges",
                    "player.json");
            }
        }

        public static PlayerIdentity LoadOrCreate()
        {
            PlayerIdentity identity = null;
            try
            {
                if (File.Exists(FilePath))
                {
                    identity = JsonConvert.DeserializeObject<PlayerIdentity>(File.ReadAllText(FilePath));
                }
            }
            catch (Exception ex)
            {
                Log.Warn("could not read player.json: " + ex.Message);
            }

            if (identity == null)
            {
                identity = new PlayerIdentity();
            }
            if (string.IsNullOrEmpty(identity.InstallId))
            {
                identity.InstallId = "install-" + Guid.NewGuid().ToString("N");
            }
            if (string.IsNullOrEmpty(identity.DisplayName))
            {
                identity.DisplayName = ModConfig.PlayerName;
            }
            identity.Save();
            return identity;
        }

        public void Save()
        {
            try
            {
                string directory = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                File.WriteAllText(
                    FilePath,
                    JsonConvert.SerializeObject(this, Formatting.Indented),
                    new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Log.Warn("could not save player.json: " + ex.Message);
            }
        }

        public void ClearToken()
        {
            Token = "";
            Save();
        }
    }
}
