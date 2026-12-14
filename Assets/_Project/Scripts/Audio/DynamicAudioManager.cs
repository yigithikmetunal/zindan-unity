using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using Zindan.Core;

namespace Zindan.Audio
{
    /// <summary>
    /// Layered dynamic audio controller using Unity AudioMixer (Master, Ambience, Music, SFX):
    /// - Crossfades region ambience loops on travel (Tavern, Forest, Mines, Tower, Lair).
    /// - Ramps up a secondary low-frequency Dragon Awakening tension/heartbeat layer at 4/8 and 6/8+.
    /// - Subscribes directly to Core ClockManager & ScarManager events for SFX feedback.
    /// </summary>
    public sealed class DynamicAudioManager : MonoBehaviour
    {
        private const string PrefMaster = "Zindan_Vol_Master";
        private const string PrefAmbience = "Zindan_Vol_Ambience";
        private const string PrefMusic = "Zindan_Vol_Music";
        private const string PrefSfx = "Zindan_Vol_Sfx";

        [Header("AudioMixer & Groups")]
        [SerializeField] private AudioMixer masterMixer;
        [SerializeField] private AudioMixerGroup ambienceGroup;
        [SerializeField] private AudioMixerGroup musicGroup;
        [SerializeField] private AudioMixerGroup sfxGroup;

        [Header("Library & Crossfade Settings")]
        [SerializeField] private AudioRegionLibrary library;
        [SerializeField, Min(0.2f)] private float ambienceCrossfadeDuration = 1.25f;
        [SerializeField, Min(0.2f)] private float tensionRampSpeed = 1.6f;

        private AudioSource _ambienceA;
        private AudioSource _ambienceB;
        private bool _usingAmbienceA = true;

        private AudioSource _baseMusicSource;
        private AudioSource _tensionLayerSource;
        private AudioSource _sfxSource;

        private ClockManager _boundClocks;
        private ScarManager _boundScars;
        private Coroutine _ambienceFadeRoutine;
        private float _targetTensionVolume;
        private string _activeRegionId;

        private void Awake()
        {
            _ambienceA = CreateChildSource("Ambience_A", ambienceGroup, loop: true);
            _ambienceB = CreateChildSource("Ambience_B", ambienceGroup, loop: true);
            _baseMusicSource = CreateChildSource("Music_Base", musicGroup, loop: true);
            _tensionLayerSource = CreateChildSource("Music_AwakeningTension", musicGroup, loop: true);
            _sfxSource = CreateChildSource("SFX_OneShot", sfxGroup, loop: false);

            LoadSavedVolumes();
            StartMusicLayersIfAvailable();
        }

        private void OnDestroy()
        {
            UnbindCoreSystems();
        }

        public void BindCoreSystems(ClockManager clocks, ScarManager scars)
        {
            UnbindCoreSystems();

            _boundClocks = clocks;
            _boundScars = scars;

            if (_boundClocks != null)
            {
                _boundClocks.OnClockEventTriggered += HandleClockEvent;
                UpdateTensionFromAwakeningSegments(_boundClocks.GetDragonAwakeningProgress());
            }

            if (_boundScars != null)
            {
                _boundScars.OnScarAwarded += HandleScarAwarded;
                _boundScars.OnGameOverTriggered += HandleGameOver;
            }
        }

        public void UnbindCoreSystems()
        {
            if (_boundClocks != null)
            {
                _boundClocks.OnClockEventTriggered -= HandleClockEvent;
                _boundClocks = null;
            }

            if (_boundScars != null)
            {
                _boundScars.OnScarAwarded -= HandleScarAwarded;
                _boundScars.OnGameOverTriggered -= HandleGameOver;
                _boundScars = null;
            }
        }

        public void CrossfadeRegionAmbience(string regionId, float duration = -1f)
        {
            if (string.IsNullOrEmpty(regionId) || regionId == _activeRegionId) return;
            _activeRegionId = regionId;

            if (library == null) return;
            var entry = library.FindRegionAmbience(regionId);
            float fadeTime = duration > 0f ? duration : ambienceCrossfadeDuration;

            if (_ambienceFadeRoutine != null) StopCoroutine(_ambienceFadeRoutine);
            _ambienceFadeRoutine = StartCoroutine(CrossfadeAmbienceRoutine(entry, fadeTime));
        }

        public void UpdateTensionFromAwakeningSegments(int dragonAwakeningSegments)
        {
            if (dragonAwakeningSegments >= 8) _targetTensionVolume = 0.95f;
            else if (dragonAwakeningSegments >= 6) _targetTensionVolume = 0.72f;
            else if (dragonAwakeningSegments >= 4) _targetTensionVolume = 0.36f;
            else _targetTensionVolume = 0f;
        }

