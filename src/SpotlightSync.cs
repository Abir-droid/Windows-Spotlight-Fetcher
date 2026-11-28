using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Security.Cryptography;

namespace SpotlightFetcher
{
    public sealed class SyncResult
    {
        public int Copied { get; set; }
        public int SkippedDuplicate { get; set; }
        public int SkippedVertical { get; set; }
        public int SkippedSmallOrInvalid { get; set; }
        public int Errors { get; set; }
        public List<string> Details { get; private set; }

        public SyncResult()
        {
            Details = new List<string>();
        }

        public string SummaryLine()
        {
            return string.Format(
                "Copied {0} new landscape image(s) | Skipped: {1} existing/duplicate, {2} vertical, {3} small/non-image{4}",
                Copied,
                SkippedDuplicate,
                SkippedVertical,
                SkippedSmallOrInvalid,
                Errors > 0 ? ", " + Errors + " error(s)" : string.Empty
            );
        }
    }

    public static class SpotlightSync
    {
        private const int MinFileBytes = 50 * 1024;
        private const int MinWidth = 1280;
        private const int MinHeight = 720;

        public static string LockScreenAssetsPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"Packages\Microsoft.Windows.ContentDeliveryManager_cw5n1h2txyewy\LocalState\Assets"
                );
            }
        }

        public static string LockScreenStagedAssetsPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"Packages\Microsoft.Windows.ContentDeliveryManager_cw5n1h2txyewy\LocalState\StagedAssets"
                );
            }
        }

        public static string DesktopIrisServicePath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"Packages\MicrosoftWindows.Client.CBS_cw5n1h2txyewy\LocalCache\Microsoft\IrisService"
                );
            }
        }

        public static SyncResult Run(AppConfig config)
        {
            var result = new SyncResult();

            if (config == null || string.IsNullOrWhiteSpace(config.SaveFolder))
            {
                result.Errors++;
                result.Details.Add("No save folder configured.");
                return result;
            }

            Directory.CreateDirectory(config.SaveFolder);

            // Hash existing destination images so duplicates are never copied even across different source names.
            var existingHashes = IndexDestinationHashes(config.SaveFolder);
            var candidateFiles = CollectSourceFiles(config);

            foreach (string sourcePath in candidateFiles)
            {
                try
                {
                    var info = new FileInfo(sourcePath);
                    if (!info.Exists || info.Length < MinFileBytes)
                    {
                        result.SkippedSmallOrInvalid++;
                        continue;
                    }

                    int width;
                    int height;
                    string targetExt;
                    if (!TryInspectImage(sourcePath, out width, out height, out targetExt))
                    {
                        result.SkippedSmallOrInvalid++;
                        continue;
                    }

                    if (width <= height)
                    {
                        result.SkippedVertical++;
                        continue;
                    }

                    if (width < MinWidth || height < MinHeight)
                    {
                        result.SkippedSmallOrInvalid++;
                        continue;
                    }

                    string destFileName = BuildDestinationFileName(sourcePath, targetExt);
                    string destPath = Path.Combine(config.SaveFolder, destFileName);
                    if (File.Exists(destPath))
                    {
                        result.SkippedDuplicate++;
                        continue;
                    }

                    string hash = ComputeSha256(sourcePath);
                    if (existingHashes.Contains(hash))
                    {
                        result.SkippedDuplicate++;
                        continue;
                    }

                    // Copy to destination with extension; original Spotlight file stays completely untouched.
                    File.Copy(sourcePath, destPath, false);
                    existingHashes.Add(hash);
                    result.Copied++;
                    result.Details.Add(string.Format("Copied {0} ({1}x{2})", destFileName, width, height));
                }
                catch (Exception ex)
                {
                    result.Errors++;
                    result.Details.Add("Error (" + Path.GetFileName(sourcePath) + "): " + ex.Message);
                }
            }

            return result;
        }

        private static List<string> CollectSourceFiles(AppConfig config)
        {
            var files = new List<string>();

            if (config.IncludeLockScreenAssets)
            {
                AddFilesFromDirectory(LockScreenAssetsPath, SearchOption.TopDirectoryOnly, files);
                AddFilesFromDirectory(LockScreenStagedAssetsPath, SearchOption.AllDirectories, files);
            }

            if (config.IncludeDesktopIrisService)
            {
                AddFilesFromDirectory(DesktopIrisServicePath, SearchOption.AllDirectories, files);
            }

            return files;
        }

        private static void AddFilesFromDirectory(string dirPath, SearchOption option, List<string> target)
        {
            if (string.IsNullOrEmpty(dirPath) || !Directory.Exists(dirPath))
            {
                return;
            }

            try
            {
                target.AddRange(Directory.GetFiles(dirPath, "*", option));
            }
            catch
            {
                // Skip inaccessible directories gracefully.
            }
        }

        private static HashSet<string> IndexDestinationHashes(string folder)
        {
            var hashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (string file in Directory.GetFiles(folder, "*.*", SearchOption.TopDirectoryOnly))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".bmp")
                    {
                        continue;
                    }

                    try
                    {
                        hashes.Add(ComputeSha256(file));
                    }
                    catch
                    {
                        // Ignore unreadable files in destination.
                    }
                }
            }
            catch
            {
                // Ignore folder enumeration errors.
            }
            return hashes;
        }

        private static bool TryInspectImage(string filePath, out int width, out int height, out string extension)
        {
            width = 0;
            height = 0;
            extension = ".jpg";

            try
            {
                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var img = Image.FromStream(fs, false, false))
                {
                    width = img.Width;
                    height = img.Height;

                    if (img.RawFormat.Guid == ImageFormat.Png.Guid)
                    {
                        extension = ".png";
                    }
                    else
                    {
                        extension = ".jpg";
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static string BuildDestinationFileName(string sourcePath, string targetExt)
        {
            string fileName = Path.GetFileName(sourcePath);
            string existingExt = Path.GetExtension(fileName);
            if (string.Equals(existingExt, ".jpg", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(existingExt, ".jpeg", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(existingExt, ".png", StringComparison.OrdinalIgnoreCase))
            {
                return fileName;
            }

            return fileName + targetExt;
        }

        private static string ComputeSha256(string filePath)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] hash = sha.ComputeHash(fs);
                return BitConverter.ToString(hash).Replace("-", string.Empty);
            }
        }
    }
}
