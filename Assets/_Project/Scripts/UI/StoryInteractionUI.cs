using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Zindan.Core;

namespace Zindan.UI
{
    /// <summary>
    /// Non-intrusive bottom-center Story & Dialogue overlay (max-width ~760px) keeping
    /// the 2.5D Living Stage and face-to-face NPC completely unobstructed above.
    /// Highlights Scar-unlocked ([İz: ...]) and Clue-unlocked ([Kanıt: ...]) choices
    /// with distinct crimson/gold framing.
    /// </summary>
    public sealed class StoryInteractionUI : MonoBehaviour, IThemeableUI
    {
        [Header("Themeable Surfaces")]
        [SerializeField] private Image panelBackground;
        [SerializeField] private Image panelBorder;

        [Header("Narrative Elements")]
        [SerializeField] private Text speakerTagText;
        [SerializeField] private Text titleText;
        [SerializeField] private Text bodyText;
        [SerializeField] private Transform choicesContainer;

        private ThemeProfile _theme;

        public event Action<StoryChoiceData> OnChoiceClicked;

        public void ApplyTheme(ThemeProfile theme)
        {
            _theme = theme;
            if (theme == null) return;

            if (panelBackground != null) panelBackground.color = theme.surfacePanel;
            if (panelBorder != null) panelBorder.color = theme.borderHairline;
            if (speakerTagText != null) speakerTagText.color = theme.accentPrimary;
            if (titleText != null) titleText.color = theme.textPrimary;
            if (bodyText != null) bodyText.color = theme.textPrimary;
        }

        public void RenderNode(
            StoryNodeData node,
            List<StoryChoiceData> visibleChoices,
            GameState state,
            ForesightPool pool,
            StoryEngine engine)
        {
            if (node == null) return;

            if (speakerTagText != null)
            {
                speakerTagText.text = string.IsNullOrEmpty(node.Speaker)
                    ? node.LocationId.ToUpperInvariant()
                    : (string.IsNullOrEmpty(node.SpeakerRole)
                        ? node.Speaker.ToUpperInvariant()
                        : $"{node.Speaker.ToUpperInvariant()} — {node.SpeakerRole}");
            }

            if (titleText != null) titleText.text = node.Title;
            if (bodyText != null) bodyText.text = string.Join("\n\n", node.Paragraphs);

            if (choicesContainer == null) return;
            for (int i = choicesContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(choicesContainer.GetChild(i).gameObject);
            }

            if (visibleChoices == null) return;
            int dialogueThreshold = FactionSystem.GetDialogueFullThreshold(state.CurrentLocationId, state.Reputation);

            foreach (var choice in visibleChoices)
            {
                bool actionable = engine == null || engine.IsChoiceActionable(state, pool, choice);
                CreateChoiceButton(choice, actionable, dialogueThreshold);
            }
        }

        private void CreateChoiceButton(StoryChoiceData choice, bool actionable, int fullThreshold)
        {
            var go = new GameObject("Choice_" + choice.Id);
            go.transform.SetParent(choicesContainer, false);

            bool hasScarCond = choice.Conditions != null && !string.IsNullOrEmpty(choice.Conditions.RequireScar);
            bool hasClueCond = choice.Conditions != null &&
                (!string.IsNullOrEmpty(choice.Conditions.RequireClue) || choice.Conditions.RequireWeaknessFullOrMinClues > 0);

            var bg = go.AddComponent<Image>();
            Color baseBg = _theme != null ? _theme.elevatedPanel : new Color(0.13f, 0.12f, 0.17f, 0.94f);
            bg.color = hasScarCond
                ? Color.Lerp(baseBg, _theme != null ? _theme.accentDanger : Color.red, 0.22f)
                : hasClueCond
                    ? Color.Lerp(baseBg, _theme != null ? _theme.accentPrimary : Color.yellow, 0.16f)
                    : baseBg;

            var outline = go.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.effectColor = hasScarCond
                ? (_theme != null ? _theme.accentDanger : new Color(0.86f, 0.15f, 0.15f, 0.85f))
                : hasClueCond
                    ? (_theme != null ? _theme.accentPrimary : new Color(0.78f, 0.61f, 0.24f, 0.85f))
                    : (_theme != null ? _theme.borderHairline : new Color(0.78f, 0.61f, 0.24f, 0.25f));

            var btn = go.AddComponent<Button>();
            btn.interactable = actionable;
            btn.onClick.AddListener(() => OnChoiceClicked?.Invoke(choice));

            var le = go.AddComponent<LayoutElement>();
            le.minHeight = 40f;

            var txtGo = new GameObject("Text");
            txtGo.transform.SetParent(go.transform, false);
            var txt = txtGo.AddComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 13;
            txt.color = actionable
                ? (_theme != null ? _theme.textPrimary : Color.white)
                : (_theme != null ? _theme.textMuted : Color.gray);
            txt.alignment = TextAnchor.MiddleLeft;

            string prefix = hasScarCond
                ? $"[İZ: {choice.Conditions.RequireScar.ToUpperInvariant()}] "
                : hasClueCond
                    ? "[KANIT / GERÇEK] "
                    : string.Empty;

            string checkSuffix = choice.Check != null
                ? $"  [1d20 {choice.Check.SkillLabel} • {fullThreshold}+ Tam]"
                : string.Empty;

            txt.text = $"{prefix}{choice.Text}{checkSuffix}";

            var rt = txt.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(12f, 6f);
            rt.offsetMax = new Vector2(-12f, -6f);
        }
    }
}
