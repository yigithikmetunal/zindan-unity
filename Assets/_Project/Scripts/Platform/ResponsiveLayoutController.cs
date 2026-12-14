using System;
using UnityEngine;
using UnityEngine.UI;

namespace Zindan.Platform
{
    /// <summary>
    /// Dual-target Steam (PC) + Mobile (iOS/Android) responsive UI controller:
    /// - Configures CanvasScaler (Scale With Screen Size, 1920x1080).
    /// - Wide / PC mode: pins Left Status Rail visible and enables keyboard shortcuts
    ///   (1-4 dialogue choice, Space roll/fast-forward, M map toggle, Esc menu/back).
    /// - Narrow / Mobile mode: converts Left Status Rail into a slide-out top-corner drawer,
    ///   scales touch buttons to >= 48dp equivalent, and leaves the 2.5D Living Stage unobstructed.
    /// </summary>
    public sealed class ResponsiveLayoutController : MonoBehaviour
    {
        [Header("Canvas & Breakpoint Settings")]
        [SerializeField] private CanvasScaler rootCanvasScaler;
        [SerializeField] private bool simulateMobileInEditor;

        [Header("Status Rail & Mobile Slide-Out Drawer")]
        [SerializeField] private RectTransform statusRailPanel;
        [SerializeField] private Button drawerToggleButton;
        [SerializeField] private GameObject drawerBackdropButtonObj;
        [SerializeField] private float drawerWidth = 310f;
        [SerializeField] private float drawerSlideSpeed = 14f;

        [Header("Story Container & Touch Targets")]
        [SerializeField] private LayoutElement storyPanelMaxWidthElement;
        [SerializeField] private Transform touchTargetsRoot;

        private ResponsiveLayoutProfile _activeProfile;
        private PlatformType _platformType;
        private Vector2Int _lastScreenSize;
        private bool _drawerOpen;
        private float _drawerSlideT;

        public ResponsiveLayoutProfile ActiveProfile => _activeProfile;
        public bool IsMobileMode => _activeProfile != null && _activeProfile.Mode == LayoutMode.NarrowMobile;
        public bool IsDrawerOpen => _drawerOpen;

        public event Action<ResponsiveLayoutProfile> OnLayoutModeChanged;
        public event Action<int> OnDialogueShortcutPressed; // 0..3 for keys 1..4
        public event Action OnRollOrAdvanceShortcutPressed; // Space
        public event Action OnMapShortcutPressed;           // M
        public event Action OnMenuShortcutPressed;          // Esc

        private void Awake()
        {
            _platformType = DetectPlatformType();

            if (drawerToggleButton != null)
                drawerToggleButton.onClick.AddListener(ToggleStatusDrawer);

            if (drawerBackdropButtonObj != null)
            {
                var btn = drawerBackdropButtonObj.GetComponent<Button>();
                if (btn != null) btn.onClick.AddListener(() => SetDrawerOpen(false));
            }

            ConfigureCanvasScaler();
            EvaluateAndApply(force: true);
        }

        private void Update()
        {
            if (_lastScreenSize.x != Screen.width || _lastScreenSize.y != Screen.height)
            {
                EvaluateAndApply(force: false);
            }

            AnimateStatusRailDrawer();
            PollDesktopKeyboardShortcuts();
        }

        public void ToggleStatusDrawer()
        {
            if (!IsMobileMode) return;
            SetDrawerOpen(!_drawerOpen);
        }

        public void SetDrawerOpen(bool open)
        {
            _drawerOpen = open;
            if (drawerBackdropButtonObj != null)
            {
                drawerBackdropButtonObj.SetActive(IsMobileMode && _drawerOpen);
            }
        }

