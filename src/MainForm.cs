using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SpotlightFetcher
{
    public sealed class MainForm : Form
    {
        private AppConfig _config;
        private bool _isFetching;
        private bool _suppressEvents;

        private TextBox _txtFolder;
        private Button _btnBrowse;
        private CheckBox _chkLockScreen;
        private CheckBox _chkDesktopIris;
        private CheckBox _chkSchedule;
        private DateTimePicker _timePicker;
        private Button _btnSaveSchedule;
        private Label _lblScheduleStatus;
        private Button _btnFetchNow;
        private Button _btnOpenFolder;
        private TextBox _txtLog;

        public MainForm()
        {
            _config = ConfigStore.Load();
            InitializeUi();
            LoadConfigToUi();
            Shown += OnFormShown;
        }

        private static int S(int px, float scale)
        {
            return (int)Math.Round(px * scale);
        }

        private void InitializeUi()
        {
            float scale = 1.0f;
            using (Graphics g = CreateGraphics())
            {
                scale = g.DpiX / 96f;
            }

            var verAttr = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            string versionSuffix = verAttr != null && !string.IsNullOrWhiteSpace(verAttr.InformationalVersion)
                ? " v" + verAttr.InformationalVersion
                : string.Empty;

            Text = "Windows Spotlight Fetcher" + versionSuffix;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Color.FromArgb(248, 249, 251);
            ClientSize = new Size(S(720, scale), S(560, scale));
            MinimumSize = new Size(S(640, scale), S(500, scale));
            StartPosition = FormStartPosition.CenterScreen;

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                // Ignore if icon cannot be extracted.
            }

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(S(14, scale)),
                ColumnCount = 1,
                RowCount = 6
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // Save location group
            var grpFolder = new GroupBox
            {
                Text = "Save Location",
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 10),
                Margin = new Padding(0, 0, 0, 8)
            };

            var folderGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1
            };
            folderGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            folderGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _txtFolder = new TextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.White,
                Margin = new Padding(0, 4, 8, 0)
            };

            _btnBrowse = new Button
            {
                Text = "Browse...",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(12, 3, 12, 3),
                Margin = new Padding(0, 2, 0, 0)
            };
            _btnBrowse.Click += delegate { ChooseFolder(true); };

            folderGrid.Controls.Add(_txtFolder, 0, 0);
            folderGrid.Controls.Add(_btnBrowse, 1, 0);
            grpFolder.Controls.Add(folderGrid);

            // Sources group
            var grpSources = new GroupBox
            {
                Text = "Spotlight Sources (originals are never modified)",
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 8)
            };

            var sourcesFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink
            };

            _chkLockScreen = new CheckBox
            {
                Text = "Lock Screen Spotlight (ContentDeliveryManager\\LocalState\\Assets)",
                AutoSize = true,
                Margin = new Padding(0, 2, 0, 4)
            };
            _chkLockScreen.CheckedChanged += delegate { SaveSourceToggles(); };

            _chkDesktopIris = new CheckBox
            {
                Text = "Windows 11 Desktop Spotlight (MicrosoftWindows.Client.CBS\\IrisService)",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 2)
            };
            _chkDesktopIris.CheckedChanged += delegate { SaveSourceToggles(); };

            sourcesFlow.Controls.Add(_chkLockScreen);
            sourcesFlow.Controls.Add(_chkDesktopIris);
            grpSources.Controls.Add(sourcesFlow);

            // Schedule group
            var grpSchedule = new GroupBox
            {
                Text = "Automatic Daily Fetch Schedule",
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 10)
            };

            var schedGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 2
            };
            schedGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            schedGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            schedGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var schedRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0)
            };

            _chkSchedule = new CheckBox
            {
                Text = "Run automatically every day at:",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 6, 8, 2)
            };

            _timePicker = new DateTimePicker
            {
                Format = DateTimePickerFormat.Time,
                ShowUpDown = true,
                Width = S(125, scale),
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, S(3, scale), S(10, scale), S(2, scale))
            };

            _btnSaveSchedule = new Button
            {
                Text = "Apply Schedule",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(12, 3, 12, 3),
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 1, 0, 2)
            };
            _btnSaveSchedule.Click += delegate { ApplySchedule(); };

            schedRow.Controls.Add(_chkSchedule);
            schedRow.Controls.Add(_timePicker);
            schedRow.Controls.Add(_btnSaveSchedule);

            _lblScheduleStatus = new Label
            {
                AutoSize = true,
                ForeColor = Color.DimGray,
                Margin = new Padding(2, 6, 0, 2)
            };

            schedGrid.Controls.Add(schedRow, 0, 0);
            schedGrid.Controls.Add(_lblScheduleStatus, 0, 1);
            grpSchedule.Controls.Add(schedGrid);

            // Action bar
            var actionFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, 0, 6)
            };

            _btnFetchNow = new Button
            {
                Text = "Fetch New Horizontal Images Now",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(14, 6, 14, 6),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                BackColor = Color.FromArgb(0, 103, 192),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0, 0, 10, 0)
            };
            _btnFetchNow.FlatAppearance.BorderSize = 0;
            _btnFetchNow.Click += delegate { RunFetchAsync(); };

            _btnOpenFolder = new Button
            {
                Text = "Open Save Folder",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(12, 6, 12, 6),
                Margin = new Padding(0)
            };
            _btnOpenFolder.Click += delegate { OpenSaveFolder(); };

            actionFlow.Controls.Add(_btnFetchNow);
            actionFlow.Controls.Add(_btnOpenFolder);

            var lblFilterNote = new Label
            {
                Text = "Filter: Landscape only (width > height, >= 1280x720) | Skips existing and duplicate files",
                AutoSize = true,
                ForeColor = Color.DimGray,
                Margin = new Padding(2, 0, 0, 6)
            };

            // Log output
            _txtLog = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.White,
                Font = new Font("Consolas", 9f),
                Margin = new Padding(0)
            };

            root.Controls.Add(grpFolder, 0, 0);
            root.Controls.Add(grpSources, 0, 1);
            root.Controls.Add(grpSchedule, 0, 2);
            root.Controls.Add(actionFlow, 0, 3);
            root.Controls.Add(lblFilterNote, 0, 4);
            root.Controls.Add(_txtLog, 0, 5);

            Controls.Add(root);
        }

        private void LoadConfigToUi()
        {
            _suppressEvents = true;
            try
            {
                _txtFolder.Text = _config.SaveFolder ?? string.Empty;
                _chkLockScreen.Checked = _config.IncludeLockScreenAssets;
                _chkDesktopIris.Checked = _config.IncludeDesktopIrisService;
                _chkSchedule.Checked = _config.ScheduleEnabled;
                _timePicker.Value = DateTime.Today.AddHours(_config.ScheduleHour).AddMinutes(_config.ScheduleMinute);
            }
            finally
            {
                _suppressEvents = false;
            }
            RefreshScheduleStatus();
            LoadRecentLogHistory();
        }

        private void OnFormShown(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_config.SaveFolder))
            {
                AppendUiLog("First launch: please choose a folder to save desktop Spotlight images.");
                ChooseFolder(true);
            }
        }

        private void ChooseFolder(bool fetchAfterSelect)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Select the folder where horizontal Windows Spotlight images (.jpg) will be saved:";
                dlg.ShowNewFolderButton = true;
                if (!string.IsNullOrWhiteSpace(_config.SaveFolder) && Directory.Exists(_config.SaveFolder))
                {
                    dlg.SelectedPath = _config.SaveFolder;
                }

                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                _config.SaveFolder = dlg.SelectedPath;
                _txtFolder.Text = _config.SaveFolder;
                ConfigStore.Save(_config);
                AppendUiLog("Save folder set to: " + _config.SaveFolder);

                if (fetchAfterSelect)
                {
                    RunFetchAsync();
                }
            }
        }

        private void SaveSourceToggles()
        {
            if (_suppressEvents)
            {
                return;
            }
            _config.IncludeLockScreenAssets = _chkLockScreen.Checked;
            _config.IncludeDesktopIrisService = _chkDesktopIris.Checked;
            ConfigStore.Save(_config);
        }

        private void ApplySchedule()
        {
            if (_chkSchedule.Checked && string.IsNullOrWhiteSpace(_config.SaveFolder))
            {
                MessageBox.Show(this, "Please select a Save Location first.", "Spotlight Fetcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _config.ScheduleEnabled = _chkSchedule.Checked;
            _config.ScheduleHour = _timePicker.Value.Hour;
            _config.ScheduleMinute = _timePicker.Value.Minute;
            ConfigStore.Save(_config);

            try
            {
                TaskSchedulerHelper.SetDailySchedule(
                    _config.ScheduleEnabled,
                    _config.ScheduleHour,
                    _config.ScheduleMinute,
                    Application.ExecutablePath
                );

                RefreshScheduleStatus();
                string msg = _config.ScheduleEnabled
                    ? string.Format("Daily auto-fetch scheduled for {0:00}:{1:00}.", _config.ScheduleHour, _config.ScheduleMinute)
                    : "Daily auto-fetch schedule disabled.";
                AppendUiLog(msg);
                ConfigStore.AppendLog(msg);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not update scheduled task:\n" + ex.Message, "Spotlight Fetcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RefreshScheduleStatus()
        {
            _lblScheduleStatus.Text = "Windows Task Status: " + TaskSchedulerHelper.GetStatusSummary();
        }

        private async void RunFetchAsync()
        {
            if (_isFetching)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(_config.SaveFolder))
            {
                ChooseFolder(true);
                return;
            }

            _isFetching = true;
            _btnFetchNow.Enabled = false;
            _btnBrowse.Enabled = false;
            AppendUiLog("Scanning Spotlight folders...");

            AppConfig snapshot = ConfigStore.Load();
            SyncResult result = await Task.Run(() => SpotlightSync.Run(snapshot));

            foreach (string detail in result.Details)
            {
                AppendUiLog("  " + detail);
            }

            string summary = result.SummaryLine();
            AppendUiLog(summary);
            ConfigStore.AppendLog("Manual run: " + summary);

            _btnFetchNow.Enabled = true;
            _btnBrowse.Enabled = true;
            _isFetching = false;
        }

        private void OpenSaveFolder()
        {
            if (string.IsNullOrWhiteSpace(_config.SaveFolder) || !Directory.Exists(_config.SaveFolder))
            {
                MessageBox.Show(this, "Save folder does not exist yet. Choose a location first.", "Spotlight Fetcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Process.Start("explorer.exe", _config.SaveFolder);
        }

        private void LoadRecentLogHistory()
        {
            try
            {
                if (!File.Exists(ConfigStore.LogPath))
                {
                    return;
                }

                string[] lines = File.ReadAllLines(ConfigStore.LogPath);
                int start = Math.Max(0, lines.Length - 25);
                for (int i = start; i < lines.Length; i++)
                {
                    _txtLog.AppendText(lines[i] + Environment.NewLine);
                }
            }
            catch
            {
                // Ignore log read errors.
            }
        }

        private void AppendUiLog(string text)
        {
            _txtLog.AppendText(string.Format("[{0:HH:mm:ss}] {1}{2}", DateTime.Now, text, Environment.NewLine));
        }
    }
}
