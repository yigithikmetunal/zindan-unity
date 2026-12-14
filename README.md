# ZİNDAN (Unity 2D URP)

**ZİNDAN** masaüstü FRP oyununun **Unity 2D (URP)** sürümü:
- `UnityEngine` bağımlılığı olmayan saf **Pure C# Çekirdek Katmanı** (`Zindan.Core`)
- **Versiyonlu & Atomik Kayıt + Hall of Fame Sistemi** (`Zindan.Data`)
- **Platform Soyutlama (Steamworks / Mobil) ve Çoklu Ekran Responsive UI** (`Zindan.Platform`)
- **2.5D Yaşayan Ortam ve Yüz Yüze NPC Sahne Sistemi** (`Zindan.Stage`)
- **Katmanlı Dinamik Ses Tasarımı** (`Zindan.Audio`)
- **Ekranı Kapatmayan Komuta Masası Arayüzü, 3'lü Tema Sistemi ve Sefer Özeti** (`Zindan.UI`)
- **40 deterministik NUnit EditMode birim testi** (`Zindan.Tests`)

Hedef platformlar: **Steam (PC)**, **App Store (iOS)** ve **Google Play (Android)**. Build profili ve `Scripting Define Symbols` detayları için [BUILD_GUIDE.md](BUILD_GUIDE.md) dosyasına bakın.

## Mimari & Klasör Yapısı

```text
zindan-unity/
├── Assets/
│   ├── _Project/
│   │   ├── Data/                                # Newtonsoft.Json uyumlu 5 statik veri dosyası
│   │   │   ├── story.json
│   │   │   ├── world.json
│   │   │   ├── scars.json
│   │   │   ├── clocks.json
│   │   │   └── classes_and_items.json
│   │   └── Scripts/
│   │       ├── Core/                            # noEngineReferences: true (Saf .NET/C# + Newtonsoft.Json)
│   │       │   ├── Zindan.Core.asmdef
│   │       │   ├── IRandomProvider.cs
│   │       │   ├── GameModels.cs
│   │       │   ├── D20Engine.cs
│   │       │   ├── ForesightPool.cs
│   │       │   ├── DiceManipulation.cs
│   │       │   ├── ClockManager.cs
│   │       │   ├── ScarManager.cs
│   │       │   ├── EquipmentDurability.cs
│   │       │   ├── FactionSystem.cs
│   │       │   ├── StoryEngine.cs
│   │       │   └── CampaignSummary.cs
│   │       ├── Data/                            # Atomik & Versiyonlu Kayıt + Hall of Fame
│   │       │   ├── Zindan.Data.asmdef
│   │       │   └── SaveManager.cs               # .tmp atomik yazım, MigrateSave(), hall_of_fame.json
│   │       ├── Platform/                        # Steamworks + Mobil + Responsive UI
│   │       │   ├── Zindan.Platform.asmdef
│   │       │   ├── IPlatformService.cs          # Platform soyutlama & AchievementIds
│   │       │   ├── SteamPlatformService.cs      # #if STEAMWORKS Steam Cloud & Başarımlar
│   │       │   ├── LocalPlatformService.cs      # Editor / iOS / Android yerel katman
│   │       │   ├── ResponsiveLayoutCalculator.cs # Saf C# breakpoint, 48dp & SafeArea hesabı
│   │       │   ├── MobileSafeArea.cs            # iPhone çentik / Dynamic Island & alt çubuk
│   │       │   └── ResponsiveLayoutController.cs # PC sabit ray+kısayol / Mobil çekmece+48dp
│   │       ├── Stage/                           # 2.5D URP Yaşayan Ortam & Yüz Yüze NPC Sahnesi
│   │       │   ├── Zindan.Stage.asmdef
│   │       │   ├── RegionVisualProfile.cs
│   │       │   ├── NpcVisualProfile.cs
│   │       │   ├── FlickerLight2D.cs
│   │       │   ├── ParallaxStageController.cs
│   │       │   ├── StageCameraRig.cs
│   │       │   ├── NpcStagePresenter.cs
│   │       │   ├── AwakeningAtmosphereController.cs
│   │       │   └── StageDebugHotkeys.cs
│   │       ├── Audio/                           # Katmanlı Dinamik Ses Sistemi (AudioMixer)
│   │       │   ├── Zindan.Audio.asmdef
│   │       │   ├── AudioRegionLibrary.cs
│   │       │   └── DynamicAudioManager.cs
│   │       ├── UI/                              # Komuta Masası Arayüzü & 3'lü Tema
│   │       │   ├── Zindan.UI.asmdef
│   │       │   ├── ThemeProfile.cs
│   │       │   ├── ThemeManager.cs
│   │       │   ├── StatusRailUI.cs
│   │       │   ├── StoryInteractionUI.cs
│   │       │   ├── ForesightDockUI.cs
│   │       │   ├── DiceRollModalUI.cs
│   │       │   ├── CombatAndTradeUI.cs
│   │       │   ├── CampaignSummaryUI.cs
│   │       │   └── GameSessionController.cs
│   │       └── Editor/
│   │           ├── Zindan.Editor.asmdef
│   │           └── StagePlaceholderGenerator.cs
│   └── Tests/
│       └── EditMode/
│           ├── Zindan.Tests.asmdef              # 40 deterministik NUnit EditMode testi
│           ├── D20AndStancesTests.cs
│           ├── ForesightPoolTests.cs
│           ├── DiceManipulationTests.cs
│           ├── ClocksAndScarsTests.cs
│           ├── EquipmentFactionsStorySummaryTests.cs
│           └── SaveAndResponsiveTests.cs
├── Packages/
│   └── manifest.json
├── BUILD_GUIDE.md
├── .gitignore
└── README.md
```

## Kurulum ve Hızlı Test

1. Unity Hub üzerinden projeyi açın (veya `Assets/_Project/` ile `Assets/Tests/` klasörlerini mevcut Unity 2D URP projenize kopyalayın).
2. `Packages/manifest.json` içindeki `com.unity.nuget.newtonsoft-json` ve URP 2D paketlerinin yüklendiğinden emin olun.
3. **EditMode Testleri:** `Window → General → Test Runner → EditMode → Run All` (40/40 PASS).
4. **Placeholder & Sahne Kurulumu:** Üst menüden **`Tools → Zindan → Generate Stage Placeholders`** veya **`Tools → Zindan → Create Gameplay Stage Scene`** tıklayıp Play’e basın.
5. **Steam / Mobil Dağıtım:** `Scripting Define Symbols` ve mağaza build profilleri için [BUILD_GUIDE.md](BUILD_GUIDE.md) rehberini izleyin.
