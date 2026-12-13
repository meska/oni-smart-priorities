using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using PeterHan.PLib.Options;
using UnityEngine;

namespace OniSmartPriorities
{
    [ConfigFile(IndentOutput: true, SharedConfigLocation: true)]
    [ModInfo("https://github.com/meska/oni-smart-priorities", "preview.png")]
    public sealed class SmartPrioritiesConfig : IOptions
    {
        [JsonProperty]
        public int MinimumPriority { get; set; } = 2;

        [JsonProperty]
        public int EqualLevelPriority { get; set; } = 3;

        [JsonProperty]
        public int MaximumPriority { get; set; } = 5;

        [JsonProperty]
        public int LifeSupportPriority { get; set; } = 4;

        [JsonProperty]
        public int TogglePriority { get; set; } = 5;

        [JsonProperty]
        public float RebalanceIntervalSeconds { get; set; } = 60f;

        [Option(
            "Auto-learn skills toward interests",
            "Automatically saves enough points for a complete route to an interest "
                + "skill, then learns the prerequisites and target only when the "
                + "result remains within the duplicant's available morale.",
            "Skill automation")]
        [JsonProperty]
        public bool AutoLearnInterestSkills { get; set; }

        [Option(
            "Speed up while everyone sleeps",
            "Switches the game to maximum speed while every duplicant is in a "
                + "sleep-only schedule block, and restores the previous speed when "
                + "anyone wakes up. It never triggers if somebody works at night, "
                + "during red alert, or while you are paused or choose a speed yourself.",
            "Time")]
        [JsonProperty]
        public bool SpeedUpWhenAllSleep { get; set; }

        [Option(
            "Dig out entombed buildings",
            "Automatically marks for digging the natural solid cells that cover buildings "
                + "reported as buried in the Burials diagnostic. It never touches constructed tiles.",
            "Digging")]
        [JsonProperty]
        public bool DigEntombedBuildings { get; set; }

        public static SmartPrioritiesConfig Load(string modPath)
        {
            try
            {
                MigrateLegacyConfig(modPath);
                var config = POptions.ReadSettings<SmartPrioritiesConfig>();

                if (config == null || !config.IsValid())
                {
                    Debug.LogWarning(
                        "[Smart Priorities] Missing or invalid options; using defaults.");
                    return new SmartPrioritiesConfig();
                }

                return config;
            }
            catch (Exception exception)
            {
                // JSON storto? Meio i default che blocar tuti i lavori.
                Debug.LogWarning(
                    $"[Smart Priorities] Cannot read config.json; using defaults. {exception.Message}");
                return new SmartPrioritiesConfig();
            }
        }

        public void OnOptionsChanged()
        {
            if (!IsValid())
            {
                Debug.LogWarning(
                    "[Smart Priorities] Invalid options; restoring defaults.");
                var defaults = new SmartPrioritiesConfig();
                POptions.WriteSettings(defaults);
                SmartPrioritiesController.Configure(defaults);
                SmartPrioritiesController.RequestRebalance();
                return;
            }

            // El toggle novo entra in funzione subito, senza reiniciar ONI.
            SmartPrioritiesController.Configure(this);
            SmartPrioritiesController.RequestRebalance();
        }

        public IEnumerable<IOptionsEntry> CreateOptions()
        {
            return null;
        }

        public bool IsValid()
        {
            return MinimumPriority >= 1
                && MinimumPriority < EqualLevelPriority
                && EqualLevelPriority < MaximumPriority
                && MaximumPriority <= 5
                && LifeSupportPriority >= 1
                && LifeSupportPriority <= 5
                && TogglePriority >= 1
                && TogglePriority <= 5
                && RebalanceIntervalSeconds >= 5f
                && RebalanceIntervalSeconds <= 600f;
        }

        private static void MigrateLegacyConfig(string modPath)
        {
            var sharedPath = POptions.GetConfigFilePath(typeof(SmartPrioritiesConfig));
            var legacyPath = Path.Combine(modPath, "config.json");
            if (File.Exists(sharedPath) || !File.Exists(legacyPath))
            {
                return;
            }

            var legacy = JsonConvert.DeserializeObject<SmartPrioritiesConfig>(
                File.ReadAllText(legacyPath));
            if (legacy != null && legacy.IsValid())
            {
                // Copia una volta sola: Local e Workshop dopo usa i stessi valori.
                POptions.WriteSettings(legacy);
            }
        }
    }
}