        /// <summary>
        /// Enforces minimum 48dp touch height on interactive buttons inside mobile layout.
        /// Call after dynamically instantiating dialogue/foresight/combat buttons.
        /// </summary>
        public void ApplyTouchTargetSizing(Transform container = null)
        {
            Transform root = container != null ? container : touchTargetsRoot;
            if (root == null || _activeProfile == null) return;

            float minHeight = _activeProfile.MinTouchTargetUnits;
            var buttons = root.GetComponentsInChildren<Button>(includeInactive: true);
            for (int i = 0; i < buttons.Length; i++)
            {
                var le = buttons[i].GetComponent<LayoutElement>();
                if (le == null) le = buttons[i].gameObject.AddComponent<LayoutElement>();
                if (le.minHeight < minHeight) le.minHeight = minHeight;
            }
        }

        private void ConfigureCanvasScaler()
        {
            if (rootCanvasScaler == null) return;
            rootCanvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            rootCanvasScaler.referenceResolution = new Vector2(
                ResponsiveLayoutCalculator.ReferenceWidth,
                ResponsiveLayoutCalculator.ReferenceHeight);
            rootCanvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        }

        private void EvaluateAndApply(bool force)
        {
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            var next = ResponsiveLayoutCalculator.Evaluate(
                Screen.width,
                Screen.height,
                Screen.dpi,
                _platformType,
                simulateMobileInEditor);

            bool changed = force || _activeProfile == null || _activeProfile.Mode != next.Mode;
            _activeProfile = next;

            if (rootCanvasScaler != null)
            {
                rootCanvasScaler.matchWidthOrHeight = next.CanvasMatchWidthOrHeight;
            }

            if (storyPanelMaxWidthElement != null)
            {
                storyPanelMaxWidthElement.preferredWidth = next.StoryPanelMaxWidth;
            }

            if (drawerToggleButton != null)
            {
                drawerToggleButton.gameObject.SetActive(next.UseSlideOutDrawer);
            }

            if (next.StatusRailPinned)
            {
                _drawerOpen = true;
                _drawerSlideT = 1f;
                if (drawerBackdropButtonObj != null) drawerBackdropButtonObj.SetActive(false);
            }
            else if (changed)
            {
                _drawerOpen = false;
                _drawerSlideT = 0f;
                if (drawerBackdropButtonObj != null) drawerBackdropButtonObj.SetActive(false);
            }

            ApplyTouchTargetSizing();

            if (changed)
            {
                OnLayoutModeChanged?.Invoke(_activeProfile);
            }
        }

        private void AnimateStatusRailDrawer()
        {
            if (statusRailPanel == null || _activeProfile == null) return;

            float target = _activeProfile.StatusRailPinned || _drawerOpen ? 1f : 0f;
            float k = 1f - Mathf.Exp(-drawerSlideSpeed * Time.unscaledDeltaTime);
            _drawerSlideT = Mathf.Lerp(_drawerSlideT, target, k);

            float x = Mathf.Lerp(-drawerWidth - 20f, 16f, _drawerSlideT);
            var pos = statusRailPanel.anchoredPosition;
            pos.x = x;
            statusRailPanel.anchoredPosition = pos;
        }

        private void PollDesktopKeyboardShortcuts()
        {
            if (_activeProfile == null || !_activeProfile.EnableKeyboardShortcuts) return;

            if (Input.GetKeyDown(KeyCode.Alpha1)) OnDialogueShortcutPressed?.Invoke(0);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) OnDialogueShortcutPressed?.Invoke(1);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) OnDialogueShortcutPressed?.Invoke(2);
            else if (Input.GetKeyDown(KeyCode.Alpha4)) OnDialogueShortcutPressed?.Invoke(3);
            else if (Input.GetKeyDown(KeyCode.Space)) OnRollOrAdvanceShortcutPressed?.Invoke();
            else if (Input.GetKeyDown(KeyCode.M)) OnMapShortcutPressed?.Invoke();
            else if (Input.GetKeyDown(KeyCode.Escape)) OnMenuShortcutPressed?.Invoke();
        }

        private static PlatformType DetectPlatformType()
        {
#if STEAMWORKS
            return PlatformType.PcSteam;
#elif UNITY_IOS
            return PlatformType.MobileIOS;
#elif UNITY_ANDROID
            return PlatformType.MobileAndroid;
#elif UNITY_EDITOR
            return PlatformType.Editor;
#else
            return PlatformType.DesktopLocal;
#endif
        }
    }
}
