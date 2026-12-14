using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Zindan.Core;

namespace Zindan.Data
{
    [Serializable]
    public sealed class SaveFileEnvelope
    {
        [JsonProperty("saveVersion")] public int SaveVersion { get; set; } = SaveManager.CurrentSaveVersion;
        [JsonProperty("savedAtUtc")] public string SavedAtUtc { get; set; } = string.Empty;
        [JsonProperty("state")] public GameState State { get; set; } = new GameState();
        [JsonProperty("clocks")] public List<ClockSnapshot> Clocks { get; set; } = new List<ClockSnapshot>();
        [JsonProperty("foresightPool")] public ForesightPoolSnapshot ForesightPool { get; set; } = new ForesightPoolSnapshot();
    }

    [Serializable]
    public sealed class HallOfFameEntry
    {
        [JsonProperty("heroName")] public string HeroName { get; set; } = string.Empty;
        [JsonProperty("classId")] public string ClassId { get; set; } = string.Empty;
        [JsonProperty("heroicTitle")] public string HeroicTitle { get; set; } = string.Empty;
        [JsonProperty("endingType")] public string EndingType { get; set; } = string.Empty;
        [JsonProperty("endingBadge")] public string EndingBadge { get; set; } = string.Empty;
        [JsonProperty("isVictory")] public bool IsVictory { get; set; }
        [JsonProperty("totalTurns")] public int TotalTurns { get; set; }
        [JsonProperty("scarsCount")] public int ScarsCount { get; set; }
        [JsonProperty("enemiesDefeated")] public int EnemiesDefeated { get; set; }
        [JsonProperty("finishedAtUtc")] public string FinishedAtUtc { get; set; } = string.Empty;
    }

    public sealed class SaveLoadResult
    {
        public bool LoadedFromDisk { get; set; }
        public bool WasMigrated { get; set; }
        public bool RecoveredFromCorruption { get; set; }
        public int SourceVersion { get; set; }
        public string RawJson { get; set; } = string.Empty;
        public SaveFileEnvelope Envelope { get; set; } = new SaveFileEnvelope();
    }

    /// <summary>
    /// Versioned, atomic JSON persistence manager for Zindan:
    /// - Serializes full GameState (Hero, RunStats, StoryFlags, Clues, Scars, Equipment, Reputation,
    ///   Active Region & Node) together with ClockManager and ForesightPool snapshots.
    /// - Writes atomically via a .tmp file before replacing the target file to prevent corruption.
    /// - Migrates legacy save versions via MigrateSave() without crashing on missing fields.
    /// - Stores completed campaigns separately in hall_of_fame.json.
    /// </summary>
    public sealed class SaveManager
    {
        public const int CurrentSaveVersion = 2;
        public const string SaveFileName = "zindan_save.json";
        public const string HallOfFameFileName = "hall_of_fame.json";
        public const int MaxHallOfFameEntries = 50;

        private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Include,
            MissingMemberHandling = MissingMemberHandling.Ignore
        };

        public string SaveDirectory { get; }
        public string SaveFilePath => Path.Combine(SaveDirectory, SaveFileName);
        public string TempSaveFilePath => SaveFilePath + ".tmp";
        public string CorruptBackupPath => Path.Combine(SaveDirectory, "zindan_save.corrupt.bak");
        public string HallOfFameFilePath => Path.Combine(SaveDirectory, HallOfFameFileName);

        public SaveManager(string saveDirectory)
        {
            if (string.IsNullOrWhiteSpace(saveDirectory))
                throw new ArgumentException("Save directory cannot be empty.", nameof(saveDirectory));
            SaveDirectory = saveDirectory;
        }

#if UNITY_5_3_OR_NEWER
        public static SaveManager CreateDefault()
        {
            return new SaveManager(UnityEngine.Application.persistentDataPath);
        }
#endif

