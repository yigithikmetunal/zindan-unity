using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Zindan.Core;

namespace Zindan.Stage
{
    /// <summary>
    /// Listens to ClockManager's Ejderha'nın Uyanışı (Dragon Awakening) stage (0, 2, 4, 6, 8)
    /// and smoothly lerps URP Global Volume (Vignette & ColorAdjustments) plus ash/ember
    /// particle emission rate without sacrificing UI/text readability.
    /// </summary>
    public sealed class AwakeningAtmosphereController : MonoBehaviour
    {
        [Header("URP Post-Processing & Particles")]
        [SerializeField] private Volume globalVolume;
        [SerializeField] private ParticleSystem ashEmberParticles;
        [SerializeField, Min(0.2f)] private float lerpSpeed = 2.2f;

        [Header("Stage Targets (0, 2, 4, 6, 8)")]
        [SerializeField] private Color calmVignetteColor = new Color(0.05f, 0.04f, 0.07f, 1f);
        [SerializeField] private Color crimsonVignetteColor = new Color(0.58f, 0.09f, 0.11f, 1f);
        [SerializeField] private Color neutralColorFilter = Color.white;
        [SerializeField] private Color emberColorFilter = new Color(1.0f, 0.86f, 0.82f, 1f);

        private ClockManager _clockManager;
        private Vignette _vignette;
        private ColorAdjustments _colorAdjustments;

        private int _currentStage;
        private float _targetVignetteIntensity = 0.18f;
        private Color _targetVignetteColor;
        private Color _targetColorFilter = Color.white;
        private float _targetSaturation;
        private float _targetEmissionRate;

        public int CurrentStage => _currentStage;

        private void Awake()
        {
            _targetVignetteColor = calmVignetteColor;
            CacheVolumeOverrides();
            SetAwakeningStage(0, immediate: true);
        }

        private void OnDestroy()
        {
            if (_clockManager != null)
            {
                _clockManager.OnClockEventTriggered -= HandleClockEvent;
            }
        }

        private void CacheVolumeOverrides()
        {
            if (globalVolume == null || globalVolume.profile == null) return;
            globalVolume.profile.TryGet(out _vignette);
            globalVolume.profile.TryGet(out _colorAdjustments);
        }

        public void Bind(ClockManager clockManager)
        {
            if (_clockManager != null)
            {
                _clockManager.OnClockEventTriggered -= HandleClockEvent;
            }

            _clockManager = clockManager;
            if (_clockManager != null)
            {
                _clockManager.OnClockEventTriggered += HandleClockEvent;
                RefreshFromClockManager();
            }
        }

        public void RefreshFromClockManager()
        {
            if (_clockManager == null) return;
            SetAwakeningStage(_clockManager.GetDragonAwakeningAtmosphereStage());
        }

        private void HandleClockEvent(string eventId)
        {
            RefreshFromClockManager();
        }

        public void SetAwakeningStage(int stage, bool immediate = false)
        {
            _currentStage = stage;

            switch (stage)
            {
                case 0:
                case 2:
                    _targetVignetteIntensity = stage == 2 ? 0.22f : 0.18f;
                    _targetVignetteColor = calmVignetteColor;
                    _targetColorFilter = neutralColorFilter;
                    _targetSaturation = 0f;
                    _targetEmissionRate = stage == 2 ? 4f : 0f;
                    break;
                case 4:
                    _targetVignetteIntensity = 0.29f;
                    _targetVignetteColor = Color.Lerp(calmVignetteColor, crimsonVignetteColor, 0.45f);
                    _targetColorFilter = Color.Lerp(neutralColorFilter, emberColorFilter, 0.30f);
                    _targetSaturation = 4f;
                    _targetEmissionRate = 12f;
                    break;
                case 6:
                    _targetVignetteIntensity = 0.37f;
                    _targetVignetteColor = Color.Lerp(calmVignetteColor, crimsonVignetteColor, 0.78f);
                    _targetColorFilter = Color.Lerp(neutralColorFilter, emberColorFilter, 0.65f);
                    _targetSaturation = 9f;
                    _targetEmissionRate = 28f;
                    break;
                default: // 8
                    _targetVignetteIntensity = 0.45f;
                    _targetVignetteColor = crimsonVignetteColor;
                    _targetColorFilter = emberColorFilter;
                    _targetSaturation = 14f;
                    _targetEmissionRate = 55f;
                    break;
            }

            if (immediate)
            {
                ApplyLerp(1f);
            }
        }

        private void Update()
        {
            float t = 1f - Mathf.Exp(-lerpSpeed * Time.deltaTime);
            ApplyLerp(t);
        }

        private void ApplyLerp(float t)
        {
            if (_vignette != null)
            {
                _vignette.intensity.overrideState = true;
                _vignette.color.overrideState = true;
                _vignette.intensity.value = Mathf.Lerp(_vignette.intensity.value, _targetVignetteIntensity, t);
                _vignette.color.value = Color.Lerp(_vignette.color.value, _targetVignetteColor, t);
            }

            if (_colorAdjustments != null)
            {
                _colorAdjustments.colorFilter.overrideState = true;
                _colorAdjustments.saturation.overrideState = true;
                _colorAdjustments.colorFilter.value = Color.Lerp(_colorAdjustments.colorFilter.value, _targetColorFilter, t);
                _colorAdjustments.saturation.value = Mathf.Lerp(_colorAdjustments.saturation.value, _targetSaturation, t);
            }

            if (ashEmberParticles != null)
            {
                var emission = ashEmberParticles.emission;
                float currentRate = emission.rateOverTimeMultiplier;
                emission.rateOverTimeMultiplier = Mathf.Lerp(currentRate, _targetEmissionRate, t);
            }
        }
    }
}
