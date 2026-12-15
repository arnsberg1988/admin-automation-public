using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AdminAutomation
{
    static class Graphite
    {
        internal static readonly Color Canvas = Color.FromArgb(29, 30, 33);
        internal static readonly Color Surface = Color.FromArgb(40, 42, 46);
        internal static readonly Color Button = Color.FromArgb(48, 50, 55);
        internal static readonly Color Hover = Color.FromArgb(62, 65, 72);
        internal static readonly Color Border = Color.FromArgb(66, 69, 75);
        internal static readonly Color Text = Color.FromArgb(242, 243, 244);
        internal static readonly Color Muted = Color.FromArgb(179, 183, 190);
        internal static readonly Color Accent = Color.FromArgb(156, 226, 188);
        internal static readonly Color Error = Color.FromArgb(255, 155, 155);

        internal static GraphicsPath Rounded(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float arc = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
            if (arc <= 0) { path.AddRectangle(rect); return path; }
            path.AddArc(rect.X, rect.Y, arc, arc, 180, 90);
            path.AddArc(rect.Right - arc, rect.Y, arc, arc, 270, 90);
            path.AddArc(rect.Right - arc, rect.Bottom - arc, arc, arc, 0, 90);
            path.AddArc(rect.X, rect.Bottom - arc, arc, arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static Label Label(string value, Rectangle bounds, Color color, float size, bool semibold)
        {
            return new Label { Text = value, Bounds = bounds, ForeColor = color,
                Font = new Font(semibold ? "Segoe UI Semibold" : "Segoe UI", size),
                AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        }
    }

    abstract class RoundedSurface : Form
    {
        readonly int radius;

        protected RoundedSurface(int radius, Color background)
        {
            this.radius = radius;
            BackColor = background;
            ForeColor = Graphite.Text;
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            DoubleBuffered = true;
        }

        protected override CreateParams CreateParams
        {
            get { CreateParams value = base.CreateParams; value.ClassStyle |= 0x00020000; return value; }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (radius == 0 || ClientSize.Width < 2 || ClientSize.Height < 2) return;
            using (GraphicsPath path = Graphite.Rounded(ClientRectangle, radius * DeviceDpi / 96f))
            {
                Region previous = Region;
                Region = new Region(path);
                if (previous != null) previous.Dispose();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Graphite.Rounded(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), radius * DeviceDpi / 96f))
            using (var border = new Pen(Graphite.Border)) e.Graphics.DrawPath(border, path);
        }
    }

    enum ButtonSymbol { None, Iso, Upgrade, Minimize, Close }

    sealed class GraphiteButton : Button
    {
        readonly ButtonSymbol symbol;
        readonly bool primary;
        bool hovering, pressed;

        internal bool Completed { get; set; }
        bool IsModule { get { return symbol == ButtonSymbol.Iso || symbol == ButtonSymbol.Upgrade; } }

        internal GraphiteButton(string text, Rectangle bounds, ButtonSymbol symbol = ButtonSymbol.None, bool primary = false)
        {
            this.symbol = symbol;
            this.primary = primary;
            Text = text;
            Bounds = bounds;
            FlatStyle = FlatStyle.Flat;
            ForeColor = Graphite.Text;
            BackColor = Graphite.Canvas;
            Font = new Font("Segoe UI Semibold", symbol == ButtonSymbol.Upgrade ? 9.5f : symbol == ButtonSymbol.Iso ? 11f : 9f);
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float scale = DeviceDpi / 96f;
            Color fill = primary && Enabled ? Graphite.Accent : Graphite.Button;
            if (!Enabled || pressed) fill = Graphite.Surface;
            else if (hovering) fill = primary ? Color.FromArgb(183, 238, 207) : Graphite.Hover;

            Color outline = Focused && ShowFocusCues ? Graphite.Accent : Graphite.Border;
            using (GraphicsPath shape = Graphite.Rounded(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), (IsModule ? 13 : 9) * scale))
            using (var brush = new SolidBrush(fill))
            using (var border = new Pen(outline))
            {
                graphics.FillPath(brush, shape);
                graphics.DrawPath(border, shape);
            }

            if (symbol == ButtonSymbol.Minimize || symbol == ButtonSymbol.Close)
            {
                float x = Width / 2f, y = Height / 2f, half = 4f * scale;
                using (var pen = new Pen(Graphite.Text, 1.4f * scale))
                {
                    if (symbol == ButtonSymbol.Minimize) graphics.DrawLine(pen, x - half, y + 2 * scale, x + half, y + 2 * scale);
                    else
                    {
                    graphics.DrawLine(pen, x - half, y - half, x + half, y + half);
                    graphics.DrawLine(pen, x - half, y + half, x + half, y - half);
                    }
                }
                return;
            }

            Color ink = !Enabled ? Graphite.Muted : primary ? Graphite.Canvas : Graphite.Text;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            Rectangle text = ClientRectangle;
            if (IsModule)
            {
                float x = 14 * scale, y = Height / 2f - 6 * scale;
                using (var pen = new Pen(Graphite.Accent, 1.45f * scale))
                {
                    float arrow = symbol == ButtonSymbol.Iso ? y + 8 * scale : y - 2 * scale;
                    float sides = symbol == ButtonSymbol.Iso ? y + 4 * scale : y + 2 * scale;
                    graphics.DrawLine(pen, x + 8 * scale, y - 2 * scale, x + 8 * scale, y + 8 * scale);
                    graphics.DrawLines(pen, new[] { new PointF(x + 4 * scale, sides), new PointF(x + 8 * scale, arrow), new PointF(x + 12 * scale, sides) });
                    graphics.DrawLines(pen, new[] { new PointF(x, y + 9 * scale), new PointF(x, y + 13 * scale), new PointF(x + 16 * scale, y + 13 * scale), new PointF(x + 16 * scale, y + 9 * scale) });
                }
                if (symbol != ButtonSymbol.Upgrade)
                using (var pen = new Pen(Completed ? Graphite.Accent : Graphite.Muted, 1.35f * scale))
                {
                    float right = Width - 17 * scale, middle = Height / 2f;
                    PointF[] glyph = Completed
                        ? new[] { new PointF(right - 4 * scale, middle), new PointF(right - scale, middle + 3 * scale), new PointF(right + 5 * scale, middle - 4 * scale) }
                        : new[] { new PointF(right - 3 * scale, middle - 4 * scale), new PointF(right + scale, middle), new PointF(right - 3 * scale, middle + 4 * scale) };
                    graphics.DrawLines(pen, glyph);
                }
                int rightPadding = symbol == ButtonSymbol.Upgrade ? 11 : 23;
                text = Rectangle.FromLTRB((int)(37 * scale), 0, Width - (int)(rightPadding * scale), Height);
                flags |= TextFormatFlags.NoPadding;
            }
            else flags |= TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(graphics, Text, Font, text, ink, flags);
        }

        protected override void OnMouseEnter(EventArgs e) { hovering = true; base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hovering = pressed = false; base.OnMouseLeave(e); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = e.Button == MouseButtons.Left; base.OnMouseDown(e); Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; base.OnMouseUp(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    abstract class GraphiteWindow : RoundedSurface
    {
        readonly Icon productIcon;

        protected GraphiteWindow(string title, Size size, bool main, bool english) : base(22, Graphite.Canvas)
        {
            Text = title;
            ClientSize = size;
            ShowInTaskbar = main;
            StartPosition = main ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
            productIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (productIcon != null) Icon = productIcon;

            var caption = Graphite.Label(title, new Rectangle(main ? 57 : 23, 16, main ? 193 : size.Width - 92, 31), Graphite.Text, main ? 12f : 13f, true);
            caption.MouseDown += BeginDrag;
            Controls.Add(caption);
            if (main)
            {
                var mark = new Panel { Bounds = new Rectangle(21, 17, 29, 29), BackColor = Graphite.Canvas };
                mark.Paint += (sender, args) => { if (productIcon != null) args.Graphics.DrawIcon(productIcon, mark.ClientRectangle); };
                mark.MouseDown += BeginDrag;
                Controls.Add(mark);
            }

            CloseButton = new GraphiteButton("", new Rectangle(size.Width - 47, 17, 31, 29), ButtonSymbol.Close);
            CloseButton.AccessibleName = english ? "Close" : "Schließen";
            CloseButton.Click += (sender, args) => Close();
            CloseButton.TabIndex = 5;
            Controls.Add(CloseButton);

            if (main)
            {
                MinimizeButton = new GraphiteButton("", new Rectangle(size.Width - 86, 17, 31, 29), ButtonSymbol.Minimize);
                MinimizeButton.AccessibleName = english ? "Minimize" : "Minimieren";
                MinimizeButton.Click += (sender, args) => WindowState = FormWindowState.Minimized;
                MinimizeButton.TabIndex = 4;
                Controls.Add(MinimizeButton);
            }
        }

        protected GraphiteButton CloseButton { get; private set; }
        protected GraphiteButton MinimizeButton { get; private set; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Y < 58 * DeviceDpi / 96f) BeginDrag(this, e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            float scale = DeviceDpi / 96f;
            using (var line = new Pen(Graphite.Surface))
                e.Graphics.DrawLine(line, 19 * scale, 60 * scale, ClientSize.Width - 19 * scale, 60 * scale);
        }

        void BeginDrag(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0x00A1, (IntPtr)2, IntPtr.Zero);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && productIcon != null) productIcon.Dispose();
        }

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);
    }

    sealed class AdminWindow : GraphiteWindow
    {
        readonly GraphiteButton language, iso, upgrade;
        readonly ContextMenuStrip isoMenu;
        readonly ToolStripMenuItem deleteIso;
        readonly Timer hoverDelay = new Timer { Interval = 420 };
        readonly ModulePopup popup = new ModulePopup();
        bool english = true;
        bool configuring;
        GraphiteButton hovered;
        IsoResult isoResult;
        string startedUpgrade;

        internal AdminWindow() : base("Admin Automation", new Size(388, 153), true, true)
        {
            SuspendLayout();
            language = new GraphiteButton("DE", new Rectangle(255, 17, 39, 29)) { TabIndex = 2 };
            language.Click += delegate { english = !english; UpdateText(); };

            var modules = new TableLayoutPanel { Bounds = new Rectangle(23, 78, 342, 59), ColumnCount = 2, RowCount = 1,
                GrowStyle = TableLayoutPanelGrowStyle.AddRows, Padding = Padding.Empty, Margin = Padding.Empty, TabIndex = 0 };
            modules.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            modules.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            modules.RowStyles.Add(new RowStyle(SizeType.Absolute, 59));
            iso = new GraphiteButton("Windows ISO", new Rectangle(0, 0, 164, 49), ButtonSymbol.Iso) { Margin = Padding.Empty, TabIndex = 0 };
            upgrade = new GraphiteButton("Windows Upgrade", new Rectangle(0, 0, 164, 49), ButtonSymbol.Upgrade) { Margin = Padding.Empty, TabIndex = 1 };
            iso.Click += PrepareIso;
            upgrade.Click += PrepareUpgrade;
            isoMenu = new ContextMenuStrip { ShowImageMargin = false, BackColor = Graphite.Surface, ForeColor = Graphite.Text,
                Renderer = new ToolStripProfessionalRenderer(new GraphiteMenuColors()) };
            deleteIso = new ToolStripMenuItem { ForeColor = Graphite.Text };
            deleteIso.Click += DeleteSavedIso;
            isoMenu.Items.Add(deleteIso);
            isoMenu.Opening += (sender, args) => { HidePopup(); args.Cancel = configuring; };
            iso.ContextMenuStrip = isoMenu;
            AddHover(iso);
            AddHover(upgrade);
            hoverDelay.Tick += (sender, args) => {
                hoverDelay.Stop();
                if (hovered != null && hovered.ClientRectangle.Contains(hovered.PointToClient(Cursor.Position)))
                {
                    if (hovered == iso) ShowIsoPopup();
                    else ShowUpgradePopup();
                }
            };
            modules.Controls.Add(iso, 0, 0);
            modules.Controls.Add(upgrade, 1, 0);
            Controls.AddRange(new Control[] { language, modules });
            FormClosing += (sender, args) => { if (configuring) args.Cancel = true; };
            Deactivate += (sender, args) => HidePopup();
            LocationChanged += (sender, args) => HidePopup();
            UpdateText();
            ResumeLayout(false);
        }

        string IsoDescription { get { return english ? "Check the Windows build and download ISO." : "Windows-Build prüfen und ISO herunterladen."; } }
        string UpgradeTitle { get { return english ? "Windows Upgrade" : "Windows-Upgrade"; } }
        string UpgradeDescription { get { return english ? "Verify and mount the saved ISO, then run Setup." : "Gespeichertes ISO prüfen, einbinden und Setup starten."; } }

        void AddHover(GraphiteButton button)
        {
            button.MouseEnter += (sender, args) => { hovered = button; if (!configuring) hoverDelay.Start(); };
            button.MouseLeave += (sender, args) => HidePopup();
        }

        void UpdateText()
        {
            language.Text = english ? "DE" : "EN";
            language.AccessibleName = english ? "Deutsch" : "English";
            MinimizeButton.AccessibleName = english ? "Minimize" : "Minimieren";
            CloseButton.AccessibleName = english ? "Close" : "Schließen";
            iso.AccessibleName = "Windows ISO";
            iso.AccessibleDescription = isoResult != null && isoResult.Path != null ? isoResult.Path : IsoDescription;
            upgrade.Text = UpgradeTitle;
            upgrade.AccessibleName = UpgradeTitle;
            upgrade.AccessibleDescription = UpgradeDescription;
            deleteIso.Text = english ? "Delete ISO…" : "ISO löschen…";
            HidePopup();
        }

        void HidePopup()
        {
            if (IsDisposed || Disposing) return;
            hoverDelay.Stop();
            if (popup.Visible) popup.Hide();
        }

        void ShowIsoPopup()
        {
            if (isoResult == null) popup.ShowNextTo(this, iso, IsoDescription, "", "", false, false);
            else if (isoResult.Path != null)
                popup.ShowNextTo(this, iso, english ? "Windows ISO ready to use" : "Windows-ISO einsatzbereit", isoResult.Path, isoResult.Release, false, false, 446);
            else popup.ShowNextTo(this, iso, english ? "Windows is up to date for this ISO release" : "Windows ist für diese ISO-Version aktuell",
                isoResult.System, isoResult.Release, false, false, 360);
        }

        void ShowUpgradePopup()
        {
            if (startedUpgrade == null) popup.ShowNextTo(this, upgrade, UpgradeDescription, "", "", false, false, 360);
            else popup.ShowNextTo(this, upgrade, english ? "Windows Setup started" : "Windows Setup gestartet", startedUpgrade, "", false, false, 446);
        }

        void SetBusy(bool value)
        {
            configuring = value;
            iso.Enabled = upgrade.Enabled = language.Enabled = !value;
        }

        SavedIso GetSavedIso()
        {
            SavedIso selected = SavedIso.Find(WindowsIso.StorageRoot, WindowsSystem.Read(), isoResult == null ? null : isoResult.Path);
            if (selected == null)
                throw new InvalidOperationException(english ? "Prepare an image with Windows ISO first." : "Bereite zuerst ein Abbild über Windows ISO vor.");
            return selected;
        }

        void ShowOperationError(string message, string title)
        {
            using (var dialog = new OperationErrorWindow(message, english, title)) dialog.ShowDialog(this);
        }

        async void DeleteSavedIso(object sender, EventArgs e)
        {
            HidePopup();
            SetBusy(true);
            try
            {
                SavedIso image = GetSavedIso();
                using (var confirm = new ConfirmIsoWindow(image, "Windows ISO", true, english))
                    if (confirm.ShowDialog(this) != DialogResult.OK) return;

                await Task.Run(() => image.Delete(WindowsIso.StorageRoot, english, IsoDrive.IsMounted));
                if (isoResult != null && string.Equals(isoResult.Path, image.Path, StringComparison.OrdinalIgnoreCase)) isoResult = null;
                iso.Completed = isoResult != null && isoResult.Path != null;
                if (string.Equals(startedUpgrade, image.Path, StringComparison.OrdinalIgnoreCase)) startedUpgrade = null;
            }
            catch (Exception problem) { ShowOperationError(problem.Message, "Windows ISO"); }
            finally { SetBusy(false); UpdateText(); }
        }

        void PrepareUpgrade(object sender, EventArgs e)
        {
            HidePopup();
            SetBusy(true);
            try
            {
                SavedIso image = GetSavedIso();
                using (var confirm = new ConfirmIsoWindow(image, UpgradeTitle, false, english))
                    if (confirm.ShowDialog(this) != DialogResult.OK) return;

                MediaRelease media = isoResult == null ? null : isoResult.Media;
                using (var work = new IsoProgressWindow<Process>(english, UpgradeTitle,
                    (progress, token) => WindowsUpgrade.StartAsync(image, media, english, progress, token)))
                {
                    work.ShowDialog(this);
                    if (work.Error != null) ShowOperationError(work.Error.Message, UpgradeTitle);
                    if (work.Result != null)
                    {
                        startedUpgrade = image.Path;
                        WatchSetup(work.Result);
                    }
                }
            }
            catch (Exception problem) { ShowOperationError(problem.Message, UpgradeTitle); }
            finally { SetBusy(false); UpdateText(); }
        }

        async void WatchSetup(Process process)
        {
            int code;
            try
            {
                using (process) code = await Task.Run(() => { process.WaitForExit(); return process.ExitCode; });
            }
            catch (InvalidOperationException) { return; }
            if (IsDisposed || code == 0 || code == 1223) return;
            startedUpgrade = null;
            string message = unchecked((uint)code) == 0xC1900204
                ? (english ? "Setup could not keep apps and files. The upgrade was stopped." : "Setup konnte Apps und Dateien nicht übernehmen. Das Upgrade wurde abgebrochen.")
                : (english ? "Windows Setup ended with code " : "Windows Setup wurde beendet mit Code ") + "0x" + unchecked((uint)code).ToString("X8");
            ShowOperationError(message, UpgradeTitle);
        }

        void PrepareIso(object sender, EventArgs e)
        {
            HidePopup();
            SetBusy(true);
            try
            {
                MediaRelease release = null;
                Uri link = null;
                string localIso = null;
                while (true)
                {
                    IsoLinkUnavailableException unavailable;
                    using (var dialog = new IsoProgressWindow<IsoResult>(english, "Windows ISO",
                        (progress, token) => WindowsIso.PrepareAsync(english, progress, token, release, link, localIso)))
                    {
                        dialog.ShowDialog(this);
                        if (dialog.Result != null)
                        {
                            isoResult = dialog.Result;
                            iso.Completed = isoResult.Path != null;
                            break;
                        }
                        if (dialog.Error == null) break;
                        unavailable = dialog.Error as IsoLinkUnavailableException;
                        if (unavailable == null)
                        {
                            using (var problem = new OperationErrorWindow(dialog.Error.Message, english, "Windows ISO")) problem.ShowDialog(this);
                            break;
                        }
                        release = unavailable.Release;
                    }

                    using (var fallback = new IsoLinkWindow(unavailable, english))
                    {
                        if (fallback.ShowDialog(this) != DialogResult.OK) break;
                        link = fallback.Link;
                        localIso = fallback.LocalIso;
                    }
                }
            }
            finally
            {
                SetBusy(false);
                UpdateText();
                if (isoResult != null && iso.ClientRectangle.Contains(iso.PointToClient(Cursor.Position))) ShowIsoPopup();
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) { hoverDelay.Dispose(); popup.Dispose(); isoMenu.Dispose(); }
        }
    }

    sealed class GraphiteMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Graphite.Surface; } }
        public override Color MenuBorder { get { return Graphite.Border; } }
        public override Color MenuItemSelected { get { return Graphite.Hover; } }
        public override Color MenuItemBorder { get { return Graphite.Border; } }
    }

    sealed class OperationErrorWindow : GraphiteWindow
    {
        internal OperationErrorWindow(string message, bool english, string module) : base(module, new Size(406, 228), false, english)
        {
            string titleText = module == "Windows ISO" ? (english ? "ISO preparation failed" : "ISO konnte nicht vorbereitet werden")
                : (english ? "Setup failed" : "Einrichtung fehlgeschlagen");
            var title = Graphite.Label(titleText, new Rectangle(23, 75, 358, 24), Graphite.Error, 11f, true);
            var details = new TextBox { Text = message, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None, BackColor = Graphite.Surface, ForeColor = Graphite.Text,
                Bounds = new Rectangle(23, 104, 359, 63), Font = new Font("Segoe UI", 9f), AccessibleName = title.Text };
            var close = new GraphiteButton("OK", new Rectangle(282, 180, 100, 32)) { DialogResult = DialogResult.OK };
            Controls.AddRange(new Control[] { title, details, close });
            AcceptButton = CancelButton = close;
        }
    }

    sealed class ModulePopup : RoundedSurface
    {
        readonly Label description, address, result;

        internal ModulePopup() : base(14, Graphite.Surface)
        {
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(308, 72);
            description = Graphite.Label("", new Rectangle(14, 10, 280, 24), Graphite.Text, 9f, false);
            address = Graphite.Label("", new Rectangle(14, 36, 280, 23), Graphite.Accent, 10f, true);
            result = Graphite.Label("", new Rectangle(14, 61, 280, 22), Graphite.Muted, 9f, false);
            Controls.AddRange(new Control[] { description, address, result });
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get { CreateParams value = base.CreateParams; value.ExStyle |= 0x08000080; return value; }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0084) { message.Result = (IntPtr)(-1); return; }
            base.WndProc(ref message);
        }

        internal void ShowNextTo(Form owner, Control anchor, string caption, string host, string status, bool failed, bool server = true, int width = 308)
        {
            SetContent(caption, host, status, failed, anchor.DeviceDpi, server, width);
            Rectangle bounds = anchor.RectangleToScreen(anchor.ClientRectangle);
            Rectangle work = Screen.FromRectangle(bounds).WorkingArea;
            int height = ClientSize.Height;
            int below = bounds.Bottom + 8;
            int y = below + height <= work.Bottom ? below : bounds.Top - height - 8;
            Location = new Point(Math.Max(work.Left, Math.Min(bounds.Left, work.Right - Width)), Math.Max(work.Top, y));
            if (!Visible) Show(owner);
        }

        internal void SetContent(string caption, string host, string status, bool failed, int dpi, bool server = true, int width = 308)
        {
            description.Text = caption;
            address.Text = server ? "Server   " + host : host;
            result.Text = status;
            result.ForeColor = failed ? Graphite.Error : Graphite.Muted;
            bool hasResult = status.Length != 0;
            result.Visible = hasResult;
            ClientSize = new Size(width * dpi / 96, (hasResult ? 94 : address.Text.Length == 0 ? 44 : 72) * dpi / 96);
            description.Width = address.Width = result.Width = ClientSize.Width - (28 * dpi / 96);
        }
    }
}
