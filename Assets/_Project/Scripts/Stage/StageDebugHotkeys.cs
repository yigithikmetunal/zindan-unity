using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Zindan.Stage
{
    /// <summary>
    /// Optional PlayMode test driver for inspecting the 2.5D Living Stage immediately:
    /// - 1..5: Crossfade between all 5 regions
    /// - Q / W / E / R: Show Alaric, Brokk, Lyra, Külkanat Vaelgor face-to-face
    /// - Space: Trigger combat hit shake & crimson flash
    /// - A: Cycle Dragon Awakening atmosphere stages (0 -> 2 -> 4 -> 6 -> 8)
    /// - Esc: Return camera to exploration view
    /// </summary>
    public sealed class StageDebugHotkeys : MonoBehaviour
    {
        [SerializeField] private ParallaxStageController parallaxStage;
        [SerializeField] private NpcStagePresenter npcPresenter;
        [SerializeField] private AwakeningAtmosphereController atmosphere;

        private static readonly int[] Stages = { 0, 2, 4, 6, 8 };
        private int _stageIdx;

        private void Update()
        {
            if (WasKeyPressed(KeyCode.Alpha1)) parallaxStage?.TransitionToRegion("tavern");
            if (WasKeyPressed(KeyCode.Alpha2)) parallaxStage?.TransitionToRegion("forest");
            if (WasKeyPressed(KeyCode.Alpha3)) parallaxStage?.TransitionToRegion("mines");
            if (WasKeyPressed(KeyCode.Alpha4)) parallaxStage?.TransitionToRegion("tower");
            if (WasKeyPressed(KeyCode.Alpha5)) parallaxStage?.TransitionToRegion("lair");

            if (WasKeyPressed(KeyCode.Q)) npcPresenter?.ShowCharacter("npc_alaric", isCombat: false);
            if (WasKeyPressed(KeyCode.W)) npcPresenter?.ShowCharacter("npc_brokk", isCombat: false);
            if (WasKeyPressed(KeyCode.E)) npcPresenter?.ShowCharacter("npc_lyra", isCombat: false);
            if (WasKeyPressed(KeyCode.R)) npcPresenter?.ShowCharacter("npc_vaelgor", isCombat: true);
            if (WasKeyPressed(KeyCode.Escape)) npcPresenter?.HideCharacter();
            if (WasKeyPressed(KeyCode.Space)) npcPresenter?.PlayDamageReaction();

            if (WasKeyPressed(KeyCode.A) && atmosphere != null)
            {
                _stageIdx = (_stageIdx + 1) % Stages.Length;
                atmosphere.SetAwakeningStage(Stages[_stageIdx]);
            }
        }

        private static bool WasKeyPressed(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                switch (key)
                {
                    case KeyCode.Alpha1: return Keyboard.current.digit1Key.wasPressedThisFrame;
                    case KeyCode.Alpha2: return Keyboard.current.digit2Key.wasPressedThisFrame;
                    case KeyCode.Alpha3: return Keyboard.current.digit3Key.wasPressedThisFrame;
                    case KeyCode.Alpha4: return Keyboard.current.digit4Key.wasPressedThisFrame;
                    case KeyCode.Alpha5: return Keyboard.current.digit5Key.wasPressedThisFrame;
                    case KeyCode.Q: return Keyboard.current.qKey.wasPressedThisFrame;
                    case KeyCode.W: return Keyboard.current.wKey.wasPressedThisFrame;
                    case KeyCode.E: return Keyboard.current.eKey.wasPressedThisFrame;
                    case KeyCode.R: return Keyboard.current.rKey.wasPressedThisFrame;
                    case KeyCode.A: return Keyboard.current.aKey.wasPressedThisFrame;
                    case KeyCode.Space: return Keyboard.current.spaceKey.wasPressedThisFrame;
                    case KeyCode.Escape: return Keyboard.current.escapeKey.wasPressedThisFrame;
                }
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(key);
#else
            return false;
#endif
        }
    }
}
