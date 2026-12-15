using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AdminAutomation
{
    sealed class IsoProgressWindow<T> : GraphiteWindow where T : class
    {
        readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        readonly Label phase, detail, transfer, percent, language;
        readonly GraphiteButton cancel;
        readonly Panel bar;
        readonly bool english;
        readonly CultureInfo culture;
        double ratio;
        bool finished;

        internal T Result { get; private set; }
        internal Exception Error { get; private set; }

        internal IsoProgressWindow(bool english, string module, Func<IProgress<IsoProgress>, CancellationToken, Task<T>> operation)
            : base(module, new Size(465, 275), false, english)
        {
            this.english = english;
            culture = CultureInfo.GetCultureInfo(english ? "en-US" : "de-DE");
            phase = Graphite.Label(english ? "Reading the Windows build…" : "Windows-Build ermitteln…",
                new Rectangle(24, 76, 348, 25), Graphite.Text, 11f, true);
            percent = Graphite.Label("", new Rectangle(375, 76, 66, 25), Graphite.Accent, 10.5f, true);
            percent.TextAlign = ContentAlignment.MiddleRight;
            detail = Graphite.Label("", new Rectangle(24, 105, 415, 22), Graphite.Muted, 9.5f, false);
            language = Graphite.Label("", new Rectangle(24, 130, 415, 22), Graphite.Muted, 9.5f, false);
            bar = new Panel { Bounds = new Rectangle(24, 163, 417, 10), BackColor = Graphite.Canvas };
            bar.Paint += PaintBar;
            transfer = Graphite.Label("", new Rectangle(24, 183, 415, 25), Graphite.Muted, 9.5f, false);
            cancel = new GraphiteButton(english ? "Cancel" : "Abbrechen", new Rectangle(334, 219, 107, 34));
            cancel.Click += (sender, args) => CancelDownload();
            Controls.AddRange(new Control[] { phase, detail, language, bar, transfer, percent, cancel });
            KeyPreview = true;
            KeyDown += (sender, args) => { if (args.KeyCode == Keys.Escape) { args.Handled = true; CancelDownload(); } };
            Shown += async delegate {
                try
                {
                    var progress = new Progress<IsoProgress>(UpdateDownload);
                    Result = await Task.Run(() => operation(progress, cancellation.Token));
                }
                catch (Exception problem)
                {
                    if (!cancellation.IsCancellationRequested) Error = problem;
                }
                finally
                {
                    finished = true;
                    Close();
                }
            };
        }

        void CancelDownload()
        {
            if (finished || cancellation.IsCancellationRequested) return;
            phase.Text = english ? "Cancelling…" : "Vorgang wird abgebrochen…";
            cancel.Enabled = false;
            cancellation.Cancel();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!finished) { e.Cancel = true; CancelDownload(); }
            base.OnFormClosing(e);
        }

        void UpdateDownload(IsoProgress status)
        {
            if (finished || IsDisposed || cancellation.IsCancellationRequested) return;
            phase.Text = status.Phase;
            detail.Text = status.Detail;
            if (!string.IsNullOrEmpty(status.Locale)) language.Text = (english ? "ISO language   " : "ISO-Sprache   ") + status.Locale;
            ratio = status.Total > 0 ? Math.Min(1, (double)status.Done / status.Total) : 0;
            percent.Text = status.Total > 0 ? ratio.ToString("P0", culture) : "";
            if (status.Total > 0 || status.Done > 0)
            {
                string received = FormatBytes(status.Done);
                if (status.Total > 0) received += " / " + FormatBytes(status.Total);
                if (status.BytesPerSecond > 0)
                {
                    received += "  ·  " + FormatBytes(status.BytesPerSecond) + "/s";
                    if (status.Total > status.Done)
                    {
                        TimeSpan remaining = TimeSpan.FromSeconds(Math.Min(86400 * 30, (status.Total - status.Done) / status.BytesPerSecond));
                        string eta = remaining.TotalHours >= 1 ? remaining.ToString(@"h\:mm\:ss", culture) : remaining.ToString(@"m\:ss", culture);
                        if (remaining.TotalDays >= 1) eta = remaining.TotalHours.ToString("0", culture) + " h";
                        received += "  ·  ~" + eta + (english ? " left" : " verbleibend");
                    }
                }
                transfer.Text = received;
                bar.AccessibleName = ratio.ToString("P0", culture);
            }
            else transfer.Text = "";
            bar.Invalidate();
        }

        string FormatBytes(double bytes)
        {
            if (bytes >= 1024 * 1024 * 1024) return (bytes / (1024 * 1024 * 1024)).ToString("0.00", culture) + " GiB";
            if (bytes >= 1024 * 1024) return (bytes / (1024 * 1024)).ToString("0.0", culture) + " MiB";
            return (bytes / 1024).ToString("0", culture) + " KiB";
        }

        void PaintBar(object sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var track = new SolidBrush(Graphite.Border))
            using (GraphicsPath path = Graphite.Rounded(bar.ClientRectangle, bar.Height / 2f))
                e.Graphics.FillPath(track, path);
            float width = (float)(bar.Width * ratio);
            if (width <= 0) return;
            using (var fill = new SolidBrush(Graphite.Accent))
            using (GraphicsPath path = Graphite.Rounded(new RectangleF(0, 0, width, bar.Height), bar.Height / 2f))
                e.Graphics.FillPath(fill, path);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) cancellation.Dispose();
        }
    }

    sealed class ConfirmIsoWindow : GraphiteWindow
    {
        internal ConfirmIsoWindow(SavedIso file, string title, bool deleting, bool english) : base(title, new Size(500, 247), false, english)
        {
            string action = deleting ? (english ? "Delete ISO" : "ISO löschen") : (english ? "Start Setup" : "Setup starten");
            string text = deleting ? (english ? "The version folder is also removed if it is empty." : "Der Versionsordner wird ebenfalls gelöscht, wenn er leer ist.")
                : (english ? "Setup upgrades with apps and files kept if available. Windows can restart."
                    : "Setup übernimmt Apps und Dateien, wenn möglich. Windows kann neu starten.");
            CultureInfo culture = CultureInfo.GetCultureInfo(english ? "en-US" : "de-DE");
            var path = Graphite.Label(file.Path, new Rectangle(24, 75, 452, 24), Graphite.Text, 10f, true);
            var size = Graphite.Label((file.Length / 1073741824d).ToString("0.00", culture) + " GiB  ·  " + file.Locale,
                new Rectangle(24, 104, 452, 22), Graphite.Muted, 9.5f, false);
            var hint = Graphite.Label(text, new Rectangle(24, 133, 452, 43), Graphite.Muted, 9.5f, false);
            var cancel = new GraphiteButton(english ? "Cancel" : "Abbrechen", new Rectangle(231, 189, 110, 35)) { DialogResult = DialogResult.Cancel, TabIndex = 0 };
            var confirm = new GraphiteButton(action, new Rectangle(350, 189, 126, 35), primary: !deleting) { DialogResult = DialogResult.OK, TabIndex = 1 };
            Controls.AddRange(new Control[] { path, size, hint, cancel, confirm });
            CancelButton = cancel;
            ActiveControl = cancel;
        }
    }

    sealed class IsoLinkWindow : GraphiteWindow
    {
        internal Uri Link { get; private set; }
        internal string LocalIso { get; private set; }

        internal IsoLinkWindow(IsoLinkUnavailableException problem, bool english) : base("Windows ISO", new Size(548, 309), false, english)
        {
            MediaRelease release = problem.Release;
            bool canVerify = release.Sha256 != null;
            var message = Graphite.Label(english ? "The Microsoft request could not be completed." : "Die Anfrage an Microsoft konnte nicht abgeschlossen werden.",
                new Rectangle(24, 74, 500, 25), Graphite.Text, 10.5f, true);
            var diagnostic = new TextBox { Bounds = new Rectangle(24, 105, 500, 19), BackColor = Graphite.Canvas, ForeColor = Graphite.Error,
                BorderStyle = BorderStyle.None, ReadOnly = true, Text = problem.Message,
                Font = new Font("Segoe UI", 9f), AccessibleName = english ? "Network error details" : "Netzwerkfehler-Details" };
            string media = "Windows 11 " + release.Version + " · " + (release.Language ?? release.Locale) + " · " + release.Architecture;
            if (release.IsSnapshot) media += " · " + MicrosoftMedia.SnapshotDate;
            var hint = Graphite.Label(media, new Rectangle(24, 136, 500, 22), Graphite.Muted, 9.5f, false);
            var input = new TextBox { Bounds = new Rectangle(24, 167, 500, 25), BackColor = Graphite.Surface, ForeColor = Graphite.Text,
                BorderStyle = BorderStyle.FixedSingle, MaxLength = 4096, AccessibleName = "Microsoft ISO URL", Font = new Font("Segoe UI", 11f) };
            string instruction = canVerify ? (english ? "Paste the Microsoft link or select the downloaded ISO." : "Microsoft-Link einfügen oder heruntergeladene ISO auswählen.")
                : (english ? "No published checksum is available for this language." : "Für diese Sprache ist keine Prüfsumme verfügbar.");
            var error = Graphite.Label(instruction, new Rectangle(24, 200, 500, 23), Graphite.Muted, 9f, false);
            var open = new GraphiteButton(english ? "Open Microsoft" : "Microsoft öffnen", new Rectangle(24, 247, 126, 35));
            var choose = new GraphiteButton(english ? "Select ISO…" : "ISO auswählen…", new Rectangle(159, 247, 114, 35)) { Enabled = canVerify };
            var cancel = new GraphiteButton(english ? "Cancel" : "Abbrechen", new Rectangle(310, 247, 102, 35)) { DialogResult = DialogResult.Cancel };
            var download = new GraphiteButton("Download", new Rectangle(420, 247, 104, 35), primary: true) { Enabled = canVerify };
            open.Click += delegate {
                try { using (Process.Start(new ProcessStartInfo(release.Page.AbsoluteUri) { UseShellExecute = true })) { } }
                catch (System.ComponentModel.Win32Exception failure) { error.Text = failure.Message; }
            };
            choose.Click += delegate {
                using (var picker = new OpenFileDialog { Filter = "Windows ISO (*.iso)|*.iso", CheckFileExists = true,
                    Title = english ? "Select the downloaded Microsoft ISO" : "Heruntergeladene Microsoft-ISO auswählen" })
                {
                    if (picker.ShowDialog(this) != DialogResult.OK) return;
                    LocalIso = picker.FileName;
                    DialogResult = DialogResult.OK;
                }
            };
            download.Click += delegate {
                Uri url;
                if (!MicrosoftMedia.TryIsoUrl(input.Text.Trim(), out url))
                {
                    error.Text = english ? "Paste a direct Microsoft ISO link." : "Einen direkten Microsoft-ISO-Link einfügen.";
                    error.ForeColor = Graphite.Error;
                    input.Focus();
                    return;
                }
                Link = url;
                DialogResult = DialogResult.OK;
            };
            Controls.AddRange(new Control[] { message, diagnostic, hint, input, error, open, choose, cancel, download });
            AcceptButton = download;
            CancelButton = cancel;
            Shown += (sender, args) => input.Focus();
        }
    }
}
