using System;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Core;

namespace Zindan.UI
{
    /// <summary>
    /// Floating Bottom Foresight Dock (Kader Tepsisi):
    /// Displays 3 × d6 pre-rolled Foresight dice (Normal gold, Ice-Blue Locked + 3 HP break button,
    /// Acid-Green Poisoned), turns remaining until refresh, usage modes, Büyücü Konseyi free reroll,
    /// and class-specific dice manipulation controls.
    /// </summary>
    public sealed class ForesightDockUI : MonoBehaviour, IThemeableUI
    {
        [Header("Themeable Surfaces")]
        [SerializeField] private Image dockBackground;
        [SerializeField] private Image dockTopAccent;

        [Header("Header & Dice Container")]
        [SerializeField] private Text headerText;
        [SerializeField] private Text statusHintText;
        [SerializeField] private Transform diceButtonsRoot;
        [SerializeField] private Transform actionsRowRoot;

        private ThemeProfile _theme;
        private string _inspectedLockedDieId;

        public event Action<string> OnDieSelected;
        public event Action<string> OnBreakLockRequested;
        public event Action<ForesightUseMode> OnModeSelected;
        public event Action OnMageFreeRerollRequested;
        public event Action<string, int> OnWarriorBoostRequested;
        public event Action<string> OnRogueFlipRequested;
        public event Action<string> OnRogueSplitRequested;
        public event Action<string, string> OnMageCombineRequested;
        public event Action<string> OnBardRewindRequested;
        public event Action<string> OnBardAmplifyRequested;

        public void ApplyTheme(ThemeProfile theme)
        {
            _theme = theme;
            if (theme == null) return;

            if (dockBackground != null) dockBackground.color = theme.surfacePanel;
            if (dockTopAccent != null) dockTopAccent.color = theme.accentPrimary;
            if (headerText != null) headerText.color = theme.accentPrimary;
            if (statusHintText != null) statusHintText.color = theme.textMuted;
        }

        public void Refresh(GameState state, ForesightPool pool)
        {
            if (state == null || pool == null) return;

            if (headerText != null)
            {
                headerText.text = $"KADER TEPSİSİ (3d6)  •  Tur {pool.TurnCounter}  •  Yenilenmeye kalan tur: {pool.TurnsUntilRefresh}";
            }

            var selected = pool.GetSelectedDie();
            if (statusHintText != null)
            {
                statusHintText.text = selected != null
                    ? $"Seçili Öngörü Zarı (+{selected.Value}) hazır — Mod: {pool.SelectedMode}"
                    : "d20 takviyesi, Ek Güç veya sınıf manipülasyonu için bir Öngörü Zarı seç.";
            }

            RebuildDiceButtons(pool, selected);
            RebuildActionsRow(state, pool, selected);
        }

        private void RebuildDiceButtons(ForesightPool pool, ForesightDie selected)
        {
            if (diceButtonsRoot == null) return;
            ClearChildren(diceButtonsRoot);

            foreach (var die in pool.Dice)
            {
                bool isSel = selected != null && selected.Id == die.Id;
                bool isLocked = !die.Used && die.Status == ForesightDieStatus.Locked;
                bool isPoisoned = !die.Used && die.Status == ForesightDieStatus.Poisoned;

                Color border = die.Used
                    ? Color.gray
                    : isLocked
                        ? (_theme != null ? _theme.statusLockedDie : new Color(0.22f, 0.74f, 0.97f))
                        : isPoisoned
                            ? (_theme != null ? _theme.statusPoisonedDie : new Color(0.52f, 0.80f, 0.09f))
                            : isSel
                                ? (_theme != null ? _theme.accentPrimary : Color.yellow)
                                : (_theme != null ? _theme.borderHairline : Color.gray);

                string label = die.Used
                    ? "—"
                    : isLocked
                        ? $"KİLİT\n+{die.Value}"
                        : isPoisoned
                            ? $"ZEHİR\n+{die.Value}"
                            : $"+{die.Value}";

                string capturedId = die.Id;
                CreateActionButton(
                    diceButtonsRoot,
                    label,
                    !die.Used,
                    border,
                    58f,
                    () =>
                    {
                        if (isLocked)
                        {
                            _inspectedLockedDieId = _inspectedLockedDieId == capturedId ? null : capturedId;
                            OnDieSelected?.Invoke(null);
                        }
                        else
                        {
                            _inspectedLockedDieId = null;
                            OnDieSelected?.Invoke(isSel ? null : capturedId);
                        }
                    });
            }
        }

