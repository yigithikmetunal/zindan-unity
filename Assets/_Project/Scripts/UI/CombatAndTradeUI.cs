using System;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Core;

namespace Zindan.UI
{
    /// <summary>
    /// Non-intrusive Combat & Trade overlay:
    /// - 3-way Stance selector (Aggressive / Balanced / Defensive)
    /// - Weapon & Armor durability indicators + Tavern/Mines Repair buttons
    /// - Partial-Success (10-14) 2-choice cost decision card ("Tehdit Saati +1" vs "Ekipman Aşınması")
    /// - Trade Haggle (1d20 + CHA / Foresight Discount) action
    /// </summary>
    public sealed class CombatAndTradeUI : MonoBehaviour, IThemeableUI
    {
        [Header("Combat Root & Stances")]
        [SerializeField] private GameObject combatPanelRoot;
        [SerializeField] private Image combatBackground;
        [SerializeField] private Text enemyHeaderText;
        [SerializeField] private Image enemyHpFill;
        [SerializeField] private Button aggressiveStanceBtn;
        [SerializeField] private Button balancedStanceBtn;
        [SerializeField] private Button defensiveStanceBtn;
        [SerializeField] private Text stanceSummaryText;

        [Header("Combat Actions")]
        [SerializeField] private Button attackButton;
        [SerializeField] private Button defendButton;
        [SerializeField] private Button parleyButton;

        [Header("Equipment Durability & Repair")]
        [SerializeField] private Text durabilitySummaryText;
        [SerializeField] private Button repairWeaponButton;
        [SerializeField] private Button repairArmorButton;

        [Header("Partial-Success (10-14) Decision Card")]
        [SerializeField] private GameObject partialCostCardRoot;
        [SerializeField] private Text partialCostPromptText;
        [SerializeField] private Button chooseThreatClockCostBtn;
        [SerializeField] private Button chooseGearWearCostBtn;
        [SerializeField] private Text chooseGearWearLabel;

        [Header("Trade Haggle Bar")]
        [SerializeField] private Button haggleButton;

        private ThemeProfile _theme;

        public event Action<CombatStance> OnStanceSelected;
        public event Action OnAttackClicked;
        public event Action OnDefendClicked;
        public event Action OnParleyClicked;
        public event Action<bool> OnPartialCostResolved; // true = ThreatClock+1, false = EquipmentWear
        public event Action<EquipmentSlot> OnRepairRequested;
        public event Action OnTradeHaggleRequested;

        private void Awake()
        {
            if (aggressiveStanceBtn != null) aggressiveStanceBtn.onClick.AddListener(() => OnStanceSelected?.Invoke(CombatStance.Aggressive));
            if (balancedStanceBtn != null) balancedStanceBtn.onClick.AddListener(() => OnStanceSelected?.Invoke(CombatStance.Balanced));
            if (defensiveStanceBtn != null) defensiveStanceBtn.onClick.AddListener(() => OnStanceSelected?.Invoke(CombatStance.Defensive));

            if (attackButton != null) attackButton.onClick.AddListener(() => OnAttackClicked?.Invoke());
            if (defendButton != null) defendButton.onClick.AddListener(() => OnDefendClicked?.Invoke());
            if (parleyButton != null) parleyButton.onClick.AddListener(() => OnParleyClicked?.Invoke());

            if (chooseThreatClockCostBtn != null) chooseThreatClockCostBtn.onClick.AddListener(() => OnPartialCostResolved?.Invoke(true));
            if (chooseGearWearCostBtn != null) chooseGearWearCostBtn.onClick.AddListener(() => OnPartialCostResolved?.Invoke(false));

            if (repairWeaponButton != null) repairWeaponButton.onClick.AddListener(() => OnRepairRequested?.Invoke(EquipmentSlot.Weapon));
            if (repairArmorButton != null) repairArmorButton.onClick.AddListener(() => OnRepairRequested?.Invoke(EquipmentSlot.Armor));
            if (haggleButton != null) haggleButton.onClick.AddListener(() => OnTradeHaggleRequested?.Invoke());

            if (partialCostCardRoot != null) partialCostCardRoot.SetActive(false);
        }

