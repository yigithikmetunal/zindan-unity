using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Zindan.Audio;
using Zindan.Platform;
using Zindan.Stage;
using Zindan.UI;

namespace Zindan.Editor
{
    /// <summary>
    /// One-click placeholder pipeline so the 2.5D Living Stage, 2D URP Lighting,
    /// Face-to-Face NPC Presenter, and Dragon Awakening Atmosphere can be tested immediately
    /// before final hand-painted art assets arrive.
    /// </summary>
    public static class StagePlaceholderGenerator
    {
        private const string ArtDir = "Assets/_Project/Art/Placeholders";
        private const string ProfilesDir = "Assets/_Project/Profiles";
        private const string ParticlesDir = "Assets/_Project/Prefabs/Particles";
        private const string ScenesDir = "Assets/_Project/Scenes";
        private const string LitMatPath = ArtDir + "/ZindanSpriteLit2D.mat";

        [MenuItem("Tools/Zindan/Generate Stage Placeholders")]
        public static void GenerateAllPlaceholders()
        {
            EnsureFolders();

            Material litMat = CreateOrLoadLitSpriteMaterial();
            var regionProfiles = GenerateRegionProfiles(litMat);
            var npcProfiles = GenerateNpcProfiles(litMat);
            var themeProfiles = GenerateThemeProfiles();
            var audioLibrary = GenerateAudioRegionLibrary();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(
                $"[Zindan] Placeholders ready: {regionProfiles.Count} RegionVisualProfile, {npcProfiles.Count} NpcVisualProfile, {themeProfiles.Count} ThemeProfile + AudioRegionLibrary ({audioLibrary.regionAmbiences.Count} regions) generated under {ProfilesDir}.");
        }

