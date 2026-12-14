using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Zindan.Stage
{
    /// <summary>
    /// 3-Layer 2.5D Parallax Stage Controller (Background, Midground, Foreground + Character/NPC layer).
    /// Reads PC mouse pointer offset from screen center (or mobile tilt / subtle ambient breathing sway),
    /// smoothly shifts layers via Mathf.SmoothDamp, and orchestrates smooth region crossfade transitions.
    /// </summary>
    public sealed class ParallaxStageController : MonoBehaviour
    {
        private static readonly int NormalMapPropId = Shader.PropertyToID("_NormalMap");

        [Header("Depth Layer Transforms")]
        [SerializeField] private Transform backgroundLayer;
        [SerializeField] private Transform midgroundLayer;
        [SerializeField] private Transform foregroundLayer;
        [SerializeField] private Transform characterLayer;

        [Header("Depth Layer SpriteRenderers")]
        [SerializeField] private SpriteRenderer backgroundRenderer;
        [SerializeField] private SpriteRenderer midgroundRenderer;
        [SerializeField] private SpriteRenderer foregroundRenderer;
        [SerializeField] private Material defaultLitSpriteMaterial;

        [Header("Parallax Weights & Smoothing")]
        [SerializeField] private Vector2 maxParallaxShift = new Vector2(0.85f, 0.32f);
        [SerializeField, Range(0f, 1.5f)] private float backgroundWeight = 0.20f;
        [SerializeField, Range(0f, 1.5f)] private float midgroundWeight = 0.52f;
        [SerializeField, Range(0f, 1.5f)] private float foregroundWeight = 0.92f;
        [SerializeField, Range(0f, 1.5f)] private float characterWeight = 0.34f;
        [SerializeField, Min(0.02f)] private float smoothTime = 0.22f;

        [Header("Ambient Sway / Mobile Tilt")]
        [SerializeField] private bool enableAmbientSway = true;
        [SerializeField, Range(0f, 0.4f)] private float ambientSwayAmount = 0.08f;
        [SerializeField, Min(0.1f)] private float ambientSwaySpeed = 0.45f;
        [SerializeField] private bool enableMobileTilt = true;

        [Header("2D URP Lighting & Particles")]
        [SerializeField] private Camera stageCamera;
        [SerializeField] private Light2D globalLight2D;
        [SerializeField] private Transform accentLightsRoot;
        [SerializeField] private Transform particlesRoot;

        [Header("Region Transition Crossfade")]
        [SerializeField] private CanvasGroup transitionFadeOverlay;
        [SerializeField, Min(0.1f)] private float defaultFadeDuration = 0.45f;

        [Header("Available Region Profiles")]
        [SerializeField] private List<RegionVisualProfile> regionProfiles = new List<RegionVisualProfile>();

        private readonly List<FlickerLight2D> _spawnedLights = new List<FlickerLight2D>();
        private GameObject _activeParticlesInstance;
        private MaterialPropertyBlock _mpb;

        private Vector3 _bgBasePos;
        private Vector3 _mgBasePos;
        private Vector3 _fgBasePos;
        private Vector3 _charBasePos;

        private Vector2 _currentNormalizedInput;
        private Vector2 _smoothVelocity;
        private Coroutine _transitionRoutine;

        public RegionVisualProfile CurrentProfile { get; private set; }
        public event Action<RegionVisualProfile> OnRegionLoaded;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (stageCamera == null) stageCamera = Camera.main;

            CacheBasePositions();
        }

        private void Start()
        {
            if (CurrentProfile == null && regionProfiles.Count > 0)
            {
                ApplyRegionImmediate(regionProfiles[0]);
            }
        }

        public void CacheBasePositions()
        {
            if (backgroundLayer != null) _bgBasePos = backgroundLayer.localPosition;
            if (midgroundLayer != null) _mgBasePos = midgroundLayer.localPosition;
            if (foregroundLayer != null) _fgBasePos = foregroundLayer.localPosition;
            if (characterLayer != null) _charBasePos = characterLayer.localPosition;
        }

        public void RegisterProfile(RegionVisualProfile profile)
        {
            if (profile != null && !regionProfiles.Contains(profile))
            {
                regionProfiles.Add(profile);
            }
        }

        public RegionVisualProfile FindProfileById(string regionId)
        {
            for (int i = 0; i < regionProfiles.Count; i++)
            {
                if (regionProfiles[i] != null && regionProfiles[i].regionId == regionId)
                    return regionProfiles[i];
            }
            return null;
        }

        public void TransitionToRegion(string regionId, float fadeDuration = -1f)
        {
            var profile = FindProfileById(regionId);
            if (profile != null)
            {
                TransitionToRegion(profile, fadeDuration);
            }
        }

        /// <summary>
        /// Smoothly crossfades the screen to dark, swaps all 3 depth layers, lighting,
        /// and ambient particles, then reveals the new region.
        /// </summary>
        public void TransitionToRegion(RegionVisualProfile profile, float fadeDuration = -1f)
        {
            if (profile == null) return;
            float duration = fadeDuration > 0f ? fadeDuration : defaultFadeDuration;

            if (_transitionRoutine != null) StopCoroutine(_transitionRoutine);
            _transitionRoutine = StartCoroutine(RegionTransitionEffectRoutine(profile, duration));
        }

        public void ApplyRegionImmediate(RegionVisualProfile profile)
        {
            if (profile == null) return;
            CurrentProfile = profile;

            ApplyLayerVisual(backgroundRenderer, backgroundLayer, profile.backgroundLayer, ref _bgBasePos);
            ApplyLayerVisual(midgroundRenderer, midgroundLayer, profile.midgroundLayer, ref _mgBasePos);
            ApplyLayerVisual(foregroundRenderer, foregroundLayer, profile.foregroundLayer, ref _fgBasePos);

            if (stageCamera != null)
            {
                stageCamera.backgroundColor = profile.cameraBackgroundColor;
            }

            if (globalLight2D != null)
            {
                globalLight2D.color = profile.globalLightColor;
                globalLight2D.intensity = profile.globalLightIntensity;
            }

            RebuildAccentLights(profile.accentLights);
            RebuildAmbientParticles(profile.ambientParticlesPrefab);

            OnRegionLoaded?.Invoke(profile);
        }

        private IEnumerator RegionTransitionEffectRoutine(RegionVisualProfile profile, float halfDuration)
        {
            if (transitionFadeOverlay != null)
            {
                yield return FadeCanvasGroup(transitionFadeOverlay, transitionFadeOverlay.alpha, 1f, halfDuration);
            }

            ApplyRegionImmediate(profile);

            if (transitionFadeOverlay != null)
            {
                yield return FadeCanvasGroup(transitionFadeOverlay, 1f, 0f, halfDuration);
            }

            _transitionRoutine = null;
        }

        private static IEnumerator FadeCanvasGroup(CanvasGroup group, float from, float to, float duration)
        {
            float elapsed = 0f;
            group.alpha = from;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                group.alpha = Mathf.Lerp(from, to, k);
                yield return null;
            }
            group.alpha = to;
        }

        private void ApplyLayerVisual(
            SpriteRenderer renderer,
            Transform layerTransform,
            StageLayerVisual visual,
            ref Vector3 cachedBasePos)
        {
            if (renderer == null || visual == null) return;

            renderer.sprite = visual.sprite;
            renderer.color = visual.tint;

            if (visual.materialOverride != null)
                renderer.sharedMaterial = visual.materialOverride;
            else if (defaultLitSpriteMaterial != null)
                renderer.sharedMaterial = defaultLitSpriteMaterial;

            if (visual.normalMap != null)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(_mpb);
                _mpb.SetTexture(NormalMapPropId, visual.normalMap);
                renderer.SetPropertyBlock(_mpb);
            }

            if (layerTransform != null)
            {
                cachedBasePos = new Vector3(visual.localOffset.x, visual.localOffset.y, cachedBasePos.z);
                layerTransform.localPosition = cachedBasePos;
                layerTransform.localScale = new Vector3(
                    Mathf.Approximately(visual.localScale.x, 0f) ? 1f : visual.localScale.x,
                    Mathf.Approximately(visual.localScale.y, 0f) ? 1f : visual.localScale.y,
                    1f);
            }
        }

        private void RebuildAccentLights(List<PointLight2DPreset> presets)
        {
            for (int i = 0; i < _spawnedLights.Count; i++)
            {
                if (_spawnedLights[i] != null)
                    Destroy(_spawnedLights[i].gameObject);
            }
            _spawnedLights.Clear();

            if (presets == null || accentLightsRoot == null) return;

            foreach (var preset in presets)
            {
                var go = new GameObject(string.IsNullOrEmpty(preset.lightName) ? "AccentLight2D" : preset.lightName);
                go.transform.SetParent(accentLightsRoot, false);
                var l2d = go.AddComponent<Light2D>();
                l2d.lightType = Light2D.LightType.Point;
                var flicker = go.AddComponent<FlickerLight2D>();
                flicker.ApplyPreset(preset);
                _spawnedLights.Add(flicker);
            }
        }

        private void RebuildAmbientParticles(GameObject prefab)
        {
            if (_activeParticlesInstance != null)
            {
                Destroy(_activeParticlesInstance);
                _activeParticlesInstance = null;
            }

            if (prefab != null && particlesRoot != null)
            {
                _activeParticlesInstance = Instantiate(prefab, particlesRoot);
                _activeParticlesInstance.transform.localPosition = Vector3.zero;
            }
        }

        private void Update()
        {
            Vector2 targetInput = SampleParallaxInput();

            float nx = Mathf.SmoothDamp(_currentNormalizedInput.x, targetInput.x, ref _smoothVelocity.x, smoothTime);
            float ny = Mathf.SmoothDamp(_currentNormalizedInput.y, targetInput.y, ref _smoothVelocity.y, smoothTime);
            _currentNormalizedInput = new Vector2(nx, ny);

            ApplyLayerOffset(backgroundLayer, _bgBasePos, backgroundWeight);
            ApplyLayerOffset(midgroundLayer, _mgBasePos, midgroundWeight);
            ApplyLayerOffset(foregroundLayer, _fgBasePos, foregroundWeight);
            ApplyLayerOffset(characterLayer, _charBasePos, characterWeight);
        }

        private void ApplyLayerOffset(Transform layer, Vector3 basePos, float weight)
        {
            if (layer == null) return;
            float ox = -_currentNormalizedInput.x * maxParallaxShift.x * weight;
            float oy = -_currentNormalizedInput.y * maxParallaxShift.y * weight;
            layer.localPosition = new Vector3(basePos.x + ox, basePos.y + oy, basePos.z);
        }

        private Vector2 SampleParallaxInput()
        {
            Vector2 input = Vector2.zero;

            if (Application.isMobilePlatform && enableMobileTilt)
            {
                Vector3 acc = Vector3.zero;
#if ENABLE_INPUT_SYSTEM
                if (Accelerometer.current != null)
                {
                    if (!Accelerometer.current.enabled) InputSystem.EnableDevice(Accelerometer.current);
                    acc = Accelerometer.current.acceleration.ReadValue();
                }
#else
                acc = Input.acceleration;
#endif
                input = new Vector2(Mathf.Clamp(acc.x * 1.6f, -1f, 1f), Mathf.Clamp((acc.y + 0.5f) * 1.4f, -1f, 1f));
            }
            else if (Screen.width > 0 && Screen.height > 0)
            {
                Vector2 mousePos = ReadPointerPosition();
                float mx = (mousePos.x / Screen.width) * 2f - 1f;
                float my = (mousePos.y / Screen.height) * 2f - 1f;
                input = new Vector2(Mathf.Clamp(mx, -1f, 1f), Mathf.Clamp(my, -1f, 1f));
            }

            if (enableAmbientSway)
            {
                float t = Time.time * ambientSwaySpeed;
                input.x = Mathf.Clamp(input.x + Mathf.Sin(t) * ambientSwayAmount, -1f, 1f);
                input.y = Mathf.Clamp(input.y + Mathf.Cos(t * 0.7f) * (ambientSwayAmount * 0.6f), -1f, 1f);
            }

            return input;
        }

        private static Vector2 ReadPointerPosition()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                return Mouse.current.position.ReadValue();
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.mousePosition;
#else
            return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
#endif
        }
    }
}