        private void RebuildActionsRow(GameState state, ForesightPool pool, ForesightDie selected)
        {
            if (actionsRowRoot == null) return;
            ClearChildren(actionsRowRoot);

            Color gold = _theme != null ? _theme.accentPrimary : new Color(0.78f, 0.61f, 0.24f);
            Color crimson = _theme != null ? _theme.accentDanger : new Color(0.72f, 0.16f, 0.18f);
            Color ice = _theme != null ? _theme.statusLockedDie : new Color(0.22f, 0.74f, 0.97f);

            // 1. Locked die shatter prompt ("3 HP ile Kilidi Kır")
            if (!string.IsNullOrEmpty(_inspectedLockedDieId))
            {
                string lockId = _inspectedLockedDieId;
                bool canPay = state.Hero.Hp > ForesightPool.LockBreakHpCost;
                CreateActionButton(actionsRowRoot, $"{ForesightPool.LockBreakHpCost} HP ile Kilidi Kır", canPay, crimson, 145f, () =>
                {
                    _inspectedLockedDieId = null;
                    OnBreakLockRequested?.Invoke(lockId);
                });
                return;
            }

            // 2. Büyücü Konseyi High Rep free lowest-die reroll
            if (FactionSystem.HasHighReputation(state.Reputation, FactionId.Mages) && !pool.MageRerollUsedThisCycle)
            {
                CreateActionButton(actionsRowRoot, "En Düşüğü Yenile", true, ice, 125f, () => OnMageFreeRerollRequested?.Invoke());
            }

            if (selected == null) return;

            // 3. Usage modes
            CreateActionButton(actionsRowRoot, $"d20 (+{selected.Value})", true, gold, 84f, () => OnModeSelected?.Invoke(ForesightUseMode.D20Boost));

            if (state.Combat.IsActive)
            {
                bool allowPower = D20Engine.GetStanceRules(state.Combat.Stance).AllowExtraPowerDamage;
                CreateActionButton(
                    actionsRowRoot,
                    allowPower ? $"Ek Güç (+{selected.Value})" : "Ek Güç Kapalı",
                    allowPower,
                    crimson,
                    110f,
                    () => OnModeSelected?.Invoke(ForesightUseMode.CombatDamage));
            }
            else
            {
                CreateActionButton(actionsRowRoot, $"İndirim (-{selected.Value * 5}G)", true, gold, 110f, () => OnModeSelected?.Invoke(ForesightUseMode.TradeDiscount));
            }

            // 4. Class Dice Manipulation Actions
            var cls = state.Hero.ClassId;
            if (cls == HeroClassId.Knight || cls == HeroClassId.Custom)
            {
                CreateActionButton(actionsRowRoot, "+1 (-2 HP)", state.Hero.Hp > 2 && selected.Value < 6, gold, 82f, () => OnWarriorBoostRequested?.Invoke(selected.Id, 1));
                CreateActionButton(actionsRowRoot, "+2 (-4 HP)", state.Hero.Hp > 4 && selected.Value < 6, gold, 82f, () => OnWarriorBoostRequested?.Invoke(selected.Id, 2));
            }
            if (cls == HeroClassId.Rogue || cls == HeroClassId.Custom)
            {
                CreateActionButton(actionsRowRoot, $"Ters ({7 - selected.Value})", true, gold, 74f, () => OnRogueFlipRequested?.Invoke(selected.Id));
                CreateActionButton(actionsRowRoot, "Böl", selected.Value >= 2, gold, 52f, () => OnRogueSplitRequested?.Invoke(selected.Id));
            }
            if (cls == HeroClassId.Mage || cls == HeroClassId.Custom)
            {
                ForesightDie partner = null;
                foreach (var d in pool.Dice)
                {
                    if (!d.Used && d.Status != ForesightDieStatus.Locked && d.Id != selected.Id)
                    {
                        partner = d;
                        break;
                    }
                }
                CreateActionButton(actionsRowRoot, "Birleştir", partner != null, ice, 78f, () =>
                {
                    if (partner != null) OnMageCombineRequested?.Invoke(selected.Id, partner.Id);
                });
            }
            if (cls == HeroClassId.Bard || cls == HeroClassId.Custom)
            {
                CreateActionButton(actionsRowRoot, "Saat -1", true, gold, 68f, () => OnBardRewindRequested?.Invoke(selected.Id));
                CreateActionButton(actionsRowRoot, "2× Sosyal", !selected.SocialAmplified, gold, 78f, () => OnBardAmplifyRequested?.Invoke(selected.Id));
            }
        }

        private void CreateActionButton(
            Transform parent,
            string text,
            bool interactable,
            Color borderColor,
            float width,
            Action onClick)
        {
            var go = new GameObject("Btn_" + text);
            go.transform.SetParent(parent, false);

            var bg = go.AddComponent<Image>();
            bg.color = _theme != null ? _theme.elevatedPanel : new Color(0.13f, 0.12f, 0.17f, 0.94f);

            var outline = go.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.effectColor = borderColor;

            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = 32f;

            var btn = go.AddComponent<Button>();
            btn.interactable = interactable;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(go.transform, false);
            var txt = txtGo.AddComponent<Text>();
            txt.text = text;
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 11;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = interactable
                ? (_theme != null ? _theme.textPrimary : Color.white)
                : (_theme != null ? _theme.textMuted : Color.gray);

            var rt = txt.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void ClearChildren(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
                Destroy(root.GetChild(i).gameObject);
        }
    }
}
