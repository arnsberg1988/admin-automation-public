using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace AdminAutomation
{
    sealed class MediaRelease
    {
        internal Uri Page;
        internal string Version, Architecture, Locale, Language, Sha256;
        internal int Build, ProductId;
        internal bool IsSnapshot;
    }

    sealed class IsoLinkUnavailableException : IOException
    {
        internal readonly MediaRelease Release;
        internal IsoLinkUnavailableException(MediaRelease release, Exception cause) : base(cause.Message, cause) { Release = release; }
    }

    static class MicrosoftMedia
    {
        const string DownloadPage = "https://www.microsoft.com/en-us/software-download/windows11";
        const string ReleasePage = "https://learn.microsoft.com/en-us/windows/release-health/supported-versions-windows-client";
        const string Connector = "https://www.microsoft.com/software-download-connector/api/";
        const string RequestProfile = "606624d44113";
        const string WebSessionOrganization = "y6jn8c31";
        const string WebSessionInstance = "560dc9f3-1aa5-4a2f-b63c-9e18f8d0e175";
        internal const string SnapshotVersion = "26H2";
        internal const string SnapshotDate = "2026-12-14";
        const int SnapshotBuild = 26300;

        static readonly Dictionary<string, string> Languages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "ar", "Arabic" }, { "bg", "Bulgarian" }, { "cs", "Czech" }, { "da", "Danish" },
            { "de", "German" }, { "el", "Greek" }, { "en", "English International" }, { "en-US", "English" },
            { "es", "Spanish" }, { "es-MX", "Spanish (Mexico)" }, { "et", "Estonian" }, { "fi", "Finnish" },
            { "fr", "French" }, { "fr-CA", "French Canadian" }, { "he", "Hebrew" }, { "hr", "Croatian" },
            { "hu", "Hungarian" }, { "it", "Italian" }, { "ja", "Japanese" }, { "ko", "Korean" },
            { "lt", "Lithuanian" }, { "lv", "Latvian" }, { "nb", "Norwegian" }, { "nn", "Norwegian" },
            { "nl", "Dutch" }, { "pl", "Polish" }, { "pt", "Portuguese" }, { "pt-BR", "Brazilian Portuguese" },
            { "ro", "Romanian" }, { "ru", "Russian" }, { "sk", "Slovak" }, { "sl", "Slovenian" },
            { "sr", "Serbian Latin" }, { "sv", "Swedish" }, { "th", "Thai" }, { "tr", "Turkish" },
            { "uk", "Ukrainian" }, { "zh-CN", "Chinese (Simplified)" }, { "zh-SG", "Chinese (Simplified)" },
            { "zh-TW", "Chinese (Traditional)" }, { "zh-HK", "Chinese (Traditional)" }, { "zh-MO", "Chinese (Traditional)" }
        };

        static readonly Regex TableRow = new Regex(@"<tr\b[^>]*>(.*?)</tr\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        static readonly Regex TableCell = new Regex(@"<td\b[^>]*>(.*?)</td\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);

        internal static HttpClient NewClient()
        {
            // Use Windows' TLS policy even when called from a differently targeted host.
            ServicePointManager.SecurityProtocol = SecurityProtocolType.SystemDefault;
            var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = true, UseProxy = true,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate };
            var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(45), MaxResponseContentBufferSize = 8 * 1024 * 1024 };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("AdminAutomation/0.1.0");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US");
            return client;
        }

        internal static Uri PageFor(string architecture) { return new Uri(DownloadPage + (architecture == "arm64" ? "arm64" : "")); }

        internal static async Task<MediaRelease> GetReleaseAsync(HttpClient client, WindowsSystem system, CancellationToken token)
        {
            Uri page = PageFor(system.Architecture);
            Task<string> catalog = ReadTextAsync(client, page, null, token);
            Task<string> support = ReadTextAsync(client, new Uri(ReleasePage), null, token);
            try
            {
                await Task.WhenAll(catalog, support).ConfigureAwait(false);
            }
            catch (Exception problem)
            {
                token.ThrowIfCancellationRequested();
                if (!SourceFailure(problem)) throw;
                if (catalog.Status != TaskStatus.RanToCompletion)
                {
                    Exception downloadProblem = catalog.Exception == null ? problem : catalog.Exception.GetBaseException();
                    throw new IsoLinkUnavailableException(Snapshot(system), downloadProblem);
                }
            }

            try
            {
                return ReadRelease(page, catalog.Result, support.Status == TaskStatus.RanToCompletion ? support.Result : "",
                    system.Locale, system.Architecture);
            }
            catch (InvalidDataException problem) { throw new IsoLinkUnavailableException(Snapshot(system), problem); }
        }

        internal static MediaRelease Snapshot(WindowsSystem system)
        {
            string language = LanguageFor(system.Locale);
            string sha = null;
            if (language != null)
            {
                // Published x64 and ARM64 checksums from Microsoft's respective download pages on SnapshotDate.
                using (var data = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("AdminAutomation.IsoChecksums26H2.tsv")))
                {
                    string line;
                    while ((line = data.ReadLine()) != null)
                    {
                        string[] row = line.Split('\t');
                        if (row.Length != 3 || row[0] != system.Architecture || LanguageKey(row[1]) != LanguageKey(language)) continue;
                        sha = row[2];
                        break;
                    }
                }
            }
            return new MediaRelease { Page = PageFor(system.Architecture), Version = SnapshotVersion, Build = SnapshotBuild,
                Architecture = system.Architecture, Locale = system.Locale, Language = language, Sha256 = sha, IsSnapshot = true };
        }

        internal static MediaRelease ReadRelease(Uri uri, string page, string support, string locale, string architecture)
        {
            Match current = Regex.Match(Plain(page), @"\bCurrent release\s*:\s*Windows\s+11\b.{0,150}?\bVersion\s+(\d{2}H[12])\b", RegexOptions.IgnoreCase);
            if (!current.Success) throw new InvalidDataException("Microsoft: Windows 11 release not found.");
            string version = current.Groups[1].Value.ToUpperInvariant();
            string[] row = Rows(support).FirstOrDefault(cells => cells.Length >= 4 && cells[0] == version
                && cells[1].IndexOf("General Availability", StringComparison.OrdinalIgnoreCase) >= 0);
            int build;
            if (row == null || !int.TryParse(row[3], NumberStyles.None, CultureInfo.InvariantCulture, out build))
            {
                if (version != SnapshotVersion) throw new InvalidDataException("Microsoft: Windows 11 build not found for " + version + ".");
                build = SnapshotBuild;
            }

            string language = LanguageFor(locale);
            string[] hash = language == null ? null : Rows(page).FirstOrDefault(cells => cells.Length >= 2 &&
                LanguageKey(Regex.Replace(cells[0], @"\s+(?:64.bit|ARM64)\s*$", "", RegexOptions.IgnoreCase)) == LanguageKey(language)
                && Regex.IsMatch(cells[1], @"\A[0-9a-f]{64}\z", RegexOptions.IgnoreCase));

            return new MediaRelease { Page = uri, Version = version, Build = build, Architecture = architecture, Locale = locale,
                Language = language, Sha256 = hash == null ? null : hash[1].ToUpperInvariant(), ProductId = ProductId(page, version, architecture) };
        }

        static IEnumerable<string[]> Rows(string html)
        {
            return TableRow.Matches(html).Cast<Match>().Select(row => TableCell.Matches(row.Groups[1].Value).Cast<Match>()
                .Select(cell => Plain(cell.Groups[1].Value)).ToArray());
        }

        static string Plain(string html)
        {
            return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " ")), @"\s+", " ").Trim();
        }

        static string LanguageFor(string locale)
        {
            string language;
            if (Languages.TryGetValue(locale, out language)) return language;
            return Languages.TryGetValue(locale.Split('-')[0], out language) ? language : null;
        }

        static string LanguageKey(string value)
        {
            string key = Regex.Replace(value.ToLowerInvariant(), "[^a-z]", "");
            switch (key)
            {
                case "englishunitedstates": case "englishus": return "english";
                case "englishunitedkingdom": case "englishuk": return "englishinternational";
                case "frenchcanada": return "frenchcanadian";
                case "frenchfrance": return "french";
                case "spanishspain": return "spanish";
                case "portuguesebrazil": return "brazilianportuguese";
                case "portugueseportugal": return "portuguese";
                case "chinesesimplifiedchina": return "chinesesimplified";
                case "chinesetraditionaltaiwan": return "chinesetraditional";
                default: return key;
            }
        }

        static int ProductId(string page, string version, string architecture)
        {
            var options = Regex.Matches(page, "<option\\b[^>]*\\bvalue\\s*=\\s*[\"']?(\\d+)[\"']?[^>]*>(.*?)</option>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            foreach (Match option in options)
            {
                string text = Plain(option.Groups[2].Value);
                if (text.IndexOf("Windows 11", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    text.IndexOf("multi-edition", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    text.IndexOf("China", StringComparison.OrdinalIgnoreCase) < 0)
                    return int.Parse(option.Groups[1].Value, CultureInfo.InvariantCulture);
            }
            return version == "26H2" ? (architecture == "arm64" ? 3816 : 3813) : 0;
        }

        internal static async Task<Uri> GetLinkAsync(HttpClient client, MediaRelease release, CancellationToken token)
        {
            try
            {
                if (release.ProductId == 0) throw new InvalidDataException("Microsoft: edition ID not found.");
                string session = Guid.NewGuid().ToString();
                await OpenWebSessionAsync(client, session, release.Page, token).ConfigureAwait(false);
                string fields = "profile=" + RequestProfile + "&friendlyFileName=undefined&Locale=en-US&sessionID=" + session;
                var skus = Object(await ReadTextAsync(client, new Uri(Connector + "GetSkuInformationByProductEdition?" + fields
                    + "&SKU=undefined&productEditionId=" + release.ProductId.ToString(CultureInfo.InvariantCulture)), release.Page, token).ConfigureAwait(false));

                var localeRow = Items(skus, "Skus").FirstOrDefault(item =>
                    LanguageKey(Value(item, "Language")) == LanguageKey(release.Language) ||
                    LanguageKey(Value(item, "LocalizedLanguage")) == LanguageKey(release.Language) ||
                    Value(item, "Language").Equals(release.Locale, StringComparison.OrdinalIgnoreCase));
                int sku;
                if (localeRow == null || !int.TryParse(Value(localeRow, "Id"), NumberStyles.None, CultureInfo.InvariantCulture, out sku))
                    throw new InvalidDataException("Microsoft: matching ISO language not returned.");

                var links = Object(await ReadTextAsync(client, new Uri(Connector + "GetProductDownloadLinksBySku?" + fields
                    + "&productEditionId=undefined&SKU=" + sku.ToString(CultureInfo.InvariantCulture)), release.Page, token).ConfigureAwait(false));
                string targetType = release.Architecture == "arm64" ? "2" : "1";
                foreach (var link in Items(links, "ProductDownloadOptions").Where(item => Value(item, "DownloadType") == targetType))
                {
                    Uri url;
                    if (TryIsoUrl(Value(link, "Uri"), out url)) return url;
                }
                throw new InvalidDataException("Microsoft: no official ISO link returned.");
            }
            catch (Exception error)
            {
                token.ThrowIfCancellationRequested();
                if (SourceFailure(error) || error is ArgumentException || error is InvalidOperationException)
                    throw new IsoLinkUnavailableException(release, error);
                throw;
            }
        }

        static async Task OpenWebSessionAsync(HttpClient client, string session, Uri referer, CancellationToken token)
        {
            // Use the short-lived session issued by the public Microsoft download page.
            await ReadTextAsync(client, new Uri("https://vlscppe.microsoft.com/tags?org_id=" + WebSessionOrganization
                + "&session_id=" + session), referer, token).ConfigureAwait(false);
            string response = await ReadTextAsync(client, new Uri("https://ov-df.microsoft.com/mdt.js?instanceId=" + WebSessionInstance
                + "&PageId=si&session_id=" + session), referer, token).ConfigureAwait(false);
            Match ticket = Regex.Match(response, @"[?&]w=([0-9a-f]+)", RegexOptions.IgnoreCase);
            Match ticks = Regex.Match(response, "rticks=\\\"\\+?(\\d+)");
            if (!ticket.Success || !ticks.Success) throw new InvalidDataException("Microsoft: download session unavailable.");
            string time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
            await ReadTextAsync(client, new Uri("https://ov-df.microsoft.com/?session_id=" + session + "&CustomerId=" + WebSessionInstance
                + "&PageId=si&w=" + ticket.Groups[1].Value + "&mdt=" + time + "&rticks=" + ticks.Groups[1].Value), referer, token).ConfigureAwait(false);
        }

        static Dictionary<string, object> Object(string json)
        {
            var document = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 }.Deserialize<Dictionary<string, object>>(json);
            if (document == null) throw new InvalidDataException("Microsoft: empty download response.");
            if (Items(document, "Errors").Any()) throw new InvalidDataException("Microsoft: unable to issue a download link.");
            return document;
        }

        static IEnumerable<Dictionary<string, object>> Items(Dictionary<string, object> document, string key)
        {
            object value;
            if (!document.TryGetValue(key, out value) || !(value is IEnumerable)) return Enumerable.Empty<Dictionary<string, object>>();
            return ((IEnumerable)value).OfType<Dictionary<string, object>>();
        }

        static string Value(Dictionary<string, object> document, string key)
        {
            object value;
            return document.TryGetValue(key, out value) ? (Convert.ToString(value, CultureInfo.InvariantCulture) ?? "") : "";
        }

        internal static bool TryIsoUrl(string value, out Uri url)
        {
            return Uri.TryCreate(value, UriKind.Absolute, out url) && IsIsoHost(url) && url.AbsolutePath.EndsWith(".iso", StringComparison.OrdinalIgnoreCase);
        }

        internal static Version BuildFromLink(Uri url)
        {
            Match match = Regex.Match(url.AbsolutePath, @"[_-](\d{5})[_.](\d{1,6})\.iso$", RegexOptions.IgnoreCase);
            return match.Success ? new Version(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)) : null;
        }

        static bool IsIsoHost(Uri url)
        {
            return IsHttps(url) && (url.Host == "software.download.prss.microsoft.com" || url.Host == "software-download.microsoft.com"
                || url.Host == "download.microsoft.com" || url.Host == "software-download.microsoft.com.edgesuite.net");
        }

        static bool IsHttps(Uri url) { return url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort && url.UserInfo.Length == 0; }

        static bool SourceFailure(Exception problem)
        {
            return problem is IOException || problem is InvalidDataException || problem is HttpRequestException || problem is OperationCanceledException;
        }

        internal static string NetworkReason(Exception problem)
        {
            string detail = null;
            for (Exception current = problem; current != null; current = current.InnerException)
            {
                var web = current as WebException;
                if (web != null) detail = web.Status.ToString();
                var socket = current as SocketException;
                if (socket != null) return (detail == null ? "" : detail + " / ") + socket.SocketErrorCode + " (" + socket.NativeErrorCode + ")";
                if (current is System.Security.Authentication.AuthenticationException) detail = "TLS authentication";
            }
            return detail ?? problem.GetBaseException().GetType().Name;
        }

        static async Task<string> ReadTextAsync(HttpClient client, Uri url, Uri referer, CancellationToken token)
        {
            using (HttpResponseMessage response = await GetAsync(client, url, referer, false, token).ConfigureAwait(false))
                return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        }

        internal static async Task<HttpResponseMessage> GetAsync(HttpClient client, Uri uri, Uri referer, bool iso, CancellationToken token)
        {
            for (int hop = 0; hop < 6; hop++)
            {
                if (iso ? !IsIsoHost(uri) : !IsHttps(uri) || !uri.Host.EndsWith(".microsoft.com", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The download server is not an allowed Microsoft HTTPS host.");

                HttpResponseMessage response;
                try
                {
                    using (var request = new HttpRequestMessage(HttpMethod.Get, uri))
                    {
                        request.Headers.Referrer = referer;
                        response = await client.SendAsync(request, iso ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false);
                    }
                }
                catch (HttpRequestException problem) { throw new HttpRequestException(uri.DnsSafeHost + " · " + NetworkReason(problem), problem); }
                catch (OperationCanceledException problem)
                {
                    token.ThrowIfCancellationRequested();
                    throw new HttpRequestException(uri.DnsSafeHost + " · Timeout", problem);
                }
                int status = (int)response.StatusCode;
                if (status >= 300 && status < 400 && response.Headers.Location != null)
                {
                    uri = new Uri(uri, response.Headers.Location);
                    response.Dispose();
                    continue;
                }
                if (response.IsSuccessStatusCode) return response;
                response.Dispose();
                throw new HttpRequestException(uri.DnsSafeHost + " · HTTP " + status.ToString(CultureInfo.InvariantCulture));
            }
            throw new HttpRequestException("Microsoft: too many redirects.");
        }
    }
}
