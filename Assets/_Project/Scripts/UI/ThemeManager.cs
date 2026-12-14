using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zindan.UI
{
    public interface IThemeableUI
    {
        void ApplyTheme(ThemeProfile theme);
    }

    /// <summary>
    /// Manages live switching between the 3 ScriptableObject ThemeProfiles
    /// (Obsidyen & Kızıl, Gece Grimoire'ı, Kemik & Zümrüt) and persists the user's choice
    /// in PlayerPrefs independently of game save files.
    /// </summary>
    public sealed class ThemeManager : MonoBehaviour
    {
        private const string ThemePrefKey = "Zindan_SelectedThemeId";

        [SerializeField] private List<ThemeProfile> themes = new List<ThemeProfile>();

        private readonly List<IThemeableUI> _listeners = new List<IThemeableUI>();
        private ThemeProfile _activeTheme;

        public ThemeProfile ActiveTheme => _activeTheme;
        public IReadOnlyList<ThemeProfile> AvailableThemes => themes;
        public event Action<ThemeProfile> OnThemeChanged;

        private void Awake()
        {
            if (themes.Count == 0)
            {
                themes.Add(CreateFallbackObsidianTheme());
            }

            string savedId = PlayerPrefs.GetString(ThemePrefKey, "obsidian_crimson");
            if (!ApplyThemeById(savedId, savePref: false))
            {
                ApplyTheme(themes[0], savePref: false);
            }
        }

        public void RegisterTheme(ThemeProfile profile)
        {
            if (profile != null && !themes.Contains(profile))
            {
                themes.Add(profile);
            }
        }

        public void RegisterListener(IThemeableUI listener)
        {
            if (listener == null) return;
            if (!_listeners.Contains(listener)) _listeners.Add(listener);
            if (_activeTheme != null) listener.ApplyTheme(_activeTheme);
        }

        public void UnregisterListener(IThemeableUI listener)
        {
            _listeners.Remove(listener);
        }

        public bool ApplyThemeById(string themeId, bool savePref = true)
        {
            for (int i = 0; i < themes.Count; i++)
            {
                if (themes[i] != null && themes[i].themeId == themeId)
                {
                    ApplyTheme(themes[i], savePref);
                    return true;
                }
            }
            return false;
        }

        public void CycleTheme()
        {
            if (themes.Count == 0) return;
            int idx = themes.IndexOf(_activeTheme);
            int next = (idx + 1) % themes.Count;
            ApplyTheme(themes[next], savePref: true);
        }

        public void ApplyTheme(ThemeProfile theme, bool savePref = true)
        {
            if (theme == null) return;
            _activeTheme = theme;

            if (savePref)
            {
                PlayerPrefs.SetString(ThemePrefKey, theme.themeId);
                PlayerPrefs.Save();
            }

            for (int i = 0; i < _listeners.Count; i++)
            {
                _listeners[i]?.ApplyTheme(theme);
            }

            OnThemeChanged?.Invoke(theme);
        }

        private static ThemeProfile CreateFallbackObsidianTheme()
        {
            var t = ScriptableObject.CreateInstance<ThemeProfile>();
            t.themeId = "obsidian_crimson";
            t.displayName = "Obsidyen & Kızıl";
            return t;
        }
    }
}
