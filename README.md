# Windows Spotlight Fetcher

A lightweight Windows 10/11 desktop utility that automatically collects horizontal **Windows Spotlight** wallpapers as `.jpg` (or `.png`) files into a folder of your choice—without modifying or breaking Windows' original Spotlight cache files.

## Features

- **Save Location Prompt:** Prompts for your target wallpaper folder on first launch and remembers it.
- **Non-Destructive Extraction:** Reads Windows Spotlight caches in place and writes `.jpg`/`.png` copies to your destination folder so Windows continues recognizing its original extensionless assets.
- **Supports Both Windows Spotlight Sources:**
  - **Lock Screen Spotlight:** `%LocalAppData%\Packages\Microsoft.Windows.ContentDeliveryManager_cw5n1h2txyewy\LocalState\Assets` (and `StagedAssets`)
  - **Windows 11 Desktop Spotlight:** `%LocalAppData%\Packages\MicrosoftWindows.Client.CBS_cw5n1h2txyewy\LocalCache\Microsoft\IrisService`
- **Desktop-Only Filtering:** Automatically skips vertical/portrait images (e.g., `1080x1920`), small thumbnails/icons, and non-image files. Only landscape images (`width > height` and `>= 1280x720`) are saved.
- **Content-Based Deduplication:** Never overwrites or duplicates images—skips matches by both filename and SHA-256 file hash (even if you renamed previously saved wallpapers).
- **Daily Auto-Fetch Schedule:** Pick a daily time in the app to create a Windows Task Scheduler job (`SpotlightFetcher_AutoSync`) that runs `SpotlightFetcher.exe --silent` in the background (and catches up on wake if the PC was asleep).
- **Zero External Dependencies:** Runs natively on Windows 10 & Windows 11 using the built-in .NET Framework 4.x runtime.

---

## Installation (for Windows 10 / 11)

### Option 1: Installer (Recommended)
1. Download **`SpotlightFetcher-Setup.exe`** from the [Releases](https://github.com/Abir-droid/Windows-Spotlight-Fetcher/releases) page.
2. Double-click `SpotlightFetcher-Setup.exe`.
   - Installs per-user into `%LocalAppData%\Programs\SpotlightFetcher` (no admin rights needed).
   - Adds a Start Menu shortcut (and optional Desktop shortcut).
   - Registers in **Windows Settings → Apps → Installed apps** for clean one-click uninstall.

### Option 2: Portable Executable
1. Download **`SpotlightFetcher.exe`** (or **`SpotlightFetcher-v*-portable.zip`**) from [Releases](https://github.com/Abir-droid/Windows-Spotlight-Fetcher/releases).
2. Run `SpotlightFetcher.exe` directly from anywhere.

---

## Building from Source

Requires Windows 10/11 (uses the built-in `.NET Framework 4.x` C# compiler `csc.exe`, no Visual Studio installation required).

```powershell
.\build.ps1
```

This generates inside `dist\`:
- `dist\SpotlightFetcher.exe` — standalone portable executable
- `dist\SpotlightFetcher-Setup.exe` — self-contained GUI installer & uninstaller
- `dist\SpotlightFetcher-v<version>-portable.zip` — portable archive

## Creating a New Release (Version Control)

1. Update `VERSION` (for example, `1.0.1`).
2. Commit and tag the release:
   ```bash
   git add VERSION
   git commit -m "Release v1.0.1"
   git tag -a v1.0.1 -m "Release v1.0.1"
   git push origin main --tags
   ```
3. The GitHub Actions workflow (`.github/workflows/release.yml`) automatically builds `SpotlightFetcher-Setup.exe`, `SpotlightFetcher.exe`, and the portable `.zip` and attaches them to the GitHub Release for that tag.

## Data & Uninstall

- Configuration and background sync logs are stored in `%LocalAppData%\SpotlightFetcher\`.
- Uninstalling from **Settings → Apps → Installed apps** removes the app, shortcuts, and scheduled task while leaving your saved wallpapers intact.

## License

[MIT](LICENSE)