        [MenuItem("Tools/Zindan/Create Gameplay Stage Scene")]
        public static void CreateGameplayTestScene()
        {
            GenerateAllPlaceholders();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Material litMat = AssetDatabase.LoadAssetAtPath<Material>(LitMatPath);
            Sprite dimmerSprite = CreateSolidColorSprite(ArtDir + "/SolidWhite.png", Color.white);

            // 1. Main Camera + StageCameraRig
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.backgroundColor = new Color(0.055f, 0.051f, 0.067f, 1f);
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var camRig = camGo.AddComponent<StageCameraRig>();

            // 2. Living Stage Root + 3 Depth Layers + Backdrop Dimmer + Character Layer
            var stageRoot = new GameObject("LivingStageRoot");
            var parallax = stageRoot.AddComponent<ParallaxStageController>();

            var bg = CreateLayerObject(stageRoot.transform, "BackgroundLayer", 0f, -30, litMat);
            var mg = CreateLayerObject(stageRoot.transform, "MidgroundLayer", -0.1f, -20, litMat);
            var fg = CreateLayerObject(stageRoot.transform, "ForegroundLayer", -0.2f, -10, litMat);

            var dimmerGo = new GameObject("BackdropFocusDimmer");
            dimmerGo.transform.SetParent(stageRoot.transform, false);
            dimmerGo.transform.localPosition = new Vector3(0f, 0f, -0.25f);
            dimmerGo.transform.localScale = new Vector3(26f, 16f, 1f);
            var dimmerSr = dimmerGo.AddComponent<SpriteRenderer>();
            dimmerSr.sprite = dimmerSprite;
            dimmerSr.color = new Color(0.03f, 0.025f, 0.04f, 0f);
            dimmerSr.sortingOrder = -5;

            var charLayer = new GameObject("CharacterLayer");
            charLayer.transform.SetParent(stageRoot.transform, false);
            charLayer.transform.localPosition = new Vector3(0f, 0f, -0.3f);

            var npcGo = new GameObject("NpcPortrait");
            npcGo.transform.SetParent(charLayer.transform, false);
            var npcSr = npcGo.AddComponent<SpriteRenderer>();
            npcSr.sharedMaterial = litMat;
            npcSr.sortingOrder = 0;

            var presenter = charLayer.AddComponent<NpcStagePresenter>();

            // 3. 2D URP Lighting Root
            var lightRoot = new GameObject("Lighting2D");
            lightRoot.transform.SetParent(stageRoot.transform, false);

            var globalLightGo = new GameObject("GlobalLight2D");
            globalLightGo.transform.SetParent(lightRoot.transform, false);
            var globalLight = globalLightGo.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.intensity = 0.55f;

            var accentRoot = new GameObject("AccentLightsRoot");
            accentRoot.transform.SetParent(lightRoot.transform, false);

            var particlesRoot = new GameObject("RegionParticlesRoot");
            particlesRoot.transform.SetParent(stageRoot.transform, false);

            // 4. Transition Crossfade Canvas
            var canvasGo = new GameObject("TransitionCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var fadeImgGo = new GameObject("FadeOverlay");
            fadeImgGo.transform.SetParent(canvasGo.transform, false);
            var fadeImg = fadeImgGo.AddComponent<Image>();
            fadeImg.color = new Color(0.04f, 0.035f, 0.05f, 1f);
            fadeImg.raycastTarget = false;
            var rect = fadeImg.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var fadeGroup = fadeImgGo.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;

            // 5. Global Volume + Awakening Atmosphere Controller
            var atmosGo = new GameObject("AwakeningAtmosphere");
            var volume = atmosGo.AddComponent<Volume>();
            volume.isGlobal = true;
            var volProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            var vig = volProfile.Add<Vignette>(true);
            vig.intensity.Override(0.18f);
            vig.smoothness.Override(0.45f);
            var colAdj = volProfile.Add<ColorAdjustments>(true);
            colAdj.colorFilter.Override(Color.white);
            colAdj.saturation.Override(0f);
            string volPath = ProfilesDir + "/GameplayGlobalVolumeProfile.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(volPath) != null)
            {
                AssetDatabase.DeleteAsset(volPath);
            }
            AssetDatabase.CreateAsset(volProfile, volPath);
            volume.profile = volProfile;

            var ashGo = new GameObject("AwakeningAshEmbers");
            ashGo.transform.SetParent(atmosGo.transform, false);
            var ashPs = ConfigureAmbientParticleSystem(ashGo, new Color(0.95f, 0.32f, 0.18f, 0.85f), 0f, 1.8f);
            var atmosCtrl = atmosGo.AddComponent<AwakeningAtmosphereController>();

            // 6. Wire SerializedFields cleanly via SerializedObject
            WireField(camRig, "targetCamera", cam);
            WireField(camRig, "backdropFocusDimmer", dimmerSr);

            WireField(parallax, "backgroundLayer", bg.transform);
            WireField(parallax, "midgroundLayer", mg.transform);
            WireField(parallax, "foregroundLayer", fg.transform);
            WireField(parallax, "characterLayer", charLayer.transform);
            WireField(parallax, "backgroundRenderer", bg.GetComponent<SpriteRenderer>());
            WireField(parallax, "midgroundRenderer", mg.GetComponent<SpriteRenderer>());
            WireField(parallax, "foregroundRenderer", fg.GetComponent<SpriteRenderer>());
            WireField(parallax, "defaultLitSpriteMaterial", litMat);
            WireField(parallax, "stageCamera", cam);
            WireField(parallax, "globalLight2D", globalLight);
            WireField(parallax, "accentLightsRoot", accentRoot.transform);
            WireField(parallax, "particlesRoot", particlesRoot.transform);
            WireField(parallax, "transitionFadeOverlay", fadeGroup);

            string[] regionFiles = { "Region_Tavern", "Region_Forest", "Region_Mines", "Region_Tower", "Region_Lair" };
            foreach (var rf in regionFiles)
            {
                var rp = AssetDatabase.LoadAssetAtPath<RegionVisualProfile>($"{ProfilesDir}/{rf}.asset");
                if (rp != null) parallax.RegisterProfile(rp);
            }
            EditorUtility.SetDirty(parallax);

            WireField(presenter, "characterRenderer", npcSr);
            WireField(presenter, "defaultLitSpriteMaterial", litMat);
            WireField(presenter, "cameraRig", camRig);

            string[] npcFiles = { "Npc_Alaric", "Npc_Brokk", "Npc_Lyra", "Npc_Vaelgor" };
            foreach (var nf in npcFiles)
            {
                var np = AssetDatabase.LoadAssetAtPath<NpcVisualProfile>($"{ProfilesDir}/{nf}.asset");
                if (np != null) presenter.RegisterProfile(np);
            }
            EditorUtility.SetDirty(presenter);

            WireField(atmosCtrl, "globalVolume", volume);
            WireField(atmosCtrl, "ashEmberParticles", ashPs);

            // 7. Responsive HUD Canvas (1920x1080 CanvasScaler + MobileSafeArea + ResponsiveLayoutController)
            var hudCanvasGo = new GameObject("CommandDeskCanvas");
            var hudCanvas = hudCanvasGo.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 20;
            var hudScaler = hudCanvasGo.AddComponent<CanvasScaler>();
            hudScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            hudScaler.referenceResolution = new Vector2(1920f, 1080f);
            hudScaler.matchWidthOrHeight = 0.5f;
            hudCanvasGo.AddComponent<GraphicRaycaster>();

            var safeRootGo = new GameObject("SafeAreaRoot");
            safeRootGo.transform.SetParent(hudCanvasGo.transform, false);
            var safeRect = safeRootGo.AddComponent<RectTransform>();
            safeRect.anchorMin = Vector2.zero;
            safeRect.anchorMax = Vector2.one;
            safeRect.offsetMin = Vector2.zero;
            safeRect.offsetMax = Vector2.zero;
            safeRootGo.AddComponent<MobileSafeArea>();

            var responsiveCtrl = hudCanvasGo.AddComponent<ResponsiveLayoutController>();
            WireField(responsiveCtrl, "rootCanvasScaler", hudScaler);
            WireField(responsiveCtrl, "touchTargetsRoot", safeRootGo.transform);

            // 8. ThemeManager (3 ScriptableObject Themes), DynamicAudioManager & GameSessionController
            var themeGo = new GameObject("ThemeManager");
            var themeMgr = themeGo.AddComponent<ThemeManager>();
            string[] themeFiles = { "Theme_ObsidianCrimson", "Theme_NightGrimoire", "Theme_BoneEmerald" };
            foreach (var tf in themeFiles)
            {
                var tp = AssetDatabase.LoadAssetAtPath<ThemeProfile>($"{ProfilesDir}/{tf}.asset");
                if (tp != null) themeMgr.RegisterTheme(tp);
            }
            EditorUtility.SetDirty(themeMgr);

            var audioGo = new GameObject("DynamicAudioManager");
            var audioMgr = audioGo.AddComponent<DynamicAudioManager>();
            var audioLibAsset = AssetDatabase.LoadAssetAtPath<AudioRegionLibrary>($"{ProfilesDir}/AudioRegionLibrary.asset");
            WireField(audioMgr, "library", audioLibAsset);

            var sessionGo = new GameObject("GameSessionController");
            var session = sessionGo.AddComponent<GameSessionController>();
            WireField(session, "parallaxStage", parallax);
            WireField(session, "npcPresenter", presenter);
            WireField(session, "atmosphereController", atmosCtrl);
            WireField(session, "audioManager", audioMgr);
            WireField(session, "themeManager", themeMgr);
            WireField(session, "responsiveLayout", responsiveCtrl);

            // 9. Add PlayMode Debug Hotkeys Driver
            var debugGo = new GameObject("StageDebugHotkeys");
            var debug = debugGo.AddComponent<StageDebugHotkeys>();
            WireField(debug, "parallaxStage", parallax);
            WireField(debug, "npcPresenter", presenter);
            WireField(debug, "atmosphere", atmosCtrl);

            string scenePath = ScenesDir + "/Gameplay.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Zindan] Gameplay test stage created at {scenePath}. Press Play and use 1-5 (regions), Q/W/E/R (NPCs), Space (hit), A (awakening).");
        }

