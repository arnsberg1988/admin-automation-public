using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AdminAutomation
{
    sealed class SavedIso
    {
        internal readonly string Path, Version, Locale, Architecture;
        internal readonly long Length;
        internal readonly DateTime LastWriteUtc;

        SavedIso(FileInfo file, string version, WindowsSystem system)
        {
            Path = file.FullName;
            Version = version;
            Locale = system.Locale;
            Architecture = system.Architecture;
            Length = file.Length;
            LastWriteUtc = file.LastWriteTimeUtc;
        }

        internal static SavedIso Find(string root, WindowsSystem system, string preferred)
        {
            SavedIso selected = null;
            foreach (string directory in Directory.EnumerateDirectories(root, "Windows 11 *"))
            {
                Match match = Regex.Match(System.IO.Path.GetFileName(directory), @"\AWindows 11 (\d{2}H[12])\z");
                if (!match.Success || (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) continue;
                string version = match.Groups[1].Value;
                var file = new FileInfo(WindowsIso.OutputPath(root, version, system.Locale, system.Architecture));
                if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                if (string.Equals(file.FullName, preferred, StringComparison.OrdinalIgnoreCase)) return new SavedIso(file, version, system);
                if (selected == null || string.CompareOrdinal(version, selected.Version) > 0) selected = new SavedIso(file, version, system);
            }
            return selected;
        }

        internal void CheckUnchanged(string root, bool english)
        {
            string expected = WindowsIso.OutputPath(root, Version, Locale, Architecture);
            if (!string.Equals(System.IO.Path.GetFullPath(expected), Path, StringComparison.OrdinalIgnoreCase))
                throw new IOException(english ? "Unexpected ISO path." : "Unerwarteter ISO-Pfad.");
            var file = new FileInfo(Path);
            if (!file.Exists || file.Length != Length || file.LastWriteTimeUtc != LastWriteUtc)
                throw new IOException(english ? "The selected ISO changed. Select it again." : "Das ausgewählte ISO wurde geändert. Bitte erneut auswählen.");
            WindowsIso.RejectReparsePoint(file.DirectoryName);
            WindowsIso.RejectReparsePoint(Path);
        }

        internal void Delete(string root, bool english, Func<string, bool> isMounted)
        {
            CheckUnchanged(root, english);
            if (isMounted(Path)) throw new IOException(english ? "This ISO is mounted. Eject its virtual drive before deleting it."
                : "Das ISO ist eingebunden. Wirf das virtuelle Laufwerk vor dem Löschen aus.");
            CheckUnchanged(root, english);
            File.Delete(Path);

            string directory = System.IO.Path.GetDirectoryName(Path);
            try
            {
                if (!Directory.EnumerateFileSystemEntries(directory).Any()) Directory.Delete(directory, false);
            }
            catch (IOException) { } // The ISO is gone; a folder that is in use can be kept.
            catch (UnauthorizedAccessException) { }
        }
    }

    static class WindowsUpgrade
    {
        internal const string SetupArguments = "/auto upgrade";

        internal static async Task<Process> StartAsync(SavedIso iso, MediaRelease previous, bool english,
            IProgress<IsoProgress> progress, CancellationToken token)
        {
            iso.CheckUnchanged(WindowsIso.StorageRoot, english);
            WindowsSystem system = WindowsSystem.Read();
            progress.Report(new IsoProgress { Phase = english ? "Checking the Windows release…" : "Windows-Version wird geprüft…", Detail = iso.Path, Locale = iso.Locale });
            using (var file = new FileStream(iso.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 1048576,
                FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                string phase = english ? "Verifying the ISO…" : "ISO wird geprüft…";
                string hash = await WindowsIso.CopyWithHashAsync(file, Stream.Null, file.Length,
                    (done, speed) => progress.Report(new IsoProgress { Phase = phase, Detail = iso.Path, Done = done, Total = file.Length, BytesPerSecond = speed }), token).ConfigureAwait(false);
                MediaRelease release = await VerifyReleaseAsync(iso, system, previous, hash, english, token).ConfigureAwait(false);
                if (release.Build < system.Build)
                    throw new InvalidOperationException(english ? "This ISO is for an older Windows release." : "Dieses ISO gehört zu einer älteren Windows-Version.");

                token.ThrowIfCancellationRequested();
                progress.Report(new IsoProgress { Phase = english ? "Mounting the ISO…" : "ISO wird eingebunden…", Detail = iso.Path });
                MountedIso mounted = IsoDrive.Mount(iso.Path);
                try
                {
                    token.ThrowIfCancellationRequested();
                    progress.Report(new IsoProgress { Phase = english ? "Starting Windows Setup…" : "Windows Setup wird gestartet…", Detail = mounted.Root });
                    Process process = Process.Start(SetupStartInfo(mounted.Root));
                    if (process == null) throw new InvalidOperationException("Windows Setup could not be started.");
                    return process;
                }
                catch
                {
                    if (mounted.NewlyMounted) IsoDrive.TryDismount(iso.Path);
                    throw;
                }
            }
        }

        internal static async Task<MediaRelease> VerifyReleaseAsync(SavedIso iso, WindowsSystem system, MediaRelease previous,
            string hash, bool english, CancellationToken token)
        {
            if (Matches(previous, iso, hash)) return previous;
            MediaRelease snapshot = MicrosoftMedia.Snapshot(system);
            if (Matches(snapshot, iso, hash)) return snapshot;
            using (HttpClient client = MicrosoftMedia.NewClient())
            {
                try
                {
                    MediaRelease live = await MicrosoftMedia.GetReleaseAsync(client, system, token).ConfigureAwait(false);
                    if (Matches(live, iso, hash)) return live;
                }
                catch (IsoLinkUnavailableException) { token.ThrowIfCancellationRequested(); }
            }
            throw new InvalidDataException(english ? "The ISO could not be verified against a Microsoft checksum. Use Windows ISO to prepare it again."
                : "Für dieses ISO konnte keine passende Microsoft-Prüfsumme bestätigt werden. Bereite es über Windows ISO erneut vor.");
        }

        static bool Matches(MediaRelease release, SavedIso iso, string hash)
        {
            return release != null && release.Version == iso.Version && release.Architecture == iso.Architecture
                && string.Equals(release.Locale, iso.Locale, StringComparison.OrdinalIgnoreCase)
                && string.Equals(release.Sha256, hash, StringComparison.OrdinalIgnoreCase);
        }

        internal static ProcessStartInfo SetupStartInfo(string driveRoot)
        {
            if (!Regex.IsMatch(driveRoot, @"\A[A-Z]:\\\z")) throw new IOException("Invalid virtual DVD drive.");
            string setup = Path.Combine(driveRoot, "setup.exe");
            return new ProcessStartInfo(setup, SetupArguments) { WorkingDirectory = driveRoot, UseShellExecute = true, Verb = "runas" };
        }
    }

    sealed class MountedIso
    {
        internal readonly string Root;
        internal readonly bool NewlyMounted;
        internal MountedIso(string root, bool newlyMounted) { Root = root; NewlyMounted = newlyMounted; }
    }

    static class IsoDrive
    {
        const string MountScript = @"
$disk = Get-DiskImage -ImagePath $image
$attachedHere = $false
try {
    if (!$disk.Attached) {
        $disk = Mount-DiskImage -ImagePath $image -StorageType ISO -Access ReadOnly -PassThru
        $attachedHere = $true
    }
    for ($i = 0; $i -lt 25; $i++) {
        foreach ($volume in ($disk | Get-Volume -ErrorAction SilentlyContinue)) {
            if (!$volume.DriveLetter) { continue }
            $drive = '{0}:\' -f $volume.DriveLetter
            if (Test-Path -LiteralPath (Join-Path $drive 'setup.exe') -PathType Leaf) {
                [Console]::WriteLine(('{0}|{1}' -f $volume.DriveLetter, [int]$attachedHere))
                return
            }
        }
        Start-Sleep -Milliseconds 200
    }
    throw 'Windows Setup (setup.exe) was not found on the mounted ISO.'
} catch {
    if ($attachedHere) { Dismount-DiskImage -ImagePath $image -ErrorAction SilentlyContinue | Out-Null }
    throw
}";

        internal static MountedIso Mount(string path)
        {
            string output = Run(path, MountScript);
            Match match = Regex.Match(output, @"\A([A-Z])\|([01])\z", RegexOptions.IgnoreCase);
            if (!match.Success) throw new IOException("Windows did not return a mounted ISO drive letter.");
            return new MountedIso(match.Groups[1].Value.ToUpperInvariant() + @":\", match.Groups[2].Value == "1");
        }

        internal static bool IsMounted(string path)
        {
            string output = Run(path, "[Console]::WriteLine([int]((Get-DiskImage -ImagePath $image).Attached))");
            if (output == "0" || output == "1") return output == "1";
            throw new IOException("Windows did not return the ISO mount status.");
        }

        internal static void TryDismount(string path)
        {
            try { Run(path, "Dismount-DiskImage -ImagePath $image | Out-Null"); }
            catch (IOException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        static string Run(string path, string script)
        {
            string prefix = "$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [System.Text.Encoding]::UTF8; $image = $env:ADMIN_AUTOMATION_ISO_PATH;\n";
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(prefix + script));
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                "-NoProfile -NonInteractive -EncodedCommand " + encoded) { UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
            start.EnvironmentVariables["ADMIN_AUTOMATION_ISO_PATH"] = path;
            using (Process process = Process.Start(start))
            {
                Task<string> output = process.StandardOutput.ReadToEndAsync();
                Task<string> error = process.StandardError.ReadToEndAsync();
                process.WaitForExit();
                if (process.ExitCode != 0)
                    throw new IOException("Windows Storage (" + process.ExitCode.ToString(CultureInfo.InvariantCulture) + "): " + error.GetAwaiter().GetResult().Trim());
                return output.GetAwaiter().GetResult().Trim();
            }
        }
    }
}
