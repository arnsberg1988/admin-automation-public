using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace AdminAutomation
{
    sealed class WindowsSystem
    {
        internal int Build, Revision;
        internal string Architecture, Locale;

        internal string Description
        {
            get { return string.Format(CultureInfo.InvariantCulture, "Build {0}.{1}  ·  {2}  ·  {3}", Build, Revision, Locale, Architecture); }
        }

        internal static WindowsSystem Read()
        {
            var system = new WindowsSystem();
            using (RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (RegistryKey version = machine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            {
                if (version == null || !int.TryParse(version.GetValue("CurrentBuildNumber", "") as string,
                    NumberStyles.None, CultureInfo.InvariantCulture, out system.Build))
                    throw new InvalidOperationException("Windows build number could not be read.");
                system.Revision = Convert.ToInt32(version.GetValue("UBR", 0), CultureInfo.InvariantCulture);
            }
            ushort process, native;
            if (!IsWow64Process2(GetCurrentProcess(), out process, out native))
                throw new InvalidOperationException("Windows architecture could not be read.");
            if (native == 0x8664) system.Architecture = "x64";
            else if (native == 0xAA64) system.Architecture = "arm64";
            else throw new InvalidOperationException("Windows 11 ISO requires x64 or ARM64.");

            system.Locale = CultureInfo.GetCultureInfo(GetSystemDefaultUILanguage()).Name;
            if (system.Locale.Length == 0) throw new InvalidOperationException("Windows install language could not be read.");
            return system;
        }

        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern ushort GetSystemDefaultUILanguage();
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool IsWow64Process2(IntPtr process, out ushort guest, out ushort native);
    }

    sealed class IsoResult
    {
        internal string Path, System, Release;
        internal MediaRelease Media;
    }

    sealed class IsoProgress
    {
        internal string Phase, Detail;
        internal string Locale;
        internal long Done, Total;
        internal double BytesPerSecond;
    }

    static class WindowsIso
    {
        internal const string StorageRoot = @"C:\";
        const int BufferSize = 1024 * 1024;
        const long MinimumIsoBytes = 100L * 1024 * 1024;
        const long SpareBytes = 64L * 1024 * 1024;

        internal static async Task<IsoResult> PrepareAsync(bool english, IProgress<IsoProgress> progress, CancellationToken token,
            MediaRelease knownRelease = null, Uri manualLink = null, string localIso = null)
        {
            WindowsSystem system = WindowsSystem.Read();
            string start = localIso != null ? (english ? "Checking the selected ISO…" : "Ausgewähltes ISO prüfen…")
                : (english ? "Checking Microsoft for the latest ISO…" : "Aktuelles ISO bei Microsoft prüfen…");
            progress.Report(new IsoProgress { Phase = start, Detail = system.Description, Locale = system.Locale });
            using (HttpClient client = MicrosoftMedia.NewClient())
            {
                MediaRelease release = knownRelease ?? await MicrosoftMedia.GetReleaseAsync(client, system, token).ConfigureAwait(false);
                string destination = OutputPath(release);
                var result = new IsoResult { System = system.Description, Media = release,
                    Release = "Windows 11 " + release.Version + "  ·  Build " + release.Build.ToString(CultureInfo.InvariantCulture) };

                if (release.Sha256 != null && File.Exists(destination))
                {
                    Report(progress, english ? "Verifying the saved ISO…" : "Gespeichertes ISO prüfen…", result.Release);
                    if (await HasHashAsync(destination, release.Sha256, token).ConfigureAwait(false))
                    {
                        result.Path = destination;
                        return result;
                    }
                }

                if (localIso == null && system.Build > release.Build) return result;
                if (release.Language == null || release.Sha256 == null)
                {
                    if (system.Build == release.Build) return result;
                    throw new InvalidDataException(english ? "Microsoft does not publish an ISO checksum for " + system.Locale + "."
                        : "Microsoft veröffentlicht keine ISO-Prüfsumme für " + system.Locale + ".");
                }

                Uri url = null;
                if (localIso == null)
                {
                    Report(progress, english ? "Requesting a Microsoft download link…" : "Downloadlink bei Microsoft abrufen…", result.Release);
                    url = manualLink ?? await MicrosoftMedia.GetLinkAsync(client, release, token).ConfigureAwait(false);
                    Version mediaBuild = MicrosoftMedia.BuildFromLink(url);
                    if (mediaBuild != null)
                    {
                        if (mediaBuild.Major != release.Build)
                            throw new InvalidDataException(english ? "The Microsoft link points to a different Windows release."
                                : "Der Microsoft-Link verweist auf eine andere Windows-Version.");
                        result.Release = "Windows 11 " + release.Version + "  ·  Build " + mediaBuild;
                    }
                    if (manualLink == null && !IsOlder(system, release, mediaBuild)) return result;
                }

                token.ThrowIfCancellationRequested();
                string directory = Path.GetDirectoryName(destination);
                CreateMediaDirectory(directory);
                using (new FileStream(Path.Combine(directory, "AdminAutomation-download.lock"), FileMode.OpenOrCreate,
                    FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose))
                {
                    if (File.Exists(destination) && await HasHashAsync(destination, release.Sha256, token).ConfigureAwait(false))
                    {
                        result.Path = destination;
                        return result;
                    }

                    try
                    {
                        if (localIso != null)
                            await ImportAsync(localIso, destination, release.Sha256, result.Release, english, progress, token).ConfigureAwait(false);
                        else await DownloadAsync(client, url, destination, release.Sha256, result.Release, english, progress, token).ConfigureAwait(false);
                    }
                    catch (HttpRequestException error)
                    {
                        token.ThrowIfCancellationRequested();
                        throw new IsoLinkUnavailableException(release, error);
                    }
                    result.Path = destination;
                    return result;
                }
            }
        }

        internal static string OutputPath(MediaRelease release)
        {
            return OutputPath(StorageRoot, release.Version, release.Locale, release.Architecture);
        }

        internal static string OutputPath(string root, string version, string locale, string architecture)
        {
            return Path.Combine(root, "Windows 11 " + version, "Windows11_" + version + "_" + locale + "_" + architecture + ".iso");
        }

        internal static bool IsOlder(WindowsSystem system, MediaRelease release, Version exact)
        {
            return system.Build < release.Build || (system.Build == release.Build && exact != null && system.Revision < exact.Minor);
        }

        static void Report(IProgress<IsoProgress> progress, string phase, string detail)
        {
            progress.Report(new IsoProgress { Phase = phase, Detail = detail });
        }

        static void CreateMediaDirectory(string path)
        {
            if (!Directory.Exists(path))
            {
                var security = new DirectorySecurity();
                security.SetAccessRuleProtection(true, false);
                AddDirectoryRule(security, WellKnownSidType.LocalSystemSid, FileSystemRights.FullControl);
                AddDirectoryRule(security, WellKnownSidType.BuiltinAdministratorsSid, FileSystemRights.FullControl);
                AddDirectoryRule(security, WellKnownSidType.BuiltinUsersSid, FileSystemRights.ReadAndExecute);
                Directory.CreateDirectory(path, security);
            }
            RejectReparsePoint(path);
        }

        static void AddDirectoryRule(DirectorySecurity security, WellKnownSidType group, FileSystemRights rights)
        {
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(group, null), rights,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        }

        internal static void RejectReparsePoint(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Windows ISO: redirected file or folder: " + path);
        }

        static async Task<bool> HasHashAsync(string path, string expected, CancellationToken token)
        {
            RejectReparsePoint(path);
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                if (file.Length < MinimumIsoBytes) return false;
                string hash = await CopyWithHashAsync(file, Stream.Null, file.Length, null, token).ConfigureAwait(false);
                return hash.Equals(expected, StringComparison.OrdinalIgnoreCase);
            }
        }

        internal static async Task DownloadAsync(HttpClient client, Uri uri, string destination, string expected, string release,
            bool english, IProgress<IsoProgress> progress, CancellationToken token)
        {
            try
            {
                using (HttpResponseMessage response = await MicrosoftMedia.GetAsync(client, uri, null, true, token).ConfigureAwait(false))
                {
                    long total = response.Content.Headers.ContentLength.GetValueOrDefault();
                    string contentType = response.Content.Headers.ContentType == null ? "" : response.Content.Headers.ContentType.MediaType;
                    if (contentType.StartsWith("text/", StringComparison.OrdinalIgnoreCase) || (total > 0 && total < MinimumIsoBytes))
                        throw new InvalidDataException(english ? "The Microsoft response is not a Windows ISO." : "Die Microsoft-Antwort ist kein Windows-ISO.");
                    using (Stream input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (CancellationTokenRegistration cancel = token.Register(input.Dispose))
                        await SaveVerifiedAsync(input, total, destination, expected, release, english,
                            english ? "Downloading Windows ISO…" : "Windows-ISO herunterladen…", progress, token).ConfigureAwait(false);
                }
            }
            catch (ObjectDisposedException) { token.ThrowIfCancellationRequested(); throw; }
            catch (IOException) { token.ThrowIfCancellationRequested(); throw; }
        }

        internal static async Task ImportAsync(string localIso, string destination, string expected, string release,
            bool english, IProgress<IsoProgress> progress, CancellationToken token)
        {
            if (!string.Equals(Path.GetExtension(localIso), ".iso", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(english ? "Select a Windows ISO file." : "Eine Windows-ISO-Datei auswählen.");
            using (var input = new FileStream(localIso, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                if (input.Length < MinimumIsoBytes)
                    throw new InvalidDataException(english ? "The selected file is too small to be a Windows ISO." : "Die gewählte Datei ist zu klein für ein Windows-ISO.");
                await SaveVerifiedAsync(input, input.Length, destination, expected, release, english,
                    english ? "Copying Windows ISO…" : "Windows-ISO kopieren…", progress, token).ConfigureAwait(false);
            }
        }

        static async Task SaveVerifiedAsync(Stream input, long total, string destination, string expected, string release,
            bool english, string phase, IProgress<IsoProgress> progress, CancellationToken token)
        {
            long required = total > 0 ? total : 8L * 1024 * 1024 * 1024;
            if (new DriveInfo(Path.GetPathRoot(destination)).AvailableFreeSpace < required + SpareBytes)
                throw new IOException(english ? "Not enough free space on C:." : "Zu wenig freier Speicher auf C:.");

            string partial = Path.Combine(Path.GetDirectoryName(destination), Guid.NewGuid().ToString("N") + ".iso.part");
            try
            {
                using (var file = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous))
                {
                    string actual = await CopyWithHashAsync(input, file, total,
                        (done, speed) => progress.Report(new IsoProgress { Phase = phase, Detail = release, Done = done, Total = total, BytesPerSecond = speed }), token).ConfigureAwait(false);
                    progress.Report(new IsoProgress { Phase = english ? "Verifying SHA-256…" : "SHA-256 prüfen…", Detail = release,
                        Done = file.Length, Total = file.Length });
                    if (file.Length < MinimumIsoBytes || !actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(english ? "The ISO failed Microsoft's SHA-256 check." : "Die ISO-Prüfsumme stimmt nicht mit Microsoft überein.");
                    file.Flush(true);
                }
                token.ThrowIfCancellationRequested();
                if (File.Exists(destination))
                {
                    RejectReparsePoint(destination);
                    File.Replace(partial, destination, null);
                }
                else File.Move(partial, destination);
            }
            finally
            {
                try { File.Delete(partial); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        internal static async Task<string> CopyWithHashAsync(Stream input, Stream output, long total,
            Action<long, double> update, CancellationToken token)
        {
            using (var sha = SHA256.Create())
            {
                var clock = Stopwatch.StartNew();
                long done = 0;
                double last = 0;
                var buffer = new byte[BufferSize];
                if (update != null) update(0, 0);
                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    int count = await input.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false);
                    if (count == 0) break;
                    done += count;
                    if (total > 0 && done > total) throw new InvalidDataException("The ISO exceeded its declared size.");
                    sha.TransformBlock(buffer, 0, count, buffer, 0);
                    await output.WriteAsync(buffer, 0, count, token).ConfigureAwait(false);
                    double elapsed = clock.Elapsed.TotalSeconds;
                    if (update != null && elapsed - last >= .25)
                    {
                        update(done, done / elapsed);
                        last = elapsed;
                    }
                }
                if (total > 0 && done != total) throw new EndOfStreamException("The ISO download was incomplete.");
                sha.TransformFinalBlock(new byte[0], 0, 0);
                if (update != null) update(done, done / Math.Max(.001, clock.Elapsed.TotalSeconds));
                return BitConverter.ToString(sha.Hash).Replace("-", "");
            }
        }
    }
}