        private static List<RegionVisualProfile> GenerateRegionProfiles(Material litMat)
        {
            var specs = new[]
            {
                new RegionSpec("tavern", "Region_Tavern", "Altın Kadeh Hanı",
                    new Color(0.11f, 0.08f, 0.09f), new Color(0.24f, 0.16f, 0.12f), new Color(0.08f, 0.06f, 0.07f),
                    new Color(0.90f, 0.72f, 0.50f), 0.58f,
                    new Color(1.0f, 0.58f, 0.20f), new Color(1.0f, 0.38f, 0.10f), 2.1f, true,
                    new Color(1.0f, 0.65f, 0.25f, 0.8f), 14f, 0.9f),

                new RegionSpec("forest", "Region_Forest", "Fısıldayan Orman",
                    new Color(0.06f, 0.09f, 0.12f), new Color(0.09f, 0.16f, 0.15f), new Color(0.04f, 0.07f, 0.08f),
                    new Color(0.62f, 0.78f, 0.95f), 0.48f,
                    new Color(0.55f, 0.80f, 1.0f), new Color(0.40f, 0.68f, 0.90f), 1.5f, false,
                    new Color(0.72f, 0.85f, 0.92f, 0.35f), 18f, 0.35f),

                new RegionSpec("mines", "Region_Mines", "Demirçekiç Madenleri",
                    new Color(0.09f, 0.08f, 0.10f), new Color(0.18f, 0.15f, 0.14f), new Color(0.07f, 0.06f, 0.08f),
                    new Color(0.76f, 0.66f, 0.55f), 0.44f,
                    new Color(0.95f, 0.50f, 0.18f), new Color(0.85f, 0.32f, 0.10f), 1.9f, true,
                    new Color(0.82f, 0.74f, 0.64f, 0.45f), 16f, 0.4f),

                new RegionSpec("tower", "Region_Tower", "Yıldızgözü Kulesi",
                    new Color(0.06f, 0.07f, 0.14f), new Color(0.13f, 0.14f, 0.25f), new Color(0.05f, 0.05f, 0.10f),
                    new Color(0.65f, 0.78f, 1.0f), 0.54f,
                    new Color(0.32f, 0.74f, 1.0f), new Color(0.58f, 0.48f, 1.0f), 2.0f, true,
                    new Color(0.55f, 0.84f, 1.0f, 0.75f), 20f, 0.6f),

                new RegionSpec("lair", "Region_Lair", "Kızıl Zindan",
                    new Color(0.12f, 0.04f, 0.05f), new Color(0.24f, 0.07f, 0.08f), new Color(0.08f, 0.03f, 0.04f),
                    new Color(0.92f, 0.42f, 0.34f), 0.46f,
                    new Color(0.95f, 0.22f, 0.14f), new Color(1.0f, 0.46f, 0.12f), 2.5f, true,
                    new Color(1.0f, 0.34f, 0.16f, 0.85f), 32f, 1.6f)
            };

            var created = new List<RegionVisualProfile>();
            foreach (var s in specs)
            {
                Sprite bgSprite = CreateBackdropLayerSprite($"{ArtDir}/{s.RegionId}_bg.png", s.BgColor, s.MgColor, 0);
                Sprite mgSprite = CreateBackdropLayerSprite($"{ArtDir}/{s.RegionId}_mg.png", s.MgColor, s.FgColor, 1);
                Sprite fgSprite = CreateBackdropLayerSprite($"{ArtDir}/{s.RegionId}_fg.png", s.FgColor, Color.black, 2);
                GameObject particlePrefab = CreateParticlePrefab($"{ParticlesDir}/PFX_{s.RegionId}.prefab", s.ParticleColor, s.ParticleRate, s.ParticleSpeed);

                string assetPath = $"{ProfilesDir}/{s.AssetName}.asset";
                var profile = AssetDatabase.LoadAssetAtPath<RegionVisualProfile>(assetPath);
                if (profile == null)
                {
                    profile = ScriptableObject.CreateInstance<RegionVisualProfile>();
                    AssetDatabase.CreateAsset(profile, assetPath);
                }

                profile.regionId = s.RegionId;
                profile.displayName = s.DisplayName;
                profile.cameraBackgroundColor = s.BgColor * 0.6f;
                profile.globalLightColor = s.GlobalLightColor;
                profile.globalLightIntensity = s.GlobalIntensity;
                profile.ambientParticlesPrefab = particlePrefab;

                profile.backgroundLayer = new StageLayerVisual
                {
                    sprite = bgSprite,
                    materialOverride = litMat,
                    tint = Color.white,
                    localScale = new Vector2(2.6f, 1.8f)
                };
                profile.midgroundLayer = new StageLayerVisual
                {
                    sprite = mgSprite,
                    materialOverride = litMat,
                    tint = Color.white,
                    localScale = new Vector2(2.6f, 1.8f)
                };
                profile.foregroundLayer = new StageLayerVisual
                {
                    sprite = fgSprite,
                    materialOverride = litMat,
                    tint = Color.white,
                    localScale = new Vector2(2.7f, 1.85f)
                };

                profile.accentLights = new List<PointLight2DPreset>
                {
                    new PointLight2DPreset
                    {
                        lightName = $"{s.DisplayName}_PrimaryLight",
                        localPosition = new Vector3(-3.2f, 0.8f, 0f),
                        baseColor = s.PointColorA,
                        warmShiftColor = s.PointColorB,
                        intensity = s.PointIntensity,
                        outerRadius = 9.5f,
                        innerRadius = 2.0f,
                        enableFlicker = s.Flicker,
                        flickerSpeed = 2.4f,
                        flickerAmplitude = 0.2f
                    },
                    new PointLight2DPreset
                    {
                        lightName = $"{s.DisplayName}_RimLight",
                        localPosition = new Vector3(3.6f, 1.5f, 0f),
                        baseColor = Color.Lerp(s.PointColorA, Color.white, 0.25f),
                        warmShiftColor = s.PointColorB,
                        intensity = s.PointIntensity * 0.65f,
                        outerRadius = 7.5f,
                        innerRadius = 1.2f,
                        enableFlicker = s.Flicker,
                        flickerSpeed = 1.9f,
                        flickerAmplitude = 0.14f
                    }
                };

                EditorUtility.SetDirty(profile);
                created.Add(profile);
            }

            return created;
        }

