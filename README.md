# Admin Automation for Windows 11

Admin Automation is a portable Windows 11 ISO downloader and upgrade tool. Download and verify an official ISO from Microsoft, then start an in-place upgrade from the same app.

### [⬇ Download AdminAutomation.exe](https://github.com/arnsberg1988/admin-automation-public/releases/latest/download/AdminAutomation.exe)

**Windows 11 · x64 and ARM64 · Portable EXE · English and German**

The link downloads the latest EXE directly. Run it and approve the Windows administrator prompt. No installation is required. The interface opens in English and can be switched to German with **DE**. [Release notes and SHA-256 checksum](https://github.com/arnsberg1988/admin-automation-public/releases/latest)

![Admin Automation for Windows 11 with Windows ISO and Windows Upgrade buttons](docs/admin-automation-windows.png)

## Download and verify a Windows 11 ISO

**Windows ISO** checks the installed build and looks up the current image from Microsoft for your Windows installation language and architecture. When a newer build is available, it downloads the ISO, displays progress, verifies the file against Microsoft's SHA-256 checksum, and saves it in a versioned folder on `C:\`.

If Microsoft does not return a download link, use the app's dialog to open Microsoft's download page and paste the official link or import the downloaded ISO. To remove an image later, right-click **Windows ISO** and select **Delete ISO**. Eject any mounted image in File Explorer first.

## Start a Windows 11 in-place upgrade

**Windows Upgrade** verifies the saved ISO again and mounts it as a virtual DVD. After you confirm, the app opens Microsoft's Windows Setup in upgrade mode, which requests keeping apps and files. Windows Setup runs its standard compatibility checks and stops if that upgrade option is unavailable. Windows may restart during the upgrade.

![Windows Upgrade confirmation showing the saved ISO and the Start Setup button](docs/admin-automation-upgrade.png)

## Build from source

Run on Windows in PowerShell. The build uses the Windows .NET Framework compiler and the assets in this repository.

```powershell
.\Build.ps1
```

In GitHub, use **Actions → Build Windows → Run workflow** to build the portable EXE. The optional release input publishes the EXE and its SHA-256 checksum from the default branch. The current binary is unsigned.

The app contacts Microsoft for the Windows release catalog and ISO files when **Windows ISO** or **Windows Upgrade** is used. It has no application analytics or telemetry service of its own.

## License

Copyright © 2026 Eugen Beidel. Admin Automation is distributed under the [GNU General Public License, version 3](LICENSE). The source code and build scripts for each release are available from the release's source archive.
