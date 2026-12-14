using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Core;
using Zindan.Data;

namespace Zindan.UI
{
    /// <summary>
    /// Full Campaign Summary & Hall of Heroes Chronicle screen triggered on any of the 4 endings
    /// (Küllerin Efendisi, Demir ve Kan / Kızıl Şafak, Sessiz Antlaşma, Zindanda Düşüş)
    /// or 4th Permanent Scar (Game Over). Persists completed runs via SaveManager into hall_of_fame.json.
    /// </summary>
    public sealed class CampaignSummaryUI : MonoBehaviour, IThemeableUI
    {
        [Header("Root & Theme Surfaces")]
        [SerializeField] private GameObject summaryRoot;
        [SerializeField] private Image backdropImage;
        [SerializeField] private Image cardBackground;

        [Header("Chronicle Content")]
        [SerializeField] private Text outcomeBadgeText;
        [SerializeField] private Text heroAndTitleText;
        [SerializeField] private Text statsSummaryText;
        [SerializeField] private Text clocksAndFactionsText;
        [SerializeField] private Text legacyNarrativeText;
        [SerializeField] private Text hallOfHeroesText;

        [Header("Action Buttons")]
        [SerializeField] private Button newHeroButton;
        [SerializeField] private Button copyChronicleButton;
        [SerializeField] private Text copyFeedbackText;

        private ThemeProfile _theme;
        private SaveManager _saveManager;
        private string _latestMarkdown = string.Empty;

        public event Action OnNewHeroRequested;

        public void BindSaveManager(SaveManager saveManager)
        {
            _saveManager = saveManager;
        }

        private SaveManager EnsureSaveManager()
        {
            if (_saveManager == null) _saveManager = SaveManager.CreateDefault();
            return _saveManager;
        }

        private void Awake()
        {
            if (newHeroButton != null) newHeroButton.onClick.AddListener(() => OnNewHeroRequested?.Invoke());
            if (copyChronicleButton != null) copyChronicleButton.onClick.AddListener(CopyChronicleToClipboard);
            if (summaryRoot != null) summaryRoot.SetActive(false);
        }

        public void ApplyTheme(ThemeProfile theme)
        {
            _theme = theme;
            if (theme == null) return;
            if (backdropImage != null) backdropImage.color = new Color(theme.voidBackground.r, theme.voidBackground.g, theme.voidBackground.b, 0.96f);
            if (cardBackground != null) cardBackground.color = theme.surfacePanel;
            if (heroAndTitleText != null) heroAndTitleText.color = theme.accentPrimary;
        }

        public void ShowSummary(GameState state, StoryEngine storyEngine, ClockManager clocks, ScarManager scars)
        {
            var report = CampaignSummary.Generate(state, storyEngine, scars);
            _latestMarkdown = CampaignSummary.ExportMarkdown(state, report, clocks);

            var hall = EnsureSaveManager().RecordCompletedRun(state, report);

            if (summaryRoot != null) summaryRoot.SetActive(true);
            if (copyFeedbackText != null) copyFeedbackText.text = string.Empty;

            if (outcomeBadgeText != null)
            {
                outcomeBadgeText.text = report.BadgeLabel;
                if (_theme != null)
                    outcomeBadgeText.color = report.IsVictory ? _theme.statusFullSuccess : _theme.statusFailureThreat;
            }

            if (heroAndTitleText != null)
                heroAndTitleText.text = $"{state.Hero.Name}  —  « {report.HeroicTitle} »\n{report.HeroicTitleReason}";

            if (statsSummaryText != null)
            {
                var r = state.RunStats.Rolls;
                statsSummaryText.text =
                    $"Toplam Tur: {state.RunStats.TotalTurns}  •  d20 ({r.Total}): Tam {r.FullSuccess} / Bedelli {r.PartialSuccess} / Başarısız {r.Failure} (Nat20: {r.Nat20}, Nat1: {r.Nat1})\n" +
                    $"Harcanan Öngörü Zarı: {state.RunStats.ForesightDiceUsed}  •  Yenilen Düşman: {state.RunStats.EnemiesDefeated}  •  Bölgeler: {state.RunStats.RegionsVisited.Count}/5  •  Altın: {state.RunStats.GoldSpent}";
            }

            if (clocksAndFactionsText != null)
            {
                var sb = new StringBuilder();
                sb.AppendLine("SAATLERİN SON DURUMU:");
                foreach (var clk in clocks.Clocks)
                    sb.AppendLine($"• {clk.Name}: {clk.CurrentSegments}/{clk.TotalSegments} ({clk.CompletedCount}× doldu)");
                sb.AppendLine();
                sb.AppendLine("FRAKSİYON MİRASI:");
                foreach (var fl in report.FactionLegacies)
                    sb.AppendLine($"• {fl.Name} ({fl.Score:+0;-0;0} — {fl.Standing}): {fl.Summary}");
                clocksAndFactionsText.text = sb.ToString();
            }

            if (legacyNarrativeText != null)
            {
                legacyNarrativeText.text = $"{report.RealmFateParagraph}\n\nİZLERİN HİKÂYESİ:\n{report.ScarsNarrative}";
            }

            RenderHallOfHeroes(hall);
        }

        public void Hide()
        {
            if (summaryRoot != null) summaryRoot.SetActive(false);
        }

        private void CopyChronicleToClipboard()
        {
            if (string.IsNullOrEmpty(_latestMarkdown)) return;
            GUIUtility.systemCopyBuffer = _latestMarkdown;
            if (copyFeedbackText != null) copyFeedbackText.text = "Kronik Markdown olarak panoya kopyalandı!";
        }

        private void RenderHallOfHeroes(List<HallOfFameEntry> hall)
        {
            if (hallOfHeroesText == null) return;
            hall = hall ?? EnsureSaveManager().LoadHallOfFame();
            var sb = new StringBuilder();
            sb.AppendLine($"KAHRAMANLAR SALONU ({hall.Count} Sefer):");
            int max = Math.Min(5, hall.Count);
            for (int i = 0; i < max; i++)
            {
                var e = hall[i];
                sb.AppendLine($"• {e.HeroName} — «{e.HeroicTitle}» ({(e.IsVictory ? "Zafer" : "Düşüş")}, {e.TotalTurns} tur, {e.ScarsCount} iz)");
            }
            hallOfHeroesText.text = sb.ToString();
        }
    }
}