        private static List<NpcVisualProfile> GenerateNpcProfiles(Material litMat)
        {
            var specs = new[]
            {
                ("npc_alaric", "Npc_Alaric", "Yüzbaşı Alaric", new Color(0.78f, 0.61f, 0.24f), new Color(0.22f, 0.22f, 0.28f), false),
                ("npc_brokk", "Npc_Brokk", "Başdemirci Brokk", new Color(0.85f, 0.46f, 0.16f), new Color(0.24f, 0.17f, 0.14f), false),
                ("npc_lyra", "Npc_Lyra", "Başarşivist Lyra", new Color(0.28f, 0.72f, 0.96f), new Color(0.14f, 0.16f, 0.28f), false),
                ("npc_vaelgor", "Npc_Vaelgor", "Külkanat Vaelgor", new Color(0.86f, 0.18f, 0.18f), new Color(0.18f, 0.08f, 0.09f), true)
            };

            var created = new List<NpcVisualProfile>();
            foreach (var (id, assetName, displayName, accent, body, isBoss) in specs)
            {
                Sprite portrait = CreateCharacterSilhouetteSprite($"{ArtDir}/{id}_portrait.png", body, accent, isBoss);
                string path = $"{ProfilesDir}/{assetName}.asset";
                var profile = AssetDatabase.LoadAssetAtPath<NpcVisualProfile>(path);
                if (profile == null)
                {
                    profile = ScriptableObject.CreateInstance<NpcVisualProfile>();
                    AssetDatabase.CreateAsset(profile, path);
                }

                profile.characterId = id;
                profile.displayName = displayName;
                profile.isBoss = isBoss;
                profile.portraitSprite = portrait;
                profile.litMaterialOverride = litMat;
                profile.stageLocalOffset = isBoss ? new Vector2(0f, -0.15f) : new Vector2(0f, -0.45f);
                profile.stageScale = isBoss ? new Vector2(1.45f, 1.45f) : new Vector2(1.1f, 1.1f);
                profile.cameraFocusOffset = new Vector2(0f, 0.15f);
                profile.breathingAmplitude = isBoss ? 0.024f : 0.016f;
                profile.breathingSpeed = isBoss ? 1.25f : 1.7f;

                EditorUtility.SetDirty(profile);
                created.Add(profile);
            }

            return created;
        }

