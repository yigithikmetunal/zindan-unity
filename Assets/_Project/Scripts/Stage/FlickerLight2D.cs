using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Zindan.Stage
{
    /// <summary>
    /// Natural Perlin-noise based intensity, radius, and warm-color-temperature flicker
    /// for 2D URP Light2D sources (fireplace, torches, arcane crystals, lava glow).
    /// </summary>
    [RequireComponent(typeof(Light2D))]
    public sealed class FlickerLight2D : MonoBehaviour
    {
        [Header("Base Settings")]
        [SerializeField] private Color baseColor = new Color(1.0f, 0.62f, 0.28f, 1f);
        [SerializeField] private Color warmShiftColor = new Color(1.0f, 0.42f, 0.14f, 1f);
        [SerializeField, Min(0f)] private float baseIntensity = 1.5f;
        [SerializeField, Min(0.1f)] private float baseOuterRadius = 7.5f;

        [Header("Perlin Flicker")]
        [SerializeField] private bool flickerEnabled = true;
        [SerializeField, Min(0.1f)] private float flickerSpeed = 2.4f;
        [SerializeField, Range(0f, 0.6f)] private float intensityAmplitude = 0.18f;
        [SerializeField, Range(0f, 0.25f)] private float radiusAmplitude = 0.05f;

        private Light2D _light2D;
        private float _noiseSeedA;
        private float _noiseSeedB;

        private void Awake()
        {
            _light2D = GetComponent<Light2D>();
            _noiseSeedA = Random.Range(0f, 100f);
            _noiseSeedB = Random.Range(100f, 200f);
        }

        public void ApplyPreset(PointLight2DPreset preset)
        {
            if (preset == null) return;
            if (_light2D == null) _light2D = GetComponent<Light2D>();

            transform.localPosition = preset.localPosition;
            baseColor = preset.baseColor;
            warmShiftColor = preset.warmShiftColor;
            baseIntensity = preset.intensity;
            baseOuterRadius = preset.outerRadius;
            flickerEnabled = preset.enableFlicker;
            flickerSpeed = preset.flickerSpeed;
            intensityAmplitude = preset.flickerAmplitude;

            if (_light2D != null)
            {
                _light2D.lightType = Light2D.LightType.Point;
                _light2D.color = baseColor;
                _light2D.intensity = baseIntensity;
                _light2D.pointLightOuterRadius = preset.outerRadius;
                _light2D.pointLightInnerRadius = Mathf.Min(preset.innerRadius, preset.outerRadius * 0.9f);
            }
        }

        private void Update()
        {
            if (_light2D == null) return;

            if (!flickerEnabled)
            {
                _light2D.intensity = baseIntensity;
                _light2D.color = baseColor;
                _light2D.pointLightOuterRadius = baseOuterRadius;
                return;
            }

            float t = Time.time * flickerSpeed;
            float n1 = Mathf.PerlinNoise(_noiseSeedA, t);
            float n2 = Mathf.PerlinNoise(_noiseSeedB, t * 1.45f);
            float centered = (n1 * 0.65f + n2 * 0.35f) * 2f - 1f; // [-1..1]

            _light2D.intensity = Mathf.Max(0.05f, baseIntensity * (1f + centered * intensityAmplitude));
            _light2D.pointLightOuterRadius = Mathf.Max(0.2f, baseOuterRadius * (1f + centered * radiusAmplitude));
            _light2D.color = Color.Lerp(baseColor, warmShiftColor, Mathf.Clamp01(n2));
        }
    }
}