        public void ApplyTheme(ThemeProfile theme)
        {
            _theme = theme;
            if (theme == null) return;
            if (combatBackground != null) combatBackground.color = theme.surfacePanel;
            if (enemyHpFill != null) enemyHpFill.color = theme.accentDanger;
            if (stanceSummaryText != null) stanceSummaryText.color = theme.textMuted;
        }

        public void Refresh(GameState state, string enemyDisplayName, bool awaitingPartialCostChoice)
        {
            if (state == null) return;

            bool inCombat = state.Combat.IsActive;
            if (combatPanelRoot != null) combatPanelRoot.SetActive(inCombat);

            if (inCombat)
            {
                if (enemyHeaderText != null)
                    enemyHeaderText.text = $"{enemyDisplayName}  •  {state.Combat.EnemyHp}/{state.Combat.EnemyMaxHp} CAN";
                if (enemyHpFill != null)
                    enemyHpFill.fillAmount = state.Combat.EnemyMaxHp > 0
                        ? Mathf.Clamp01((float)state.Combat.EnemyHp / state.Combat.EnemyMaxHp)
                        : 0f;

                var rules = D20Engine.GetStanceRules(state.Combat.Stance);
                if (stanceSummaryText != null)
                {
                    stanceSummaryText.text = state.Combat.Stance == CombatStance.Aggressive
                        ? "SALDIRGAN: 13+ Tam • +2 Hasar • ≤9: 1.5× Alınan Hasar"
                        : state.Combat.Stance == CombatStance.Defensive
                            ? "SAVUNMACI: 10–14 Saat İlerlemez (-2 Can) • -2 Hasar • Ek Güç Kapalı"
                            : "DENGELİ: 15+ Tam • 10–14 Bedelli • ≤9 Başarısızlık";
                }

                if (attackButton != null) attackButton.interactable = !awaitingPartialCostChoice;
                if (defendButton != null) defendButton.interactable = !awaitingPartialCostChoice;
                if (parleyButton != null) parleyButton.interactable = !awaitingPartialCostChoice;

                if (partialCostCardRoot != null) partialCostCardRoot.SetActive(awaitingPartialCostChoice);
                if (awaitingPartialCostChoice && chooseGearWearLabel != null)
                {
                    bool dwarfShield = FactionSystem.HasHighReputation(state.Reputation, FactionId.Dwarves) &&
                        !state.Combat.DwarfWearNegatedThisCombat;
                    chooseGearWearLabel.text = dwarfShield
                        ? "Cüce Loncası: Aşınmayı Yok Say (1x)"
                        : $"Silah Aşınsın ({state.Hero.WeaponCondition})";
                }

                if (partialCostPromptText != null)
                {
                    partialCostPromptText.text = $"Bedelli Başarı (10–{rules.FullSuccessThreshold - 1})! Ödeyeceğin bedeli seç:";
                }
            }

            // Equipment Durability & Repair availability
            if (durabilitySummaryText != null)
            {
                durabilitySummaryText.text = $"Silah: {FormatCondition(state.Hero.WeaponCondition)}  •  Zırh: {FormatCondition(state.Hero.ArmorCondition)}";
            }

            bool canRepairHere = !inCombat && (state.CurrentLocationId == "tavern" || state.CurrentLocationId == "mines");
            if (repairWeaponButton != null)
                repairWeaponButton.interactable = canRepairHere && state.Hero.WeaponCondition != EquipmentCondition.Intact;
            if (repairArmorButton != null)
                repairArmorButton.interactable = canRepairHere && state.Hero.ArmorCondition != EquipmentCondition.Intact;
            if (haggleButton != null)
                haggleButton.interactable = !inCombat && state.CurrentLocationId == "tavern";
        }

        private static string FormatCondition(EquipmentCondition cond)
        {
            switch (cond)
            {
                case EquipmentCondition.Worn: return "Aşınmış";
                case EquipmentCondition.Broken: return "Kırık";
                default: return "Sağlam";
            }
        }
    }
}
