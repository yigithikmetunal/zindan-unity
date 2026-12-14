using UnityEngine;

namespace Zindan.UI
{
    /// <summary>
    /// ScriptableObject defining one of Zindan's 3 selectable UI themes:
    /// - Obsidyen & Kızıl (default)
    /// - Gece Grimoire'ı
    /// - Kemik & Zümrüt
    /// Semantic status colors remain high-contrast and consistent across every theme.
    /// </summary>
    [CreateAssetMenu(fileName = "ThemeProfile", menuName = "Zindan/UI/Theme Profile")]
    public sealed class ThemeProfile : ScriptableObject
    {
        [Header("Identity")]
        public string themeId = "obsidian_crimson";
        public string displayName = "Obsidyen & Kızıl";

        [Header("Core Surfaces")]
        public Color voidBackground = new Color(0.055f, 0.051f, 0.067f, 1f);         // #0E0D11
        public Color surfacePanel = new Color(0.098f, 0.090f, 0.125f, 0.88f);        // #191720 translucent glass
        public Color elevatedPanel = new Color(0.133f, 0.122f, 0.169f, 0.95f);       // #221F2B

        [Header("Accents & Hairlines")]
        public Color accentPrimary = new Color(0.784f, 0.608f, 0.235f, 1f);          // #C89B3C
        public Color accentDanger = new Color(0.722f, 0.161f, 0.184f, 1f);           // #B8292F
        public Color borderHairline = new Color(0.784f, 0.608f, 0.235f, 0.26f);

        [Header("Typography")]
        public Color textPrimary = new Color(0.902f, 0.882f, 0.839f, 1f);            // #E6E1D6
        public Color textMuted = new Color(0.604f, 0.576f, 0.525f, 1f);              // #9A9386

        [Header("Semantic Status Colors (Consistent Across Themes)")]
        public Color statusFullSuccess = new Color(0.180f, 0.545f, 0.341f, 1f);      // #2E8B57 Emerald
        public Color statusPartialSuccess = new Color(0.851f, 0.467f, 0.024f, 1f);   // #D97706 Amber
        public Color statusFailureThreat = new Color(0.863f, 0.149f, 0.149f, 1f);    // #DC2626 Crimson
        public Color statusPoisonedDie = new Color(0.518f, 0.800f, 0.086f, 1f);      // #84CC16 Acid Green
        public Color statusLockedDie = new Color(0.220f, 0.741f, 0.973f, 1f);        // #38BDF8 Ice Blue
    }
}