        public string SaveGame(GameState state, ClockManager clocks, ForesightPool foresight)
        {
            var envelope = new SaveFileEnvelope
            {
                SaveVersion = CurrentSaveVersion,
                SavedAtUtc = DateTime.UtcNow.ToString("O"),
                State = state ?? new GameState(),
                Clocks = clocks != null ? clocks.ExportSnapshots() : new List<ClockSnapshot>(),
                ForesightPool = foresight != null ? foresight.ExportSnapshot() : new ForesightPoolSnapshot()
            };

            string json = JsonConvert.SerializeObject(envelope, SerializerSettings);
            WriteFileAtomically(SaveFilePath, json);
            return json;
        }

        public SaveLoadResult LoadGame()
        {
            if (!File.Exists(SaveFilePath))
            {
                return new SaveLoadResult
                {
                    LoadedFromDisk = false,
                    SourceVersion = CurrentSaveVersion,
                    Envelope = CreateFreshEnvelope()
                };
            }

            try
            {
                string rawJson = File.ReadAllText(SaveFilePath, Encoding.UTF8);
                return DeserializeAndMigrate(rawJson, loadedFromDisk: true);
            }
            catch
            {
                TryBackupCorruptFile(SaveFilePath, CorruptBackupPath);
                return new SaveLoadResult
                {
                    LoadedFromDisk = false,
                    RecoveredFromCorruption = true,
                    SourceVersion = 0,
                    Envelope = CreateFreshEnvelope()
                };
            }
        }

        /// <summary>
        /// Parses raw JSON (from local disk or Steam/Mobile Cloud) and runs MigrateSave() safely.
        /// Falls back to a fresh envelope on corrupt JSON without throwing.
        /// </summary>
        public SaveLoadResult DeserializeAndMigrate(string rawJson, bool loadedFromDisk = false)
        {
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                return new SaveLoadResult
                {
                    LoadedFromDisk = false,
                    RecoveredFromCorruption = loadedFromDisk,
                    Envelope = CreateFreshEnvelope()
                };
            }

