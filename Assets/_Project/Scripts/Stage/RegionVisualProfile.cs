using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zindan.Stage
{
    [Serializable]
    public sealed class StageLayerVisual
    {
        public Sprite sprite;
        [Tooltip("Optional normal map texture applied via MaterialPropertyBlock (_NormalMap) for 2D URP Lit depth.")]
        public Texture2D normalMap;
        [Tooltip("Optional custom 2D URP Lit material override.")]
        public Material materialOverride;
        public Color tint = Color.white;
        public Vector2 localOffset = Vector2.zero;
        public Vector2 localScale = Vector2.one;
    }

    [Serializable]
    public sealed class PointLight2DPreset
    {
        public string lightName = "AccentLight";
        public Vector3 localPosition = new Vector3(-2.5f, 0.5f, 0f);
        public Color baseColor = new Color(1.0f, 0.62f, 0.28f, 1f);
        public Color warmShiftColor = new Color(1.0f, 0.45f, 0.16f, 1f);
        [Min(0f)] public float intensity = 1.6f;
        [Min(0.1f)] public float outerRadius = 7.5f;
        [Min(0f)] public float innerRadius = 1.5f;
        public bool enableFlicker = true;
        [Min(0.1f)] public float flickerSpeed = 2.4f;
        [Range(0f, 0.6f)] public float flickerAmplitude = 0.18f;
    }

    /// <summary>
    /// ScriptableObject defining the complete 2.5D visual identity of a Zindan region:
    /// 3 parallax sprite layers (with optional normal maps), 2D URP global & accent lights,
    /// and ambient particle prefab.
    /// </summary>
    [CreateAssetMenu(fileName = "RegionVisualProfile", menuName = "Zindan/Stage/Region Visual Profile")]
    public sealed class RegionVisualProfile : ScriptableObject
    {
        [Header("Identity")]
        public string regionId = "tavern";
        public string displayName = "Altın Kadeh Hanı";

        [Header("3 Depth Parallax Layers")]
        public StageLayerVisual backgroundLayer = new StageLayerVisual();
        public StageLayerVisual midgroundLayer = new StageLayerVisual();
        public StageLayerVisual foregroundLayer = new StageLayerVisual();

        [Header("2D URP Global Lighting")]
        public Color cameraBackgroundColor = new Color(0.055f, 0.051f, 0.067f, 1f);
        public Color globalLightColor = new Color(0.86f, 0.72f, 0.58f, 1f);
        [Range(0f, 2f)] public float globalLightIntensity = 0.55f;

        [Header("2D URP Accent / Flickering Lights")]
        public List<PointLight2DPreset> accentLights = new List<PointLight2DPreset>();

        [Header("Ambient Atmosphere Particles")]
        public GameObject ambientParticlesPrefab;
    }
}
