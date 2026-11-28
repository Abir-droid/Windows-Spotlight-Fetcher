using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace SpotlightFetcher
{
    [DataContract]
    public sealed class AppConfig
    {
        [DataMember] public string SaveFolder { get; set; }
        [DataMember] public bool IncludeLockScreenAssets { get; set; }
        [DataMember] public bool IncludeDesktopIrisService { get; set; }
        [DataMember] public bool ScheduleEnabled { get; set; }
        [DataMember] public int ScheduleHour { get; set; }
        [DataMember] public int ScheduleMinute { get; set; }

        public AppConfig()
        {
            SaveFolder = string.Empty;
            IncludeLockScreenAssets = true;
            IncludeDesktopIrisService = true;
            ScheduleEnabled = false;
            ScheduleHour = 9;
            ScheduleMinute = 0;
        }
    }

    public static class ConfigStore
    {
        public static string AppDataDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SpotlightFetcher"
                );
            }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(AppDataDir, "config.json"); }
        }

        public static string LogPath
        {
            get { return Path.Combine(AppDataDir, "sync.log"); }
        }

        public static AppConfig Load()
        {
            try
            {
                if (!File.Exists(ConfigPath))
                {
                    return new AppConfig();
                }

                byte[] bytes = File.ReadAllBytes(ConfigPath);
                using (var ms = new MemoryStream(bytes))
                {
                    var serializer = new DataContractJsonSerializer(typeof(AppConfig));
                    var cfg = serializer.ReadObject(ms) as AppConfig;
                    return cfg ?? new AppConfig();
                }
            }
            catch
            {
                return new AppConfig();
            }
        }

        public static void Save(AppConfig config)
        {
            Directory.CreateDirectory(AppDataDir);
            var serializer = new DataContractJsonSerializer(typeof(AppConfig));
            using (var ms = new MemoryStream())
            {
                serializer.WriteObject(ms, config);
                File.WriteAllBytes(ConfigPath, ms.ToArray());
            }
        }

        public static void AppendLog(string message)
        {
            try
            {
                Directory.CreateDirectory(AppDataDir);
                string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}{2}", DateTime.Now, message, Environment.NewLine);
                File.AppendAllText(LogPath, line, Encoding.UTF8);
            }
            catch
            {
                // Ignore logging errors during background execution.
            }
        }
    }
}
