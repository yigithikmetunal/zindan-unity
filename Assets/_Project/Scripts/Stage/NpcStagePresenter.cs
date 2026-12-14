using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Zindan.Stage
{
    /// <summary>
    /// Presents NPCs (Alaric, Brokk, Lyra, Vaelgor) and combat enemies face-to-face on the 2.5D stage.
    /// Renders with a 2D URP Lit Sprite material so ambient/fireplace/lava Light2D illuminates the character.
    /// Includes smooth entrance, subtle idle breathing, speaking highlight, and combat hit shake/crimson flash.
    /// </summary>
    public sealed class NpcStagePresenter : MonoBehaviour
    {
        private static readonly int NormalMapPropId = Shader.PropertyToID("_NormalMap");

        [Header("References")]
        [SerializeField] private SpriteRenderer characterRenderer;
        [SerializeField] private Material defaultLitSpriteMaterial;
        [SerializeField] private StageCameraRig cameraRig;

        [Header("Animation & Feedback")]
        [SerializeField, Min(0.05f)] private float entranceDuration = 0.34f;
        [SerializeField] private float entranceSlideDistance = 0.45f;
        [SerializeField] private Color damageFlashColor = new Color(0.86f, 0.15f, 0.15f, 1f);
        [SerializeField, Min(0.05f)] private float damageReactionDuration = 0.28f;
        [SerializeField] private float damageShakeAmount = 0.18f;
        [SerializeField] private Color idleDimMultiplier = new Color(0.86f, 0.84f, 0.88f, 1f);

        [Header("Registered NPC / Enemy Profiles")]
        [SerializeField] private List<NpcVisualProfile> profiles = new List<NpcVisualProfile>();

        private MaterialPropertyBlock _mpb;
        private NpcVisualProfile _activeProfile;
        private Vector3 _baseLocalPosition;
        private Vector3 _baseLocalScale = Vector3.one;
        private bool _isVisible;
        private bool _isSpeaking = true;
        private float _visibilityAlpha;
        private float _entranceProgress = 1f;
        private Coroutine _transitionRoutine;
        private Coroutine _damageRoutine;
        private Vector3 _damageShakeOffset;
        private float _damageFlashBlend;

        public NpcVisualProfile ActiveProfile => _activeProfile;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (characterRenderer != null)
            {
                if (defaultLitSpriteMaterial != null)
                    characterRenderer.sharedMaterial = defaultLitSpriteMaterial;
                SetRendererAlpha(0f);
                characterRenderer.enabled = false;
            }
        }

        public void RegisterProfile(NpcVisualProfile profile)
        {
            if (profile != null && !profiles.Contains(profile))
            {
                profiles.Add(profile);
            }
        }

        public NpcVisualProfile FindProfileById(string characterId)
        {
            for (int i = 0; i < profiles.Count; i++)
            {
                if (profiles[i] != null && profiles[i].characterId == characterId)
                    return profiles[i];
            }
            return null;
        }

        public void ShowCharacter(string characterId, bool isCombat = false)
        {
            var profile = FindProfileById(characterId);
            if (profile != null)
            {
                ShowCharacter(profile, isCombat);
            }
        }

        public void ShowCharacter(NpcVisualProfile profile, bool isCombat = false)
        {
            if (profile == null || characterRenderer == null) return;

            _activeProfile = profile;
            _isVisible = true;
            _isSpeaking = true;
            _damageFlashBlend = 0f;
            _damageShakeOffset = Vector3.zero;

            characterRenderer.enabled = true;
            characterRenderer.sprite = profile.portraitSprite;

            if (profile.litMaterialOverride != null)
                characterRenderer.sharedMaterial = profile.litMaterialOverride;
            else if (defaultLitSpriteMaterial != null)
                characterRenderer.sharedMaterial = defaultLitSpriteMaterial;

            if (profile.optionalNormalMap != null)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                characterRenderer.GetPropertyBlock(_mpb);
                _mpb.SetTexture(NormalMapPropId, profile.optionalNormalMap);
                characterRenderer.SetPropertyBlock(_mpb);
            }

            _baseLocalPosition = new Vector3(profile.stageLocalOffset.x, profile.stageLocalOffset.y, 0f);
            _baseLocalScale = new Vector3(
                Mathf.Approximately(profile.stageScale.x, 0f) ? 1f : profile.stageScale.x,
                Mathf.Approximately(profile.stageScale.y, 0f) ? 1f : profile.stageScale.y,
                1f);

            if (cameraRig != null)
            {
                if (isCombat) cameraRig.EnterCombatFocus(profile.cameraFocusOffset);
                else cameraRig.EnterDialogueFocus(profile.cameraFocusOffset);
            }

            if (_transitionRoutine != null) StopCoroutine(_transitionRoutine);
            _transitionRoutine = StartCoroutine(AnimateEntranceRoutine());
        }

        public void HideCharacter()
        {
            if (!_isVisible) return;
            _isVisible = false;

            if (cameraRig != null) cameraRig.ExitFocus();

            if (_transitionRoutine != null) StopCoroutine(_transitionRoutine);
            _transitionRoutine = StartCoroutine(AnimateExitRoutine());
        }

        public void SetSpeaking(bool speaking)
        {
            _isSpeaking = speaking;
        }

        /// <summary>
        /// Plays a crisp horizontal impact shake + crimson flash when the enemy/character takes damage.
        /// </summary>
        public void PlayDamageReaction()
        {
            if (!_isVisible || characterRenderer == null) return;
            if (_damageRoutine != null) StopCoroutine(_damageRoutine);
            _damageRoutine = StartCoroutine(DamageReactionRoutine());

            if (cameraRig != null)
            {
                cameraRig.TriggerShake(0.14f, 0.2f);
            }
        }

        private IEnumerator AnimateEntranceRoutine()
        {
            float elapsed = 0f;
            _entranceProgress = 0f;
            while (elapsed < entranceDuration)
            {
                elapsed += Time.deltaTime;
                _entranceProgress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / entranceDuration));
                _visibilityAlpha = _entranceProgress;
                yield return null;
            }
            _entranceProgress = 1f;
            _visibilityAlpha = 1f;
            _transitionRoutine = null;
        }

        private IEnumerator AnimateExitRoutine()
        {
            float elapsed = 0f;
            float startAlpha = _visibilityAlpha;
            float exitDuration = entranceDuration * 0.75f;
            while (elapsed < exitDuration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(elapsed / exitDuration);
                _visibilityAlpha = Mathf.Lerp(startAlpha, 0f, k);
                yield return null;
            }
            _visibilityAlpha = 0f;
            SetRendererAlpha(0f);
            if (characterRenderer != null) characterRenderer.enabled = false;
            _activeProfile = null;
            _transitionRoutine = null;
        }

        private IEnumerator DamageReactionRoutine()
        {
            float elapsed = 0f;
            while (elapsed < damageReactionDuration)
            {
                elapsed += Time.deltaTime;
                float norm = Mathf.Clamp01(elapsed / damageReactionDuration);
                float damper = 1f - norm;
                float shakeX = Mathf.Sin(norm * Mathf.PI * 6f) * damageShakeAmount * damper;
                _damageShakeOffset = new Vector3(shakeX, 0f, 0f);
                _damageFlashBlend = damper;
                yield return null;
            }
            _damageShakeOffset = Vector3.zero;
            _damageFlashBlend = 0f;
            _damageRoutine = null;
        }

        private void Update()
        {
            if (characterRenderer == null || !characterRenderer.enabled || _activeProfile == null)
                return;

            // Idle breathing animation (subtle vertical scale + slight rise)
            float breathWave = Mathf.Sin(Time.time * _activeProfile.breathingSpeed);
            float breathScaleY = 1f + breathWave * _activeProfile.breathingAmplitude;
            float breathOffsetY = breathWave * (_activeProfile.breathingAmplitude * 1.4f);

            float slideOffsetY = (1f - _entranceProgress) * -entranceSlideDistance;
            float entranceScale = Mathf.Lerp(0.95f, 1f, _entranceProgress);

            characterRenderer.transform.localPosition =
                _baseLocalPosition + new Vector3(0f, breathOffsetY + slideOffsetY, 0f) + _damageShakeOffset;

            characterRenderer.transform.localScale = new Vector3(
                _baseLocalScale.x * entranceScale,
                _baseLocalScale.y * entranceScale * breathScaleY,
                1f);

            Color targetTint = _isSpeaking
                ? _activeProfile.speakingHighlightTint
                : (_activeProfile.baseTint * idleDimMultiplier);
            Color finalColor = Color.Lerp(targetTint, damageFlashColor, _damageFlashBlend);
            finalColor.a = Mathf.Clamp01(_visibilityAlpha);
            characterRenderer.color = finalColor;
        }

        private void SetRendererAlpha(float alpha)
        {
            if (characterRenderer == null) return;
            var c = characterRenderer.color;
            c.a = Mathf.Clamp01(alpha);
            characterRenderer.color = c;
        }
    }
}
