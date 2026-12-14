using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Zindan.Core;

namespace Zindan.UI
{
    /// <summary>
    /// Narrow, translucent dark-glass Left Status Rail:
    /// Hero identity, HP/MP bars, Permanent Scars badges (with hover tooltip),
    /// and circular radial Clocks (Ejderha'nın Uyanışı, Düşman Baskısı, Kadim Zayıflık).
    /// </summary>
    public sealed class StatusRailUI : MonoBehaviour, IThemeableUI
    {
        [Header("Themeable Surfaces")]
        [SerializeField] private Image railBackground;
        [SerializeField] private Image railBorder;

        [Header("Hero Summary")]
        [SerializeField] private Text heroNameText;
        [SerializeField] private Text heroSubtitleText;
        [SerializeField] private Image hpFillImage;
        [SerializeField] private Text hpValueText;
        [SerializeField] private Image mpFillImage;
        [SerializeField] private Text mpValueText;
        [SerializeField] private Text goldValueText;

        [Header("Permanent Scars")]
        [SerializeField] private Text scarsCounterText;
        [SerializeField] private Transform scarsContainer;
        [SerializeField] private GameObject tooltipPanel;
        [SerializeField] private Text tooltipText;

        [Header("Circular Radial Clocks")]
        [SerializeField] private Image dragonClockRadialFill;
        [SerializeField] private Text dragonClockValueText;
        [SerializeField] private Image enemyClockRadialFill;
        [SerializeField] private Text enemyClockValueText;
        [SerializeField] private Image weaknessClockRadialFill;
        [SerializeField] private Text weaknessClockValueText;

        private ThemeProfile _theme;

        public void ApplyTheme(ThemeProfile theme)
        {
            _theme = theme;
            if (theme == null) return;

            if (railBackground != null) railBackground.color = theme.surfacePanel;
            if (railBorder != null) railBorder.color = theme.borderHairline;
            if (heroNameText != null) heroNameText.color = theme.accentPrimary;
            if (heroSubtitleText != null) heroSubtitleText.color = theme.textMuted;
            if (hpFillImage != null) hpFillImage.color = theme.accentDanger;
            if (dragonClockRadialFill != null) dragonClockRadialFill.color = theme.statusFailureThreat;
            if (enemyClockRadialFill != null) enemyClockRadialFill.color = theme.statusFailureThreat;
            if (weaknessClockRadialFill != null) weaknessClockRadialFill.color = theme.accentPrimary;
        }

        public void Refresh(GameState state, ClockManager clocks, ScarManager scars)
        {
            if (state == null) return;

            var hero = state.Hero;
            if (heroNameText != null) heroNameText.text = $"{hero.Name}  •  SVY {hero.Level}";
            if (heroSubtitleText != null) heroSubtitleText.text = $"{hero.ClassId} • {state.CurrentLocationId}";

            if (hpFillImage != null)
                hpFillImage.fillAmount = hero.MaxHp > 0 ? Mathf.Clamp01((float)hero.Hp / hero.MaxHp) : 0f;
            if (hpValueText != null) hpValueText.text = $"{hero.Hp}/{hero.MaxHp}";

            if (mpFillImage != null)
                mpFillImage.fillAmount = hero.MaxMana > 0 ? Mathf.Clamp01((float)hero.Mana / hero.MaxMana) : 0f;
            if (mpValueText != null) mpValueText.text = $"{hero.Mana}/{hero.MaxMana}";

            if (goldValueText != null) goldValueText.text = $"{hero.Gold} Altın";

            RefreshScars(hero.Scars, scars);
            RefreshClocks(clocks);
        }

        private void RefreshScars(List<string> scarIds, ScarManager scars)
        {
            int count = scarIds != null ? scarIds.Count : 0;
            if (scarsCounterText != null)
            {
                scarsCounterText.text = $"KALICI İZLER  {count} / {ScarManager.MaxScars}";
                if (_theme != null)
                    scarsCounterText.color = count >= ScarManager.MaxScars ? _theme.statusFailureThreat : _theme.textMuted;
            }

            if (scarsContainer == null) return;
            for (int i = scarsContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(scarsContainer.GetChild(i).gameObject);
            }

            if (scarIds == null) return;
            foreach (var id in scarIds)
            {
                var def = scars != null ? scars.GetScar(id) : null;
                string label = def != null ? def.Name : id;
                string tip = def != null
                    ? $"{def.Name}\n+ {def.AdvantageText}\n− {def.DisadvantageText}"
                    : id;

                CreateScarBadge(label, tip);
            }
        }

        private void CreateScarBadge(string label, string tooltipContent)
        {
            var go = new GameObject("ScarBadge_" + label);
            go.transform.SetParent(scarsContainer, false);

            var bg = go.AddComponent<Image>();
            bg.color = _theme != null
                ? new Color(_theme.accentDanger.r, _theme.accentDanger.g, _theme.accentDanger.b, 0.24f)
                : new Color(0.72f, 0.16f, 0.18f, 0.24f);

            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 24f;

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(go.transform, false);
            var txt = txtGo.AddComponent<Text>();
            txt.text = $"• {label}";
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 11;
            txt.color = _theme != null ? _theme.textPrimary : Color.white;
            txt.alignment = TextAnchor.MiddleLeft;
            var rt = txt.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(8f, 0f);
            rt.offsetMax = new Vector2(-6f, 0f);

            var trigger = go.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => ShowTooltip(tooltipContent));
            trigger.triggers.Add(enter);

            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => HideTooltip());
            trigger.triggers.Add(exit);
        }

        private void RefreshClocks(ClockManager clocks)
        {
            if (clocks == null) return;
            UpdateSingleClock(clocks.GetClock(ClockManager.DragonAwakeningId), dragonClockRadialFill, dragonClockValueText);
            UpdateSingleClock(clocks.GetClock(ClockManager.EnemyReinforcementId), enemyClockRadialFill, enemyClockValueText);
            UpdateSingleClock(clocks.GetClock(ClockManager.AncientWeaknessId), weaknessClockRadialFill, weaknessClockValueText);
        }

        private static void UpdateSingleClock(GameClock clock, Image radialFill, Text valueText)
        {
            if (clock == null) return;
            if (radialFill != null)
            {
                radialFill.type = Image.Type.Filled;
                radialFill.fillMethod = Image.FillMethod.Radial360;
                radialFill.fillOrigin = (int)Image.Origin360.Top;
                radialFill.fillClockwise = true;
                radialFill.fillAmount = clock.TotalSegments > 0
                    ? Mathf.Clamp01((float)clock.CurrentSegments / clock.TotalSegments)
                    : 0f;
            }
            if (valueText != null)
            {
                valueText.text = $"{clock.Name}  {clock.CurrentSegments}/{clock.TotalSegments}";
            }
        }

        private void ShowTooltip(string content)
        {
            if (tooltipPanel != null) tooltipPanel.SetActive(true);
            if (tooltipText != null) tooltipText.text = content;
        }

        private void HideTooltip()
        {
            if (tooltipPanel != null) tooltipPanel.SetActive(false);
        }
    }
}
