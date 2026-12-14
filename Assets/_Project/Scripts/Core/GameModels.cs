using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace Zindan.Core
{
    public enum StatType
    {
        Str,
        Dex,
        Con,
        Int,
        Wis,
        Cha
    }

    public enum FactionId
    {
        Kingdom,
        Dwarves,
        Mages
    }

    public enum HeroClassId
    {
        Knight,
        Mage,
        Rogue,
        Bard,
        Custom
    }

    public enum EquipmentSlot
    {
        Weapon,
        Armor
    }

    [Serializable]
    public sealed class StatBlock
    {
        [JsonProperty("str")] public int Str { get; set; }
        [JsonProperty("dex")] public int Dex { get; set; }
        [JsonProperty("con")] public int Con { get; set; }
        [JsonProperty("int")] public int Int { get; set; }
        [JsonProperty("wis")] public int Wis { get; set; }
        [JsonProperty("cha")] public int Cha { get; set; }

        public int Get(StatType stat)
        {
            switch (stat)
            {
                case StatType.Str: return Str;
                case StatType.Dex: return Dex;
                case StatType.Con: return Con;
                case StatType.Int: return Int;
                case StatType.Wis: return Wis;
                case StatType.Cha: return Cha;
                default: return 10;
            }
        }

        public static int CalculateModifier(int statValue)
        {
            return (int)Math.Floor((statValue - 10) / 2.0);
        }
    }

    [Serializable]
    public sealed class FactionReputation
    {
        [JsonProperty("kingdom")] public int Kingdom { get; set; }
        [JsonProperty("dwarves")] public int Dwarves { get; set; }
        [JsonProperty("mages")] public int Mages { get; set; }

        public int Get(FactionId faction)
        {
            switch (faction)
            {
                case FactionId.Kingdom: return Kingdom;
                case FactionId.Dwarves: return Dwarves;
                case FactionId.Mages: return Mages;
                default: return 0;
            }
        }

        public void Add(FactionId faction, int delta)
        {
            switch (faction)
            {
                case FactionId.Kingdom: Kingdom += delta; break;
                case FactionId.Dwarves: Dwarves += delta; break;
                case FactionId.Mages: Mages += delta; break;
            }
        }
    }

    [Serializable]
    public sealed class DiceFormula
    {
        [JsonProperty("count")] public int Count { get; set; }
        [JsonProperty("sides")] public int Sides { get; set; }
    }

    // ======================== STORY DTOs (story.json) ========================
    [Serializable]
    public sealed class StoryDatabase
    {
        [JsonProperty("schemaVersion")] public string SchemaVersion { get; set; } = "1.0.0";
        [JsonProperty("startNodeId")] public string StartNodeId { get; set; } = "tavern_intro";
        [JsonProperty("hubNodeId")] public string HubNodeId { get; set; } = "tavern_hub";
        [JsonProperty("npcs")] public List<NpcData> Npcs { get; set; } = new List<NpcData>();
        [JsonProperty("storyFlags")] public List<StoryFlagMetadata> StoryFlags { get; set; } = new List<StoryFlagMetadata>();
        [JsonProperty("endings")] public List<StoryEndingMetadata> Endings { get; set; } = new List<StoryEndingMetadata>();
        [JsonProperty("nodes")] public List<StoryNodeData> Nodes { get; set; } = new List<StoryNodeData>();
    }

    [Serializable]
    public sealed class NpcData
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("name")] public string Name { get; set; } = string.Empty;
        [JsonProperty("role")] public string Role { get; set; } = string.Empty;
        [JsonProperty("factionId")] public string FactionId { get; set; } = string.Empty;
        [JsonProperty("locationId")] public string LocationId { get; set; } = string.Empty;
        [JsonProperty("goal")] public string Goal { get; set; } = string.Empty;
        [JsonProperty("hiddenAgenda")] public string HiddenAgenda { get; set; } = string.Empty;
        [JsonProperty("nodeIds")] public List<string> NodeIds { get; set; } = new List<string>();
    }

    [Serializable]
    public sealed class StoryFlagMetadata
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("title")] public string Title { get; set; } = string.Empty;
        [JsonProperty("region")] public string Region { get; set; } = string.Empty;
        [JsonProperty("summary")] public string Summary { get; set; } = string.Empty;
        [JsonProperty("isEvidence")] public bool IsEvidence { get; set; }
    }

    [Serializable]
    public sealed class StoryEndingMetadata
    {
        [JsonProperty("nodeId")] public string NodeId { get; set; } = string.Empty;
        [JsonProperty("endingType")] public string EndingType { get; set; } = string.Empty;
        [JsonProperty("title")] public string Title { get; set; } = string.Empty;
        [JsonProperty("endingTitle")] public string EndingTitle { get; set; } = string.Empty;
        [JsonProperty("endingSummary")] public string EndingSummary { get; set; } = string.Empty;
        [JsonProperty("eventId")] public string EventId { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class StoryNodeData
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("locationId")] public string LocationId { get; set; } = string.Empty;
        [JsonProperty("speaker")] public string Speaker { get; set; } = string.Empty;
        [JsonProperty("speakerRole")] public string SpeakerRole { get; set; } = string.Empty;
        [JsonProperty("title")] public string Title { get; set; } = string.Empty;
        [JsonProperty("paragraphs")] public List<string> Paragraphs { get; set; } = new List<string>();
        [JsonProperty("endingType")] public string EndingType { get; set; } = string.Empty;
        [JsonProperty("endingTitle")] public string EndingTitle { get; set; } = string.Empty;
        [JsonProperty("endingSummary")] public string EndingSummary { get; set; } = string.Empty;
        [JsonProperty("choices")] public List<StoryChoiceData> Choices { get; set; } = new List<StoryChoiceData>();
    }

    [Serializable]
    public sealed class StorySkillCheckData
    {
        [JsonProperty("stat")] public string Stat { get; set; } = string.Empty;
        [JsonProperty("skillLabel")] public string SkillLabel { get; set; } = string.Empty;
        [JsonProperty("dc")] public int Dc { get; set; }
    }

    [Serializable]
    public sealed class StoryChoiceConditionsData
    {
        [JsonProperty("requireFlag")] public string RequireFlag { get; set; } = string.Empty;
        [JsonProperty("hideIfFlag")] public string HideIfFlag { get; set; } = string.Empty;
        [JsonProperty("requireStoryFlag")] public string RequireStoryFlag { get; set; } = string.Empty;
        [JsonProperty("hideIfStoryFlag")] public string HideIfStoryFlag { get; set; } = string.Empty;
        [JsonProperty("requireClue")] public string RequireClue { get; set; } = string.Empty;
        [JsonProperty("hideIfClue")] public string HideIfClue { get; set; } = string.Empty;
        [JsonProperty("requireScar")] public string RequireScar { get; set; } = string.Empty;
        [JsonProperty("requireMinClues")] public int RequireMinClues { get; set; }
        [JsonProperty("requireAwakeningMin")] public int RequireAwakeningMin { get; set; }
        [JsonProperty("requireWeaknessFullOrMinClues")] public int RequireWeaknessFullOrMinClues { get; set; }
        [JsonProperty("requireUnusedForesightDie")] public bool RequireUnusedForesightDie { get; set; }
        [JsonProperty("requireItemId")] public string RequireItemId { get; set; } = string.Empty;
        [JsonProperty("requireGold")] public int RequireGold { get; set; }
    }

    [Serializable]
    public sealed class StoryChoiceTransitionsData
    {
        [JsonProperty("nextNodeId")] public string NextNodeId { get; set; } = string.Empty;
        [JsonProperty("failNodeId")] public string FailNodeId { get; set; } = string.Empty;
        [JsonProperty("startCombatEnemyId")] public string StartCombatEnemyId { get; set; } = string.Empty;
        [JsonProperty("combatVictoryNodeId")] public string CombatVictoryNodeId { get; set; } = string.Empty;
        [JsonProperty("combatParleyNodeId")] public string CombatParleyNodeId { get; set; } = string.Empty;
        [JsonProperty("failStartCombatEnemyId")] public string FailStartCombatEnemyId { get; set; } = string.Empty;
        [JsonProperty("failCombatVictoryNodeId")] public string FailCombatVictoryNodeId { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class ClockAdvanceEffectData
    {
        [JsonProperty("clockId")] public string ClockId { get; set; } = string.Empty;
        [JsonProperty("amount")] public int Amount { get; set; }
    }

    [Serializable]
    public sealed class StoryChoiceEffectData
    {
        [JsonProperty("hpDelta")] public int HpDelta { get; set; }
        [JsonProperty("manaDelta")] public int ManaDelta { get; set; }
        [JsonProperty("goldDelta")] public int GoldDelta { get; set; }
        [JsonProperty("xpDelta")] public int XpDelta { get; set; }
        [JsonProperty("addItemIds")] public List<string> AddItemIds { get; set; } = new List<string>();
        [JsonProperty("removeItemId")] public string RemoveItemId { get; set; } = string.Empty;
        [JsonProperty("setFlags")] public List<string> SetFlags { get; set; } = new List<string>();
        [JsonProperty("setStoryFlags")] public List<string> SetStoryFlags { get; set; } = new List<string>();
        [JsonProperty("addClues")] public List<string> AddClues { get; set; } = new List<string>();
        [JsonProperty("advanceClock")] public ClockAdvanceEffectData AdvanceClock { get; set; }
        [JsonProperty("spendForesightDie")] public bool SpendForesightDie { get; set; }
        [JsonProperty("reputation")] public FactionReputation Reputation { get; set; } = new FactionReputation();
        [JsonProperty("unlockLocation")] public string UnlockLocation { get; set; } = string.Empty;
        [JsonProperty("fullRest")] public bool FullRest { get; set; }
    }

    [Serializable]
    public sealed class StoryChoiceData
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("text")] public string Text { get; set; } = string.Empty;
        [JsonProperty("hint")] public string Hint { get; set; } = string.Empty;
        [JsonProperty("check")] public StorySkillCheckData Check { get; set; }
        [JsonProperty("conditions")] public StoryChoiceConditionsData Conditions { get; set; } = new StoryChoiceConditionsData();
        [JsonProperty("transitions")] public StoryChoiceTransitionsData Transitions { get; set; } = new StoryChoiceTransitionsData();
        [JsonProperty("effect")] public StoryChoiceEffectData Effect { get; set; }
        [JsonProperty("failEffect")] public StoryChoiceEffectData FailEffect { get; set; }
    }

    // ======================== WORLD, SCARS, CLOCKS, ITEMS DTOs ========================
    [Serializable]
    public sealed class WorldDatabase
    {
        [JsonProperty("schemaVersion")] public string SchemaVersion { get; set; } = "1.0.0";
        [JsonProperty("locations")] public List<LocationData> Locations { get; set; } = new List<LocationData>();
        [JsonProperty("factions")] public List<FactionData> Factions { get; set; } = new List<FactionData>();
        [JsonProperty("awakeningStages")] public List<AwakeningStageData> AwakeningStages { get; set; } = new List<AwakeningStageData>();
    }

    [Serializable]
    public sealed class LocationData
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("name")] public string Name { get; set; } = string.Empty;
        [JsonProperty("subtitle")] public string Subtitle { get; set; } = string.Empty;
        [JsonProperty("entryNodeId")] public string EntryNodeId { get; set; } = string.Empty;
        [JsonProperty("controllingFactionId")] public string ControllingFactionId { get; set; } = string.Empty;
        [JsonProperty("dangerLabel")] public string DangerLabel { get; set; } = string.Empty;
        [JsonProperty("connectedLocationIds")] public List<string> ConnectedLocationIds { get; set; } = new List<string>();
    }

    [Serializable]
    public sealed class FactionData
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("name")] public string Name { get; set; } = string.Empty;
        [JsonProperty("title")] public string Title { get; set; } = string.Empty;
        [JsonProperty("highReputationThreshold")] public int HighReputationThreshold { get; set; } = 3;
        [JsonProperty("lowReputationThreshold")] public int LowReputationThreshold { get; set; } = -1;
    }

    [Serializable]
    public sealed class AwakeningStageData
    {
        [JsonProperty("stage")] public int Stage { get; set; }
        [JsonProperty("minSegments")] public int MinSegments { get; set; }
        [JsonProperty("maxSegments")] public int MaxSegments { get; set; }
        [JsonProperty("title")] public string Title { get; set; } = string.Empty;
        [JsonProperty("atmosphereEffect")] public string AtmosphereEffect { get; set; } = string.Empty;
        [JsonProperty("narrativeText")] public string NarrativeText { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class ScarsDatabase
    {
        [JsonProperty("schemaVersion")] public string SchemaVersion { get; set; } = "1.0.0";
        [JsonProperty("maxScars")] public int MaxScars { get; set; } = 3;
        [JsonProperty("recoveryHpRatio")] public float RecoveryHpRatio { get; set; } = 0.4f;
        [JsonProperty("gameOverEventId")] public string GameOverEventId { get; set; } = "TRIGGER_FOURTH_SCAR_GAME_OVER";
        [JsonProperty("scars")] public List<ScarData> Scars { get; set; } = new List<ScarData>();
    }

    [Serializable]
    public sealed class ScarData
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("name")] public string Name { get; set; } = string.Empty;
        [JsonProperty("description")] public string Description { get; set; } = string.Empty;
        [JsonProperty("advantageText")] public string AdvantageText { get; set; } = string.Empty;
        [JsonProperty("disadvantageText")] public string DisadvantageText { get; set; } = string.Empty;
        [JsonProperty("statModifiers")] public StatBlock StatModifiers { get; set; } = new StatBlock();
        [JsonProperty("maxHpDelta")] public int MaxHpDelta { get; set; }
        [JsonProperty("acBonus")] public int AcBonus { get; set; }
        [JsonProperty("bonusDamage")] public int BonusDamage { get; set; }
        [JsonProperty("triggerTags")] public List<string> TriggerTags { get; set; } = new List<string>();
        [JsonProperty("reactiveChoiceIds")] public List<string> ReactiveChoiceIds { get; set; } = new List<string>();
    }

    [Serializable]
    public sealed class ClocksDatabase
    {
        [JsonProperty("schemaVersion")] public string SchemaVersion { get; set; } = "1.0.0";
        [JsonProperty("clocks")] public List<ClockData> Clocks { get; set; } = new List<ClockData>();
    }

    [Serializable]
    public sealed class ClockStageTriggerData
    {
        [JsonProperty("atSegments")] public int AtSegments { get; set; }
        [JsonProperty("eventId")] public string EventId { get; set; } = string.Empty;
        [JsonProperty("description")] public string Description { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class ClockData
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("name")] public string Name { get; set; } = string.Empty;
        [JsonProperty("description")] public string Description { get; set; } = string.Empty;
        [JsonProperty("totalSegments")] public int TotalSegments { get; set; }
        [JsonProperty("initialSegments")] public int InitialSegments { get; set; }
        [JsonProperty("type")] public string Type { get; set; } = "THREAT";
        [JsonProperty("resetOnComplete")] public bool ResetOnComplete { get; set; } = true;
        [JsonProperty("onCompleteEventId")] public string OnCompleteEventId { get; set; } = string.Empty;
        [JsonProperty("stageTriggers")] public List<ClockStageTriggerData> StageTriggers { get; set; } = new List<ClockStageTriggerData>();
    }

    [Serializable]
    public sealed class ClassesAndItemsDatabase
    {
        [JsonProperty("schemaVersion")] public string SchemaVersion { get; set; } = "1.0.0";
        [JsonProperty("items")] public List<ItemData> Items { get; set; } = new List<ItemData>();
        [JsonProperty("enemies")] public List<EnemyData> Enemies { get; set; } = new List<EnemyData>();
    }

    [Serializable]
    public sealed class ItemData
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("name")] public string Name { get; set; } = string.Empty;
        [JsonProperty("type")] public string Type { get; set; } = string.Empty;
        [JsonProperty("description")] public string Description { get; set; } = string.Empty;
        [JsonProperty("price")] public int Price { get; set; }
        [JsonProperty("inShop")] public bool InShop { get; set; }
        [JsonProperty("attackBonus")] public int AttackBonus { get; set; }
        [JsonProperty("acBonus")] public int AcBonus { get; set; }
    }

    [Serializable]
    public sealed class EnemyData
    {
        [JsonProperty("id")] public string Id { get; set; } = string.Empty;
        [JsonProperty("name")] public string Name { get; set; } = string.Empty;
        [JsonProperty("maxHp")] public int MaxHp { get; set; }
        [JsonProperty("ac")] public int Ac { get; set; }
        [JsonProperty("tactics")] public List<string> Tactics { get; set; } = new List<string>();
        [JsonProperty("tacticClockId")] public string TacticClockId { get; set; } = string.Empty;
    }

    // ======================== RUNTIME GAME STATE ========================
    [Serializable]
    public sealed class RunRollStats
    {
        public int FullSuccess { get; set; }
        public int PartialSuccess { get; set; }
        public int Failure { get; set; }
        public int Nat20 { get; set; }
        public int Nat1 { get; set; }
        public int Total => FullSuccess + PartialSuccess + Failure;
    }

    [Serializable]
    public sealed class RunStats
    {
        public int TotalTurns { get; set; }
        public RunRollStats Rolls { get; set; } = new RunRollStats();
        public int ForesightDiceUsed { get; set; }
        public int EnemiesDefeated { get; set; }
        public List<string> RegionsVisited { get; set; } = new List<string> { "tavern" };
        public int GoldSpent { get; set; }
    }

    [Serializable]
    public sealed class HeroState
    {
        public string Name { get; set; } = "Gezgin";
        public string RaceId { get; set; } = "human";
        public HeroClassId ClassId { get; set; } = HeroClassId.Knight;
        public int Level { get; set; } = 1;
        public int Hp { get; set; } = 50;
        public int MaxHp { get; set; } = 50;
        public int Mana { get; set; } = 24;
        public int MaxMana { get; set; } = 24;
        public int Gold { get; set; } = 50;
        public StatBlock Stats { get; set; } = new StatBlock { Str = 14, Dex = 12, Con = 14, Int = 12, Wis = 12, Cha = 12 };
        public string EquippedWeaponId { get; set; } = "steel_longsword";
        public string EquippedArmorId { get; set; } = "chainmail";
        public EquipmentCondition WeaponCondition { get; set; } = EquipmentCondition.Intact;
        public EquipmentCondition ArmorCondition { get; set; } = EquipmentCondition.Intact;
        public List<string> InventoryItemIds { get; set; } = new List<string>();
        public List<string> Scars { get; set; } = new List<string>();
    }

    [Serializable]
    public sealed class CombatState
    {
        public bool IsActive { get; set; }
        public string EnemyId { get; set; } = string.Empty;
        public int EnemyHp { get; set; }
        public int EnemyMaxHp { get; set; }
        public CombatStance Stance { get; set; } = CombatStance.Balanced;
        public D20OutcomeTier? LastPlayerOutcome { get; set; }
        public bool DwarfWearNegatedThisCombat { get; set; }
    }

    [Serializable]
    public sealed class GameState
    {
        public HeroState Hero { get; set; } = new HeroState();
        public string CurrentNodeId { get; set; } = "tavern_intro";
        public string CurrentLocationId { get; set; } = "tavern";
        public List<string> Flags { get; set; } = new List<string>();
        public List<string> StoryFlags { get; set; } = new List<string>();
        public List<string> Clues { get; set; } = new List<string>();
        public FactionReputation Reputation { get; set; } = new FactionReputation();
        public CombatState Combat { get; set; } = new CombatState();
        public bool KingdomRestShieldUsed { get; set; }
        public bool GameOverByFourthScar { get; set; }
        public RunStats RunStats { get; set; } = new RunStats();
    }

    public static class GameDataLoader
    {
        public static T LoadFromJson<T>(string jsonText)
        {
            if (string.IsNullOrWhiteSpace(jsonText))
                throw new ArgumentException("JSON content cannot be empty.", nameof(jsonText));

            var result = JsonConvert.DeserializeObject<T>(jsonText);
            if (result == null)
                throw new InvalidDataException($"Failed to deserialize JSON into {typeof(T).Name}.");
            return result;
        }

        public static T LoadFromFile<T>(string filePath)
        {
            return LoadFromJson<T>(File.ReadAllText(filePath));
        }
    }
}