        private static List<ThemeProfile> GenerateThemeProfiles()
        {
            var created = new List<ThemeProfile>();

            // 1. Obsidyen & Kızıl (Default)
            created.Add(CreateOrUpdateTheme(
                "Theme_ObsidianCrimson", "obsidian_crimson", "Obsidyen & Kızıl",
                new Color(0.055f, 0.051f, 0.067f, 1f),
                new Color(0.098f, 0.090f, 0.125f, 0.88f),
                new Color(0.133f, 0.122f, 0.169f, 0.95f),
                new Color(0.784f, 0.608f, 0.235f, 1f),
                new Color(0.722f, 0.161f, 0.184f, 1f),
                new Color(0.784f, 0.608f, 0.235f, 0.26f),
                new Color(0.902f, 0.882f, 0.839f, 1f),
                new Color(0.604f, 0.576f, 0.525f, 1f)));

            // 2. Gece Grimoire'ı
            created.Add(CreateOrUpdateTheme(
                "Theme_NightGrimoire", "night_grimoire", "Gece Grimoire'ı",
                new Color(0.043f, 0.059f, 0.102f, 1f),
                new Color(0.078f, 0.106f, 0.176f, 0.88f),
                new Color(0.114f, 0.153f, 0.251f, 0.95f),
                new Color(0.831f, 0.686f, 0.416f, 1f),
                new Color(0.576f, 0.200f, 0.918f, 1f),
                new Color(0.545f, 0.659f, 0.910f, 0.28f),
                new Color(0.886f, 0.910f, 0.941f, 1f),
                new Color(0.580f, 0.639f, 0.722f, 1f)));

            // 3. Kemik & Zümrüt
            created.Add(CreateOrUpdateTheme(
                "Theme_BoneEmerald", "bone_emerald", "Kemik & Zümrüt",
                new Color(0.063f, 0.078f, 0.067f, 1f),
                new Color(0.094f, 0.125f, 0.102f, 0.88f),
                new Color(0.133f, 0.180f, 0.145f, 0.95f),
                new Color(0.839f, 0.780f, 0.663f, 1f),
                new Color(0.722f, 0.161f, 0.184f, 1f),
                new Color(0.180f, 0.545f, 0.341f, 0.34f),
                new Color(0.925f, 0.906f, 0.863f, 1f),
                new Color(0.620f, 0.655f, 0.608f, 1f)));

            return created;
        }