        public void SetChannelVolume(string mixerParamName, float linear01)
        {
            float clamped = Mathf.Clamp(linear01, 0.0001f, 1f);
            float db = Mathf.Log10(clamped) * 20f;
            if (masterMixer != null)
            {
                masterMixer.SetFloat(mixerParamName, db);
            }

            if (mixerParamName == "MasterVolume") PlayerPrefs.SetFloat(PrefMaster, clamped);
            else if (mixerParamName == "AmbienceVolume") PlayerPrefs.SetFloat(PrefAmbience, clamped);
            else if (mixerParamName == "MusicVolume") PlayerPrefs.SetFloat(PrefMusic, clamped);
            else if (mixerParamName == "SfxVolume") PlayerPrefs.SetFloat(PrefSfx, clamped);
            PlayerPrefs.Save();
        }

        // ---- Tabletop SFX Triggers ----
        public void PlayDiceRoll() => PlayOneShot(library != null ? library.diceRollSfx : null, 0.85f);
        public void PlayNatural20() => PlayOneShot(library != null ? library.nat20CritSfx : null, 1.0f);
        public void PlayNatural1() => PlayOneShot(library != null ? library.nat1FailSfx : null, 1.0f);
        public void PlayClockBell() => PlayOneShot(library != null ? library.clockBellSfx : null, 0.9f);
        public void PlayScarTrauma() => PlayOneShot(library != null ? library.scarTraumaSfx : null, 1.0f);
        public void PlayLockBreak() => PlayOneShot(library != null ? library.lockBreakSfx : null, 0.9f);
        public void PlayPageTurn() => PlayOneShot(library != null ? library.pageTurnSfx : null, 0.65f);
        public void PlayCombatHit() => PlayOneShot(library != null ? library.combatHitSfx : null, 0.9f);
        public void PlayCoinClink() => PlayOneShot(library != null ? library.coinClinkSfx : null, 0.8f);

        private void HandleClockEvent(string eventId)
        {
            PlayClockBell();
            if (_boundClocks != null)
            {
                UpdateTensionFromAwakeningSegments(_boundClocks.GetDragonAwakeningProgress());
            }
        }

        private void HandleScarAwarded(ScarData scar)
        {
            PlayScarTrauma();
        }

        private void HandleGameOver(string eventId)
        {
            PlayScarTrauma();
            _targetTensionVolume = 0.95f;
        }

        private void StartMusicLayersIfAvailable()
        {
            if (library == null) return;

            if (library.baseMusicLoop != null)
            {
                _baseMusicSource.clip = library.baseMusicLoop;
                _baseMusicSource.volume = 0.45f;
                _baseMusicSource.Play();
            }

            if (library.awakeningTensionLoop != null)
            {
                _tensionLayerSource.clip = library.awakeningTensionLoop;
                _tensionLayerSource.volume = 0f;
                _tensionLayerSource.Play();
            }
        }

        private IEnumerator CrossfadeAmbienceRoutine(RegionAmbienceEntry nextEntry, float duration)
        {
            var outgoing = _usingAmbienceA ? _ambienceA : _ambienceB;
            var incoming = _usingAmbienceA ? _ambienceB : _ambienceA;
            _usingAmbienceA = !_usingAmbienceA;

            float startOutVol = outgoing.volume;
            float targetInVol = nextEntry != null && nextEntry.ambienceLoop != null ? nextEntry.targetVolume : 0f;

            if (nextEntry != null && nextEntry.ambienceLoop != null)
            {
                incoming.clip = nextEntry.ambienceLoop;
                incoming.volume = 0f;
                incoming.Play();
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(elapsed / duration);
                outgoing.volume = Mathf.Lerp(startOutVol, 0f, k);
                if (incoming.clip != null) incoming.volume = Mathf.Lerp(0f, targetInVol, k);
                yield return null;
            }

            outgoing.volume = 0f;
            outgoing.Stop();
            if (incoming.clip != null) incoming.volume = targetInVol;
            _ambienceFadeRoutine = null;
        }

        private void Update()
        {
            if (_tensionLayerSource != null && _tensionLayerSource.clip != null)
            {
                float k = 1f - Mathf.Exp(-tensionRampSpeed * Time.unscaledDeltaTime);
                _tensionLayerSource.volume = Mathf.Lerp(_tensionLayerSource.volume, _targetTensionVolume, k);
            }
        }

        private void PlayOneShot(AudioClip clip, float volume)
        {
            if (clip == null || _sfxSource == null) return;
            _sfxSource.PlayOneShot(clip, volume);
        }

        private AudioSource CreateChildSource(string name, AudioMixerGroup group, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.outputAudioMixerGroup = group;
            return src;
        }

        private void LoadSavedVolumes()
        {
            SetChannelVolume("MasterVolume", PlayerPrefs.GetFloat(PrefMaster, 0.85f));
            SetChannelVolume("AmbienceVolume", PlayerPrefs.GetFloat(PrefAmbience, 0.80f));
            SetChannelVolume("MusicVolume", PlayerPrefs.GetFloat(PrefMusic, 0.70f));
            SetChannelVolume("SfxVolume", PlayerPrefs.GetFloat(PrefSfx, 0.90f));
        }
    }
}
