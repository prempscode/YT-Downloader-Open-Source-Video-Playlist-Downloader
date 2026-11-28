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
        private static Color Ink { get { return Theme.Background; } }
        private static Color PanelColor { get { return Theme.Surface; } }
        private static Color Soft { get { return Theme.SurfaceInput; } }
        private static Color Blue { get { return Theme.Accent; } }
        private static Color Accent { get { return Theme.Accent; } }
        private static Color Cream { get { return Theme.Text; } }
        private static Color Muted { get { return Theme.TextMuted; } }
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private readonly Process backend;
        private readonly string apiRoot;
        private readonly string token;
        private readonly Panel body;
        private readonly Panel pageHost;
        private readonly Panel page;
        private readonly RoundedPanel setupCard;
        private readonly Label setupMessage;
        private readonly Label setupDetail;
        private readonly ModernProgressBar setupProgress;
        private readonly Button retrySetup;
        private readonly ModernTextBox urlBox;
        private readonly ModernButton analyzeButton;
        private readonly Label analysisStatus;
        private readonly StatusIndicator statusDot;
        private readonly FlowLayoutPanel analysisStatusRow;
        private readonly ModernProgressBar analysisProgress;
        private readonly Label errorLabel;
        private readonly RoundedPanel resultCard;
        private readonly Label videoTitle;
        private readonly Label videoMeta;
        private readonly ModernButton combinedTab;
        private readonly ModernButton videoTab;
        private readonly ModernButton audioTab;
        private readonly ListView formats;
        private readonly ModernTextBox outputFolder;
        private readonly ModernCheckBox playlistNumbering;
        private readonly ModernButton downloadButton;
        private readonly FlowLayoutPanel jobsPanel;
        private readonly ModernButton clearJobs;
        private readonly Control emptyJobsState;
        private readonly PictureBox videoThumbnail;
        private readonly Label thumbnailPlaceholder;
        private readonly ModernButton pasteButton;
        private readonly ToolTip jobActionToolTip = new ToolTip();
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
        private bool updatingPageLayout;
        private HttpWebRequest analyzeRequest;
        private SynchronizationContext uiContext;
        private string activeAnalysisId;
        private string jobsSignature = null;

        public MainForm()
        {
            Text = "YT Downloader";
            AutoScaleMode = AutoScaleMode.Dpi;
            Theme.EnableDarkTitleBar(this);
            Icon = LoadIcon();
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(Theme.MainMinWidth, Theme.MainMinHeight);
            ClientSize = new Size(Theme.MainWindowWidth, Theme.MainWindowHeight);
            Font = Theme.CreateFont(Theme.BodyFont, FontStyle.Regular);
            Padding = new Padding(0);
            BackColor = Ink;
            ForeColor = Cream;

            var port = FindAvailablePort();
            token = CreateToken();
            apiRoot = "http://127.0.0.1:" + port;
            backend = StartBackend(port, token);

            var header = new Panel { Dock = DockStyle.Top, Height = Theme.HeaderHeight, Padding = new Padding(Theme.Space24, Theme.Space8, Theme.Space24, Theme.Space8), BackColor = Ink };
            header.Tag = "background";
            var logo = MakeLabel("↓  YT Downloader", Theme.LogoFont, true, Cream);
            logo.Dock = DockStyle.Left;
            header.Controls.Add(logo);
            var settingsButton = MakeButton("⚙  Settings", false);
            settingsButton.Dock = DockStyle.Right;
            settingsButton.Width = Theme.SettingsButtonWidth;
            settingsButton.Click += delegate { OpenSettings(); };
            header.Controls.Add(settingsButton);
            Controls.Add(header);

            body = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Ink,
                Padding = new Padding(Theme.Space32, Theme.Space24, Theme.Space32, Theme.Space24)
            };
            body.Tag = "background";
            pageHost = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = Ink,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                Tag = "background"
            };
            page = new Panel
            {
                Dock = DockStyle.None,
                AutoSize = false,
                Width = Theme.ContentMaxWidth,
                BackColor = Ink,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                Tag = "background"
            };
            pageHost.Controls.Add(page);
            var lastPageHostWidth = -1;
            pageHost.SizeChanged += delegate
            {
                var width = pageHost.ClientSize.Width;
                if (width == lastPageHostWidth) return;
                lastPageHostWidth = width;
                CenterPage();
            };
            body.Controls.Add(pageHost);
            body.Resize += delegate { CenterPage(); };
            Controls.Add(body);
            Theme.EnableDarkScrollbars(body);

            var eyebrow = MakeLabel("YOUTUBE VIDEO & PLAYLIST DOWNLOADER", Theme.EyebrowFont, true, Accent);
            eyebrow.Margin = new Padding(0, Theme.Space12, 0, Theme.Space8);
            AddPage(eyebrow, Theme.HeaderEyebrowHeight, new Padding(0, Theme.Space12, 0, Theme.Space8));
            var heading = MakeLabel("Download what you love.", Theme.TitleFont, true, Cream);
            heading.AutoSize = false;
            heading.TextAlign = ContentAlignment.MiddleLeft;
            heading.Padding = new Padding(0, Theme.Space4, 0, 0);
            AddPage(heading, Theme.MainTitleHeight, new Padding(0, 0, 0, Theme.HeadingBottomGap));
            var intro = MakeLabel("Save videos and playlists in your preferred format, with downloads organized right on this PC.", Theme.BodyFont, false, Muted);
            AddPage(intro, Theme.MainSubtitleHeight);

            setupCard = MakeCard(0);
            setupCard.AutoSize = true;
            setupCard.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            var setupLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 4,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = Color.Transparent
            };
            setupLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            setupLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var setupTitle = MakeLabel("Getting your app ready", Theme.SectionFont, true, Cream);
            setupLayout.Controls.Add(setupTitle, 0, 0);
            setupLayout.SetColumnSpan(setupTitle, 2);
            setupMessage = MakeLabel("Preparing the required tools. This is only needed once.", Theme.BodyFont, false, Muted);
            setupMessage.Margin = new Padding(0, Theme.Space8, 0, Theme.Space8);
            setupLayout.Controls.Add(setupMessage, 0, 1);
            setupLayout.SetColumnSpan(setupMessage, 2);
            setupDetail = MakeLabel("Checking setup...", Theme.CaptionFont, false, Muted);
            setupLayout.Controls.Add(setupDetail, 0, 2);
            setupProgress = new ModernProgressBar { Dock = DockStyle.Top, Height = Theme.ProgressHeight, Indeterminate = true, Margin = new Padding(0, Theme.Space8, 0, 0) };
            setupLayout.Controls.Add(setupProgress, 0, 3);
            setupLayout.SetColumnSpan(setupProgress, 2);
            retrySetup = MakeButton("Try again", false);
            retrySetup.Size = new Size(Theme.RetryButtonWidth, Theme.ControlHeight);
            retrySetup.Visible = false;
            retrySetup.Click += async delegate
            {
                retrySetup.Enabled = false;
                try { await Task.Run(delegate { Request("setup/retry", new Dictionary<string, object>()); }); }
                catch (Exception ex) { SetError(ex.Message); }
                retrySetup.Enabled = true;
                await RefreshSetup();
            };
            setupLayout.Controls.Add(retrySetup, 1, 2);
            setupCard.Controls.Add(setupLayout);
            AddPage(setupCard, 0);

            var urlCard = MakeCard(0);
            urlCard.AutoSize = true;
            urlCard.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            var urlLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Color.Transparent,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            urlLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var urlHeader = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 0, 0, Theme.Space8), BackColor = Color.Transparent };
            urlHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            urlHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var urlTitle = MakeLabel("Paste a video or playlist link", Theme.BodyFont, true, Cream);
            var local = MakeLabel("Runs on this PC", Theme.CaptionFont, false, Muted);
            local.TextAlign = ContentAlignment.MiddleRight;
            urlHeader.Controls.Add(urlTitle, 0, 0);
            urlHeader.Controls.Add(local, 1, 0);
            urlLayout.Controls.Add(urlHeader, 0, 0);

            var inputRow = new TableLayoutPanel { Dock = DockStyle.Top, Height = Theme.InputHeight, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty, BackColor = Color.Transparent };
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.Space12));
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.UrlAnalyzeButtonWidth));
            urlBox = new ModernTextBox { Dock = DockStyle.Fill, Height = Theme.InputHeight, TabIndex = 0 };
            urlBox.SetPlaceholder("Paste a YouTube video or playlist link...");
            urlBox.AccessibleName = "YouTube video or playlist link";
            pasteButton = urlBox.AddTrailingButton("Paste", delegate
            {
                if (Clipboard.ContainsText()) urlBox.Text = Clipboard.GetText().Trim();
            });
            pasteButton.AccessibleName = "Paste link from clipboard";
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
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    if (!analyzing && analyzeButton.Enabled) await Analyze();
                }
            };
            urlBox.TextChanged += delegate { UpdateAnalyzeButton(); };
            analyzeButton = MakeButton("Analyze link", true);
            analyzeButton.Dock = DockStyle.Fill;
            analyzeButton.Height = Theme.InputHeight;
            analyzeButton.MaximumSize = new Size(0, Theme.InputHeight);
            analyzeButton.Margin = Padding.Empty;
            analyzeButton.TabIndex = 1;
            analyzeButton.Click += async delegate { await Analyze(); };
            analyzeButton.AccessibleName = "Analyze link";
            inputRow.Controls.Add(urlBox, 0, 0);
            inputRow.Controls.Add(new Panel { Dock = DockStyle.Fill, Width = Theme.Space12, BackColor = Color.Transparent }, 1, 0);
            inputRow.Controls.Add(analyzeButton, 2, 0);
            urlLayout.Controls.Add(inputRow, 0, 1);

            analysisStatusRow = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Padding(0, Theme.Space8, 0, 0),
                Padding = Padding.Empty,
                Visible = false
            };
            statusDot = new StatusIndicator { Margin = new Padding(0, Theme.Space8, Theme.Space8, 0) };
            analysisStatus = MakeLabel("", Theme.CaptionFont, false, Muted);
            analysisStatus.AutoEllipsis = true;
            analysisStatus.Margin = new Padding(0, Theme.Space4, Theme.Space12, 0);
            analysisProgress = new ModernProgressBar { Width = Theme.AnalysisProgressWidth, Margin = new Padding(0, Theme.Space8, 0, 0), Visible = false };
            analysisStatusRow.Controls.Add(statusDot);
            analysisStatusRow.Controls.Add(analysisStatus);
            analysisStatusRow.Controls.Add(analysisProgress);
            urlLayout.Controls.Add(analysisStatusRow, 0, 2);
            urlCard.Controls.Add(urlLayout);
            analysisStatus.Tag = "muted";
            AddPage(urlCard, 0);

            errorLabel = MakeLabel("", Theme.ErrorFont, true, Theme.Error);
            errorLabel.Tag = "error";
            errorLabel.Visible = false;
            AddPage(errorLabel, Theme.ErrorLabelHeight);

            resultCard = MakeCard(0);
            resultCard.AutoSize = true;
            resultCard.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            resultCard.Visible = false;
            var resultLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 5,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = Color.Transparent
            };
            resultLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var resultHeader = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 3,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, Theme.Space16),
                BackColor = Color.Transparent
            };
            resultHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.ThumbnailWidth));
            resultHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.Space16));
            resultHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var thumbnailFrame = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = Theme.ThumbnailHeight,
                BackColor = Soft,
                BorderColor = Theme.Border,
                Radius = Theme.ControlRadius
            };
            videoThumbnail = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Soft,
                Visible = false,
                BorderStyle = BorderStyle.None,
                AccessibleName = "Video thumbnail",
                Tag = "field"
            };
            ApplyRoundedCorners(videoThumbnail, Theme.ControlRadius);
            videoThumbnail.SizeChanged += delegate { ApplyRoundedCorners(videoThumbnail, Theme.ControlRadius); };
            thumbnailFrame.Controls.Add(videoThumbnail);
            thumbnailPlaceholder = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Thumbnail unavailable",
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Theme.CreateFont(Theme.CaptionFont, FontStyle.Regular),
                ForeColor = Muted,
                BackColor = Soft,
                AccessibleName = "Video thumbnail status",
                AccessibleDescription = "The video thumbnail is loading.",
                Tag = "muted"
            };
            thumbnailFrame.Controls.Add(thumbnailPlaceholder);
            resultHeader.Controls.Add(thumbnailFrame, 0, 0);
            resultHeader.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent }, 1, 0);
            var titleStack = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 3,
                Margin = Padding.Empty,
                BackColor = Color.Transparent
            };
            titleStack.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.TitleTextHeight));
            titleStack.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.Space4));
            titleStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            videoTitle = MakeLabel("", Theme.VideoTitleFont, true, Cream);
            videoTitle.AutoSize = false;
            videoTitle.Dock = DockStyle.Fill;
            videoTitle.AutoEllipsis = true;
            var titleToolTip = new ToolTip();
            videoTitle.TextChanged += delegate { titleToolTip.SetToolTip(videoTitle, videoTitle.Text); };
            videoMeta = MakeLabel("", Theme.CaptionFont, false, Muted);
            videoMeta.Dock = DockStyle.Fill;
            videoMeta.Tag = "muted";
            titleStack.Controls.Add(videoTitle, 0, 0);
            titleStack.Controls.Add(new Panel { BackColor = Color.Transparent }, 0, 1);
            titleStack.Controls.Add(videoMeta, 0, 2);
            resultHeader.Controls.Add(titleStack, 2, 0);
            resultLayout.Controls.Add(resultHeader, 0, 0);

            var tabs = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Padding(0, 0, 0, Theme.Space12),
                Padding = Padding.Empty,
                BackColor = Color.Transparent
            };
            combinedTab = MakeTab("Video + audio", "combined");
            videoTab = MakeTab("Video only", "video");
            audioTab = MakeTab("Audio only", "audio");
            tabs.Controls.Add(combinedTab);
            tabs.Controls.Add(videoTab);
            tabs.Controls.Add(audioTab);
            resultLayout.Controls.Add(tabs, 0, 1);

            var formatsFrame = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = Theme.QualityListHeight,
                BackColor = Soft,
                BorderColor = Theme.Border,
                Radius = Theme.ControlRadius,
                Padding = new Padding(Theme.Space4),
                Margin = new Padding(0, 0, 0, Theme.Space16)
            };
            formats = new ThemedListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                GridLines = false,
                HideSelection = false,
                BackColor = Soft,
                ForeColor = Cream,
                BorderStyle = BorderStyle.None,
                ShowItemToolTips = true,
                Tag = "field"
            };
            formats.Columns.Add("Quality", Theme.QualityColumnWidth);
            formats.Columns.Add("Video / audio", Theme.QualityDetailsMinWidth);
            formats.Columns.Add("Container", Theme.ContainerColumnWidth);
            formats.Columns.Add("Size", Theme.SizeColumnWidth, HorizontalAlignment.Right);
            formats.SelectedIndexChanged += delegate { downloadButton.Enabled = formats.SelectedItems.Count > 0; };
            formats.AccessibleName = "Available download formats";
            formatsFrame.Controls.Add(formats);
            resultLayout.Controls.Add(formatsFrame, 0, 2);
            Theme.EnableDarkScrollbars(formats);

            var saveSection = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0, 0, 0, Theme.Space12),
                BackColor = Color.Transparent
            };
            var folderLabel = MakeLabel("Save to", Theme.CaptionFont, true, Muted);
            folderLabel.Margin = new Padding(0, 0, 0, Theme.Space8);
            outputFolder = MakeTextBox();
            outputFolder.AccessibleName = "Save to folder";
            outputFolder.Dock = DockStyle.Fill;
            outputFolder.Height = Theme.ControlHeight;
            var folderInputRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = Theme.ControlHeight,
                ColumnCount = 3,
                RowCount = 1,
                Margin = Padding.Empty,
                BackColor = Color.Transparent
            };
            folderInputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            folderInputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.Space12));
            folderInputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.BrowseButtonWidth));
            var browse = MakeButton("Browse", false);
            browse.Dock = DockStyle.Fill;
            browse.MaximumSize = new Size(Theme.BrowseButtonWidth, Theme.BrowseHeight);
            browse.AccessibleName = "Browse for download folder";
            browse.Click += delegate { BrowseForFolder(outputFolder); };
            folderInputRow.Controls.Add(outputFolder, 0, 0);
            folderInputRow.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent }, 1, 0);
            folderInputRow.Controls.Add(browse, 2, 0);
            saveSection.Controls.Add(folderLabel, 0, 0);
            saveSection.Controls.Add(folderInputRow, 0, 1);
            resultLayout.Controls.Add(saveSection, 0, 3);

            playlistNumbering = new ModernCheckBox
            {
                Text = "Prefix filenames with playlist order (1., 2., 3., ...)",
                Dock = DockStyle.Top,
                Visible = false,
                Margin = new Padding(0, 0, 0, Theme.Space8),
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
            resultLayout.Controls.Add(playlistNumbering, 0, 4);
            downloadButton = MakeButton("Download", true);
            downloadButton.Dock = DockStyle.Top;
            downloadButton.Height = Theme.DownloadButtonHeight;
            downloadButton.Margin = new Padding(0, Theme.Space16, 0, 0);
            downloadButton.Click += async delegate { await QueueDownload(); };
            downloadButton.Enabled = false;
            resultLayout.RowCount++;
            resultLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            resultLayout.Controls.Add(downloadButton, 0, 5);
            resultCard.Controls.Add(resultLayout);
            resultCard.Resize += delegate
            {
                FitFormatColumns();
            };
            formats.Resize += delegate { FitFormatColumns(); };
            AddPage(resultCard, 0);

            var queueHead = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Width = Theme.ContentMaxWidth,
                Height = Theme.ControlHeight,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Ink,
                Margin = new Padding(0, Theme.Space24, 0, Theme.Space8)
            };
            queueHead.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            queueHead.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var queueTitle = MakeLabel("Downloads", Theme.DownloadHeaderFont, true, Cream);
            queueTitle.Dock = DockStyle.Fill;
            queueTitle.TextAlign = ContentAlignment.MiddleLeft;
            queueHead.Controls.Add(queueTitle, 0, 0);
            clearJobs = MakeButton("Clear finished", false);
            clearJobs.Width = Theme.ClearButtonWidth;
            clearJobs.Height = Theme.ControlHeight;
            clearJobs.Click += async delegate
            {
                try { await Task.Run(delegate { Request("job", new Dictionary<string, object> { { "action", "clear" } }); }); await RefreshJobs(); }
                catch (Exception ex) { SetError(ex.Message); }
            };
            queueHead.Controls.Add(clearJobs, 1, 0);
            AddPage(queueHead, Theme.ControlHeight, new Padding(0, Theme.Space24, 0, Theme.Space8));
            jobsPanel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Height = Theme.DownloadsPanelHeight,
                Width = Theme.ContentMaxWidth,
                BackColor = Ink,
                Margin = Padding.Empty,
                Tag = "background"
            };
            emptyJobsState = CreateEmptyJobsState();
            jobsPanel.Resize += delegate
            {
                var width = JobsContentWidth();
                if (jobsPanel.Controls.Contains(emptyJobsState)) emptyJobsState.Width = width;
                foreach (Control item in jobsPanel.Controls)
                {
                    if (!Object.ReferenceEquals(item, emptyJobsState)) ResizeJobCard(item, width);
                }
            };
            AddPage(jobsPanel, Theme.DownloadsPanelHeight, new Padding(0, 0, 0, Theme.Space8));
            Theme.EnableDarkScrollbars(jobsPanel);

            note = MakeLabel("Only download content you own or have permission to download, and follow applicable laws and YouTube's Terms of Service. This app does not bypass DRM, logins, or paywalls.", Theme.CaptionFont, false, Muted);
            note.MaximumSize = new Size(Theme.ContentMaxWidth, Theme.DisclaimerMaxHeight);
            note.Margin = new Padding(0, Theme.Space24, 0, Theme.Space24);
            AddPage(note, 0, new Padding(0, Theme.Space24, 0, Theme.Space24));

            setupTimer = new System.Windows.Forms.Timer { Interval = 700 };
            setupTimer.Tick += async delegate { await RefreshSetup(); };
            jobsTimer = new System.Windows.Forms.Timer { Interval = 250 };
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

        private void AddPage(Control control, int height, Padding? margin = null)
        {
            control.Width = Theme.ContentMaxWidth;
            if (height > 0)
            {
                control.AutoSize = false;
                control.Height = height;
                control.MinimumSize = new Size(control.MinimumSize.Width, height);
            }
            control.Margin = margin ?? new Padding(0, 0, 0, Theme.CardGap);
            control.Dock = DockStyle.None;
            page.Controls.Add(control);
            control.SizeChanged += PageChildLayoutChanged;
            control.VisibleChanged += PageChildLayoutChanged;
            control.MarginChanged += PageChildLayoutChanged;
            LayoutPage();
        }

        private static Control CreateEmptyJobsState()
        {
            var state = new TableLayoutPanel
            {
                Height = Theme.EmptyStateHeight,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent,
                Margin = Padding.Empty,
                Padding = new Padding(0, Theme.Space16, 0, Theme.Space16)
            };
            state.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            state.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            state.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            var title = MakeLabel("↓  No downloads yet", Theme.BodyFont, true, Muted);
            title.Dock = DockStyle.Fill;
            title.TextAlign = ContentAlignment.BottomCenter;
            var hint = MakeLabel("Analyze a link to get started", Theme.CaptionFont, false, Muted);
            hint.Dock = DockStyle.Fill;
            hint.TextAlign = ContentAlignment.TopCenter;
            state.Controls.Add(title, 0, 0);
            state.Controls.Add(hint, 0, 1);
            return state;
        }

        private void CenterPage()
        {
            if (page == null || pageHost == null || body == null || updatingPageLayout) return;
            updatingPageLayout = true;
            page.SuspendLayout();
            var availableWidth = Math.Max(1, pageHost.ClientSize.Width);
            var width = Math.Min(Theme.ContentMaxWidth, availableWidth);
            var sideMargin = Math.Max(0, (availableWidth - width) / 2);
            page.MinimumSize = new Size(width, 0);
            page.MaximumSize = new Size(width, 0);
            page.Width = width;
            foreach (Control control in page.Controls)
            {
                control.MaximumSize = new Size(width, 0);
                control.MinimumSize = new Size(width, control.MinimumSize.Height);
                control.Width = width;
            }
            page.Location = new Point(sideMargin, 0);
            page.ResumeLayout(true);
            updatingPageLayout = false;
            LayoutPage();
        }

        private void PageChildLayoutChanged(object sender, EventArgs e)
        {
            if (!updatingPageLayout) LayoutPage();
        }

        private void LayoutPage()
        {
            if (page == null || pageHost == null || body == null || updatingPageLayout) return;
            updatingPageLayout = true;
            page.SuspendLayout();
            var width = Math.Max(1, page.ClientSize.Width);
            var top = 0;
            foreach (Control control in page.Controls)
            {
                if (!control.Visible) continue;
                control.MaximumSize = new Size(width, 0);
                control.MinimumSize = new Size(width, control.MinimumSize.Height);
                control.Width = width;
                control.PerformLayout();
                if (control.AutoSize)
                {
                    var preferredSize = control.GetPreferredSize(new Size(width, 0));
                    if (preferredSize.Height > 0) control.Height = preferredSize.Height;
                }
                var margin = control.Margin;
                control.Location = new Point(margin.Left, top + margin.Top);
                top += margin.Vertical + Math.Max(control.Height, control.MinimumSize.Height);
            }
            page.Height = Math.Max(1, top);
            page.ResumeLayout(true);
            pageHost.Height = page.Height;
            body.AutoScrollMinSize = new Size(0, pageHost.Height);
            updatingPageLayout = false;
        }

        private int JobsContentWidth()
        {
            return Math.Max(1, jobsPanel.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
        }

        private void FitFormatColumns()
        {
            if (formats == null || formats.Columns.Count < 4) return;
            var availableWidth = Math.Max(1, formats.ClientSize.Width);
            if (formats.Items.Count * Theme.QualityRowHeight > formats.ClientSize.Height)
                availableWidth = Math.Max(1, availableWidth - SystemInformation.VerticalScrollBarWidth);

            var preferredFixedWidth = Theme.QualityColumnWidth +
                Theme.ContainerColumnWidth + Theme.SizeColumnWidth;
            var detailsWidth = Math.Min(Theme.QualityDetailsMinWidth,
                Math.Max(1, availableWidth / 3));
            var qualityWidth = Theme.QualityColumnWidth;
            var containerWidth = Theme.ContainerColumnWidth;
            var sizeWidth = Theme.SizeColumnWidth;
            if (availableWidth >= preferredFixedWidth + Theme.QualityDetailsMinWidth)
            {
                detailsWidth = availableWidth - preferredFixedWidth;
            }
            else if (availableWidth >= preferredFixedWidth)
            {
                detailsWidth = availableWidth - preferredFixedWidth;
            }
            else
            {
                detailsWidth = Math.Min(Theme.QualityDetailsMinWidth,
                    Math.Max(1, availableWidth / 3));
                var fixedWidth = Math.Max(3, availableWidth - detailsWidth);
                var scale = fixedWidth / (double)preferredFixedWidth;
                qualityWidth = Math.Max(1, (int)Math.Floor(Theme.QualityColumnWidth * scale));
                containerWidth = Math.Max(1, (int)Math.Floor(Theme.ContainerColumnWidth * scale));
                sizeWidth = Math.Max(1, fixedWidth - qualityWidth - containerWidth);
            }
            formats.Columns[0].Width = qualityWidth;
            formats.Columns[1].Width = detailsWidth;
            formats.Columns[2].Width = containerWidth;
            formats.Columns[3].Width = sizeWidth;
        }

        private static Label MakeLabel(string text, float size, bool bold, Color color)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = Theme.CreateFont(size, bold ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = color,
                BackColor = Color.Transparent,
                Tag = color == Muted ? "muted" : color == Accent ? "accent" : "text"
            };
        }

        private static RoundedPanel MakeCard(int height)
        {
            var card = new RoundedPanel
            {
                Height = height,
                BackColor = PanelColor,
                Padding = new Padding(Theme.CardPadding),
                BorderColor = Theme.Border,
                Tag = "card"
            };
            return card;
        }

        private static ModernButton MakeButton(string text, bool primary)
        {
            var button = new ModernButton
            {
                Text = text,
                Kind = primary ? ButtonKind.Primary : ButtonKind.Secondary,
                MinimumSize = new Size(Theme.ButtonMinWidth, Theme.ControlHeight),
                Margin = Padding.Empty
            };
            return button;
        }

        private static void EnableDarkTitleBar(Form form)
        {
            Theme.EnableDarkTitleBar(form);
        }

        private static ModernButton MakeIconButton(string glyph)
        {
            var button = new ModernButton
            {
                Text = glyph,
                IconOnly = true,
                Kind = ButtonKind.Secondary,
                MinimumSize = new Size(Theme.IconButtonSize, Theme.IconButtonSize),
                Size = new Size(Theme.IconButtonSize, Theme.IconButtonSize),
                Font = Theme.CreateFont(Theme.IconGlyphFont, FontStyle.Bold),
                AccessibleRole = AccessibleRole.PushButton
            };
            return button;
        }

        private static ModernTextBox MakeTextBox()
        {
            return new ModernTextBox
            {
                BackColor = Theme.SurfaceInput,
                ForeColor = Theme.Text,
                Height = Theme.ControlHeight
            };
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

        private ModernButton MakeTab(string text, string mode)
        {
            var button = MakeButton(text, false);
            button.Height = Theme.SegmentedTabHeight;
            button.Width = mode == "combined" ? Theme.SegmentedCombinedWidth : Theme.SegmentedTabWidth;
            button.Margin = new Padding(0, 0, Theme.Space8, 0);
            button.Click += delegate { SelectMode(mode); };
            return button;
        }

        private async void MainFormShown(object sender, EventArgs e)
        {
            uiContext = SynchronizationContext.Current;
            body.AutoScrollPosition = Point.Empty;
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
                setupProgress.Indeterminate = false;
                setupProgress.Value = 0;
                SetError(ex.Message);
                MessageBox.Show(this, ex.Message + "\n\nCheck the app log in %LOCALAPPDATA%\\YTDownloader\\app.log.", "YT Downloader", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task LoadThumbnail(string url)
        {
            if (videoThumbnail.Image != null)
            {
                videoThumbnail.Image.Dispose();
                videoThumbnail.Image = null;
            }
            videoThumbnail.Visible = false;
            thumbnailPlaceholder.Text = "Loading preview...";
            thumbnailPlaceholder.AccessibleDescription = "The video thumbnail is loading.";
            thumbnailPlaceholder.Visible = true;

            var candidates = new List<string>();
            Uri thumbnailUri;
            if (Uri.TryCreate(url, UriKind.Absolute, out thumbnailUri) &&
                (thumbnailUri.Scheme == Uri.UriSchemeHttp || thumbnailUri.Scheme == Uri.UriSchemeHttps))
                candidates.Add(thumbnailUri.AbsoluteUri);
            var videoId = GetString(videoInfo, "id");
            if (!String.IsNullOrWhiteSpace(videoId))
            {
                var fallback = "https://i.ytimg.com/vi/" + Uri.EscapeDataString(videoId) + "/hqdefault.jpg";
                if (!candidates.Contains(fallback)) candidates.Add(fallback);
            }

            Exception lastError = null;
            foreach (var candidate in candidates)
            {
                try
                {
                    var image = await Task.Run(delegate
                    {
                        return DownloadThumbnail(candidate);
                    });
                    if (closing)
                    {
                        image.Dispose();
                        return;
                    }
                    videoThumbnail.Image = image;
                    videoThumbnail.Visible = true;
                    videoThumbnail.BringToFront();
                    videoThumbnail.Invalidate();
                    thumbnailPlaceholder.Visible = false;
                    return;
                }
                catch (WebException ex) { lastError = ex; }
                catch (IOException ex) { lastError = ex; }
                catch (ArgumentException ex) { lastError = ex; }
            }
            thumbnailPlaceholder.Text = "Thumbnail unavailable";
            thumbnailPlaceholder.AccessibleDescription = lastError == null
                ? "No valid thumbnail URL was supplied."
                : "Thumbnail could not be loaded: " + lastError.Message;
        }

        private static Image DownloadThumbnail(string url)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.Timeout = 10000;
            request.ReadWriteTimeout = 10000;
            request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0 Safari/537.36";
            using (var response = (HttpWebResponse)request.GetResponse())
            using (var responseStream = response.GetResponseStream())
            using (var buffer = new MemoryStream())
            {
                if (responseStream == null) throw new IOException("The thumbnail response was empty.");
                if (!response.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The thumbnail response was not an image.");
                responseStream.CopyTo(buffer);
                buffer.Position = 0;
                using (var downloaded = Image.FromStream(buffer))
                    return new Bitmap(downloaded);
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
                    setupProgress.Indeterminate = false;
                    setupProgress.Value = 0;
                }
                else
                {
                    setupMessage.Text = "Preparing the required tools. This is only needed once.";
                    setupDetail.Text = GetString(result, "message", "Checking setup...");
                    retrySetup.Visible = false;
                    if (percent.HasValue)
                    {
                        setupProgress.Indeterminate = false;
                        setupProgress.Value = Math.Max(0, Math.Min(100, percent.Value));
                    }
                    else
                    {
                        setupProgress.Indeterminate = true;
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
            analyzeButton.AccessibleName = "Cancel analysis";
            analyzeButton.Kind = ButtonKind.Danger;
            analyzeButton.Enabled = true;
            analysisStatus.Text = "Checking the link. Video checks stop after 20s; playlists after 60s. You can cancel.";
            analysisStatus.ForeColor = Theme.Accent;
            statusDot.IndicatorColor = Theme.Accent;
            analysisStatus.Visible = true;
            analysisStatusRow.Visible = true;
            analysisProgress.Visible = true;
            analysisProgress.Indeterminate = true;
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
                analysisStatus.ForeColor = Theme.Success;
                statusDot.IndicatorColor = Theme.Success;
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
                    statusDot.IndicatorColor = Theme.Warning;
                    analysisStatus.Visible = true;
                    analysisStatusRow.Visible = true;
                    SetError("");
                }
            }
            catch (Exception ex)
            {
                if (!closing)
                {
                    analysisStatus.Text = "Couldn't analyze the link. Check the message below and try again.";
                    analysisStatus.ForeColor = Theme.Danger;
                    statusDot.IndicatorColor = Theme.Danger;
                    analysisStatus.Visible = true;
                    analysisStatusRow.Visible = true;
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
                    analyzeButton.AccessibleName = "Analyze link";
                    analyzeButton.Kind = ButtonKind.Primary;
                    UpdateAnalyzeButton();
                    analysisProgress.Visible = false;
                    analysisProgress.Indeterminate = false;
                }
            }
        }

        private void SelectMode(string mode)
        {
            currentMode = mode;
            combinedTab.Selected = mode == "combined";
            videoTab.Selected = mode == "video";
            audioTab.Selected = mode == "audio";
            PopulateFormats();
        }

        private void PopulateFormats()
        {
            formats.Items.Clear();
            FitFormatColumns();
            downloadButton.Enabled = false;
            if (videoInfo == null) return;
            var all = AsDictionary(GetValue(videoInfo, "formats"));
            var rows = AsList(GetValue(all, currentMode));
            foreach (var raw in rows)
            {
                var row = AsDictionary(raw);
                if (row == null) continue;
                var item = new ListViewItem(GetString(row, "title", "Format"), 0);
                item.SubItems.Add(GetFormatDetails(row));
                item.SubItems.Add(GetString(row, "ext", "").ToUpperInvariant());
                var size = GetNullableLong(row, "size");
                item.SubItems.Add(size.HasValue ? (GetBool(row, "approx") ? "~" : "") + FormatBytes(size.Value) : "Size unknown");
                item.Tag = row;
                formats.Items.Add(item);
            }
            FitFormatColumns();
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
            downloadButton.Enabled = true;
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
                        if (!Object.ReferenceEquals(old, emptyJobsState)) old.Dispose();
                    }
                    foreach (var item in jobs)
                    {
                        var job = AsDictionary(item);
                        if (job != null) jobsPanel.Controls.Add(CreateJobCard(job));
                    }
                    if (jobs.Count == 0)
                    {
                        emptyJobsState.Width = JobsContentWidth();
                        jobsPanel.Controls.Add(emptyJobsState);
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
            var card = MakeCard(0);
            card.AutoSize = false;
            card.Width = jobsPanel.ClientSize.Width > 0 ? JobsContentWidth() : page.Width;
            card.Margin = new Padding(0, 0, 0, Theme.Space8);
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = Color.Transparent
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var title = MakeLabel(GetString(job, "title", "Download"), Theme.BodyFont, true, Cream);
            title.Dock = DockStyle.Top;
            title.AutoEllipsis = true;
            title.Margin = new Padding(0, 0, 0, Theme.Space4);
            layout.Controls.Add(title, 0, layout.RowCount - 1);
            layout.RowCount++;
            var detail = MakeLabel(GetJobDetail(job), Theme.CaptionFont, false, Muted);
            detail.Dock = DockStyle.Top;
            detail.AutoEllipsis = true;
            detail.Margin = new Padding(0, 0, 0, Theme.Space8);
            layout.Controls.Add(detail, 0, layout.RowCount - 1);
            layout.RowCount++;
            var active = status == "starting" || status == "downloading" || status == "merging";
            if (active || status == "done")
            {
                var progress = new ModernProgressBar { Dock = DockStyle.Top, Height = Theme.ProgressHeight, Maximum = 100 };
                progress.Value = status == "done" ? 100 :
                    status == "starting" ? 0 : Math.Max(0, Math.Min(100, (int)GetNumber(job, "percent")));
                progress.Margin = new Padding(0, 0, 0, Theme.Space8);
                layout.Controls.Add(progress, 0, layout.RowCount - 1);
                layout.RowCount++;
                var stats = MakeLabel(status == "done" ? "Download complete · 100%" : GetJobProgress(job), Theme.CaptionFont, false, Muted);
                stats.Dock = DockStyle.Top;
                stats.Margin = new Padding(0, 0, 0, Theme.Space8);
                layout.Controls.Add(stats, 0, layout.RowCount - 1);
                layout.RowCount++;
            }
            else if (status == "done")
            {
                detail.Text = GetString(job, "path");
                detail.AutoEllipsis = false;
            }
            else if (status == "error")
            {
                detail.Text = "Download failed. " + GetString(job, "error");
                detail.ForeColor = Theme.Danger;
                detail.AutoEllipsis = true;
                var details = MakeButton("View details", false);
                details.Size = new Size(Theme.DetailButtonWidth, Theme.ControlHeight);
                details.Click += delegate
                {
                    var lines = AsList(GetValue(job, "log"));
                    MessageBox.Show(this, lines.Count == 0 ? GetString(job, "error") : String.Join(Environment.NewLine, lines.ToArray()), "Download details", MessageBoxButtons.OK, MessageBoxIcon.Information);
                };
                layout.Controls.Add(details, 0, layout.RowCount - 1);
                layout.RowCount++;
            }
            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Margin = new Padding(0, Theme.Space8, 0, 0),
                Padding = Padding.Empty
            };
            if (active || status == "queued") AddJobAction(actions, "Cancel", "cancel", job);
            if (status == "error" || status == "cancelled") AddJobAction(actions, "Retry", "retry", job);
            if (status == "done")
            {
                AddJobAction(actions, "Open file", "open", job);
                AddJobAction(actions, "Open folder", "reveal", job);
            }
            if (!active && status != "queued") AddJobAction(actions, "Remove", "remove", job);
            layout.Controls.Add(actions, 0, layout.RowCount - 1);
            card.Controls.Add(layout);
            ResizeJobCard(card, card.Width);
            return card;
        }

        private static void ResizeJobCard(Control control, int width)
        {
            var card = control as RoundedPanel;
            if (card == null) return;
            card.Width = Math.Max(1, width);
            if (card.Controls.Count == 0) return;
            var layout = card.Controls[0] as TableLayoutPanel;
            if (layout == null) return;
            var contentWidth = Math.Max(1, card.ClientSize.Width);
            layout.MinimumSize = new Size(contentWidth, layout.MinimumSize.Height);
            layout.MaximumSize = new Size(contentWidth, 0);
            layout.Width = contentWidth;
            layout.PerformLayout();
            var preferredSize = layout.GetPreferredSize(new Size(contentWidth, 0));
            card.Height = Math.Max(Theme.ControlHeight, preferredSize.Height + card.Padding.Vertical);
        }

        private void AddJobAction(FlowLayoutPanel panel, string title, string action, Dictionary<string, object> job)
        {
            var glyph = action == "cancel" ? "×" : action == "retry" ? "↻" :
                action == "open" ? "↗" : action == "reveal" ? "▣" : "−";
            var width = action == "reveal" ? 120 : action == "open" ? 112 :
                action == "remove" ? 100 : action == "cancel" ? 96 : 88;
            var button = MakeButton(glyph + "  " + title, false);
            button.Size = new Size(width, Theme.JobActionHeight);
            button.AccessibleName = title;
            button.AccessibleDescription = title;
            jobActionToolTip.SetToolTip(button, title);
            button.Margin = new Padding(0, 0, Theme.Space8, 0);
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

        private void BrowseForFolder(ModernTextBox target)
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
            Theme.SetLight(light);
            var background = light ? Theme.LightBackground : Theme.Background;
            var surface = light ? Theme.LightSurface : Theme.Surface;
            var field = light ? Theme.LightField : Theme.Field;
            var foreground = light ? Theme.LightText : Theme.Text;
            var muted = light ? Theme.LightMuted : Theme.Muted;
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
                var modernTextBox = control as ModernTextBox;
                if (modernTextBox != null)
                {
                    modernTextBox.RefreshTheme();
                    continue;
                }
                var modernComboBox = control as ModernComboBox;
                if (modernComboBox != null)
                {
                    modernComboBox.RefreshTheme();
                    continue;
                }
                var role = control.Tag as string;
                if (role == "background") control.BackColor = background;
                else if (role == "card") control.BackColor = surface;
                else if (role == "field") { control.BackColor = field; control.ForeColor = foreground; }
                else if (role == "checkbox") { control.BackColor = surface; control.ForeColor = foreground; }
                else if (role == "primary") { control.BackColor = Blue; control.ForeColor = Cream; }
                else if (role == "secondary") { control.BackColor = light ? Theme.LightSurface : Theme.SurfaceElevated; control.ForeColor = foreground; }
                else if (role == "muted") { control.BackColor = Color.Transparent; control.ForeColor = muted; }
                else if (role == "accent") { control.BackColor = Color.Transparent; control.ForeColor = light ? Blue : Accent; }
                else if (role == "error") { control.BackColor = Color.Transparent; control.ForeColor = light ? Theme.LightError : Theme.Error; }
                else if (role == "text") { control.BackColor = Color.Transparent; control.ForeColor = foreground; }
                else { control.BackColor = background; control.ForeColor = foreground; }
                var card = control as RoundedPanel;
                if (card != null)
                    card.BorderColor = light ? Theme.LightBorder : Theme.Border;
                var button = control as Button;
                if (button != null)
                    button.FlatAppearance.BorderColor = role == "primary"
                        ? (light ? Theme.Primary : Theme.PrimaryHover)
                        : (light ? Theme.LightBorder : Theme.Border);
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
            private readonly ModernSpinner toolSpinner;
            private readonly Panel content;
            private readonly TableLayoutPanel grid;
            private TableLayoutPanel sectionGrid;

            public SettingsForm(MainForm main, Dictionary<string, object> current)
            {
                owner = main;
                initial = current;
                Text = "YT Downloader — Settings";
                Icon = main.Icon;
                AutoScaleMode = AutoScaleMode.Dpi;
                DoubleBuffered = true;
                StartPosition = FormStartPosition.CenterParent;
                FormBorderStyle = FormBorderStyle.Sizable;
                MinimumSize = new Size(Theme.SettingsMinimumWidth, Theme.SettingsMinimumHeight);
                ClientSize = new Size(Theme.SettingsWindowWidth, Theme.SettingsWindowHeight);
                EnableDarkTitleBar(this);
                BackColor = Ink;
                ForeColor = Cream;
                Font = Theme.CreateFont(Theme.BodyFont, FontStyle.Regular);
                content = new Panel
                {
                    Dock = DockStyle.Fill,
                    AutoScroll = true,
                    Padding = new Padding(Theme.SettingsPadding),
                    BackColor = Ink,
                    Tag = "background"
                };
                grid = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = true,
                    ColumnCount = 1,
                    BackColor = Ink,
                    Tag = "background",
                    Margin = Padding.Empty,
                    Padding = new Padding(0, 0, 0, Theme.Space24)
                };
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                AddSection(grid, "Appearance");
                AddCombo(sectionGrid, "Theme", "theme", new[] { "system", "light", "dark" });
                AddSection(grid, "Download");
                AddText(sectionGrid, "Default folder", "outdir");
                AddCombo(sectionGrid, "Default mode", "mode", new[] { "combined", "video", "audio" });
                AddCombo(sectionGrid, "Default quality", "quality", new[] { "highest", "2160", "1440", "1080", "720", "480", "360" });
                AddText(sectionGrid, "Filename template", "template");
                AddCombo(sectionGrid, "Merged container", "container", new[] { "auto", "mkv" });
                AddCombo(sectionGrid, "Audio-only output", "audio_convert", new[] { "none", "mp3" });
                AddCheck(sectionGrid, "Prefix playlist filenames with order", "playlist_numbering");
                AddSection(grid, "Performance");
                AddCombo(sectionGrid, "Simultaneous downloads", "max_concurrent", new[] { "1", "2", "3", "4" });
                AddText(sectionGrid, "Temporary folder (optional)", "temp_dir");
                AddSection(grid, "Advanced");
                status = new Label
                {
                    Text = "Loading tool versions...",
                    AutoSize = true,
                    ForeColor = Theme.TextMuted,
                    BackColor = Color.Transparent,
                    Margin = new Padding(0, Theme.Space8, 0, Theme.Space8),
                    Tag = "muted"
                };
                toolSpinner = new ModernSpinner { Visible = true, Margin = new Padding(0, Theme.Space8, Theme.Space8, 0) };
                var toolStatus = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty, BackColor = Color.Transparent };
                toolStatus.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                toolStatus.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                toolStatus.Controls.Add(toolSpinner, 0, 0);
                toolStatus.Controls.Add(status, 1, 0);
                AddRow(sectionGrid, "Installed tools", toolStatus, null, null, Theme.ToolStatusRowHeight);
                var actions = new FlowLayoutPanel
                {
                    AutoSize = true,
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = true,
                    BackColor = Color.Transparent,
                    Margin = Padding.Empty,
                    Padding = Padding.Empty
                };
                AddAction(actions, "Update yt-dlp", UpdateTools);
                AddAction(actions, "Clear cache", ClearCache);
                AddAction(actions, "Open logs folder", OpenLogs);
                AddAction(actions, "Reset settings", ResetSettings);
                AddRow(sectionGrid, "", actions, null);
                content.Controls.Add(grid);
                grid.SizeChanged += delegate { content.AutoScrollMinSize = new Size(0, grid.Height); };
                content.Resize += delegate { ResizeSettingsGrid(); };
                ResizeSettingsGrid();
                Theme.EnableDarkScrollbars(content);

                var footer = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = Theme.SettingsFooterHeight,
                    BackColor = Theme.Surface,
                    Padding = new Padding(Theme.Space24, Theme.Space12, Theme.Space24, Theme.Space12)
                };
                footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = Theme.BorderWidth, BackColor = Theme.Border });
                var buttons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Right,
                    AutoSize = true,
                    FlowDirection = FlowDirection.RightToLeft,
                    WrapContents = false,
                    Padding = Padding.Empty,
                    Margin = Padding.Empty,
                    BackColor = Color.Transparent
                };
                var save = MakeButton("Save settings", true);
                save.Size = new Size(Theme.SaveButtonWidth, Theme.ControlHeight);
                save.Click += async delegate { await SaveSettings(); };
                var cancel = MakeButton("Cancel", false);
                cancel.Size = new Size(Theme.CancelButtonWidth, Theme.ControlHeight);
                cancel.Margin = new Padding(0, 0, Theme.Space8, 0);
                cancel.DialogResult = DialogResult.Cancel;
                buttons.Controls.Add(save);
                buttons.Controls.Add(cancel);
                Controls.Add(content);
                footer.Controls.Add(buttons);
                Controls.Add(footer);
                footer.BringToFront();
                AcceptButton = save;
                CancelButton = cancel;
                Shown += LoadToolStatus;
                Shown += delegate
                {
                    content.AutoScrollPosition = Point.Empty;
                    ResizeSettingsGrid();
                    owner.ApplyTheme(this);
                };
            }

            private void ResizeSettingsGrid()
            {
                var width = Math.Max(1, content.ClientSize.Width - content.Padding.Horizontal);
                grid.MaximumSize = new Size(width, 0);
                grid.MinimumSize = new Size(width, grid.MinimumSize.Height);
                grid.Width = width;
                foreach (Control control in grid.Controls)
                {
                    control.MaximumSize = new Size(width, 0);
                    control.MinimumSize = new Size(width, control.MinimumSize.Height);
                    control.Width = width;
                    var card = control as RoundedPanel;
                    if (card == null || card.Controls.Count == 0) continue;
                    var section = card.Controls[0] as TableLayoutPanel;
                    if (section == null) continue;
                    var sectionWidth = Math.Max(1, width - card.Padding.Horizontal);
                    section.MaximumSize = new Size(sectionWidth, 0);
                    section.MinimumSize = new Size(sectionWidth, section.MinimumSize.Height);
                    section.Width = sectionWidth;
                }
                grid.PerformLayout();
                content.PerformLayout();
            }

            private void AddSection(TableLayoutPanel grid, string title)
            {
                var card = new RoundedPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    BackColor = Theme.Surface,
                    BorderColor = Theme.Border,
                    Padding = new Padding(Theme.CardPadding),
                    Margin = new Padding(0, 0, 0, Theme.Space24),
                    Tag = "card"
                };
                sectionGrid = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = true,
                    ColumnCount = 2,
                    BackColor = Color.Transparent,
                    Margin = Padding.Empty,
                    Padding = Padding.Empty
                };
                sectionGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.SettingsLabelWidth));
                sectionGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                var label = new Label
                {
                    Text = title,
                    AutoSize = false,
                    Dock = DockStyle.Fill,
                    Font = Theme.CreateFont(Theme.SectionFont, FontStyle.Bold),
                    ForeColor = Theme.Accent,
                    BackColor = Color.Transparent,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Margin = Padding.Empty,
                    Tag = "accent"
                };
                sectionGrid.Controls.Add(label, 0, sectionGrid.RowCount);
                sectionGrid.SetColumnSpan(label, 2);
                sectionGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.SettingsSectionHeaderHeight));
                sectionGrid.RowCount++;
                var divider = new Panel { Height = Theme.BorderWidth, Dock = DockStyle.Fill, BackColor = Theme.Border, Margin = new Padding(0, 0, 0, Theme.Space8), Tag = "divider" };
                sectionGrid.Controls.Add(divider, 0, sectionGrid.RowCount);
                sectionGrid.SetColumnSpan(divider, 2);
                sectionGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.SettingsDividerRowHeight));
                sectionGrid.RowCount++;
                card.Controls.Add(sectionGrid);
                var row = grid.RowCount;
                grid.RowCount++;
                grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                grid.Controls.Add(card, 0, row);
            }

            private void AddRow(TableLayoutPanel grid, string title, Control field, string key,
                Control settingField = null, int rowHeight = 0)
            {
                var row = grid.RowCount;
                grid.RowCount++;
                var minimumHeight = rowHeight > 0 ? rowHeight : Theme.SettingsRowHeight;
                grid.RowStyles.Add(rowHeight > 0
                    ? new RowStyle(SizeType.Absolute, rowHeight)
                    : new RowStyle(SizeType.AutoSize));
                var label = new Label
                {
                    Text = title,
                    AutoSize = false,
                    Dock = DockStyle.Fill,
                    ForeColor = Theme.TextMuted,
                    BackColor = Color.Transparent,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Margin = new Padding(0, Theme.Space4, Theme.Space16, Theme.Space4),
                    MinimumSize = new Size(0, Math.Max(0, minimumHeight - Theme.Space8)),
                    Tag = "muted"
                };
                grid.Controls.Add(label, 0, row);
                field.Dock = DockStyle.Fill;
                field.Margin = new Padding(0, Theme.Space4, 0, Theme.Space4);
                field.MinimumSize = new Size(field.MinimumSize.Width,
                    Math.Max(field.MinimumSize.Height, minimumHeight - Theme.Space8));
                var accessibleField = settingField ?? field;
                if (!String.IsNullOrEmpty(title)) accessibleField.AccessibleName = title;
                grid.Controls.Add(field, 1, row);
                if (!String.IsNullOrEmpty(key)) fields[key] = settingField ?? field;
            }

            private void AddText(TableLayoutPanel grid, string title, string key)
            {
                var box = MakeTextBox();
                box.Text = GetString(initial, key);
                if (key == "outdir" || key == "temp_dir")
                {
                    box.Dock = DockStyle.Fill;
                    box.Margin = Padding.Empty;
                    var row = new TableLayoutPanel
                    {
                        Dock = DockStyle.Fill,
                        Height = Theme.ControlHeight,
                        MinimumSize = new Size(0, Theme.ControlHeight),
                        MaximumSize = new Size(0, Theme.ControlHeight),
                        ColumnCount = 3,
                        RowCount = 1,
                        Margin = Padding.Empty,
                        BackColor = Color.Transparent
                    };
                    row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                    row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.Space12));
                    row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.BrowseButtonWidth));
                    row.Controls.Add(box, 0, 0);
                    row.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent }, 1, 0);
                    var browse = MakeButton("Browse", false);
                    browse.Dock = DockStyle.Fill;
                    browse.Margin = Padding.Empty;
                    browse.MinimumSize = new Size(Theme.BrowseButtonWidth, Theme.BrowseHeight);
                    browse.MaximumSize = new Size(Theme.BrowseButtonWidth, Theme.BrowseHeight);
                    browse.AccessibleName = key == "outdir" ? "Browse for default download folder" : "Browse for temporary folder";
                    browse.Click += delegate { owner.BrowseForFolder(box); };
                    row.Controls.Add(browse, 2, 0);
                    AddRow(grid, title, row, key, box, Theme.SettingsRowHeight);
                }
                else if (key == "template")
                {
                    var editor = new TableLayoutPanel
                    {
                        Dock = DockStyle.Fill,
                        AutoSize = true,
                        ColumnCount = 3,
                        RowCount = 3,
                        Margin = Padding.Empty,
                        Padding = Padding.Empty,
                        BackColor = Color.Transparent,
                        MinimumSize = new Size(0, Theme.TemplateRowHeight)
                    };
                    editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                    editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.Space12));
                    editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.TemplatePresetWidth));
                    editor.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.CaptionFont + Theme.Space8));
                    editor.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.ControlHeight));
                    editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    var presetLabel = new Label
                    {
                        Text = "Template preset",
                        AutoSize = false,
                        Dock = DockStyle.Fill,
                        Font = Theme.CreateFont(Theme.CaptionFont, FontStyle.Regular),
                        ForeColor = Theme.TextMuted,
                        BackColor = Color.Transparent,
                        TextAlign = ContentAlignment.MiddleLeft,
                        Margin = Padding.Empty,
                        Tag = "muted"
                    };
                    var presets = new ModernComboBox
                    {
                        Dock = DockStyle.Fill,
                        Margin = Padding.Empty,
                        AccessibleName = "Filename template preset"
                    };
                    presets.Items.AddRange(new object[] { "Title [id]", "Channel - Title", "Custom" });
                    presets.SelectedIndexChanged += delegate
                    {
                        if (presets.SelectedIndex == 0) box.Text = "%(title)s [%(id)s].%(ext)s";
                        else if (presets.SelectedIndex == 1) box.Text = "%(uploader)s - %(title)s.%(ext)s";
                    };
                    presets.SelectedIndex = GetString(initial, key) == "%(title)s [%(id)s].%(ext)s" ? 0
                        : GetString(initial, key) == "%(uploader)s - %(title)s.%(ext)s" ? 1 : 2;
                    var preview = new Label
                    {
                        Text = "Example: " + ResolveTemplatePreview(box.Text),
                        AutoSize = false,
                        Dock = DockStyle.Fill,
                        ForeColor = Theme.TextMuted,
                        BackColor = Color.Transparent,
                        Margin = new Padding(0, Theme.Space4, 0, 0),
                        Font = Theme.CreateFont(Theme.CaptionFont, FontStyle.Regular),
                        TextAlign = ContentAlignment.MiddleLeft,
                        Tag = "muted"
                    };
                    box.TextChanged += delegate { preview.Text = "Example: " + ResolveTemplatePreview(box.Text); };
                    box.Dock = DockStyle.Fill;
                    box.Margin = Padding.Empty;
                    editor.Controls.Add(presetLabel, 2, 0);
                    editor.Controls.Add(box, 0, 1);
                    editor.Controls.Add(presets, 2, 1);
                    editor.Controls.Add(preview, 0, 2);
                    editor.SetColumnSpan(preview, 3);
                    AddRow(grid, title, editor, key, box, Theme.TemplateSettingsRowHeight);
                }
                else AddRow(grid, title, box, key);
            }

            private static string ResolveTemplatePreview(string template)
            {
                if (String.IsNullOrWhiteSpace(template)) return "A Sample Video [dQw4w9WgXcQ].mp4";
                return template.Replace("%(title)s", "A Sample Video")
                    .Replace("%(id)s", "dQw4w9WgXcQ")
                    .Replace("%(uploader)s", "Example Channel")
                    .Replace("%(channel)s", "Example Channel")
                    .Replace("%(ext)s", "mp4")
                    .Replace("%(height)s", "1080")
                    .Replace("%(resolution)s", "1920x1080");
            }

            private void AddCombo(TableLayoutPanel grid, string title, string key, string[] options)
            {
                var combo = new ModernComboBox { Dock = DockStyle.Fill };
                combo.Items.AddRange(options);
                combo.SelectedItem = GetString(initial, key, options[0]);
                if (combo.SelectedIndex < 0) combo.SelectedIndex = 0;
                AddRow(grid, title, combo, key);
            }

            private void AddCheck(TableLayoutPanel grid, string title, string key)
            {
                var check = new ModernCheckBox
                {
                    Text = title,
                    Checked = GetBool(initial, key),
                    Dock = DockStyle.Fill,
                    AccessibleName = title
                };
                AddRow(grid, "", check, key);
            }

            private void AddAction(FlowLayoutPanel panel, string title, Action action)
            {
                var button = MakeButton(title, false);
                button.Size = new Size(Theme.ToolActionButtonWidth, Theme.ControlHeight);
                button.Margin = new Padding(0, 0, Theme.Space8, 0);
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
                toolSpinner.Visible = true;
                try
                {
                    var result = await Task.Run(delegate { return owner.Call("status", null); });
                    var tools = AsDictionary(GetValue(result, "tools"));
                    toolSpinner.Visible = false;
                    status.ForeColor = Theme.TextMuted;
                    status.Text = "yt-dlp: " + GetString(tools, "yt-dlp", "missing") +
                        "\r\nFFmpeg: " + GetString(tools, "ffmpeg", "missing") +
                        "\r\nDeno: " + GetString(tools, "deno", "missing") +
                        "\r\nData and logs: " + GetString(result, "data_dir");
                }
                catch (Exception ex)
                {
                    toolSpinner.Visible = false;
                    status.ForeColor = Theme.Danger;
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
                    var combo = pair.Value as ModernComboBox;
                    var box = pair.Value as ModernTextBox;
                    var check = pair.Value as ModernCheckBox;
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
        private readonly ImageList rowHeightImages = new ImageList();
        private int hotRow = -1;

        public ThemedListView()
        {
            OwnerDraw = true;
            DoubleBuffered = true;
            BackColor = Theme.SurfaceInput;
            ForeColor = Theme.Text;
            Font = Theme.CreateFont(Theme.BodyFont, FontStyle.Regular);
            rowHeightImages.ImageSize = new Size(Theme.RowImageWidth, Theme.QualityRowHeight);
            rowHeightImages.ColorDepth = ColorDepth.Depth32Bit;
            rowHeightImages.Images.Add(new Bitmap(Theme.RowImageWidth, Theme.QualityRowHeight));
            SmallImageList = rowHeightImages;
            DrawColumnHeader += DrawHeader;
            DrawItem += DrawRow;
            DrawSubItem += DrawSubItemHandler;
            MouseMove += ShowTruncatedTextTooltip;
            MouseLeave += delegate
            {
                if (hotRow >= 0 && hotRow < Items.Count) Invalidate(GetItemRect(hotRow));
                hotRow = -1;
                tooltip.SetToolTip(this, "");
            };
            Theme.EnableDarkScrollbars(this);
        }

        private void DrawHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (var brush = new SolidBrush(Theme.Surface))
                e.Graphics.FillRectangle(brush, e.Bounds);
            using (var pen = new Pen(Theme.Border))
                e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            TextRenderer.DrawText(e.Graphics, e.Header.Text,
                Theme.CreateFont(Theme.CaptionFont, FontStyle.Bold),
                Rectangle.Inflate(e.Bounds,
                    e.Header.Text == "Container" || e.Header.Text == "Size" ? -Theme.Space4 : -Theme.Space12,
                    0), Theme.TextMuted,
                TextFormatFlags.VerticalCenter |
                (e.Header.Text == "Size" ? TextFormatFlags.Right : TextFormatFlags.Left) |
                TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        private void DrawRow(object sender, DrawListViewItemEventArgs e)
        {
            using (var brush = new SolidBrush(Theme.SurfaceInput))
                e.Graphics.FillRectangle(brush, e.Bounds);
            var pointer = PointToClient(Cursor.Position);
            var hovered = e.Bounds.Contains(pointer);
            if (e.Item.Selected)
            {
                using (var brush = new SolidBrush(Theme.SelectedRowTint))
                    e.Graphics.FillRectangle(brush, e.Bounds);
            }
            else if (hovered)
            {
                using (var brush = new SolidBrush(Theme.SurfaceHover))
                    e.Graphics.FillRectangle(brush, e.Bounds);
            }
            if (e.Item.Selected)
            {
                using (var brush = new SolidBrush(Theme.Accent))
                    e.Graphics.FillRectangle(brush, e.Bounds.Left, e.Bounds.Top + Theme.Space4,
                        Theme.SelectedBarWidth, e.Bounds.Height - Theme.Space8);
            }
            using (var pen = new Pen(Theme.Border))
                e.Graphics.DrawLine(pen, e.Bounds.Left + Theme.Space8, e.Bounds.Bottom - 1,
                    e.Bounds.Right, e.Bounds.Bottom - 1);
        }

        private void DrawSubItemHandler(object sender, DrawListViewSubItemEventArgs e)
        {
            var horizontalPadding = e.ColumnIndex == 1 ? Theme.Space12 : Theme.Space4;
            var bounds = Rectangle.Inflate(e.Bounds, -horizontalPadding, 0);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
            if (e.ColumnIndex == 3)
            {
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Font, bounds,
                    Theme.Text, flags | TextFormatFlags.Right);
                return;
            }
            if (e.ColumnIndex != 1)
            {
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Font, bounds,
                    Theme.Text, flags | TextFormatFlags.Left);
                return;
            }
            var row = e.Item.Tag as Dictionary<string, object>;
            var detail = ReadString(row, "detail");
            var codec = CodecLabel(detail);
            var hint = ReadString(row, "hint");
            var x = bounds.Left;
            if (!String.IsNullOrEmpty(codec))
            {
                var chipWidth = TextRenderer.MeasureText(codec,
                    Theme.CreateFont(Theme.CaptionFont, FontStyle.Bold)).Width + Theme.Space12;
                DrawChip(e.Graphics, codec, new Rectangle(x, bounds.Top + Theme.Space8,
                    chipWidth, Theme.ChipHeight), Theme.SurfaceHover, Theme.Text);
                x += chipWidth + Theme.Space8;
            }
            var right = bounds.Right;
            if (!String.IsNullOrEmpty(hint))
            {
                var hintWidth = TextRenderer.MeasureText(hint,
                    Theme.CreateFont(Theme.CaptionFont, FontStyle.Regular)).Width + Theme.Space12;
                var hintLeft = Math.Max(x, bounds.Right - hintWidth);
                DrawChip(e.Graphics, hint, new Rectangle(hintLeft, bounds.Top + Theme.Space8,
                    bounds.Right - hintLeft, Theme.ChipHeight), Theme.WarningChip, Theme.Warning);
                right = hintLeft - Theme.Space8;
            }
            var description = e.SubItem.Text;
            if (!String.IsNullOrEmpty(codec)) description = description.Replace(codec, "").Trim(' ', ',', '·');
            TextRenderer.DrawText(e.Graphics, description, Font,
                new Rectangle(x, bounds.Top, Math.Max(1, right - x), bounds.Height),
                Theme.Text, flags | TextFormatFlags.Left);
        }

        private void ShowTruncatedTextTooltip(object sender, MouseEventArgs e)
        {
            var info = HitTest(e.Location);
            var nextHotRow = info.Item == null ? -1 : info.Item.Index;
            if (hotRow != nextHotRow)
            {
                if (hotRow >= 0 && hotRow < Items.Count) Invalidate(GetItemRect(hotRow));
                if (nextHotRow >= 0) Invalidate(GetItemRect(nextHotRow));
                hotRow = nextHotRow;
            }
            if (info.Item == null || info.SubItem == null)
            {
                tooltip.SetToolTip(this, "");
                return;
            }
            var text = info.SubItem.Text;
            var row = info.Item.Tag as Dictionary<string, object>;
            if (row != null && !String.IsNullOrEmpty(ReadString(row, "hint")))
                text += " — " + ReadString(row, "hint");
            tooltip.SetToolTip(this, text);
        }

        private static string ReadString(Dictionary<string, object> values, string key)
        {
            object value;
            return values != null && values.TryGetValue(key, out value) && value != null
                ? Convert.ToString(value)
                : "";
        }

        private static string CodecLabel(string detail)
        {
            var normalized = (detail ?? "").ToUpperInvariant();
            if (normalized.Contains("H.264") || normalized.Contains("AVC")) return "H.264";
            if (normalized.Contains("VP9")) return "VP9";
            if (normalized.Contains("AV1")) return "AV1";
            return "";
        }

        private static void DrawChip(Graphics graphics, string text, Rectangle bounds, Color background, Color foreground)
        {
            using (var path = RoundedPanel.CreatePath(bounds, Theme.ChipRadius))
            using (var brush = new SolidBrush(background))
                graphics.FillPath(brush, path);
            TextRenderer.DrawText(graphics, text,
                Theme.CreateFont(Theme.CaptionFont, FontStyle.Regular),
                bounds, foreground, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }

}
