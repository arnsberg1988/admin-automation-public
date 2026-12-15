<h1 align="center">Admin Automation</h1>

<p align="center">
  <strong>Portable Windows 11 ISO downloader and upgrade tool</strong><br>
  Get an official ISO from Microsoft, verify it, and start an in-place upgrade.
</p>

<h2 align="center">
  <a href="https://github.com/arnsberg1988/admin-automation-public/releases/latest/download/AdminAutomation.exe">⬇ Download AdminAutomation.exe</a>
</h2>

<p align="center"><strong>Windows 11 · x64 and ARM64 · Portable EXE · English and German</strong></p>

<p align="center">
  Run the EXE and approve the Windows administrator prompt. No installation is required.<br>
  The app opens in English. Select <strong>DE</strong> to switch to German.
</p>

<p align="center">
  <a href="https://github.com/arnsberg1988/admin-automation-public/releases/latest">Release notes and SHA-256 checksum</a>
</p>

<p align="center">
  <img src="docs/admin-automation-windows.png" alt="Admin Automation for Windows 11 with Windows ISO and Windows Upgrade buttons" width="388">
</p>

<h2 align="center">Download and verify a Windows 11 ISO</h2>

<p align="center">
  <strong>Windows ISO</strong> checks your installed build and finds the current Microsoft image for your Windows installation language and architecture.
  When a newer build is available, the app downloads the ISO, displays progress, verifies Microsoft's <strong>SHA-256 checksum</strong>, and saves the file in a versioned folder on <code>C:\</code>.
</p>

<p align="center">
  If Microsoft does not return a download link, use the app's dialog to open Microsoft's download page and paste the official link or import the downloaded ISO.
  To remove an image later, right-click <strong>Windows ISO</strong> and select <strong>Delete ISO</strong>. Eject any mounted image in File Explorer first.
</p>

<h2 align="center">Start a Windows 11 in-place upgrade</h2>

<p align="center">
  <strong>Windows Upgrade</strong> verifies and mounts the saved ISO as a virtual DVD.
  After you confirm, the app opens Microsoft Windows Setup in upgrade mode and requests <strong>keeping apps and files</strong>.
  Setup checks compatibility and stops if that option is unavailable. Windows may restart during the upgrade.
</p>

<p align="center">
  <img src="docs/admin-automation-upgrade.png" alt="Windows Upgrade confirmation showing the saved ISO and the Start Setup button" width="500">
</p>

<h2 align="center">Build from source</h2>

<p align="center">Run <code>.\Build.ps1</code> in PowerShell on Windows to build with the Windows .NET Framework compiler and the assets in this repository.</p>

<p align="center">
  On GitHub, choose <strong>Actions → Build Windows → Run workflow</strong> to build the portable EXE.
  The optional release input publishes the EXE and its SHA-256 checksum from the default branch. The current binary is unsigned.
</p>

<h2 align="center">Code signing policy</h2>

<p align="center">
  Admin Automation is applying for free code signing provided by <a href="https://signpath.io/">SignPath.io</a>, with a certificate from the <a href="https://signpath.org/">SignPath Foundation</a>.
  The current release is unsigned.
</p>

<p align="center">
  <a href="https://github.com/arnsberg1988">Eugen Beidel</a> maintains the source repository and reviews contributions.
  The maintainer will approve each signing request for a public release.
</p>

<p align="center">
  The app contacts Microsoft for the Windows release catalog and ISO files when <strong>Windows ISO</strong> or <strong>Windows Upgrade</strong> is used.
  It has no application analytics or telemetry service of its own.
</p>

<h2 align="center">License</h2>

<p align="center">
  Copyright © 2026 Eugen Beidel. Licensed under the <a href="LICENSE">GNU General Public License, version 3</a>.<br>
  The source code and build scripts for each release are available from the release's source archive.
</p>