        private static ThemeProfile CreateOrUpdateTheme(
            string assetName, string themeId, string displayName,
            Color voidBg, Color surface, Color elevated,
            Color accentPrimary, Color accentDanger, Color borderHairline,
            Color textPrimary, Color textMuted)
        {
            string path = $"{ProfilesDir}/{assetName}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<ThemeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<ThemeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            profile.themeId = themeId;
            profile.displayName = displayName;
            profile.voidBackground = voidBg;
            profile.surfacePanel = surface;
            profile.elevatedPanel = elevated;
            profile.accentPrimary = accentPrimary;
            profile.accentDanger = accentDanger;
            profile.borderHairline = borderHairline;
            profile.textPrimary = textPrimary;
            profile.textMuted = textMuted;

            // Consistent high-contrast semantic status colors across every theme
            profile.statusFullSuccess = new Color(0.180f, 0.545f, 0.341f, 1f);
            profile.statusPartialSuccess = new Color(0.851f, 0.467f, 0.024f, 1f);
            profile.statusFailureThreat = new Color(0.863f, 0.149f, 0.149f, 1f);
            profile.statusPoisonedDie = new Color(0.518f, 0.800f, 0.086f, 1f);
            profile.statusLockedDie = new Color(0.220f, 0.741f, 0.973f, 1f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static AudioRegionLibrary GenerateAudioRegionLibrary()
        {
            string path = $"{ProfilesDir}/AudioRegionLibrary.asset";
            var lib = AssetDatabase.LoadAssetAtPath<AudioRegionLibrary>(path);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<AudioRegionLibrary>();
                AssetDatabase.CreateAsset(lib, path);
            }

            string[] regionIds = { "tavern", "forest", "mines", "tower", "lair" };
            foreach (var rid in regionIds)
            {
                if (lib.FindRegionAmbience(rid) == null)
                {
                    lib.regionAmbiences.Add(new RegionAmbienceEntry
                    {
                        regionId = rid,
                        ambienceLoop = null,
                        targetVolume = 0.75f
                    });
                }
            }

            EditorUtility.SetDirty(lib);
            return lib;
        }

        private static Material CreateOrLoadLitSpriteMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(LitMatPath);
            if (mat != null) return mat;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default")
                ?? Shader.Find("Sprites/Default");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, LitMatPath);
            return mat;
        }

        private static Sprite CreateSolidColorSprite(string assetPath, Color color)
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var pixels = new Color[16 * 16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = color;
            tex.SetPixels(pixels);
            tex.Apply();
            return SaveTextureAsSprite(tex, assetPath, 16f);
        }

