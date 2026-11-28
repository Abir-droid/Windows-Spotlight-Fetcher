<div align="center">

# Windows Spotlight Fetcher

**Automatically save desktop-ready horizontal Windows Spotlight wallpapers without touching Windows' original cache files.**

[![Download Installer](https://img.shields.io/badge/Download-Installer%20(.exe)-0067C0?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/Abir-droid/Windows-Spotlight-Fetcher/releases/latest/download/SpotlightFetcher-Setup.exe)
[![Download Portable](https://img.shields.io/badge/Download-Portable%20(.zip)-2EA44F?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/Abir-droid/Windows-Spotlight-Fetcher/releases/latest/download/SpotlightFetcher-portable.zip)
[![Latest Release](https://img.shields.io/github/v/release/Abir-droid/Windows-Spotlight-Fetcher?style=for-the-badge&color=555555)](https://github.com/Abir-droid/Windows-Spotlight-Fetcher/releases/latest)

[![Windows 10 / 11](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D4?style=flat-square)](#installation)
[![No Admin Required](https://img.shields.io/badge/Admin%20Access-Not%20Required-2EA44F?style=flat-square)](#installation)
[![Release Workflow](https://img.shields.io/github/actions/workflow/status/Abir-droid/Windows-Spotlight-Fetcher/release.yml?style=flat-square&label=Build)](https://github.com/Abir-droid/Windows-Spotlight-Fetcher/actions)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow?style=flat-square)](LICENSE)

<br />

<img src="assets/screenshot.png" alt="Windows Spotlight Fetcher Screenshot" width="760" />

</div>

---

## Features

| Feature | Details |
| :--- | :--- |
| **Non-Destructive** | Reads Spotlight caches in place and writes `.jpg` / `.png` copies—Windows' original extensionless files are never renamed or modified. |
| **Both Spotlight Sources** | Supports **Lock Screen Spotlight** (`ContentDeliveryManager\LocalState\Assets` & `StagedAssets`) and **Windows 11 Desktop Spotlight** (`Client.CBS\IrisService`). |
| **Desktop-Only Filter** | Skips vertical/portrait images (e.g., `1080x1920`), small icons, and non-image files. Only saves landscape images (`width > height`, `>= 1280x720`). |
| **SHA-256 Deduplication** | Skips files already present in your save folder by both filename and SHA-256 hash—even if you renamed previously saved wallpapers. |
| **Daily Auto-Fetch** | Built-in time picker registers a per-user Windows Task Scheduler job (`SpotlightFetcher_AutoSync`) that runs silently (`--silent`) and catches up on wake. |
| **Zero Dependencies** | Runs natively on Windows 10 & 11 using the built-in .NET Framework 4.x runtime—no extra downloads or admin rights required. |

---

## Installation

### Option 1 — Installer (Recommended)
1. Click [![Download Installer](https://img.shields.io/badge/Download-SpotlightFetcher--Setup.exe-0067C0?style=flat-square&logo=windows&logoColor=white)](https://github.com/Abir-droid/Windows-Spotlight-Fetcher/releases/latest/download/SpotlightFetcher-Setup.exe)
2. Run `SpotlightFetcher-Setup.exe` (no administrator prompt needed).
   - Installs per-user to `%LocalAppData%\Programs\SpotlightFetcher`
   - Adds a Start Menu shortcut (and optional Desktop shortcut)
   - Registers in **Windows Settings → Apps → Installed apps** for clean one-click uninstall

### Option 2 — Portable
1. Click [![Download Portable](https://img.shields.io/badge/Download-SpotlightFetcher--portable.zip-2EA44F?style=flat-square)](https://github.com/Abir-droid/Windows-Spotlight-Fetcher/releases/latest/download/SpotlightFetcher-portable.zip) *(or grab standalone [`SpotlightFetcher.exe`](https://github.com/Abir-droid/Windows-Spotlight-Fetcher/releases/latest/download/SpotlightFetcher.exe))*.
2. Extract and run `SpotlightFetcher.exe` directly from any folder.

---

## Usage

1. On first launch, choose the destination folder where you want wallpapers saved—the first fetch runs right away.
2. *(Optional)* Enable **Run automatically every day at**, pick your preferred time, and click **Apply Schedule**.
3. Config and background sync logs are stored in `%LocalAppData%\SpotlightFetcher\`.
4. Uninstalling via **Windows Settings → Apps** removes the app, shortcuts, and scheduled task while keeping all your saved wallpapers intact.

---

## Building from Source

Requires Windows 10/11 (uses the built-in `.NET Framework 4.x` C# compiler `csc.exe`—no Visual Studio installation required):

```powershell
.\build.ps1
```

Generated artifacts in `dist\`:
- `dist\SpotlightFetcher.exe` — standalone portable executable
- `dist\SpotlightFetcher-Setup.exe` — self-contained GUI installer & uninstaller
- `dist\SpotlightFetcher-portable.zip` — portable archive

## Creating a New Release

1. Update [`VERSION`](VERSION) (for example, `1.0.2`).
2. Commit, tag, and push:
   ```bash
   git add VERSION
   git commit -m "Release v1.0.2"
   git push origin main
   git tag -a v1.0.2 -m "Release v1.0.2"
   git push origin v1.0.2
   ```
3. GitHub Actions ([`.github/workflows/release.yml`](.github/workflows/release.yml)) automatically builds and publishes the new release assets.

## License

[MIT](LICENSE)
