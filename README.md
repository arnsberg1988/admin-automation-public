# Admin Automation

Portable Windows 11 utility for preparing official installation media and starting an in-place upgrade. The interface opens in English and can be switched to German.

Download `AdminAutomation.exe` from [Releases](../../releases/latest) and run it. Windows asks for administrator approval. No installation is required.

## Windows ISO

Checks the installed Windows build and looks up the current Windows 11 ISO from Microsoft for the system's installation language and architecture. Downloads the ISO when a newer build is available, verifies it against Microsoft's SHA-256 checksum, and saves it in a versioned folder on `C:\`.

If Microsoft does not return a download link to the app, open the official download page from the dialog and paste the Microsoft link or import the ISO you downloaded. Right-click **Windows ISO** to delete the saved image. Eject a mounted image in File Explorer before removing it.

## Windows Upgrade

Checks the saved ISO again, mounts it as a virtual DVD, and starts Microsoft's Windows Setup after confirmation. The upgrade uses Windows Setup's standard compatibility checks and requests keeping apps and data. Setup stops if it cannot perform that upgrade. Windows may restart during the upgrade.

## Build from source

Run on Windows in PowerShell. The build uses the Windows .NET Framework compiler and the assets in this repository.

```powershell
.\Build.ps1
```

In GitHub, use **Actions → Build Windows → Run workflow** to build the portable EXE. The optional release input publishes the EXE and its SHA-256 checksum from the default branch. The current releases are unsigned.

The app contacts Microsoft for the Windows release catalog and ISO files when **Windows ISO** or **Windows Upgrade** is used. It has no application analytics or telemetry service of its own.

## License

Copyright © 2026 Eugen Beidel. Admin Automation is distributed under the [GNU General Public License, version 3](LICENSE). The source code and build scripts for each release are available from the release's source archive.
