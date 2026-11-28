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

        public SetupForm()
        {
            string version = InstallerProgram.GetAppVersion();
            Text = "Windows Spotlight Fetcher Setup (v" + version + ")";
            Font = new Font("Segoe UI", 9.5f);
            ClientSize = new Size(500, 260);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                // Ignore icon extraction failure.
            }

            var lblTitle = new Label
            {
                Text = "Install Windows Spotlight Fetcher v" + version,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                Location = new Point(16, 14),
                AutoSize = true
            };

            var lblDesc = new Label
            {
                Text = "Extracts desktop-suitable horizontal Windows Spotlight wallpapers without modifying originals.",
                Location = new Point(16, 42),
                Size = new Size(468, 34),
                ForeColor = Color.DimGray
            };

            var lblDir = new Label
            {
                Text = "Install folder:",
                Location = new Point(16, 82),
                AutoSize = true
            };

            _txtInstallDir = new TextBox
            {
                Text = InstallerProgram.DefaultInstallDir(),
                Location = new Point(16, 104),
                Size = new Size(376, 25)
            };

            var btnBrowse = new Button
            {
                Text = "Browse...",
                Location = new Point(400, 102),
                Size = new Size(84, 28)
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

            _chkStartMenu = new CheckBox
            {
                Text = "Create Start Menu shortcut",
                Checked = true,
                Location = new Point(16, 140),
                AutoSize = true
            };

            _chkDesktop = new CheckBox
            {
                Text = "Create Desktop shortcut",
                Checked = false,
                Location = new Point(240, 140),
                AutoSize = true
            };

            _chkLaunch = new CheckBox
            {
                Text = "Launch Windows Spotlight Fetcher after install",
                Checked = true,
                Location = new Point(16, 170),
                AutoSize = true
            };

            _btnInstall = new Button
            {
                Text = "Install",
                Location = new Point(296, 210),
                Size = new Size(92, 32),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            _btnInstall.Click += OnInstallClick;

            var btnCancel = new Button
            {
                Text = "Cancel",
                Location = new Point(394, 210),
                Size = new Size(90, 32)
            };
            btnCancel.Click += delegate { Close(); };

            Controls.Add(lblTitle);
            Controls.Add(lblDesc);
            Controls.Add(lblDir);
            Controls.Add(_txtInstallDir);
            Controls.Add(btnBrowse);
            Controls.Add(_chkStartMenu);
            Controls.Add(_chkDesktop);
            Controls.Add(_chkLaunch);
            Controls.Add(_btnInstall);
            Controls.Add(btnCancel);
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
