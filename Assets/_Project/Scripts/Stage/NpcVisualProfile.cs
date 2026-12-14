using UnityEngine;

namespace Zindan.Stage
{
    /// <summary>
    /// ScriptableObject defining a face-to-face NPC or Enemy visual on the 2.5D stage.
    /// Uses a 2D URP Lit Sprite material so ambient/fireplace/lava Light2D illuminates the character.
    /// </summary>
    [CreateAssetMenu(fileName = "NpcVisualProfile", menuName = "Zindan/Stage/NPC Visual Profile")]
    public sealed class NpcVisualProfile : ScriptableObject
    {
        [Header("Identity")]
        public string characterId = "npc_alaric";
        public string displayName = "Yüzbaşı Alaric";
        public bool isBoss;

        [Header("2D URP Lit Visuals")]
        public Sprite portraitSprite;
        public Texture2D optionalNormalMap;
        public Material litMaterialOverride;
        public Color baseTint = Color.white;
        public Color speakingHighlightTint = new Color(1.12f, 1.08f, 1.02f, 1f);

        [Header("Stage Framing & Idle Motion")]
        public Vector2 stageLocalOffset = new Vector2(0f, -0.35f);
        public Vector2 stageScale = Vector2.one;
        public Vector2 cameraFocusOffset = new Vector2(0f, 0.15f);
        [Range(0f, 0.08f)] public float breathingAmplitude = 0.018f;
        [Range(0.2f, 4f)] public float breathingSpeed = 1.6f;
    }
}
