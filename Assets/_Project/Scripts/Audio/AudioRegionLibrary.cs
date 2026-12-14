using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zindan.Audio
{
    [Serializable]
    public sealed class RegionAmbienceEntry
    {
        public string regionId = "tavern";
        public AudioClip ambienceLoop;
        [Range(0f, 1f)] public float targetVolume = 0.75f;
    }

    /// <summary>
    /// ScriptableObject catalog for region ambience loops, base/tension music layers,
    /// and tabletop interaction SFX clips.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioRegionLibrary", menuName = "Zindan/Audio/Audio Region Library")]
    public sealed class AudioRegionLibrary : ScriptableObject
    {
        [Header("5 Region Ambience Loops")]
        public List<RegionAmbienceEntry> regionAmbiences = new List<RegionAmbienceEntry>();

        [Header("Music & Dragon Awakening Tension Layer")]
        public AudioClip baseMusicLoop;
        public AudioClip awakeningTensionLoop;

        [Header("Tabletop & Core Interaction SFX")]
        public AudioClip diceRollSfx;
        public AudioClip nat20CritSfx;
        public AudioClip nat1FailSfx;
        public AudioClip clockBellSfx;
        public AudioClip scarTraumaSfx;
        public AudioClip lockBreakSfx;
        public AudioClip pageTurnSfx;
        public AudioClip combatHitSfx;
        public AudioClip coinClinkSfx;

        public RegionAmbienceEntry FindRegionAmbience(string regionId)
        {
            for (int i = 0; i < regionAmbiences.Count; i++)
            {
                if (regionAmbiences[i] != null && regionAmbiences[i].regionId == regionId)
                    return regionAmbiences[i];
            }
            return null;
        }
    }
}
