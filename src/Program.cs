using System;
using System.Windows.Forms;

namespace SpotlightFetcher
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (args != null && args.Length > 0 &&
                string.Equals(args[0], "--silent", StringComparison.OrdinalIgnoreCase))
            {
                RunSilent();
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }

        private static void RunSilent()
        {
            AppConfig config = ConfigStore.Load();
            if (string.IsNullOrWhiteSpace(config.SaveFolder))
            {
                ConfigStore.AppendLog("Scheduled run skipped: no save folder configured.");
                return;
            }

            SyncResult result = SpotlightSync.Run(config);
            ConfigStore.AppendLog("Scheduled run: " + result.SummaryLine());
        }
    }
}
