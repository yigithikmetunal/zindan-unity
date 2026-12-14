using UnityEngine;

namespace Zindan.Platform
{
    /// <summary>
    /// Adjusts a RectTransform to Unity's Screen.safeArea for iOS Notch, Dynamic Island,
    /// rounded corners, and Android gesture navigation bars under a 1920x1080 CanvasScaler.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class MobileSafeArea : MonoBehaviour
    {
        [SerializeField] private bool conformHorizontal = true;
        [SerializeField] private bool conformVertical = true;

        private RectTransform _rectTransform;
        private Rect _lastSafeArea = Rect.zero;
        private Vector2Int _lastScreenSize = Vector2Int.zero;
        private ScreenOrientation _lastOrientation = ScreenOrientation.AutoRotation;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            ApplySafeArea(force: true);
        }

        private void Update()
        {
            if (_lastSafeArea != Screen.safeArea ||
                _lastScreenSize.x != Screen.width ||
                _lastScreenSize.y != Screen.height ||
                _lastOrientation != Screen.orientation)
            {
                ApplySafeArea(force: false);
            }
        }

        public void ApplySafeArea(bool force)
        {
            if (_rectTransform == null) _rectTransform = GetComponent<RectTransform>();
            if (_rectTransform == null) return;

            Rect safeArea = Screen.safeArea;
            int width = Screen.width;
            int height = Screen.height;

            if (!force && safeArea == _lastSafeArea && width == _lastScreenSize.x && height == _lastScreenSize.y)
                return;

            _lastSafeArea = safeArea;
            _lastScreenSize = new Vector2Int(width, height);
            _lastOrientation = Screen.orientation;

            var anchors = ResponsiveLayoutCalculator.ComputeSafeAreaAnchors(
                safeArea.x, safeArea.y, safeArea.width, safeArea.height, width, height);

            float minX = conformHorizontal ? anchors.MinX : 0f;
            float maxX = conformHorizontal ? anchors.MaxX : 1f;
            float minY = conformVertical ? anchors.MinY : 0f;
            float maxY = conformVertical ? anchors.MaxY : 1f;

            _rectTransform.anchorMin = new Vector2(minX, minY);
            _rectTransform.anchorMax = new Vector2(maxX, maxY);
            _rectTransform.offsetMin = Vector2.zero;
            _rectTransform.offsetMax = Vector2.zero;
        }
    }
}
