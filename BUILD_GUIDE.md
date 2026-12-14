# ZİNDAN — Steam (PC) ve Mobil (iOS / Android) Build Rehberi

Bu rehber, **ZİNDAN (Unity 2D URP)** projesini önce **Steam (Windows x64)**, ardından **App Store (iOS)** ve **Google Play (Android)** mağazalarına derlemek için gerekli `Scripting Define Symbols`, paket ve platform ayarlarını özetler.

---

## 1. Ortak Proje Ayarları (Tüm Platformlar)

- **Render Pipeline:** Universal Render Pipeline (URP 2D), `2D Renderer` aktif.
- **JSON & Veri Klasörü:** `Assets/_Project/Data/` altındaki 5 JSON dosyasını (`story.json`, `world.json`, `scars.json`, `clocks.json`, `classes_and_items.json`) release build öncesinde `Assets/StreamingAssets/Data/` içine kopyalayın (`GameSessionController` önce `StreamingAssets/Data`, yoksa `_Project/Data` okur).
- **UI Ölçekleme:** Ana HUD Canvas’ta `CanvasScaler` → **Scale With Screen Size (`1920 × 1080`)**, kök panelde `MobileSafeArea` ve `ResponsiveLayoutController` bileşenleri bağlı olmalıdır.
- **Kayıt Dosyaları (`Application.persistentDataPath`):**
  - Aktif sefer: `zindan_save.json` (atomik `.tmp` yazımı + `saveVersion: 2` + `MigrateSave()`)
  - Tamamlanan seferler: `hall_of_fame.json`
- **Build Öncesi Doğrulama:** `Window → General → Test Runner → EditMode → Run All` (tüm NUnit testleri yeşil geçmelidir).

---

## 2. Steam (Windows x64) Build Profili

### Paket ve AppID Kurulumu
1. **Steamworks.NET** paketini (`com.rlabrecque.steamworks.net`) UPM üzerinden projeye ekleyin.
2. Proje köküne ve build çıkış klasörüne kendi Steam AppID’nizi içeren `steam_appid.txt` dosyasını yerleştirin (geliştirme testi için `480`).

### Build & Player Settings
- **Platform:** `Windows, Mac, Linux` → Target: **Windows**, Architecture: **x86_64**
- **Scripting Backend:** `IL2CPP` (önerilen) veya `Mono`
- **API Compatibility Level:** `.NET Standard 2.1`
- **Scripting Define Symbols (`Project Settings → Player → Other Settings`):**
  ```text
  STEAMWORKS
  ```
- **Steamworks Özellikleri (`SteamPlatformService.cs`):**
  - **Steam Cloud:** `SteamRemoteStorage` üzerinden `zindan_save.json` senkronize edilir. Steamworks partner panelinde *Auto-Cloud* veya *Steam Cloud API* kotasını en az `10 MB` açın.
  - **Steam Başarımları (API Adları):**
    | API ID | Tetiklenme Koşulu |
    | :--- | :--- |
    | `ACH_CONFRONT_VAELGOR` | Külkanat Vaelgor ile yüzleşme |
    | `ACH_ENDING_ASH_LORD` | *Küllerin Efendisi* sonu |
    | `ACH_ENDING_IRON_AND_BLOOD` | *Demir ve Kan* sonu |
    | `ACH_ENDING_SILENT_PACT` | *Sessiz Antlaşma* sonu |
    | `ACH_ENDING_RED_DAWN` | *Kızıl Şafak* sonu |
    | `ACH_FOURTH_SCAR_FALLEN` | 4. Kalıcı İz (Game Over) |
- **PC Klavye Kısayolları (`ResponsiveLayoutController.cs`):**
  - `1`–`4`: Diyalog seçimi, `Space`: Saldırı / zar ilerlet, `M`: Harita, `Esc`: Menü / çekmece kapat.

---

## 3. App Store (iOS) Build Profili

- **Platform:** `iOS`
- **Scripting Backend:** `IL2CPP`, **Architecture:** `ARM64`
- **Target Minimum iOS Version:** `15.0+`
- **Scripting Define Symbols:** `STEAMWORKS` sembolü **EKLENMEMELİDİR** (boş bırakın veya ileride Game Center için `IOS_GAMECENTER` ekleyin). `PlatformServiceFactory` otomatik olarak `LocalPlatformService` (`PlatformType.MobileIOS`) kullanır.
- **Ekran & Çentik (Safe Area):**
  - `MobileSafeArea.cs` bileşeni iPhone Çentik / Dynamic Island ve alt Home Indicator alanlarını `Screen.safeArea` üzerinden otomatik hesaplar.
  - `ResponsiveLayoutController.cs` Sol Durum Şeridini açılır-kapanır çekmeceye çevirir ve tüm dokunmatik butonları en az `48dp` eşdeğerine büyütür.
- **Xcode Çıkışı:** *Automatically Manage Signing* aktif, *Render outside safe area* açık (2.5D ortam arka planı tam ekran kenarlara taşsın, UI `MobileSafeArea` içinde kalsın).

---

## 4. Google Play (Android) Build Profili

- **Platform:** `Android`
- **Build App Bundle (Google Play):** **İşaretli (`.aab`)**
- **Scripting Backend:** `IL2CPP`
- **Target Architectures:** **ARM64** işaretli (ARMv7 opsiyonel)
- **Minimum API Level:** `Android 9.0 (API 28)` | **Target API Level:** `Automatic (highest installed)` (Play Console güncel API şartına uyumlu)
- **Scripting Define Symbols:** `STEAMWORKS` sembolü **EKLENMEMELİDİR** (ileride Play Games için `ANDROID_PLAYGAMES` eklenebilir).
- **Safe Area & Ekran:** `Render outside safe area` açık; `MobileSafeArea.cs` kamera deliği (punch-hole) ve hareket çubuğunu korur, `ResponsiveLayoutController.cs` dokunma alanlarını `≥ 48dp` tutar.
