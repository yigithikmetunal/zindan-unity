using System;

namespace Zindan.Platform
{
    public enum LayoutMode
    {
        WideDesktop,
        NarrowMobile
    }

    public readonly struct SafeAreaAnchors
    {
        public float MinX { get; }
        public float MinY { get; }
        public float MaxX { get; }
        public float MaxY { get; }

        public SafeAreaAnchors(float minX, float minY, float maxX, float maxY)
        {
            MinX = minX;
            MinY = minY;
            MaxX = maxX;
            MaxY = maxY;
        }
    }

    public sealed class ResponsiveLayoutProfile
    {
        public LayoutMode Mode { get; set; }
        public bool StatusRailPinned { get; set; }
        public bool UseSlideOutDrawer { get; set; }
        public bool EnableKeyboardShortcuts { get; set; }
        public float MinTouchTargetUnits { get; set; }
        public float CanvasMatchWidthOrHeight { get; set; }
        public float StoryPanelMaxWidth { get; set; }
    }

    /// <summary>
    /// Pure C# responsive breakpoint, safe-area anchor, and 48dp touch-target calculator
    /// shared by ResponsiveLayoutController, MobileSafeArea, and EditMode NUnit tests.
    /// </summary>
    public static class ResponsiveLayoutCalculator
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;
        public const float NarrowAspectThreshold = 1.45f;
        public const float NarrowLogicalWidthThreshold = 960f;
        public const float MobileMinTouchDp = 48f;
        public const float DesktopMinButtonHeight = 40f;

        /// <summary>
        /// Evaluates whether the viewport should use WideDesktop (PC / Steam) or NarrowMobile (iOS / Android) layout.
        /// </summary>
        public static ResponsiveLayoutProfile Evaluate(
            int screenWidth,
            int screenHeight,
            float screenDpi,
            PlatformType platformType,
            bool forceMobileInEditor = false)
        {
            int safeW = Math.Max(1, screenWidth);
            int safeH = Math.Max(1, screenHeight);
            float dpi = screenDpi > 0f ? screenDpi : 160f;
            float aspect = (float)safeW / safeH;

            // Convert physical pixels to logical dp width
            float logicalWidthDp = safeW / (dpi / 160f);

            bool isHandheldPlatform = platformType == PlatformType.MobileIOS || platformType == PlatformType.MobileAndroid;
            bool isNarrowViewport = aspect < NarrowAspectThreshold || logicalWidthDp < NarrowLogicalWidthThreshold;
            bool useMobile = forceMobileInEditor || isHandheldPlatform || isNarrowViewport;

            if (useMobile)
            {
                float touchUnits = CalculateMinTouchTargetCanvasUnits(safeW, safeH, dpi);
                return new ResponsiveLayoutProfile
                {
                    Mode = LayoutMode.NarrowMobile,
                    StatusRailPinned = false,
                    UseSlideOutDrawer = true,
                    EnableKeyboardShortcuts = false,
                    MinTouchTargetUnits = touchUnits,
                    CanvasMatchWidthOrHeight = aspect < 1f ? 0f : 0.5f,
                    StoryPanelMaxWidth = aspect < 1f ? 920f : 720f
                };
            }

            return new ResponsiveLayoutProfile
            {
                Mode = LayoutMode.WideDesktop,
                StatusRailPinned = true,
                UseSlideOutDrawer = false,
                EnableKeyboardShortcuts = true,
                MinTouchTargetUnits = DesktopMinButtonHeight,
                CanvasMatchWidthOrHeight = 0.5f,
                StoryPanelMaxWidth = 760f
            };
        }

        /// <summary>
        /// Maps Material/iOS 48dp minimum touch target size into 1920x1080 reference canvas units.
        /// Guarantees at least 64 canvas units on mobile so buttons never shrink below comfortable thumb size.
        /// </summary>
        public static float CalculateMinTouchTargetCanvasUnits(int screenWidth, int screenHeight, float screenDpi)
        {
            float dpi = screenDpi > 0f ? screenDpi : 320f;
            float physicalPixels = MobileMinTouchDp * (dpi / 160f);
            float scaleToRefHeight = ReferenceHeight / Math.Max(1f, screenHeight);
            float canvasUnits = physicalPixels * scaleToRefHeight;
            return Math.Max(64f, Math.Min(120f, canvasUnits));
        }

        /// <summary>
        /// Normalizes a safe-area rectangle (x, y, width, height) to [0..1] RectTransform anchors.
        /// Handles iPhone notch / Dynamic Island and bottom home indicator bars cleanly.
        /// </summary>
        public static SafeAreaAnchors ComputeSafeAreaAnchors(
            float safeX,
            float safeY,
            float safeWidth,
            float safeHeight,
            int screenWidth,
            int screenHeight)
        {
            if (screenWidth <= 0 || screenHeight <= 0 || safeWidth <= 0f || safeHeight <= 0f)
            {
                return new SafeAreaAnchors(0f, 0f, 1f, 1f);
            }

            float minX = Clamp01(safeX / screenWidth);
            float minY = Clamp01(safeY / screenHeight);
            float maxX = Clamp01((safeX + safeWidth) / screenWidth);
            float maxY = Clamp01((safeY + safeHeight) / screenHeight);

            if (maxX <= minX || maxY <= minY)
            {
                return new SafeAreaAnchors(0f, 0f, 1f, 1f);
            }

            return new SafeAreaAnchors(minX, minY, maxX, maxY);
        }

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }
    }
}
