using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace YTDownloader
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "YT Downloader could not start", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    internal sealed class MainForm : Form
    {
        private static readonly Color Ink = AppTheme.Background;
        private static readonly Color PanelColor = AppTheme.Surface;
        private static readonly Color Soft = AppTheme.Field;
        private static readonly Color Blue = AppTheme.Primary;
        private static readonly Color Accent = AppTheme.PrimaryHover;
        private static readonly Color Cream = AppTheme.Text;
        private static readonly Color Muted = AppTheme.Muted;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private readonly Process backend;
        private readonly string apiRoot;
        private readonly string token;
        private readonly Panel body;
        private readonly FlowLayoutPanel page;
        private readonly Panel setupCard;
        private readonly Label setupMessage;
        private readonly Label setupDetail;
        private readonly ProgressBar setupProgress;
        private readonly Button retrySetup;
        private readonly TextBox urlBox;
        private readonly Button analyzeButton;
        private readonly Label analysisStatus;
        private readonly ProgressBar analysisProgress;
        private readonly Label errorLabel;
        private readonly Panel resultCard;
        private readonly Label videoTitle;
        private readonly Label videoMeta;
        private readonly Button combinedTab;
        private readonly Button videoTab;
        private readonly Button audioTab;
        private readonly ListView formats;
        private readonly TextBox outputFolder;
        private readonly CheckBox playlistNumbering;
        private readonly Button downloadButton;
        private readonly FlowLayoutPanel jobsPanel;
        private readonly Button clearJobs;
        private readonly Label emptyJobsState;
        private readonly PictureBox videoThumbnail;
        private readonly Button pasteButton;
        private readonly Label note;
        private readonly System.Windows.Forms.Timer setupTimer;
        private readonly System.Windows.Forms.Timer jobsTimer;
        private Dictionary<string, object> settings;
        private Dictionary<string, object> videoInfo;
        private string currentMode = "combined";
        private bool loading;
        private bool setupBusy;
        private bool jobsBusy;
        private bool closing;
        private bool setupReady;
        private bool analyzing;
        private volatile bool analyzeCancelRequested;
        private HttpWebRequest analyzeRequest;
        private SynchronizationContext uiContext;
        private string activeAnalysisId;
        private string jobsSignature = "";

        public MainForm()
        {
            Text = "YT Downloader";
            EnableDarkTitleBar(this);
            Icon = LoadIcon();
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(900, 600);
            ClientSize = new Size(1080, 860);
            Font = new Font("Segoe UI", 9.5f);
            Padding = new Padding(0);
            BackColor = Ink;
            ForeColor = Cream;

            var port = FindAvailablePort();
            token = CreateToken();
            apiRoot = "http://127.0.0.1:" + port;
            backend = StartBackend(port, token);

            var header = new Panel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(24, 8, 24, 8), BackColor = Ink };
            header.Tag = "background";
            var logo = MakeLabel("↓  YT Downloader", 18, true, Cream);
            logo.Dock = DockStyle.Left;
            header.Controls.Add(logo);
            var settingsButton = MakeButton("⚙  Settings", false);
            settingsButton.Dock = DockStyle.Right;
            settingsButton.Width = 132;
            settingsButton.Click += delegate { OpenSettings(); };
            header.Controls.Add(settingsButton);
            Controls.Add(header);

            body = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Ink, Padding = new Padding(24, 16, 24, 32) };
            body.Tag = "background";
            page = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Width = 900,
                Location = new Point(0, 12),
                BackColor = Ink,
                Margin = Padding.Empty,
                Tag = "background"
            };
            body.Controls.Add(page);
            body.Resize += delegate { CenterPage(); };
            Controls.Add(body);

            var eyebrow = MakeLabel("YOUTUBE VIDEO & PLAYLIST DOWNLOADER", 10, true, Accent);
            eyebrow.Margin = new Padding(0, 12, 0, 8);
            AddPage(eyebrow, 32);
            var heading = MakeLabel("Download what you love.", 32, true, Cream);
            heading.Margin = new Padding(0, 0, 0, 5);
            AddPage(heading, 48);
            var intro = MakeLabel("Save videos and playlists in your preferred format, with downloads organized right on this PC.", 11, false, Muted);
            AddPage(intro, 28);

            setupCard = MakeCard(116);
            var setupTitle = MakeLabel("Getting your app ready", 16, true, Cream);
            setupTitle.Location = new Point(18, 13);
            setupCard.Controls.Add(setupTitle);
            setupMessage = MakeLabel("Preparing the required tools. This is only needed once.", 10, false, Muted);
            setupMessage.Location = new Point(20, 43);
            setupCard.Controls.Add(setupMessage);
            setupDetail = MakeLabel("Checking setup...", 9, false, Muted);
            setupDetail.Location = new Point(20, 72);
            setupCard.Controls.Add(setupDetail);
            setupProgress = new ProgressBar { Location = new Point(20, 96), Size = new Size(680, 8), Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 24 };
            setupCard.Controls.Add(setupProgress);
            retrySetup = MakeButton("Try again", false);
            retrySetup.Size = new Size(100, 32);
            retrySetup.Location = new Point(735, 68);
            retrySetup.Visible = false;
            retrySetup.Click += async delegate
            {
                retrySetup.Enabled = false;
                try { await Task.Run(delegate { Request("setup/retry", new Dictionary<string, object>()); }); }
                catch (Exception ex) { SetError(ex.Message); }
                retrySetup.Enabled = true;
                await RefreshSetup();
            };
            setupCard.Controls.Add(retrySetup);
            AddPage(setupCard, 126);

            var urlCard = MakeCard(158);
            var urlTitle = MakeLabel("Paste a video or playlist link", 11, true, Cream);
            urlTitle.Location = new Point(18, 13);
            urlCard.Controls.Add(urlTitle);
            var local = MakeLabel("Runs on this PC", 9, false, Muted);
            local.TextAlign = ContentAlignment.MiddleRight;
            local.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            local.Location = new Point(650, 14);
            local.Size = new Size(210, 22);
            urlCard.Controls.Add(local);
            urlBox = MakeTextBox();
            urlBox.Location = new Point(18, 52);
            urlBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            urlBox.Size = new Size(680, 38);
            urlBox.Font = new Font("Segoe UI", 11);
            SetCueBanner(urlBox, "Paste a YouTube video or playlist link...");
            AddTextPadding(urlBox);
            pasteButton = MakeIconButton("Paste");
            pasteButton.Location = new Point(urlBox.Right - 82, urlBox.Top + 5);
            pasteButton.Size = new Size(70, 28);
            pasteButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            pasteButton.Click += delegate
            {
                if (Clipboard.ContainsText()) urlBox.Text = Clipboard.GetText().Trim();
            };
            urlCard.Controls.Add(pasteButton);
            urlBox.KeyDown += async delegate(object sender, KeyEventArgs e)
            {
                if (e.Control && e.KeyCode == Keys.V)
                {
                    if (Clipboard.ContainsText()) urlBox.Text = Clipboard.GetText().Trim();
                    e.SuppressKeyPress = true;
                    return;
                }
                if (e.KeyCode == Keys.Escape && analyzing)
                {
                    await Analyze();
                    e.SuppressKeyPress = true;
                    return;
                }
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                if (!analyzing) await Analyze();
            };
            urlBox.TextChanged += delegate { UpdateAnalyzeButton(); };
            urlCard.Controls.Add(urlBox);
            analyzeButton = MakeButton("Analyze link", true);
            analyzeButton.Location = new Point(710, 50);
            analyzeButton.Size = new Size(150, 42);
            analyzeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            analyzeButton.Click += async delegate { await Analyze(); };
            urlCard.Controls.Add(analyzeButton);
            analysisStatus = MakeLabel("", 9, false, Muted);
            analysisStatus.Location = new Point(20, 98);
            analysisStatus.Size = new Size(820, 18);
            analysisStatus.Visible = false;
            urlCard.Controls.Add(analysisStatus);
            analysisProgress = new ProgressBar
            {
                Location = new Point(20, 120),
                Size = new Size(260, 8),
                Style = ProgressBarStyle.Marquee,
                MarqueeAnimationSpeed = 18,
                Visible = false
            };
            urlCard.Controls.Add(analysisProgress);
            urlCard.Resize += delegate
            {
                urlBox.Width = Math.Max(120, urlCard.ClientSize.Width - 200);
                pasteButton.Left = urlBox.Right - pasteButton.Width - 4;
                analyzeButton.Left = urlCard.ClientSize.Width - analyzeButton.Width - 18;
                local.Left = urlCard.ClientSize.Width - local.Width - 18;
                analysisStatus.Width = Math.Max(120, urlCard.ClientSize.Width - 36);
            };
            AddPage(urlCard, 168);

            errorLabel = MakeLabel("", 10, true, AppTheme.Error);
            errorLabel.Tag = "error";
            errorLabel.Visible = false;
            AddPage(errorLabel, 34);

            resultCard = MakeCard(452);
            resultCard.Visible = false;
            videoThumbnail = new PictureBox
            {
                Location = new Point(18, 14),
                Size = new Size(160, 90),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Soft,
                Visible = false,
                BorderStyle = BorderStyle.None,
                Tag = "field"
            };
            ApplyRoundedCorners(videoThumbnail, 8);
            resultCard.Controls.Add(videoThumbnail);
            videoTitle = MakeLabel("", 16, true, Cream);
            videoTitle.Location = new Point(192, 14);
            videoTitle.Size = new Size(680, 44);
            videoTitle.AutoEllipsis = true;
            videoTitle.MaximumSize = new Size(680, 44);
            resultCard.Controls.Add(videoTitle);
            videoMeta = MakeLabel("", 10, false, Muted);
            videoMeta.Location = new Point(192, 64);
            videoMeta.Size = new Size(680, 20);
            videoMeta.Tag = "muted";
            resultCard.Controls.Add(videoMeta);
            combinedTab = MakeTab("Video + audio", "combined");
            videoTab = MakeTab("Video only", "video");
            audioTab = MakeTab("Audio only", "audio");
            combinedTab.Location = new Point(192, 92);
            videoTab.Location = new Point(340, 92);
            audioTab.Location = new Point(468, 92);
            resultCard.Controls.Add(combinedTab);
            resultCard.Controls.Add(videoTab);
            resultCard.Controls.Add(audioTab);
            formats = new ThemedListView
            {
                Location = new Point(18, 126),
                Size = new Size(844, 184),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                GridLines = false,
                HideSelection = false,
                BackColor = Soft,
                ForeColor = Cream,
                BorderStyle = BorderStyle.None,
                Tag = "field"
            };
            formats.Font = new Font("Segoe UI", 10.5f);
            ApplyRoundedCorners(formats, 8);
            formats.Columns.Add("Quality", 95);
            formats.Columns.Add("Video / audio", 360);
            formats.Columns.Add("Container", 95);
            formats.Columns.Add("Size", 130);
            resultCard.Controls.Add(formats);
            var folderLabel = MakeLabel("Save to", 10, true, Cream);
            folderLabel.Location = new Point(18, 318);
            resultCard.Controls.Add(folderLabel);
            outputFolder = MakeTextBox();
            outputFolder.Location = new Point(18, 342);
            outputFolder.Size = new Size(700, 36);
            outputFolder.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            resultCard.Controls.Add(outputFolder);
            var browse = MakeButton("Browse", false);
            browse.Location = new Point(730, 340);
            browse.Size = new Size(132, 40);
            browse.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            browse.Click += delegate { BrowseForFolder(outputFolder); };
            resultCard.Controls.Add(browse);
            playlistNumbering = new CheckBox
            {
                Text = "Prefix filenames with playlist order (1., 2., 3., ...)",
                Location = new Point(18, 384),
                AutoSize = true,
                ForeColor = Cream,
                BackColor = PanelColor,
                Visible = false,
                Tag = "checkbox"
            };
            playlistNumbering.CheckedChanged += async delegate
            {
                if (loading || settings == null) return;
                try
                {
                    settings = await Task.Run(delegate
                    {
                        return Request("settings", new Dictionary<string, object> { { "playlist_numbering", playlistNumbering.Checked } });
                    });
                }
                catch (Exception ex) { SetError(ex.Message); }
            };
            resultCard.Controls.Add(playlistNumbering);
            downloadButton = MakeButton("Download", true);
            downloadButton.Location = new Point(18, 400);
            downloadButton.Size = new Size(844, 42);
            downloadButton.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            downloadButton.Click += async delegate { await QueueDownload(); };
            resultCard.Controls.Add(downloadButton);
            resultCard.Resize += delegate
            {
                formats.Width = resultCard.ClientSize.Width - 36;
                var containerWidth = formats.Width;
                formats.Columns[0].Width = 95;
                formats.Columns[2].Width = 95;
                formats.Columns[3].Width = 130;
                formats.Columns[1].Width = Math.Max(180, containerWidth - 320);
                outputFolder.Width = resultCard.ClientSize.Width - browse.Width - 54;
                browse.Left = resultCard.ClientSize.Width - browse.Width - 18;
                downloadButton.Width = resultCard.ClientSize.Width - 36;
                videoTitle.Width = Math.Max(260, resultCard.ClientSize.Width - 210);
                videoMeta.Width = videoTitle.Width;
            };
            AddPage(resultCard, 462);

            var queueHead = new Panel { Width = 900, Height = 40, BackColor = Ink, Margin = new Padding(0, 24, 0, 2) };
            var queueTitle = MakeLabel("Downloads", 17, true, Cream);
            queueTitle.Location = new Point(2, 4);
            queueHead.Controls.Add(queueTitle);
            clearJobs = MakeButton("Clear finished", false);
            clearJobs.Location = new Point(720, 1);
            clearJobs.Size = new Size(150, 34);
            clearJobs.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            clearJobs.Click += async delegate
            {
                try { await Task.Run(delegate { Request("job", new Dictionary<string, object> { { "action", "clear" } }); }); await RefreshJobs(); }
                catch (Exception ex) { SetError(ex.Message); }
            };
            queueHead.Controls.Add(clearJobs);
            queueHead.Resize += delegate { clearJobs.Left = queueHead.ClientSize.Width - clearJobs.Width; };
            AddPage(queueHead, 44);
            jobsPanel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Height = 220,
                Width = 900,
                BackColor = Ink,
                Margin = Padding.Empty,
                Tag = "background"
            };
            emptyJobsState = MakeLabel("↓  No downloads yet", 12, true, Muted);
            emptyJobsState.TextAlign = ContentAlignment.MiddleCenter;
            emptyJobsState.Dock = DockStyle.Fill;
            emptyJobsState.Tag = "muted";
            jobsPanel.Controls.Add(emptyJobsState);
            AddPage(jobsPanel, 220);

            note = MakeLabel("Only download content you own or have permission to download, and follow applicable laws and YouTube's Terms of Service. This app does not bypass DRM, logins, or paywalls.", 9, false, Muted);
            note.MaximumSize = new Size(890, 80);
            note.Margin = new Padding(0, 26, 0, 24);
            AddPage(note, 44);

            setupTimer = new System.Windows.Forms.Timer { Interval = 700 };
            setupTimer.Tick += async delegate { await RefreshSetup(); };
            jobsTimer = new System.Windows.Forms.Timer { Interval = 900 };
            jobsTimer.Tick += async delegate { await RefreshJobs(); };
            Shown += MainFormShown;
            FormClosing += MainFormClosing;
            FormClosed += delegate { SystemEvents.UserPreferenceChanged -= SystemPreferenceChanged; };
            SystemEvents.UserPreferenceChanged += SystemPreferenceChanged;
            analyzeButton.Enabled = false;
            ApplyTheme(this);
        }

        private static Icon LoadIcon()
        {
            try
            {
                var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "yt-downloader.ico");
                return File.Exists(path) ? new Icon(path) : SystemIcons.Application;
            }
            catch { return SystemIcons.Application; }
        }

        private static int FindAvailablePort()
        {
            var listener = new TcpListener(System.Net.IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        private static string CreateToken()
        {
            var bytes = new byte[32];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            var value = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes) value.Append(b.ToString("x2"));
            return value.ToString();
        }

        private static Process StartBackend(int port, string sessionToken)
        {
            var executable = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "YouTubeDownloader.Backend.exe");
            if (!File.Exists(executable)) throw new FileNotFoundException("The downloader backend is missing.", executable);
            var start = new ProcessStartInfo
            {
                FileName = executable,
                Arguments = "--server --port " + port + " --token " + sessionToken,
                WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardInput = true
            };
            var process = Process.Start(start);
            if (process == null) throw new InvalidOperationException("Windows could not start the downloader backend.");
            return process;
        }

        private void AddPage(Control control, int height)
        {
            control.Width = 900;
            if (height > 0) control.Height = height;
            control.Margin = new Padding(0, 0, 0, 14);
            page.Controls.Add(control);
        }

        private void CenterPage()
        {
            page.Width = Math.Min(1000, Math.Max(620, body.ClientSize.Width - 64));
            foreach (Control control in page.Controls) control.Width = page.Width;
            page.Left = Math.Max(12, (body.ClientSize.Width - page.Width) / 2);
        }

        private static Label MakeLabel(string text, float size, bool bold, Color color)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = color,
                BackColor = Color.Transparent,
                Tag = color == Muted ? "muted" : color == Accent ? "accent" : "text"
            };
        }

        private static Panel MakeCard(int height)
        {
            var card = new RoundedCard(12)
            {
                Height = height,
                BackColor = PanelColor,
                Padding = new Padding(16),
                BorderStyle = BorderStyle.None,
                BorderColor = AppTheme.Border,
                Tag = "card"
            };
            return card;
        }

        private static Button MakeButton(string text, bool primary)
        {
            var button = new Button
            {
                Text = text,
                FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Blue : Soft,
                ForeColor = Cream,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
                Tag = primary ? "primary" : "secondary"
            };
            button.FlatAppearance.BorderColor = primary ? AppTheme.BorderStrong : AppTheme.Border;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.MouseOverBackColor = primary ? AppTheme.PrimaryHover : AppTheme.SurfaceElevated;
            button.FlatAppearance.MouseDownBackColor = primary ? AppTheme.PrimaryPressed : AppTheme.SurfaceElevated;
            button.EnabledChanged += delegate
            {
                button.ForeColor = button.Enabled ? Cream : AppTheme.DisabledText;
                button.Cursor = button.Enabled ? Cursors.Hand : Cursors.Default;
                button.FlatAppearance.BorderColor = button.Enabled
                    ? (primary ? AppTheme.BorderStrong : AppTheme.Border)
                    : AppTheme.Border;
            };
            button.MouseEnter += delegate { if (button.Enabled) button.FlatAppearance.BorderColor = AppTheme.PrimaryHover; };
            button.MouseLeave += delegate { if (button.Enabled) button.FlatAppearance.BorderColor = primary ? AppTheme.BorderStrong : AppTheme.Border; };
            ApplyRoundedCorners(button, 8);
            return button;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref RECT lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private const int EM_SETCUEBANNER = 0x1501;
        private const int EM_SETRECT = 0xB3;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private static void EnableDarkTitleBar(Form form)
        {
            form.HandleCreated += delegate
            {
                var useDark = 1;
                DwmSetWindowAttribute(form.Handle, 20, ref useDark, sizeof(int));
            };
        }

        private static void SetCueBanner(TextBox box, string text)
        {
            box.HandleCreated += delegate { SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, text); };
        }

        private static void AddTextPadding(TextBox box)
        {
            Action apply = delegate
            {
                if (!box.IsHandleCreated) return;
                var rect = new RECT { Left = 12, Top = 8, Right = box.Width - 12, Bottom = box.Height - 8 };
                SendMessage(box.Handle, EM_SETRECT, IntPtr.Zero, ref rect);
            };
            box.HandleCreated += delegate { apply(); };
            box.Resize += delegate { apply(); };
        }

        private static Button MakeIconButton(string text)
        {
            var button = MakeButton(text, false);
            button.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            button.Tag = "secondary";
            return button;
        }

        private static TextBox MakeTextBox()
        {
            var box = new TextBox
            {
                BackColor = Soft,
                ForeColor = Cream,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI Variable", 10.5f, FontStyle.Regular),
                Tag = "field"
            };
            box.GotFocus += delegate
            {
                box.BackColor = AppTheme.SurfaceElevated;
            };
            box.LostFocus += delegate
            {
                box.BackColor = Soft;
            };
            AddTextPadding(box);
            ApplyRoundedCorners(box, 8);
            return box;
        }

        private static void ApplyRoundedCorners(Control control, int radius)
        {
            Action apply = delegate
            {
                if (control.Width < 2 || control.Height < 2) return;
                var diameter = Math.Min(radius * 2, Math.Min(control.Width, control.Height));
                using (var path = new GraphicsPath())
                {
                    path.AddArc(0, 0, diameter, diameter, 180, 90);
                    path.AddArc(control.Width - diameter, 0, diameter, diameter, 270, 90);
                    path.AddArc(control.Width - diameter, control.Height - diameter, diameter, diameter, 0, 90);
                    path.AddArc(0, control.Height - diameter, diameter, diameter, 90, 90);
                    path.CloseFigure();
                    var previous = control.Region;
                    control.Region = new Region(path);
                    if (previous != null) previous.Dispose();
                }
            };
            control.Resize += delegate { apply(); };
            control.HandleCreated += delegate { apply(); };
            apply();
        }

        private Button MakeTab(string text, string mode)
        {
            var button = MakeButton(text, false);
            button.Size = new Size(mode == "combined" ? 140 : 120, 34);
            button.Click += delegate { SelectMode(mode); };
            return button;
        }

        private async void MainFormShown(object sender, EventArgs e)
        {
            uiContext = SynchronizationContext.Current;
            CenterPage();
            try
            {
                await WaitForBackend();
                settings = await Task.Run(delegate { return Request("settings", null); });
                loading = true;
                outputFolder.Text = GetString(settings, "outdir");
                playlistNumbering.Checked = GetBool(settings, "playlist_numbering");
                loading = false;
                ApplyTheme(this);
                setupTimer.Start();
                jobsTimer.Start();
                await RefreshSetup();
                await RefreshJobs();
                urlBox.Focus();
            }
            catch (Exception ex)
            {
                setupMessage.Text = "The downloader service could not start.";
                setupDetail.Text = ex.Message;
                setupProgress.Style = ProgressBarStyle.Blocks;
                setupProgress.Value = 0;
                SetError(ex.Message);
                MessageBox.Show(this, ex.Message + "\n\nCheck the app log in %LOCALAPPDATA%\\YTDownloader\\app.log.", "YT Downloader", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task LoadThumbnail(string url)
        {
            videoThumbnail.Visible = false;
            if (String.IsNullOrWhiteSpace(url)) return;
            try
            {
                var bytes = await Task.Run(delegate
                {
                    using (var client = new WebClient()) return client.DownloadData(url);
                });
                using (var stream = new MemoryStream(bytes))
                using (var downloaded = Image.FromStream(stream))
                {
                    if (videoThumbnail.Image != null) videoThumbnail.Image.Dispose();
                    videoThumbnail.Image = new Bitmap(downloaded);
                    videoThumbnail.Visible = true;
                }
            }
            catch
            {
                videoThumbnail.Visible = false;
            }
        }

        private async Task WaitForBackend()
        {
            var until = DateTime.UtcNow.AddSeconds(20);
            Exception lastError = null;
            while (DateTime.UtcNow < until)
            {
                if (backend.HasExited) throw new InvalidOperationException("The downloader backend exited with code " + backend.ExitCode + ".");
                try
                {
                    await Task.Run(delegate { Request("ping", null); });
                    return;
                }
                catch (Exception ex) { lastError = ex; }
                await Task.Delay(200);
            }
            throw new TimeoutException("The downloader backend did not become ready. " + (lastError == null ? "" : lastError.Message));
        }

        private Dictionary<string, object> Request(string route, Dictionary<string, object> data)
        {
            var request = (HttpWebRequest)WebRequest.Create(apiRoot + "/api/" + route);
            request.Headers["X-Token"] = token;
            request.Proxy = null;
            request.Timeout = route == "analyze" ? 70000 : route == "update" ? 200000 : route == "status" ? 60000 : 15000;
            request.ReadWriteTimeout = request.Timeout;
            if (route == "analyze")
            {
                Interlocked.Exchange(ref analyzeRequest, request);
                if (analyzeCancelRequested) request.Abort();
            }
            try
            {
                if (data != null)
                {
                    request.Method = "POST";
                    request.ContentType = "application/json; charset=utf-8";
                    var bytes = Encoding.UTF8.GetBytes(json.Serialize(data));
                    request.ContentLength = bytes.Length;
                    using (var stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
                }
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                {
                    return AsDictionary(json.DeserializeObject(reader.ReadToEnd()));
                }
            }
            catch (WebException ex)
            {
                if (route == "analyze" && analyzeCancelRequested)
                    throw new OperationCanceledException("Analysis cancelled.", ex);
                var response = ex.Response as HttpWebResponse;
                if (response == null) throw new InvalidOperationException("Could not connect to the local download service: " + ex.Message, ex);
                using (response)
                using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                {
                    var message = AsDictionary(json.DeserializeObject(reader.ReadToEnd()));
                    throw new InvalidOperationException(GetString(message, "error", "The request failed."));
                }
            }
            finally
            {
                if (route == "analyze")
                    Interlocked.CompareExchange(ref analyzeRequest, null, request);
            }
        }

        private void UpdateAnalyzeButton()
        {
            if (analyzing) return;
            var address = urlBox == null ? "" : urlBox.Text.Trim();
            var valid = false;
            Uri uri;
            if (Uri.TryCreate(address, UriKind.Absolute, out uri))
            {
                var host = uri.Host.ToLowerInvariant();
                valid = host == "youtu.be" || host == "youtube.com" || host.EndsWith(".youtube.com");
            }
            analyzeButton.Enabled = setupReady && valid;
            urlBox.BorderStyle = address.Length == 0
                ? BorderStyle.None
                : (valid ? BorderStyle.None : BorderStyle.FixedSingle);
            if (address.Length > 0 && !valid) urlBox.BackColor = AppTheme.SurfaceElevated;
        }

        private async Task RefreshSetup()
        {
            if (setupBusy || backend.HasExited || closing) return;
            setupBusy = true;
            try
            {
                var result = await Task.Run(delegate { return Request("setup", null); });
                var state = GetString(result, "state");
                setupReady = state == "ready";
                var percent = GetNullableInt(result, "percent");
                setupCard.Visible = state != "ready";
                UpdateAnalyzeButton();
                if (state == "error")
                {
                    setupMessage.Text = "Setup needs a little help.";
                    setupDetail.Text = GetString(result, "error", GetString(result, "message"));
                    retrySetup.Visible = true;
                    setupProgress.Style = ProgressBarStyle.Blocks;
                    setupProgress.Value = 0;
                }
                else
                {
                    setupMessage.Text = "Preparing the required tools. This is only needed once.";
                    setupDetail.Text = GetString(result, "message", "Checking setup...");
                    retrySetup.Visible = false;
                    if (percent.HasValue)
                    {
                        setupProgress.Style = ProgressBarStyle.Blocks;
                        setupProgress.Value = Math.Max(0, Math.Min(100, percent.Value));
                    }
                    else
                    {
                        setupProgress.Style = ProgressBarStyle.Marquee;
                        setupProgress.MarqueeAnimationSpeed = 24;
                    }
                }
            }
            catch (Exception ex)
            {
                setupMessage.Text = "Can't connect to the download service.";
                setupDetail.Text = ex.Message;
                retrySetup.Visible = false;
            }
            finally { setupBusy = false; }
        }

        private async Task Analyze()
        {
            if (analyzing)
            {
                analyzeCancelRequested = true;
                analyzeButton.Enabled = false;
                analysisStatus.Text = "Cancelling analysis...";
                var requestId = activeAnalysisId;
                try
                {
                    await Task.Run(delegate
                    {
                        Request("analyze/cancel", new Dictionary<string, object> { { "request_id", requestId } });
                    });
                }
                catch (Exception ex)
                {
                    if (!closing) SetError("Could not stop the analysis process: " + ex.Message);
                }
                finally
                {
                    var activeRequest = Interlocked.Exchange(ref analyzeRequest, null);
                    if (activeRequest != null) activeRequest.Abort();
                }
                return;
            }
            var address = urlBox.Text.Trim();
            SetError("");
            if (address.Length == 0) { SetError("Paste a YouTube link first."); return; }
            if (!setupReady) { SetError("Wait for first-time setup to finish before analyzing a link."); return; }
            analyzing = true;
            analyzeCancelRequested = false;
            activeAnalysisId = Guid.NewGuid().ToString("N");
            analyzeButton.Enabled = false;
            analyzeButton.Text = "Cancel";
            analyzeButton.BackColor = AppTheme.Danger;
            analyzeButton.FlatAppearance.BorderColor = AppTheme.Danger;
            analyzeButton.Tag = "danger";
            analyzeButton.Enabled = true;
            analysisStatus.Text = "Checking the link. Video checks stop after 20s; playlists after 60s. You can cancel.";
            analysisStatus.Visible = true;
            analysisProgress.Visible = true;
            try
            {
                var result = await Task.Run(delegate
                {
                    return Request("analyze", new Dictionary<string, object>
                    {
                        { "url", address },
                        { "request_id", activeAnalysisId }
                    });
                });
                if (closing) return;
                if (analyzeCancelRequested) throw new OperationCanceledException();
                videoInfo = result;
                currentMode = GetString(settings, "mode", "combined");
                videoTitle.Text = GetString(videoInfo, "title", "YouTube video");
                var playlist = AsDictionary(GetValue(videoInfo, "playlist"));
                videoMeta.Text = playlist != null
                    ? GetString(playlist, "count") + " videos in playlist"
                    : String.Join("  |  ", new[] { GetString(videoInfo, "channel"), FormatTime(GetNumber(videoInfo, "duration")) });
                await LoadThumbnail(GetString(videoInfo, "thumb"));
                analysisStatus.Text = "Ready: " + (playlist == null ? "video found" : "playlist found");
                analysisStatus.ForeColor = AppTheme.Success;
                analysisStatus.Visible = true;
                outputFolder.Text = GetString(settings, "outdir");
                playlistNumbering.Visible = playlist != null;
                loading = true;
                playlistNumbering.Checked = GetBool(settings, "playlist_numbering");
                loading = false;
                downloadButton.Text = playlist == null ? "Download" : "Download playlist (" + GetString(playlist, "count") + " videos)";
                resultCard.Visible = true;
                SelectMode(currentMode);
                CenterPage();
                formats.Focus();
            }
            catch (OperationCanceledException)
            {
                if (!closing)
                {
                    analysisStatus.Text = "Analysis cancelled. You can try another link.";
                    analysisStatus.Visible = true;
                    SetError("");
                }
            }
            catch (Exception ex)
            {
                if (!closing)
                {
                    analysisStatus.Text = "Couldn't analyze the link. Check the message below and try again.";
                    analysisStatus.Visible = true;
                    SetError(ex.Message);
                }
            }
            finally
            {
                analyzing = false;
                analyzeCancelRequested = false;
                activeAnalysisId = null;
                Interlocked.Exchange(ref analyzeRequest, null);
                if (!IsDisposed && !closing)
                {
                    analyzeButton.Text = "Analyze link";
                    analyzeButton.BackColor = AppTheme.Primary;
                    analyzeButton.FlatAppearance.BorderColor = AppTheme.BorderStrong;
                    analyzeButton.Tag = "primary";
                    UpdateAnalyzeButton();
                    analysisProgress.Visible = false;
                }
            }
        }

        private void SelectMode(string mode)
        {
            currentMode = mode;
            combinedTab.BackColor = mode == "combined" ? Blue : Soft;
            videoTab.BackColor = mode == "video" ? Blue : Soft;
            audioTab.BackColor = mode == "audio" ? Blue : Soft;
            PopulateFormats();
        }

        private void PopulateFormats()
        {
            formats.Items.Clear();
            if (videoInfo == null) return;
            var all = AsDictionary(GetValue(videoInfo, "formats"));
            var rows = AsList(GetValue(all, currentMode));
            foreach (var raw in rows)
            {
                var row = AsDictionary(raw);
                if (row == null) continue;
                var item = new ListViewItem(GetString(row, "title", "Format"));
                item.SubItems.Add(GetFormatDetails(row));
                item.SubItems.Add(GetString(row, "ext", "").ToUpperInvariant());
                var size = GetNullableLong(row, "size");
                item.SubItems.Add(size.HasValue ? (GetBool(row, "approx") ? "~" : "") + FormatBytes(size.Value) : "Size unknown");
                item.Tag = row;
                formats.Items.Add(item);
            }
            if (formats.Items.Count == 0) return;
            var preferred = GetString(settings, "quality", "highest");
            var selected = 0;
            int cap;
            if (currentMode != "audio" && Int32.TryParse(preferred, out cap))
            {
                selected = formats.Items.Count - 1;
                for (var i = 0; i < formats.Items.Count; i++)
                {
                    if (GetInt((Dictionary<string, object>)formats.Items[i].Tag, "height") <= cap)
                    {
                        selected = i;
                        break;
                    }
                }
            }
            formats.Items[selected].Selected = true;
            formats.Items[selected].Focused = true;
            formats.EnsureVisible(selected);
        }

        private static string GetFormatDetails(Dictionary<string, object> row)
        {
            var values = new List<string>();
            var tag = GetString(row, "tag");
            var detail = GetString(row, "detail");
            var audio = GetString(row, "audio");
            var hint = GetString(row, "hint");
            if (!String.IsNullOrEmpty(tag)) values.Add(tag);
            if (!String.IsNullOrEmpty(detail)) values.Add(detail);
            if (!String.IsNullOrEmpty(audio)) values.Add("+ " + audio);
            if (!String.IsNullOrEmpty(hint)) values.Add(hint);
            return String.Join(", ", values.ToArray());
        }

        private async Task QueueDownload()
        {
            if (videoInfo == null || formats.SelectedItems.Count == 0) { SetError("Choose a quality first."); return; }
            var row = (Dictionary<string, object>)formats.SelectedItems[0].Tag;
            var playlist = AsDictionary(GetValue(videoInfo, "playlist"));
            var request = new Dictionary<string, object>
            {
                { "mode", currentMode },
                { "ext", GetString(row, "ext") },
                { "outdir", outputFolder.Text.Trim() }
            };
            SetError("");
            downloadButton.Enabled = false;
            try
            {
                if (playlist != null)
                {
                    request["playlist_id"] = GetString(playlist, "id");
                    request["height"] = GetInt(row, "height");
                    request["numbering"] = playlistNumbering.Checked;
                    await Task.Run(delegate { Request("playlist-download", request); });
                }
                else
                {
                    request["url"] = GetString(videoInfo, "url");
                    request["format"] = GetString(row, "format");
                    request["title"] = GetString(videoInfo, "title");
                    request["label"] = GetString(row, "title") + " - " + ModeLabel(currentMode);
                    request["size"] = GetLong(row, "size");
                    await Task.Run(delegate { Request("download", request); });
                }
                settings = await Task.Run(delegate { return Request("settings", new Dictionary<string, object> { { "outdir", outputFolder.Text.Trim() } }); });
                await RefreshJobs();
            }
            catch (Exception ex) { SetError(ex.Message); }
            finally { downloadButton.Enabled = true; }
        }

        private async Task RefreshJobs()
        {
            if (jobsBusy || backend.HasExited || closing) return;
            jobsBusy = true;
            try
            {
                var result = await Task.Run(delegate { return Request("state", null); });
                var jobs = AsList(GetValue(result, "jobs"));
                var signature = new StringBuilder();
                foreach (var item in jobs)
                {
                    var job = AsDictionary(item);
                    if (job == null) continue;
                    signature.Append(GetString(job, "id")).Append(':')
                        .Append(GetString(job, "status")).Append(':')
                        .Append(GetNumber(job, "percent").ToString("0")).Append('|');
                }
                var nextSignature = signature.ToString();
                if (!String.Equals(jobsSignature, nextSignature, StringComparison.Ordinal))
                {
                    jobsPanel.SuspendLayout();
                    while (jobsPanel.Controls.Count > 0)
                    {
                        var old = jobsPanel.Controls[0];
                        jobsPanel.Controls.RemoveAt(0);
                        old.Dispose();
                    }
                    foreach (var item in jobs)
                    {
                        var job = AsDictionary(item);
                        if (job != null) jobsPanel.Controls.Add(CreateJobCard(job));
                    }
                    if (jobs.Count == 0)
                    {
                        var empty = MakeLabel("↓  No downloads yet", 12, true, Muted);
                        empty.TextAlign = ContentAlignment.MiddleCenter;
                        empty.Width = jobsPanel.ClientSize.Width;
                        empty.Height = 80;
                        empty.Tag = "muted";
                        jobsPanel.Controls.Add(empty);
                    }
                    jobsPanel.ResumeLayout();
                    jobsSignature = nextSignature;
                    ApplyTheme(this);
                }
                clearJobs.Enabled = jobs.Count > 0;
            }
            catch (Exception ex)
            {
                if (backend.HasExited) SetError("The download service stopped unexpectedly.");
                else SetError(ex.Message);
            }
            finally { jobsBusy = false; }
        }

        private Control CreateJobCard(Dictionary<string, object> job)
        {
            var status = GetString(job, "status");
            var card = MakeCard(status == "error" ? 150 : 132);
            card.Width = jobsPanel.ClientSize.Width > 0 ? jobsPanel.ClientSize.Width : page.Width;
            var title = MakeLabel(GetString(job, "title", "Download"), 10, true, Cream);
            title.Location = new Point(16, 10);
            title.AutoEllipsis = true;
            title.Size = new Size(card.Width - 36, 22);
            title.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            card.Controls.Add(title);
            var detail = MakeLabel(GetJobDetail(job), 9, false, Muted);
            detail.Location = new Point(18, 36);
            detail.AutoEllipsis = true;
            detail.Size = new Size(card.Width - 36, 22);
            detail.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            card.Controls.Add(detail);
            var active = status == "starting" || status == "downloading" || status == "merging";
            if (active)
            {
                var progress = new ProgressBar { Location = new Point(18, 62), Size = new Size(card.Width - 36, 12), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Maximum = 100 };
                progress.Value = status == "starting" || status == "merging" ? 0 : Math.Max(0, Math.Min(100, (int)GetNumber(job, "percent")));
                card.Controls.Add(progress);
                var stats = MakeLabel(GetJobProgress(job), 8, false, Muted);
                stats.Location = new Point(18, 78);
                card.Controls.Add(stats);
            }
            else if (status == "done")
            {
                detail.Text = GetString(job, "path");
                detail.AutoEllipsis = false;
                detail.Height = 36;
            }
            else if (status == "error")
            {
                detail.Text = "Download failed. " + GetString(job, "error");
                detail.ForeColor = AppTheme.Error;
                detail.AutoEllipsis = true;
                var details = MakeButton("View details", false);
                details.Size = new Size(110, 30);
                details.Location = new Point(18, 88);
                details.Click += delegate
                {
                    var lines = AsList(GetValue(job, "log"));
                    MessageBox.Show(this, lines.Count == 0 ? GetString(job, "error") : String.Join(Environment.NewLine, lines.ToArray()), "Download details", MessageBoxButtons.OK, MessageBoxIcon.Information);
                };
                card.Controls.Add(details);
            }
            var actions = new FlowLayoutPanel { Location = new Point(16, card.Height - 42), Size = new Size(card.Width - 32, 34), Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right, WrapContents = false, BackColor = PanelColor, Margin = Padding.Empty };
            if (active || status == "queued") AddJobAction(actions, "Cancel", "cancel", job);
            if (status == "error" || status == "cancelled") AddJobAction(actions, "Retry", "retry", job);
            if (status == "done")
            {
                AddJobAction(actions, "Open file", "open", job);
                AddJobAction(actions, "Open folder", "reveal", job);
            }
            if (!active && status != "queued") AddJobAction(actions, "Remove", "remove", job);
            card.Controls.Add(actions);
            return card;
        }

        private void AddJobAction(FlowLayoutPanel panel, string title, string action, Dictionary<string, object> job)
        {
            var button = MakeButton(title, false);
            button.Size = new Size(title == "Open folder" ? 118 : 96, 30);
            button.Margin = new Padding(0, 0, 8, 0);
            button.Click += async delegate
            {
                try
                {
                    if (action == "open" || action == "reveal")
                    {
                        await Task.Run(delegate
                        {
                            Request("open", new Dictionary<string, object> { { "id", GetString(job, "id") }, { "reveal", action == "reveal" } });
                        });
                    }
                    else
                    {
                        await Task.Run(delegate
                        {
                            Request("job", new Dictionary<string, object> { { "action", action }, { "id", GetString(job, "id") } });
                        });
                    }
                    await RefreshJobs();
                }
                catch (Exception ex) { SetError(ex.Message); }
            };
            panel.Controls.Add(button);
        }

        private static string GetJobDetail(Dictionary<string, object> job)
        {
            var label = GetString(job, "label");
            var status = GetString(job, "status");
            if (status == "queued") return String.IsNullOrEmpty(label) ? "Waiting in queue" : label + " · Waiting in queue";
            if (status == "cancelled") return "Cancelled";
            if (status == "done") return "Download complete";
            if (status == "starting") return "Starting download";
            if (status == "merging") return "Merging with FFmpeg (no re-encoding)";
            return String.IsNullOrEmpty(label) ? status : label;
        }

        private static string GetJobProgress(Dictionary<string, object> job)
        {
            return String.Format("{0:0}%   {1}/s   ETA {2}   {3} / {4}",
                GetNumber(job, "percent"),
                FormatBytes(GetLong(job, "speed")),
                GetNullableInt(job, "eta").HasValue ? FormatTime(GetNullableInt(job, "eta").Value) : "--:--",
                FormatBytes(GetLong(job, "done")),
                FormatBytes(GetLong(job, "total")));
        }

        private async void OpenSettings()
        {
            try
            {
                var fresh = await Task.Run(delegate { return Request("settings", null); });
                using (var dialog = new SettingsForm(this, fresh))
                {
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        settings = await Task.Run(delegate { return Request("settings", null); });
                        loading = true;
                        outputFolder.Text = GetString(settings, "outdir");
                        playlistNumbering.Checked = GetBool(settings, "playlist_numbering");
                        loading = false;
                        ApplyTheme(this);
                        if (videoInfo != null) PopulateFormats();
                    }
                }
            }
            catch (Exception ex) { SetError(ex.Message); }
        }

        private void BrowseForFolder(TextBox target)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Choose where to save downloads";
                dialog.ShowNewFolderButton = true;
                if (Directory.Exists(target.Text)) dialog.SelectedPath = target.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK) target.Text = dialog.SelectedPath;
            }
        }

        private void MainFormClosing(object sender, FormClosingEventArgs e)
        {
            closing = true;
            setupTimer.Stop();
            jobsTimer.Stop();
            analyzeCancelRequested = true;
            var requestId = activeAnalysisId;
            var activeRequest = Interlocked.CompareExchange(ref analyzeRequest, null, null);
            if (activeRequest != null) activeRequest.Abort();
            try
            {
                Task.Run(delegate
                {
                    if (!String.IsNullOrEmpty(requestId))
                    {
                        try { Request("analyze/cancel", new Dictionary<string, object> { { "request_id", requestId } }); }
                        catch { }
                    }
                    try { Request("quit", new Dictionary<string, object>()); }
                    catch { }
                });
            }
            catch { }
        }

        private void SetError(string message)
        {
            errorLabel.Text = message;
            errorLabel.Visible = !String.IsNullOrEmpty(message);
        }

        private void ApplyTheme(Control root)
        {
            var theme = GetString(settings, "theme", "dark");
            var light = theme == "light";
            if (theme == "system")
            {
                try
                {
                    var value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0);
                    light = Convert.ToInt32(value) != 0;
                }
                catch { light = false; }
            }
            var background = light ? AppTheme.LightBackground : AppTheme.Background;
            var surface = light ? AppTheme.LightSurface : AppTheme.Surface;
            var field = light ? AppTheme.LightField : AppTheme.Field;
            var foreground = light ? AppTheme.LightText : AppTheme.Text;
            var muted = light ? AppTheme.LightMuted : AppTheme.Muted;
            root.BackColor = background;
            root.ForeColor = foreground;
            ApplyThemeToControls(root, background, surface, field, foreground, muted, light);
        }

        private void SystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General && e.Category != UserPreferenceCategory.Color) return;
            var context = uiContext;
            if (context == null) return;
            context.Post(async delegate(object state)
            {
                if (closing || settings == null || GetString(settings, "theme") != "system") return;
                foreach (Form form in Application.OpenForms) ApplyTheme(form);
                jobsSignature = "";
                await RefreshJobs();
            }, null);
        }

        private static void ApplyThemeToControls(Control root, Color background, Color surface, Color field, Color foreground, Color muted, bool light)
        {
            foreach (Control control in root.Controls)
            {
                var role = control.Tag as string;
                if (role == "background") control.BackColor = background;
                else if (role == "card") control.BackColor = surface;
                else if (role == "field") { control.BackColor = field; control.ForeColor = foreground; }
                else if (role == "checkbox") { control.BackColor = surface; control.ForeColor = foreground; }
                else if (role == "primary") { control.BackColor = Blue; control.ForeColor = Cream; }
                else if (role == "secondary") { control.BackColor = light ? AppTheme.LightSurface : AppTheme.SurfaceElevated; control.ForeColor = foreground; }
                else if (role == "muted") { control.BackColor = Color.Transparent; control.ForeColor = muted; }
                else if (role == "accent") { control.BackColor = Color.Transparent; control.ForeColor = light ? Blue : Accent; }
                else if (role == "error") { control.BackColor = Color.Transparent; control.ForeColor = light ? AppTheme.LightError : AppTheme.Error; }
                else if (role == "text") { control.BackColor = Color.Transparent; control.ForeColor = foreground; }
                else { control.BackColor = background; control.ForeColor = foreground; }
                var card = control as RoundedCard;
                if (card != null)
                    card.BorderColor = light ? AppTheme.LightBorder : AppTheme.Border;
                var button = control as Button;
                if (button != null)
                    button.FlatAppearance.BorderColor = role == "primary"
                        ? (light ? AppTheme.Primary : AppTheme.PrimaryHover)
                        : (light ? AppTheme.LightBorder : AppTheme.Border);
                if (control.HasChildren)
                    ApplyThemeToControls(control, background, surface, field, foreground, muted, light);
            }
        }

        private static string ModeLabel(string mode)
        {
            return mode == "video" ? "Video only" : mode == "audio" ? "Audio only" : "Video + audio";
        }

        private static string FormatBytes(long value)
        {
            if (value <= 0) return "0 B";
            if (value >= 1000000000) return (value / 1000000000.0).ToString("0.00") + " GB";
            if (value >= 1000000) return (value / 1000000.0).ToString("0.0") + " MB";
            return (value / 1000.0).ToString("0") + " KB";
        }

        private static string FormatTime(double value)
        {
            var seconds = Math.Max(0, (int)Math.Round(value));
            var hours = seconds / 3600;
            var minutes = seconds % 3600 / 60;
            var remain = seconds % 60;
            return (hours > 0 ? hours.ToString() + ":" : "") + minutes.ToString("00") + ":" + remain.ToString("00");
        }

        private static object GetValue(Dictionary<string, object> value, string key)
        {
            object result;
            return value != null && value.TryGetValue(key, out result) ? result : null;
        }

        private static Dictionary<string, object> AsDictionary(object value)
        {
            return value as Dictionary<string, object>;
        }

        private static List<object> AsList(object value)
        {
            var list = value as object[];
            return list == null ? new List<object>() : new List<object>(list);
        }

        private static string GetString(Dictionary<string, object> value, string key, string fallback = "")
        {
            var item = GetValue(value, key);
            return item == null ? fallback : Convert.ToString(item);
        }

        private static int GetInt(Dictionary<string, object> value, string key)
        {
            int result;
            return Int32.TryParse(GetString(value, key), out result) ? result : 0;
        }

        private static long GetLong(Dictionary<string, object> value, string key)
        {
            long result;
            return Int64.TryParse(GetString(value, key), out result) ? result : 0;
        }

        private static double GetNumber(Dictionary<string, object> value, string key)
        {
            double result;
            return Double.TryParse(GetString(value, key), out result) ? result : 0;
        }

        private static int? GetNullableInt(Dictionary<string, object> value, string key)
        {
            var item = GetValue(value, key);
            if (item == null) return null;
            int result;
            return Int32.TryParse(Convert.ToString(item), out result) ? (int?)result : null;
        }

        private static long? GetNullableLong(Dictionary<string, object> value, string key)
        {
            var item = GetValue(value, key);
            if (item == null) return null;
            long result;
            return Int64.TryParse(Convert.ToString(item), out result) ? (long?)result : null;
        }

        private static bool GetBool(Dictionary<string, object> value, string key)
        {
            var item = GetValue(value, key);
            return item != null && Convert.ToBoolean(item);
        }

        internal Dictionary<string, object> Call(string route, Dictionary<string, object> data)
        {
            return Request(route, data);
        }

        private sealed class SettingsForm : Form
        {
            private readonly MainForm owner;
            private readonly Dictionary<string, object> initial;
            private readonly Dictionary<string, Control> fields = new Dictionary<string, Control>();
            private readonly Label status;

            public SettingsForm(MainForm main, Dictionary<string, object> current)
            {
                owner = main;
                initial = current;
                Text = "YT Downloader — Settings";
                StartPosition = FormStartPosition.CenterParent;
                FormBorderStyle = FormBorderStyle.Sizable;
                MinimumSize = new Size(720, 600);
                StartPosition = FormStartPosition.CenterParent;
                ClientSize = new Size(760, 680);
                EnableDarkTitleBar(this);
                BackColor = Ink;
                ForeColor = Cream;
                Font = new Font("Segoe UI", 9);
                var content = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(18), BackColor = Ink, Tag = "background" };
                var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = Ink, Tag = "background" };
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 205));
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                AddSection(grid, "Appearance");
                AddCombo(grid, "Theme", "theme", new[] { "system", "light", "dark" });
                AddSection(grid, "Download");
                AddText(grid, "Default folder", "outdir");
                AddCombo(grid, "Default mode", "mode", new[] { "combined", "video", "audio" });
                AddCombo(grid, "Default quality", "quality", new[] { "highest", "2160", "1440", "1080", "720", "480", "360" });
                AddText(grid, "Filename template", "template");
                AddCombo(grid, "Merged container", "container", new[] { "auto", "mkv" });
                AddCombo(grid, "Audio-only output", "audio_convert", new[] { "none", "mp3" });
                AddCheck(grid, "Prefix playlist filenames with order", "playlist_numbering");
                AddSection(grid, "Performance");
                AddCombo(grid, "Simultaneous downloads", "max_concurrent", new[] { "1", "2", "3", "4" });
                AddText(grid, "Temporary folder (optional)", "temp_dir");
                AddSection(grid, "Advanced");
                status = new Label { Text = "Loading tool versions...", AutoSize = true, ForeColor = Muted, BackColor = Ink, Margin = new Padding(3, 5, 3, 12) };
                grid.Controls.Add(new Label { Text = "Installed tools", AutoSize = true, ForeColor = Muted, BackColor = Ink, Margin = new Padding(3, 7, 3, 7) }, 0, grid.RowCount);
                grid.Controls.Add(status, 1, grid.RowCount++);
                var actions = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, BackColor = Ink, Margin = new Padding(0, 5, 0, 12) };
                AddAction(actions, "Update yt-dlp", UpdateTools);
                AddAction(actions, "Clear cache", ClearCache);
                AddAction(actions, "Open logs folder", OpenLogs);
                AddAction(actions, "Reset settings", ResetSettings);
                grid.Controls.Add(new Label { Text = "", BackColor = Ink }, 0, grid.RowCount);
                grid.Controls.Add(actions, 1, grid.RowCount++);
                content.Controls.Add(grid);

                var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(10), BackColor = Ink };
                var save = MakeButton("Save settings", true);
                save.Size = new Size(138, 34);
                save.Click += async delegate { await SaveSettings(); };
                var cancel = MakeButton("Cancel", false);
                cancel.Size = new Size(92, 34);
                cancel.DialogResult = DialogResult.Cancel;
                buttons.Controls.Add(save);
                buttons.Controls.Add(cancel);
                Controls.Add(content);
                Controls.Add(buttons);
                AcceptButton = save;
                CancelButton = cancel;
                Shown += LoadToolStatus;
                Shown += delegate { owner.ApplyTheme(this); };
            }

            private void AddSection(TableLayoutPanel grid, string title)
            {
                var label = new Label { Text = title, AutoSize = true, Font = new Font("Segoe UI", 12, FontStyle.Bold), ForeColor = Accent, BackColor = Ink, Margin = new Padding(3, 12, 3, 6), Tag = "accent" };
                grid.Controls.Add(label, 0, grid.RowCount);
                grid.SetColumnSpan(label, 2);
                grid.RowCount++;
                var divider = new Panel { Height = 1, Dock = DockStyle.Fill, BackColor = AppTheme.Border, Margin = new Padding(3, 0, 3, 8), Tag = "divider" };
                grid.Controls.Add(divider, 0, grid.RowCount);
                grid.SetColumnSpan(divider, 2);
                grid.RowCount++;
            }

            private void AddRow(TableLayoutPanel grid, string title, Control field, string key)
            {
                grid.RowCount++;
                grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                grid.Controls.Add(new Label { Text = title, AutoSize = true, ForeColor = Muted, BackColor = Ink, Margin = new Padding(3, 9, 3, 8), Tag = "muted" }, 0, grid.RowCount - 1);
                field.Dock = DockStyle.Fill;
                field.Margin = new Padding(3, 4, 3, 4);
                grid.Controls.Add(field, 1, grid.RowCount - 1);
                fields[key] = field;
            }

            private void AddText(TableLayoutPanel grid, string title, string key)
            {
                var box = MakeTextBox();
                box.Text = GetString(initial, key);
                AddRow(grid, title, box, key);
                if (key == "template")
                {
                    var presets = new ComboBox
                    {
                        DropDownStyle = ComboBoxStyle.DropDownList,
                        BackColor = Soft,
                        ForeColor = Cream,
                        FlatStyle = FlatStyle.Flat,
                        Tag = "field",
                        Width = 190
                    };
                    presets.Items.AddRange(new object[] { "Preset: Title [id]", "Preset: Channel - Title" });
                    presets.SelectedIndexChanged += delegate
                    {
                        box.Text = presets.SelectedIndex == 0
                            ? "{title} [{id}]"
                            : "{uploader} - {title}";
                    };
                    grid.RowCount++;
                    grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    grid.Controls.Add(presets, 1, grid.RowCount - 1);

                    var preview = new Label
                    {
                        Text = "Preview: " + ResolveTemplatePreview(box.Text),
                        AutoSize = true,
                        ForeColor = Muted,
                        BackColor = Ink,
                        Margin = new Padding(3, 4, 3, 10),
                        Tag = "muted"
                    };
                    box.TextChanged += delegate { preview.Text = "Preview: " + ResolveTemplatePreview(box.Text); };
                    grid.RowCount++;
                    grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    grid.Controls.Add(preview, 1, grid.RowCount - 1);
                }
            }

            private static string ResolveTemplatePreview(string template)
            {
                if (String.IsNullOrWhiteSpace(template)) return "Sample Video";
                return template.Replace("{title}", "Sample Video")
                    .Replace("{id}", "dQw4w9WgXcQ")
                    .Replace("{uploader}", "Example Channel")
                    .Replace("{ext}", "mp4");
            }

            private void AddCombo(TableLayoutPanel grid, string title, string key, string[] options)
            {
                var combo = new ComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    BackColor = Soft,
                    ForeColor = Cream,
                    FlatStyle = FlatStyle.Flat,
                    DrawMode = DrawMode.OwnerDrawFixed,
                    ItemHeight = 28,
                    Tag = "field"
                };
                combo.DrawItem += delegate(object sender, DrawItemEventArgs e)
                {
                    if (e.Index < 0) return;
                    var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                    var background = selected ? AppTheme.SurfaceHover : AppTheme.Surface;
                    e.Graphics.FillRectangle(new SolidBrush(background), e.Bounds);
                    TextRenderer.DrawText(e.Graphics, Convert.ToString(combo.Items[e.Index]), combo.Font,
                        e.Bounds, selected ? AppTheme.Text : AppTheme.Muted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                    e.DrawFocusRectangle();
                };
                combo.Items.AddRange(options);
                combo.SelectedItem = GetString(initial, key, options[0]);
                if (combo.SelectedIndex < 0) combo.SelectedIndex = 0;
                ApplyRoundedCorners(combo, 8);
                AddRow(grid, title, combo, key);
            }

            private void AddCheck(TableLayoutPanel grid, string title, string key)
            {
                var check = new CheckBox { Text = title, Checked = GetBool(initial, key), AutoSize = true, ForeColor = Cream, BackColor = Ink, Tag = "checkbox" };
                AddRow(grid, "", check, key);
            }

            private void AddAction(FlowLayoutPanel panel, string title, Action action)
            {
                var button = MakeButton(title, false);
                button.AutoSize = true;
                button.MinimumSize = new Size(98, 32);
                button.Margin = new Padding(0, 0, 6, 6);
                button.Click += async delegate
                {
                    button.Enabled = false;
                    try { await Task.Run(delegate { action(); }); }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error); }
                    finally { button.Enabled = true; }
                };
                panel.Controls.Add(button);
            }

            private async void LoadToolStatus(object sender, EventArgs e)
            {
                status.Text = "Checking tool versions...";
                var spinner = new System.Windows.Forms.Timer { Interval = 180 };
                var frames = new[] { "◐", "◓", "◑", "◒" };
                var frame = 0;
                spinner.Tick += delegate
                {
                    status.Text = frames[frame++ % frames.Length] + " Checking tool versions...";
                };
                spinner.Start();
                try
                {
                    var result = await Task.Run(delegate { return owner.Call("status", null); });
                    var tools = AsDictionary(GetValue(result, "tools"));
                    spinner.Stop();
                    status.Text = "yt-dlp: " + GetString(tools, "yt-dlp", "missing") +
                        "\r\nFFmpeg: " + GetString(tools, "ffmpeg", "missing") +
                        "\r\nDeno: " + GetString(tools, "deno", "missing") +
                        "\r\nData and logs: " + GetString(result, "data_dir");
                }
                catch (Exception ex)
                {
                    spinner.Stop();
                    status.ForeColor = AppTheme.Danger;
                    status.Text = "Could not read tool status: " + ex.Message;
                }
            }

            private void UpdateTools()
            {
                var result = owner.Call("update", new Dictionary<string, object>());
                MessageBox.Show(this, GetString(result, "output", "Update finished."), "yt-dlp update", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            private void ClearCache()
            {
                owner.Call("cache/clear", new Dictionary<string, object>());
                status.Text = "Cached video information cleared.";
            }

            private void OpenLogs()
            {
                owner.Call("logs/open", new Dictionary<string, object>());
            }

            private void ResetSettings()
            {
                if (MessageBox.Show(this, "Reset all settings to defaults?", "Reset settings", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                owner.Call("settings/reset", new Dictionary<string, object>());
                DialogResult = DialogResult.OK;
                Close();
            }

            private async Task SaveSettings()
            {
                var patch = new Dictionary<string, object>();
                foreach (var pair in fields)
                {
                    var combo = pair.Value as ComboBox;
                    var box = pair.Value as TextBox;
                    var check = pair.Value as CheckBox;
                    patch[pair.Key] = combo != null ? combo.SelectedItem : box != null ? box.Text : (object)(check != null && check.Checked);
                }
                try
                {
                    await Task.Run(delegate { owner.Call("settings", patch); });
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "Could not save settings", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }

    internal sealed class ThemedListView : ListView
    {
        private readonly ToolTip tooltip = new ToolTip();

        public ThemedListView()
        {
            OwnerDraw = true;
            DoubleBuffered = true;
            BackColor = AppTheme.Field;
            ForeColor = AppTheme.Text;
            Font = new Font("Segoe UI Variable", 10.5f);
            DrawColumnHeader += DrawHeader;
            DrawItem += DrawRow;
            DrawSubItem += DrawSubItemHandler;
            MouseMove += ShowTruncatedTextTooltip;
        }

        private void DrawHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            e.Graphics.FillRectangle(new SolidBrush(AppTheme.SurfaceElevated), e.Bounds);
            using (var pen = new Pen(AppTheme.Border))
                e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, Font, e.Bounds, AppTheme.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }

        private void DrawRow(object sender, DrawListViewItemEventArgs e)
        {
            var hovered = ClientRectangle.Contains(PointToClient(Cursor.Position)) && e.Bounds.Contains(PointToClient(Cursor.Position));
            var background = e.Item.Selected ? AppTheme.SurfaceHover : (hovered ? AppTheme.SurfaceElevated : AppTheme.Field);
            e.Graphics.FillRectangle(new SolidBrush(background), e.Bounds);
            if (e.Item.Selected)
            {
                using (var brush = new SolidBrush(AppTheme.Primary))
                    e.Graphics.FillRectangle(brush, e.Bounds.Left, e.Bounds.Top + 2, 3, e.Bounds.Height - 4);
            }
        }

        private void DrawSubItemHandler(object sender, DrawListViewSubItemEventArgs e)
        {
            var textColor = e.Item.Selected ? AppTheme.Text : AppTheme.Text;
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Font, e.Bounds,
                textColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }

        private void ShowTruncatedTextTooltip(object sender, MouseEventArgs e)
        {
            var info = HitTest(e.Location);
            if (info.Item == null || info.SubItem == null)
            {
                tooltip.SetToolTip(this, "");
                return;
            }
            var text = info.SubItem.Text;
            tooltip.SetToolTip(this, text);
        }
    }

    internal sealed class RoundedCard : Panel
    {
        private readonly int cornerRadius;
        private Color borderColor;

        public Color BorderColor
        {
            get { return borderColor; }
            set
            {
                if (borderColor == value) return;
                borderColor = value;
                Invalidate();
            }
        }

        public RoundedCard(int radius)
        {
            cornerRadius = radius;
            borderColor = AppTheme.Border;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = CreateRoundedPath())
            using (var brush = new SolidBrush(BackColor))
                e.Graphics.FillPath(brush, path);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = CreateRoundedPath(1))
            using (var pen = new Pen(BorderColor, 1.4f))
                e.Graphics.DrawPath(pen, path);
        }

        private GraphicsPath CreateRoundedPath(int inset = 0)
        {
            var bounds = ClientRectangle;
            bounds.Inflate(-inset, -inset);
            bounds.Width = Math.Max(1, bounds.Width - 1);
            bounds.Height = Math.Max(1, bounds.Height - 1);
            var diameter = Math.Min(cornerRadius * 2, Math.Min(bounds.Width, bounds.Height));
            var path = new GraphicsPath();
            if (diameter < 2)
            {
                path.AddRectangle(bounds);
                return path;
            }

            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
