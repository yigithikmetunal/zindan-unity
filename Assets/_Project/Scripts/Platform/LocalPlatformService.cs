using System;
using System.Collections.Generic;
using System.Text;

namespace Zindan.Platform
{
    /// <summary>
    /// Local / Editor / Mobile fallback implementation of IPlatformService.
    /// Ready to delegate to Apple Game Center (iOS) or Google Play Games (Android)
    /// without altering any caller code.
    /// </summary>
    public sealed class LocalPlatformService : IPlatformService
    {
        private const string AchievementsPrefKey = "Zindan_Local_Achievements";

        private readonly PlatformType _platformType;
        private readonly HashSet<string> _unlocked = new HashSet<string>(StringComparer.Ordinal);
        private string _lastSyncedCloudJson = string.Empty;

        public LocalPlatformService(PlatformType? overridePlatformType = null)
        {
            _platformType = overridePlatformType ?? DetectRuntimePlatform();
            LoadLocalAchievements();
        }

        public PlatformType GetPlatformType() => _platformType;

        public bool UnlockAchievement(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            bool added = _unlocked.Add(id);
            if (added)
            {
                PersistLocalAchievements();
            }
            return true;
        }

        public bool IsAchievementUnlocked(string id)
        {
            return !string.IsNullOrWhiteSpace(id) && _unlocked.Contains(id);
        }

        public bool SyncCloudSave(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            _lastSyncedCloudJson = json;
            // Extension point: forward to iCloud (iOS) or Google Play Saved Games (Android)
            return true;
        }

        public bool TryLoadCloudSave(out string json)
        {
            json = _lastSyncedCloudJson;
            return !string.IsNullOrWhiteSpace(json);
        }

        public void Tick()
        {
            // No-op for local/mobile service
        }

        private static PlatformType DetectRuntimePlatform()
        {
#if UNITY_EDITOR
            return PlatformType.Editor;
#elif UNITY_IOS
            return PlatformType.MobileIOS;
#elif UNITY_ANDROID
            return PlatformType.MobileAndroid;
#else
            return PlatformType.DesktopLocal;
#endif
        }

        private void LoadLocalAchievements()
        {
#if UNITY_5_3_OR_NEWER
            string raw = UnityEngine.PlayerPrefs.GetString(AchievementsPrefKey, string.Empty);
            if (string.IsNullOrEmpty(raw)) return;
            var parts = raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                _unlocked.Add(parts[i]);
            }
#endif
        }

        private void PersistLocalAchievements()
        {
#if UNITY_5_3_OR_NEWER
            var sb = new StringBuilder();
            bool first = true;
            foreach (var id in _unlocked)
            {
                if (!first) sb.Append(',');
                sb.Append(id);
                first = false;
            }
            UnityEngine.PlayerPrefs.SetString(AchievementsPrefKey, sb.ToString());
            UnityEngine.PlayerPrefs.Save();
#endif
        }
    }
}
