using UnityEngine;

namespace Invictus.Art.Campaign
{
    public static class CampaignCutsceneContext
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterTextFormatter()
        {
            CutscenePlaybackContext.RegisterTextFormatter(AddCampaignDataToText);
        }

        public const string PlayerNamePlayerPrefsKey = "PlayerName";
        public const string DefaultPlayerName = "Player";

        public static string PlayerName
        {
            get
            {
                string playerName = PlayerPrefs.GetString(PlayerNamePlayerPrefsKey, DefaultPlayerName);
                if (string.IsNullOrWhiteSpace(playerName))
                    return DefaultPlayerName;

                string trimmedPlayerName = playerName.Trim();
                return char.ToUpperInvariant(trimmedPlayerName[0]) + trimmedPlayerName.Substring(1);
            }
        }

        public static string AddCampaignDataToText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            string playerName = PlayerName;
            return text
                .Replace("[PlayerName]", playerName)
                .Replace("[playerName]", playerName)
                .Replace("[Player]", playerName)
                .Replace("[player]", playerName);
        }
    }
}
