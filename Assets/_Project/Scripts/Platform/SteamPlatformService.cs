using System;
using System.Collections.Generic;
using System.Text;

#if STEAMWORKS
using Steamworks;
#endif

namespace Zindan.Platform
{
    /// <summary>
    /// Steamworks.NET platform service compiled when the STEAMWORKS scripting define is active.
    /// Provides Steam Cloud synchronization (SteamRemoteStorage) and Steam Achievements
    /// for all 4 endings, 4th Permanent Scar, and Vaelgor Confrontation.
    /// </summary>
    public sealed class SteamPlatformService : IPlatformService
    {
        public const string CloudSaveFileName = "zindan_save.json";

        private readonly HashSet<string> _cachedUnlocked = new HashSet<string>(StringComparer.Ordinal);
        private bool _initialized;

        public bool IsSteamReady => _initialized;

        public SteamPlatformService()
        {
#if STEAMWORKS
            try
            {
                _initialized = SteamAPI.Init();
                if (_initialized)
                {
                    SteamUserStats.RequestCurrentStats();
                }
            }
            catch
            {
                _initialized = false;
            }
#else
            _initialized = false;
#endif
        }

        public PlatformType GetPlatformType() => PlatformType.PcSteam;

        public bool UnlockAchievement(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            _cachedUnlocked.Add(id);

#if STEAMWORKS
            if (!_initialized) return false;
            try
            {
                if (SteamUserStats.GetAchievement(id, out bool alreadyAchieved) && alreadyAchieved)
                    return true;

                bool ok = SteamUserStats.SetAchievement(id);
                if (ok) SteamUserStats.StoreStats();
                return ok;
            }
            catch
            {
                return false;
            }
#else
            return false;
#endif
        }

        public bool IsAchievementUnlocked(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
#if STEAMWORKS
            if (_initialized && SteamUserStats.GetAchievement(id, out bool achieved))
            {
                if (achieved) _cachedUnlocked.Add(id);
                return achieved;
            }
#endif
            return _cachedUnlocked.Contains(id);
        }

        public bool SyncCloudSave(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
#if STEAMWORKS
            if (!_initialized || !SteamRemoteStorage.IsCloudEnabledForApp()) return false;
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                return SteamRemoteStorage.FileWrite(CloudSaveFileName, bytes, bytes.Length);
            }
            catch
            {
                return false;
            }
#else
            return false;
#endif
        }

        public bool TryLoadCloudSave(out string json)
        {
            json = string.Empty;
#if STEAMWORKS
            if (!_initialized || !SteamRemoteStorage.IsCloudEnabledForApp()) return false;
            try
            {
                if (!SteamRemoteStorage.FileExists(CloudSaveFileName)) return false;
                int size = SteamRemoteStorage.GetFileSize(CloudSaveFileName);
                if (size <= 0) return false;

                byte[] buffer = new byte[size];
                int read = SteamRemoteStorage.FileRead(CloudSaveFileName, buffer, size);
                if (read <= 0) return false;

                json = Encoding.UTF8.GetString(buffer, 0, read);
                return !string.IsNullOrWhiteSpace(json);
            }
            catch
            {
                return false;
            }
#else
            return false;
#endif
        }

        public void Tick()
        {
#if STEAMWORKS
            if (_initialized)
            {
                SteamAPI.RunCallbacks();
            }
#endif
        }
    }

    public static class PlatformServiceFactory
    {
        public static IPlatformService CreateBestAvailable()
        {
#if STEAMWORKS
            var steam = new SteamPlatformService();
            if (steam.IsSteamReady) return steam;
#endif
            return new LocalPlatformService();
        }
    }
}