        private static Sprite CreateBackdropLayerSprite(string assetPath, Color topColor, Color bottomColor, int depthKind)
        {
            const int w = 512;
            const int h = 288;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    if (depthKind == 0)
                    {
                        // Full sky / stone wall backdrop gradient
                        Color c = Color.Lerp(bottomColor, topColor, ny);
                        tex.SetPixel(x, y, c);
                    }
                    else if (depthKind == 1)
                    {
                        // Midground gothic arches / silhouettes with transparent upper window
                        float pillarWave = Mathf.Abs(Mathf.Sin(nx * Mathf.PI * 4f));
                        bool solid = ny < 0.28f || (pillarWave < 0.22f && ny < 0.85f);
                        tex.SetPixel(x, y, solid ? Color.Lerp(bottomColor, topColor, ny) : Color.clear);
                    }
                    else
                    {
                        // Foreground dark edge framing pillars / floor vignette
                        bool edgeFrame = nx < 0.11f || nx > 0.89f || ny < 0.10f;
                        tex.SetPixel(x, y, edgeFrame ? new Color(topColor.r, topColor.g, topColor.b, 0.94f) : Color.clear);
                    }
                }
            }

            tex.Apply();
            return SaveTextureAsSprite(tex, assetPath, 64f);
        }

        private static Sprite CreateCharacterSilhouetteSprite(string assetPath, Color bodyColor, Color accentColor, bool isBoss)
        {
            const int w = 256;
            const int h = 384;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f; // [-1..1]
                    bool torso = ny < 0.68f && Mathf.Abs(nx) < (isBoss ? 0.58f - ny * 0.25f : 0.44f - ny * 0.18f);
                    bool head = ny >= 0.66f && ny <= 0.86f && (nx * nx * 6.5f + (ny - 0.76f) * (ny - 0.76f) * 85f) < 1f;
                    bool wings = isBoss && ny > 0.35f && ny < 0.88f && Mathf.Abs(nx) > 0.35f && Mathf.Abs(nx) < 0.92f && (ny - 0.35f) > (Mathf.Abs(nx) - 0.35f) * 0.55f;

                    if (head || torso || wings)
                    {
                        bool rim = Mathf.Abs(nx) > (isBoss ? 0.42f : 0.28f) || (ny > 0.74f && ny < 0.79f);
                        Color c = rim ? Color.Lerp(bodyColor, accentColor, 0.62f) : bodyColor;
                        tex.SetPixel(x, y, c);
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }

            tex.Apply();
            return SaveTextureAsSprite(tex, assetPath, 64f);
        }

        private static Sprite SaveTextureAsSprite(Texture2D tex, string assetPath, float pixelsPerUnit)
        {
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            File.WriteAllBytes(assetPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = pixelsPerUnit;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static GameObject CreateParticlePrefab(string prefabPath, Color color, float rate, float speed)
        {
            var go = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            ConfigureAmbientParticleSystem(go, color, rate, speed);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static ParticleSystem ConfigureAmbientParticleSystem(GameObject go, Color color, float rate, float speed)
        {
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startColor = color;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(16f, 8f, 1f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(speed * 0.35f, speed * 0.85f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.sortingOrder = 5;
            }
            return ps;
        }

        private static GameObject CreateLayerObject(Transform parent, string name, float z, int sortingOrder, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;
            sr.sharedMaterial = mat;
            return go;
        }

        private static void WireField(Object target, string fieldName, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void EnsureFolders()
        {
            string[] folders = { ArtDir, ProfilesDir, ParticlesDir, ScenesDir };
            foreach (var f in folders)
            {
                if (!Directory.Exists(f)) Directory.CreateDirectory(f);
            }
        }

        private readonly struct RegionSpec
        {
            public readonly string RegionId;
            public readonly string AssetName;
            public readonly string DisplayName;
            public readonly Color BgColor;
            public readonly Color MgColor;
            public readonly Color FgColor;
            public readonly Color GlobalLightColor;
            public readonly float GlobalIntensity;
            public readonly Color PointColorA;
            public readonly Color PointColorB;
            public readonly float PointIntensity;
            public readonly bool Flicker;
            public readonly Color ParticleColor;
            public readonly float ParticleRate;
            public readonly float ParticleSpeed;

            public RegionSpec(
                string regionId, string assetName, string displayName,
                Color bgColor, Color mgColor, Color fgColor,
                Color globalLightColor, float globalIntensity,
                Color pointColorA, Color pointColorB, float pointIntensity, bool flicker,
                Color particleColor, float particleRate, float particleSpeed)
            {
                RegionId = regionId;
                AssetName = assetName;
                DisplayName = displayName;
                BgColor = bgColor;
                MgColor = mgColor;
                FgColor = fgColor;
                GlobalLightColor = globalLightColor;
                GlobalIntensity = globalIntensity;
                PointColorA = pointColorA;
                PointColorB = pointColorB;
                PointIntensity = pointIntensity;
                Flicker = flicker;
                ParticleColor = particleColor;
                ParticleRate = particleRate;
                ParticleSpeed = particleSpeed;
            }
        }
    }
}