            try
            {
                var rootObj = JObject.Parse(rawJson);
                bool hasSaveVersion = rootObj["saveVersion"] != null;
                bool hasStateWrapper = rootObj["state"] != null;
                bool looksLikeLegacyBareGameState = !hasSaveVersion && !hasStateWrapper &&
                    (rootObj["Hero"] != null || rootObj["hero"] != null ||
                     rootObj["CurrentLocationId"] != null || rootObj["currentLocationId"] != null);

                SaveFileEnvelope parsed;
                if (looksLikeLegacyBareGameState)
                {
                    var bareState = rootObj.ToObject<GameState>(JsonSerializer.Create(SerializerSettings));
                    parsed = new SaveFileEnvelope
                    {
                        SaveVersion = 0,
                        State = bareState ?? new GameState()
                    };
                }
                else
                {
                    parsed = rootObj.ToObject<SaveFileEnvelope>(JsonSerializer.Create(SerializerSettings));
                    if (parsed == null)
                    {
                        if (loadedFromDisk) TryBackupCorruptFile(SaveFilePath, CorruptBackupPath);
                        return new SaveLoadResult
                        {
                            LoadedFromDisk = false,
                            RecoveredFromCorruption = true,
                            Envelope = CreateFreshEnvelope()
                        };
                    }
                    if (!hasSaveVersion) parsed.SaveVersion = 0;
                }

                int sourceVersion = parsed.SaveVersion;
                var migrated = MigrateSave(parsed, out bool wasMigrated);

                return new SaveLoadResult
                {
                    LoadedFromDisk = loadedFromDisk,
                    WasMigrated = wasMigrated,
                    RecoveredFromCorruption = false,
                    SourceVersion = sourceVersion,
                    RawJson = rawJson,
                    Envelope = migrated
                };
            }
            catch
            {
                if (loadedFromDisk) TryBackupCorruptFile(SaveFilePath, CorruptBackupPath);
                return new SaveLoadResult
                {
                    LoadedFromDisk = false,
                    RecoveredFromCorruption = true,
                    Envelope = CreateFreshEnvelope()
                };
            }
        }

        public static SaveFileEnvelope MigrateSave(SaveFileEnvelope envelope, out bool wasMigrated)
        {
            wasMigrated = false;
            if (envelope == null)
            {
                wasMigrated = true;
                return CreateFreshEnvelope();
            }

            if (envelope.SaveVersion < CurrentSaveVersion)
            {
                wasMigrated = true;
            }

            if (envelope.State == null)
            {
                envelope.State = new GameState();
                wasMigrated = true;
            }

            var st = envelope.State;

            if (st.Hero == null)
            {
                st.Hero = new HeroState();
                wasMigrated = true;
            }
            if (string.IsNullOrWhiteSpace(st.Hero.Name)) st.Hero.Name = "Gezgin";
            if (string.IsNullOrWhiteSpace(st.Hero.RaceId)) st.Hero.RaceId = "human";
            if (st.Hero.MaxHp <= 0) st.Hero.MaxHp = 50;
            if (st.Hero.Hp < 0) st.Hero.Hp = 0;
            if (st.Hero.Hp > st.Hero.MaxHp) st.Hero.Hp = st.Hero.MaxHp;
            if (st.Hero.MaxMana <= 0) st.Hero.MaxMana = 24;
            if (st.Hero.Mana < 0) st.Hero.Mana = 0;
            if (st.Hero.Mana > st.Hero.MaxMana) st.Hero.Mana = st.Hero.MaxMana;
            if (st.Hero.Stats == null ||
                (st.Hero.Stats.Str == 0 && st.Hero.Stats.Dex == 0 && st.Hero.Stats.Con == 0 &&
                 st.Hero.Stats.Int == 0 && st.Hero.Stats.Wis == 0 && st.Hero.Stats.Cha == 0))
            {
                st.Hero.Stats = new StatBlock { Str = 14, Dex = 12, Con = 14, Int = 12, Wis = 12, Cha = 12 };
                wasMigrated = true;
            }
            if (string.IsNullOrWhiteSpace(st.Hero.EquippedWeaponId)) st.Hero.EquippedWeaponId = "steel_longsword";
            if (string.IsNullOrWhiteSpace(st.Hero.EquippedArmorId)) st.Hero.EquippedArmorId = "chainmail";
            if (st.Hero.InventoryItemIds == null) st.Hero.InventoryItemIds = new List<string>();
            if (st.Hero.Scars == null) st.Hero.Scars = new List<string>();

            if (string.IsNullOrWhiteSpace(st.CurrentNodeId)) st.CurrentNodeId = "tavern_intro";
            if (string.IsNullOrWhiteSpace(st.CurrentLocationId)) st.CurrentLocationId = "tavern";
            if (st.Flags == null) st.Flags = new List<string>();
            if (st.StoryFlags == null) st.StoryFlags = new List<string>();
            if (st.Clues == null) st.Clues = new List<string>();
            if (st.Reputation == null) st.Reputation = new FactionReputation();
            if (st.Combat == null) st.Combat = new CombatState();

            if (st.RunStats == null)
            {
                st.RunStats = new RunStats();
                wasMigrated = true;
            }
            if (st.RunStats.Rolls == null) st.RunStats.Rolls = new RunRollStats();
            if (st.RunStats.RegionsVisited == null || st.RunStats.RegionsVisited.Count == 0)
            {
                st.RunStats.RegionsVisited = new List<string> { st.CurrentLocationId };
            }

            if (envelope.Clocks == null)
            {
                envelope.Clocks = new List<ClockSnapshot>();
                wasMigrated = true;
            }

            if (envelope.ForesightPool == null)
            {
                envelope.ForesightPool = new ForesightPoolSnapshot();
                wasMigrated = true;
            }
            if (envelope.ForesightPool.TurnCounter < 1) envelope.ForesightPool.TurnCounter = 1;
            if (envelope.ForesightPool.Dice == null) envelope.ForesightPool.Dice = new List<ForesightDie>();
            foreach (var d in envelope.ForesightPool.Dice)
            {
                if (d == null) continue;
                d.Value = Math.Max(1, Math.Min(6, d.Value));
                d.LockTurnsRemaining = Math.Max(0, d.LockTurnsRemaining);
            }

            envelope.SaveVersion = CurrentSaveVersion;
            if (string.IsNullOrWhiteSpace(envelope.SavedAtUtc))
                envelope.SavedAtUtc = DateTime.UtcNow.ToString("O");

            return envelope;
        }

        public bool DeleteSave()
        {
            bool deleted = false;
            if (File.Exists(SaveFilePath))
            {
                File.Delete(SaveFilePath);
                deleted = true;
            }
            if (File.Exists(TempSaveFilePath))
            {
                File.Delete(TempSaveFilePath);
            }
            return deleted;
        }

        // ======================== HALL OF FAME (hall_of_fame.json) ========================

        public List<HallOfFameEntry> LoadHallOfFame()
        {
            if (!File.Exists(HallOfFameFilePath))
                return new List<HallOfFameEntry>();

            try
            {
                string json = File.ReadAllText(HallOfFameFilePath, Encoding.UTF8);
                return JsonConvert.DeserializeObject<List<HallOfFameEntry>>(json, SerializerSettings)
                    ?? new List<HallOfFameEntry>();
            }
            catch
            {
                return new List<HallOfFameEntry>();
            }
        }

        public List<HallOfFameEntry> RecordCompletedRun(GameState state, CampaignSummaryReport report)
        {
            var entries = LoadHallOfFame();
            var entry = new HallOfFameEntry
            {
                HeroName = state?.Hero?.Name ?? "Gezgin",
                ClassId = state?.Hero?.ClassId.ToString() ?? HeroClassId.Knight.ToString(),
                HeroicTitle = report?.HeroicTitle ?? "Küllerin Tanığı",
                EndingType = report != null ? report.EndingKind.ToString() : "Unknown",
                EndingBadge = report?.BadgeLabel ?? "SEFER TAMAMLANDI",
                IsVictory = report != null && report.IsVictory,
                TotalTurns = state?.RunStats?.TotalTurns ?? 0,
                ScarsCount = state?.Hero?.Scars?.Count ?? 0,
                EnemiesDefeated = state?.RunStats?.EnemiesDefeated ?? 0,
                FinishedAtUtc = DateTime.UtcNow.ToString("O")
            };

            entries.Insert(0, entry);
            if (entries.Count > MaxHallOfFameEntries)
            {
                entries.RemoveRange(MaxHallOfFameEntries, entries.Count - MaxHallOfFameEntries);
            }

            string json = JsonConvert.SerializeObject(entries, SerializerSettings);
            WriteFileAtomically(HallOfFameFilePath, json);
            return entries;
        }

        private static SaveFileEnvelope CreateFreshEnvelope()
        {
            return new SaveFileEnvelope
            {
                SaveVersion = CurrentSaveVersion,
                SavedAtUtc = DateTime.UtcNow.ToString("O"),
                State = new GameState(),
                Clocks = new List<ClockSnapshot>(),
                ForesightPool = new ForesightPoolSnapshot()
            };
        }

        /// <summary>
        /// Writes payload to a sibling .tmp file, flushes to disk, then replaces target atomically.
        /// </summary>
        private void WriteFileAtomically(string targetPath, string content)
        {
            if (!Directory.Exists(SaveDirectory))
                Directory.CreateDirectory(SaveDirectory);

            string tmpPath = targetPath + ".tmp";
            using (var fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var sw = new StreamWriter(fs, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                sw.Write(content);
                sw.Flush();
                fs.Flush(true);
            }

            if (File.Exists(targetPath))
            {
                try
                {
                    File.Replace(tmpPath, targetPath, null);
                }
                catch
                {
                    // Fallback on platforms where File.Replace is restricted
                    File.Delete(targetPath);
                    File.Move(tmpPath, targetPath);
                }
            }
            else
            {
                File.Move(tmpPath, targetPath);
            }
        }

        private static void TryBackupCorruptFile(string sourcePath, string backupPath)
        {
            try
            {
                if (File.Exists(sourcePath))
                {
                    File.Copy(sourcePath, backupPath, overwrite: true);
                }
            }
            catch
            {
                // Best-effort backup
            }
        }
    }
}
