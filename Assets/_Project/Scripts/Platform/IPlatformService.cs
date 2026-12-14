using System;

namespace Zindan.Platform
{
    public enum PlatformType
    {
        PcSteam,
        MobileIOS,
        MobileAndroid,
        DesktopLocal,
        Editor
    }

    /// <summary>
    /// Canonical cross-platform achievement IDs shared across Steamworks,
    /// Apple Game Center, and Google Play Games Services.
    /// </summary>
    public static class AchievementIds
    {
        public const string EndingAshLord = "ACH_ENDING_ASH_LORD";
        public const string EndingIronAndBlood = "ACH_ENDING_IRON_AND_BLOOD";
        public const string EndingSilentPact = "ACH_ENDING_SILENT_PACT";
        public const string EndingRedDawn = "ACH_ENDING_RED_DAWN";
        public const string FourthScarFallen = "ACH_FOURTH_SCAR_FALLEN";
        public const string ConfrontVaelgor = "ACH_CONFRONT_VAELGOR";

        public static string ResolveForEnding(string endingType, bool isFourthScarGameOver)
        {
            if (isFourthScarGameOver) return FourthScarFallen;
            if (string.IsNullOrWhiteSpace(endingType)) return string.Empty;

            switch (endingType.Trim().ToLowerInvariant())
            {
                case "ash_lord":
                case "crown":
                case "hero":
                    return EndingAshLord;
                case "iron_and_blood":
                case "slayer":
                case "dragon_slayer":
                    return EndingIronAndBlood;
                case "silent_pact":
                case "pact":
                case "truce":
                    return EndingSilentPact;
                case "red_dawn":
                case "dragon_awakened":
                    return EndingRedDawn;
                case "fallen":
                case "gameoverfourthscar":
                    return FourthScarFallen;
                default:
                    return string.Empty;
            }
        }
    }

    /// <summary>
    /// Platform abstraction isolating Steam (PC), iOS, Android, and local Editor services
    /// from core gameplay and UI code.
    /// </summary>
    public interface IPlatformService
    {
        PlatformType GetPlatformType();
        bool UnlockAchievement(string id);
        bool IsAchievementUnlocked(string id);
        bool SyncCloudSave(string json);
        bool TryLoadCloudSave(out string json);
        void Tick();
    }
}
