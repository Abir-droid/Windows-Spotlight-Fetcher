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

        private void InitializeUi()
        {
            var verAttr = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            string versionSuffix = verAttr != null && !string.IsNullOrWhiteSpace(verAttr.InformationalVersion)
                ? " v" + verAttr.InformationalVersion
                : string.Empty;

            Text = "Windows Spotlight Fetcher" + versionSuffix;
            Font = new Font("Segoe UI", 9.5f);
            ClientSize = new Size(650, 520);
            MinimumSize = new Size(600, 480);
            StartPosition = FormStartPosition.CenterScreen;

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                // Ignore if icon cannot be extracted.
            }

            // Save location group
            var grpFolder = new GroupBox
            {
                Text = "Save Location",
                Location = new Point(14, 12),
                Size = new Size(622, 68),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _txtFolder = new TextBox
            {
                Location = new Point(14, 28),
                Size = new Size(500, 25),
                ReadOnly = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _btnBrowse = new Button
            {
                Text = "Browse...",
                Location = new Point(522, 26),
                Size = new Size(86, 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnBrowse.Click += delegate { ChooseFolder(true); };

            grpFolder.Controls.Add(_txtFolder);
            grpFolder.Controls.Add(_btnBrowse);

            // Sources group
            var grpSources = new GroupBox
            {
                Text = "Spotlight Sources (originals are never modified)",
                Location = new Point(14, 88),
                Size = new Size(622, 82),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _chkLockScreen = new CheckBox
            {
                Text = "Lock Screen Spotlight (ContentDeliveryManager\\LocalState\\Assets)",
                Location = new Point(14, 24),
                AutoSize = true
            };
            _chkLockScreen.CheckedChanged += delegate { SaveSourceToggles(); };

            _chkDesktopIris = new CheckBox
            {
                Text = "Windows 11 Desktop Spotlight (MicrosoftWindows.Client.CBS\\IrisService)",
                Location = new Point(14, 50),
                AutoSize = true
            };
            _chkDesktopIris.CheckedChanged += delegate { SaveSourceToggles(); };

            grpSources.Controls.Add(_chkLockScreen);
            grpSources.Controls.Add(_chkDesktopIris);

            // Schedule group
            var grpSchedule = new GroupBox
            {
                Text = "Automatic Daily Fetch Schedule",
                Location = new Point(14, 178),
                Size = new Size(622, 88),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            _chkSchedule = new CheckBox
            {
                Text = "Run automatically every day at:",
                Location = new Point(14, 28),
                AutoSize = true
            };

            _timePicker = new DateTimePicker
            {
                Format = DateTimePickerFormat.Time,
                ShowUpDown = true,
                Location = new Point(236, 24),
                Size = new Size(115, 25)
            };

            _btnSaveSchedule = new Button
            {
                Text = "Apply Schedule",
                Location = new Point(365, 22),
                Size = new Size(118, 28)
            };
            _btnSaveSchedule.Click += delegate { ApplySchedule(); };

            _lblScheduleStatus = new Label
            {
                Location = new Point(14, 58),
                Size = new Size(590, 20),
                ForeColor = Color.DimGray,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            grpSchedule.Controls.Add(_chkSchedule);
            grpSchedule.Controls.Add(_timePicker);
            grpSchedule.Controls.Add(_btnSaveSchedule);
            grpSchedule.Controls.Add(_lblScheduleStatus);

            // Action bar
            _btnFetchNow = new Button
            {
                Text = "Fetch New Horizontal Images Now",
                Location = new Point(14, 276),
                Size = new Size(245, 34),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            _btnFetchNow.Click += delegate { RunFetchAsync(); };

            _btnOpenFolder = new Button
            {
                Text = "Open Save Folder",
                Location = new Point(270, 276),
                Size = new Size(140, 34)
            };
            _btnOpenFolder.Click += delegate { OpenSaveFolder(); };

            var lblFilterNote = new Label
            {
                Text = "Filter: Landscape only (width > height, >= 1280x720) | Skips existing/duplicate files",
                Location = new Point(14, 316),
                Size = new Size(622, 20),
                ForeColor = Color.DimGray,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            // Log output
            _txtLog = new TextBox
            {
                Location = new Point(14, 340),
                Size = new Size(622, 166),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.White,
                Font = new Font("Consolas", 9f),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };

            Controls.Add(grpFolder);
            Controls.Add(grpSources);
            Controls.Add(grpSchedule);
            Controls.Add(_btnFetchNow);
            Controls.Add(_btnOpenFolder);
            Controls.Add(lblFilterNote);
            Controls.Add(_txtLog);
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
