using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SpotlightFetcherSetup
{
    internal static class InstallerProgram
    {
        private const string AppName = "Windows Spotlight Fetcher";
        private const string ShortcutName = "Spotlight Fetcher.lnk";
        private const string UninstallRegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SpotlightFetcher";
        private const string ScheduledTaskName = "SpotlightFetcher_AutoSync";

        [STAThread]
        private static int Main(string[] args)
        {
            bool uninstall = HasArg(args, "--uninstall");
            bool silent = HasArg(args, "--silent");
            bool noShortcuts = HasArg(args, "--no-shortcuts");
            bool noLaunch = HasArg(args, "--no-launch");
            string customDir = GetArgValue(args, "--dir");

            if (uninstall)
            {
                return RunUninstall(silent, noShortcuts);
            }

            if (silent)
            {
                string targetDir = string.IsNullOrWhiteSpace(customDir) ? DefaultInstallDir() : customDir;
                try
                {
                    PerformInstall(targetDir, !noShortcuts, false, !noLaunch && !silent);
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("Install failed: " + ex.Message);
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm());
            return 0;
        }

        internal static string DefaultInstallDir()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Programs\SpotlightFetcher"
            );
        }

        internal static string GetAppVersion()
        {
            var attr = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            return attr != null && !string.IsNullOrWhiteSpace(attr.InformationalVersion)
                ? attr.InformationalVersion
                : "1.0.0";
        }

        internal static void PerformInstall(string installDir, bool createStartMenu, bool createDesktop, bool launchAfter)
        {
            if (string.IsNullOrWhiteSpace(installDir))
            {
                throw new ArgumentException("Install folder cannot be empty.");
            }

            StopRunningApp();
            Directory.CreateDirectory(installDir);

            string exeTarget = Path.Combine(installDir, "SpotlightFetcher.exe");
            string icoTarget = Path.Combine(installDir, "spotlight.ico");
            string uninstallerTarget = Path.Combine(installDir, "Uninstall.exe");

            ExtractResource("SpotlightFetcher.exe", exeTarget);
            ExtractResource("spotlight.ico", icoTarget);

            string selfPath = Application.ExecutablePath;
            if (!string.Equals(Path.GetFullPath(selfPath), Path.GetFullPath(uninstallerTarget), StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(selfPath, uninstallerTarget, true);
            }

            if (createStartMenu)
            {
                string startMenuDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Windows\Start Menu\Programs"
                );
                CreateShortcut(Path.Combine(startMenuDir, ShortcutName), exeTarget, installDir, icoTarget);
            }

            if (createDesktop)
            {
                string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                CreateShortcut(Path.Combine(desktopDir, ShortcutName), exeTarget, installDir, icoTarget);
            }

            RegisterUninstallEntry(installDir, uninstallerTarget, icoTarget);

            if (launchAfter)
            {
                Process.Start(new ProcessStartInfo(exeTarget) { WorkingDirectory = installDir, UseShellExecute = true });
            }
        }

        private static int RunUninstall(bool silent, bool skipShortcuts)
        {
            if (!silent)
            {
                Application.EnableVisualStyles();
                DialogResult res = MessageBox.Show(
                    "Uninstall " + AppName + "?\n\nYour saved wallpaper images will NOT be deleted.",
                    AppName + " Uninstall",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2
                );
                if (res != DialogResult.Yes)
                {
                    return 0;
                }
            }

            try
            {
                StopRunningApp();
                RemoveScheduledTask();

                if (!skipShortcuts)
                {
                    string startShortcut = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        @"Microsoft\Windows\Start Menu\Programs\" + ShortcutName
                    );
                    DeleteFileIfExists(startShortcut);

                    string desktopShortcut = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                        ShortcutName
                    );
                    DeleteFileIfExists(desktopShortcut);
                }

                string installDir = ReadInstallLocationFromRegistry();
                if (string.IsNullOrWhiteSpace(installDir))
                {
                    installDir = Path.GetDirectoryName(Application.ExecutablePath);
                }

                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallRegKey, false))
                {
                    if (key != null)
                    {
                        Registry.CurrentUser.DeleteSubKeyTree(UninstallRegKey, false);
                    }
                }

                if (!string.IsNullOrWhiteSpace(installDir) && Directory.Exists(installDir))
                {
                    DeleteFileIfExists(Path.Combine(installDir, "SpotlightFetcher.exe"));
                    DeleteFileIfExists(Path.Combine(installDir, "spotlight.ico"));

                    // Schedule self-cleanup after Uninstall.exe exits if Uninstall.exe lives in installDir.
                    if (File.Exists(Path.Combine(installDir, "Uninstall.exe")))
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = "cmd.exe",
                            Arguments = "/c ping 127.0.0.1 -n 2 > nul & rmdir /s /q \"" + installDir + "\"",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                    }
                }

                if (!silent)
                {
                    MessageBox.Show(AppName + " has been uninstalled.", AppName + " Uninstall", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return 0;
            }
            catch (Exception ex)
            {
                if (!silent)
                {
                    MessageBox.Show("Uninstall error: " + ex.Message, AppName + " Uninstall", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return 1;
            }
        }

        private static void RegisterUninstallEntry(string installDir, string uninstallerPath, string iconPath)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallRegKey))
            {
                if (key == null)
                {
                    return;
                }

                key.SetValue("DisplayName", AppName);
                key.SetValue("DisplayVersion", GetAppVersion());
                key.SetValue("Publisher", "Abir-droid");
                key.SetValue("DisplayIcon", iconPath);
                key.SetValue("InstallLocation", installDir);
                key.SetValue("UninstallString", "\"" + uninstallerPath + "\" --uninstall");
                key.SetValue("QuietUninstallString", "\"" + uninstallerPath + "\" --uninstall --silent");
                key.SetValue("URLInfoAbout", "https://github.com/Abir-droid/Windows-Spotlight-Fetcher");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", 120, RegistryValueKind.DWord);
            }
        }

        private static string ReadInstallLocationFromRegistry()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallRegKey, false))
                {
                    return key != null ? key.GetValue("InstallLocation") as string : null;
                }
            }
            catch
            {
                return null;
            }
        }

        private static void ExtractResource(string resourceName, string outputPath)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("Embedded resource missing: " + resourceName);
                }

                using (var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write))
                {
                    stream.CopyTo(fs);
                }
            }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string workingDir, string iconPath)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null)
            {
                return;
            }

            dynamic shell = Activator.CreateInstance(shellType);
            dynamic sc = shell.CreateShortcut(shortcutPath);
            sc.TargetPath = targetPath;
            sc.WorkingDirectory = workingDir;
            sc.IconLocation = iconPath + ",0";
            sc.Description = "Fetch horizontal Windows Spotlight desktop wallpapers";
            sc.Save();
        }

        private static void StopRunningApp()
        {
            foreach (Process proc in Process.GetProcessesByName("SpotlightFetcher"))
            {
                try
                {
                    if (!proc.CloseMainWindow() || !proc.WaitForExit(1500))
                    {
                        proc.Kill();
                        proc.WaitForExit(2000);
                    }
                }
                catch
                {
                    // Ignore process access/exit races.
                }
                finally
                {
                    proc.Dispose();
                }
            }
        }

        private static void RemoveScheduledTask()
        {
            try
            {
                Type serviceType = Type.GetTypeFromProgID("Schedule.Service");
                if (serviceType == null)
                {
                    return;
                }

                dynamic service = Activator.CreateInstance(serviceType);
                service.Connect();
                dynamic rootFolder = service.GetFolder("\\");
                rootFolder.DeleteTask(ScheduledTaskName, 0);
            }
            catch
            {
                // Task may not exist.
            }
        }

        private static void DeleteFileIfExists(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Ignore locked files.
            }
        }

        private static bool HasArg(string[] args, string flag)
        {
            if (args == null) return false;
            foreach (string a in args)
            {
                if (string.Equals(a, flag, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static string GetArgValue(string[] args, string key)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }

    internal sealed class SetupForm : Form
    {
        private TextBox _txtInstallDir;
        private CheckBox _chkStartMenu;
        private CheckBox _chkDesktop;
        private CheckBox _chkLaunch;
        private Button _btnInstall;

        private static int S(int px, float scale)
        {
            return (int)Math.Round(px * scale);
        }

        public SetupForm()
        {
            float scale = 1.0f;
            using (Graphics g = CreateGraphics())
            {
                scale = g.DpiX / 96f;
            }

            string version = InstallerProgram.GetAppVersion();
            Text = "Windows Spotlight Fetcher Setup (v" + version + ")";
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Color.FromArgb(248, 249, 251);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            StartPosition = FormStartPosition.CenterScreen;

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                // Ignore icon extraction failure.
            }

            var root = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(S(18, scale)),
                ColumnCount = 1,
                RowCount = 7
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            var lblTitle = new Label
            {
                Text = "Install Windows Spotlight Fetcher v" + version,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            };

            var lblDesc = new Label
            {
                Text = "Extracts desktop-suitable horizontal Windows Spotlight wallpapers without modifying originals.",
                AutoSize = true,
                ForeColor = Color.DimGray,
                Margin = new Padding(0, 0, 0, 14)
            };

            var lblDir = new Label
            {
                Text = "Install folder:",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            };

            var dirGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 12)
            };
            dirGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            dirGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _txtInstallDir = new TextBox
            {
                Text = InstallerProgram.DefaultInstallDir(),
                Width = S(400, scale),
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(0, S(3, scale), S(8, scale), 0)
            };

            var btnBrowse = new Button
            {
                Text = "Browse...",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(12, 3, 12, 3),
                Margin = new Padding(0)
            };
            btnBrowse.Click += delegate
            {
                using (var dlg = new FolderBrowserDialog())
                {
                    dlg.SelectedPath = _txtInstallDir.Text;
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        _txtInstallDir.Text = dlg.SelectedPath;
                    }
                }
            };

            dirGrid.Controls.Add(_txtInstallDir, 0, 0);
            dirGrid.Controls.Add(btnBrowse, 1, 0);

            var shortcutRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, 0, 6)
            };

            _chkStartMenu = new CheckBox
            {
                Text = "Create Start Menu shortcut",
                Checked = true,
                AutoSize = true,
                Margin = new Padding(0, 0, 18, 0)
            };

            _chkDesktop = new CheckBox
            {
                Text = "Create Desktop shortcut",
                Checked = false,
                AutoSize = true,
                Margin = new Padding(0)
            };

            shortcutRow.Controls.Add(_chkStartMenu);
            shortcutRow.Controls.Add(_chkDesktop);

            _chkLaunch = new CheckBox
            {
                Text = "Launch Windows Spotlight Fetcher after install",
                Checked = true,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 16)
            };

            var btnRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0)
            };

            var btnCancel = new Button
            {
                Text = "Cancel",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(14, 5, 14, 5),
                Margin = new Padding(8, 0, 0, 0)
            };
            btnCancel.Click += delegate { Close(); };

            _btnInstall = new Button
            {
                Text = "Install",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(18, 5, 18, 5),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                BackColor = Color.FromArgb(0, 103, 192),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0)
            };
            _btnInstall.FlatAppearance.BorderSize = 0;
            _btnInstall.Click += OnInstallClick;

            btnRow.Controls.Add(btnCancel);
            btnRow.Controls.Add(_btnInstall);

            root.Controls.Add(lblTitle, 0, 0);
            root.Controls.Add(lblDesc, 0, 1);
            root.Controls.Add(lblDir, 0, 2);
            root.Controls.Add(dirGrid, 0, 3);
            root.Controls.Add(shortcutRow, 0, 4);
            root.Controls.Add(_chkLaunch, 0, 5);
            root.Controls.Add(btnRow, 0, 6);

            Controls.Add(root);
        }

        private void OnInstallClick(object sender, EventArgs e)
        {
            _btnInstall.Enabled = false;
            try
            {
                InstallerProgram.PerformInstall(
                    _txtInstallDir.Text.Trim(),
                    _chkStartMenu.Checked,
                    _chkDesktop.Checked,
                    _chkLaunch.Checked
                );

                if (!_chkLaunch.Checked)
                {
                    MessageBox.Show(this, "Windows Spotlight Fetcher installed successfully!", "Setup Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                Close();
            }
            catch (Exception ex)
            {
                _btnInstall.Enabled = true;
                MessageBox.Show(this, "Installation failed:\n" + ex.Message, "Setup Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
