using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Core;

namespace Zindan.UI
{
    /// <summary>
    /// Centered animated d20 decision roll modal with configurable Fast Roll mode
    /// persisted in PlayerPrefs ("Zindan_FastRoll").
    /// </summary>
    public sealed class DiceRollModalUI : MonoBehaviour, IThemeableUI
    {
        private const string FastRollPrefKey = "Zindan_FastRoll";

        [Header("Modal Elements")]
        [SerializeField] private GameObject modalRoot;
        [SerializeField] private Image cardBackground;
        [SerializeField] private Outline cardBorder;
        [SerializeField] private Text labelText;
        [SerializeField] private Text dieValueText;
        [SerializeField] private Transform dieIconTransform;
        [SerializeField] private Text mathBreakdownText;
        [SerializeField] private Text verdictBadgeText;
        [SerializeField] private Text costNoteText;
        [SerializeField] private Button continueButton;

        [Header("Timing")]
        [SerializeField] private float normalRollDuration = 0.65f;
        [SerializeField] private float fastRollDuration = 0.14f;

        private ThemeProfile _theme;
        private Action _onContinue;
        private Coroutine _rollRoutine;

        public bool FastRollEnabled
        {
            get => PlayerPrefs.GetInt(FastRollPrefKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(FastRollPrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        private void Awake()
        {
            if (continueButton != null)
            {
                continueButton.onClick.AddListener(HandleContinueClicked);
            }
            if (modalRoot != null) modalRoot.SetActive(false);
        }

        public void ApplyTheme(ThemeProfile theme)
        {
            _theme = theme;
            if (theme == null) return;
            if (cardBackground != null) cardBackground.color = theme.elevatedPanel;
            if (labelText != null) labelText.color = theme.accentPrimary;
        }

        public void ShowRoll(D20RollResult roll, string costNote, Action onComplete)
        {
            if (roll == null)
            {
                onComplete?.Invoke();
                return;
            }

            _onContinue = onComplete;
            if (modalRoot != null) modalRoot.SetActive(true);
            if (continueButton != null) continueButton.interactable = false;

            if (labelText != null) labelText.text = $"{roll.Label.ToUpperInvariant()} • 1d20";
            if (mathBreakdownText != null) mathBreakdownText.text = "Zar atılıyor...";
            if (verdictBadgeText != null) verdictBadgeText.text = string.Empty;
            if (costNoteText != null) costNoteText.text = string.Empty;

            if (_rollRoutine != null) StopCoroutine(_rollRoutine);
            _rollRoutine = StartCoroutine(AnimateRollRoutine(roll, costNote));
        }

        private IEnumerator AnimateRollRoutine(D20RollResult roll, string costNote)
        {
            float duration = FastRollEnabled ? fastRollDuration : normalRollDuration;
            float elapsed = 0f;
            float tick = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                tick += Time.unscaledDeltaTime;
                if (tick >= 0.05f)
                {
                    tick = 0f;
                    if (dieValueText != null)
                        dieValueText.text = UnityEngine.Random.Range(1, 21).ToString();
                }

                if (dieIconTransform != null)
                {
                    dieIconTransform.Rotate(0f, 0f, -540f * Time.unscaledDeltaTime);
                }
                yield return null;
            }

            if (dieIconTransform != null)
            {
                dieIconTransform.localRotation = Quaternion.identity;
            }

            if (dieValueText != null) dieValueText.text = roll.RawRoll.ToString();

            Color verdictColor = GetVerdictColor(roll.Tier);
            if (cardBorder != null) cardBorder.effectColor = verdictColor;

            string modStr = roll.Modifier >= 0 ? $"+{roll.Modifier}" : roll.Modifier.ToString();
            string foreStr = roll.ForesightBonus > 0 ? $"  +Öngörü({roll.ForesightBonus})" : string.Empty;
            if (mathBreakdownText != null)
            {
                mathBreakdownText.text = $"Zar: {roll.RawRoll}  Mod: {modStr}{foreStr}  =  Toplam: {roll.Total}";
            }

            if (verdictBadgeText != null)
            {
                verdictBadgeText.color = verdictColor;
                verdictBadgeText.text = roll.IsNatural20
                    ? "KRİTİK 20 — TAM BAŞARI (BEDELSİZ)"
                    : roll.IsNatural1
                        ? "KRİTİK 1 — BAŞARISIZLIK"
                        : roll.Tier == D20OutcomeTier.Full
                            ? $"{roll.FullThreshold}+ TAM BAŞARI (BEDELSİZ)"
                            : roll.Tier == D20OutcomeTier.Partial
                                ? $"10–{roll.FullThreshold - 1} BEDELLİ BAŞARI"
                                : "≤9 BAŞARISIZLIK";
            }

            if (costNoteText != null)
            {
                costNoteText.text = string.IsNullOrEmpty(costNote) ? string.Empty : $"⚠ {costNote}";
            }

            if (continueButton != null) continueButton.interactable = true;
            _rollRoutine = null;
        }

        private Color GetVerdictColor(D20OutcomeTier tier)
        {
            if (_theme == null)
            {
                return tier == D20OutcomeTier.Full ? Color.green
                    : tier == D20OutcomeTier.Partial ? Color.yellow : Color.red;
            }
            return tier == D20OutcomeTier.Full
                ? _theme.statusFullSuccess
                : tier == D20OutcomeTier.Partial
                    ? _theme.statusPartialSuccess
                    : _theme.statusFailureThreat;
        }

        private void HandleContinueClicked()
        {
            if (modalRoot != null) modalRoot.SetActive(false);
            var cb = _onContinue;
            _onContinue = null;
            cb?.Invoke();
        }
    }
}
