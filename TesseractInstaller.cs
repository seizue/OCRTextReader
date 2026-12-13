using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace OCRTextReader
{
    public static class TesseractInstaller
    {
        private const string GitHubApiLatest =
            "https://api.github.com/repos/UB-Mannheim/tesseract/releases/latest";

        private const string FallbackInstallerUrl =
            "https://github.com/UB-Mannheim/tesseract/releases/download/v5.4.0.20240606/tesseract-ocr-w64-setup-5.4.0.20240606.exe";

        private static readonly string[] KnownInstallPaths = new[]
        {
            @"C:\Program Files\Tesseract-OCR\tessdata",
            @"C:\Program Files (x86)\Tesseract-OCR\tessdata"
        };

        public static bool EnsureInstalled()
        {
            if (IsTesseractInstalled())
                return true;

            var result = MessageBox.Show(
                "Tesseract OCR is not installed on this system.\n\n" +
                "Tesseract is required to extract text from images.\n\n" +
                "Would you like to download and install it now?\n" +
                "(~50 MB download, requires administrator privileges)",
                "Tesseract OCR Not Found",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (result != DialogResult.Yes)
                return false;

            return DownloadAndInstall();
        }

        public static bool IsTesseractInstalled()
        {
            // #40: KnownInstallPaths are hardcoded absolute paths — no silent drop risk
            return Array.Exists(KnownInstallPaths,
                path => File.Exists(path + @"\eng.traineddata"));
        }

        /// <summary>Returns the tessdata folder of the detected install, or null.</summary>
        public static string GetTessDataPath()
        {
            return KnownInstallPaths.FirstOrDefault(
                path => File.Exists(path + @"\eng.traineddata"));
        }

        /// <summary>Returns the Tesseract install directory, or null if not installed.</summary>
        public static string GetInstallDirectory()
        {
            string tessData = GetTessDataPath();
            return tessData == null ? null : Directory.GetParent(tessData)?.FullName;
        }

        /// <summary>
        /// Returns the installed Tesseract version (e.g. "5.4.0.20240606"),
        /// or null if it cannot be determined. The UB-Mannheim build ships
        /// without a version resource, so we run "tesseract.exe --version".
        /// </summary>
        public static string GetInstalledVersion()
        {
            string dir = GetInstallDirectory();
            if (dir == null)
                return null;

            string exe = Path.Combine(dir, "tesseract.exe");
            if (!File.Exists(exe))
                return null;

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = "--version",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using (var proc = Process.Start(psi))
                {
                    if (proc == null)
                        return null;

                    string output = proc.StandardOutput.ReadToEnd();
                    if (!proc.WaitForExit(10_000))
                    {
                        try { proc.Kill(); } catch { }
                        return null;
                    }

                    // First line looks like: "tesseract v5.4.0.20240606"
                    var match = Regex.Match(output, @"tesseract\s+v?(\d+\.\d+[\d.]*)");
                    if (match.Success)
                        return match.Groups[1].Value;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception)
            {
                Trace.TraceWarning("Could not determine Tesseract version: {0}", ex.Message);
            }

            // Fallback: version resource (populated on some builds)
            try
            {
                string fileVersion = FileVersionInfo.GetVersionInfo(exe).FileVersion;
                return string.IsNullOrWhiteSpace(fileVersion) ? null : fileVersion;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
            {
                Trace.TraceWarning("Could not read Tesseract version info: {0}", ex.Message);
                return null;
            }
        }

        /// <summary>Returns the latest release tag (e.g. "v5.4.0.20240606"), or null on failure.</summary>
        public static string GetLatestVersion()
        {
            try
            {
                using (var client = new WebClient())
                {
                    client.Headers.Add("User-Agent", "OCRTextReader");
                    string json = client.DownloadString(GitHubApiLatest);

                    var match = Regex.Match(json, @"""tag_name""\s*:\s*""([^""]+)""");
                    return match.Success ? match.Groups[1].Value : null;
                }
            }
            catch (WebException ex)
            {
                Trace.TraceWarning("Latest version check failed (network): {0}", ex.Message);
                return null;
            }
        }

        /// <summary>Returns the names of installed *.traineddata language files.</summary>
        public static string[] GetInstalledLanguages()
        {
            string tessData = GetTessDataPath();
            if (tessData == null || !Directory.Exists(tessData))
                return Array.Empty<string>();

            return Directory.GetFiles(tessData, "*.traineddata")
                .Select(Path.GetFileNameWithoutExtension)
                .OrderBy(name => name)
                .ToArray();
        }

        /// <summary>
        /// Downloads and runs the latest Tesseract installer.
        /// Works for both fresh installs and updates.
        /// </summary>
        public static bool InstallOrUpdate()
        {
            return DownloadAndInstall();
        }

        private static string ResolveInstallerUrl()
        {
            try
            {
                using (var client = new WebClient())
                {
                    client.Headers.Add("User-Agent", "OCRTextReader");
                    string json = client.DownloadString(GitHubApiLatest);

                    var match = Regex.Match(json,
                        @"""browser_download_url""\s*:\s*""(https://github\.com/UB-Mannheim/tesseract/releases/download/[^""]*w64-setup[^""]*\.exe)""");

                    if (match.Success)
                        return match.Groups[1].Value;
                }
            }
            catch (WebException ex)
            {
                System.Diagnostics.Trace.TraceWarning("Tesseract URL resolution failed (network): {0}", ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                System.Diagnostics.Trace.TraceWarning("Tesseract URL resolution failed (parse): {0}", ex.Message);
            }

            return FallbackInstallerUrl;
        }

        private static bool DownloadAndInstall()
        {
            string tempInstaller = Path.GetTempPath() + "tesseract-setup.exe";

            try
            {
                string installerUrl = ResolveInstallerUrl();

                using (var progress = new DownloadProgressForm())
                {
                    progress.Show();
                    Application.DoEvents();

                    using (var client = new WebClient())
                    {
                        client.DownloadProgressChanged += (s, e) =>
                        {
                            progress.UpdateProgress(e.ProgressPercentage,
                                $"Downloading Tesseract installer... {e.ProgressPercentage}%");
                        };

                        client.DownloadFileCompleted += (s, e) =>
                        {
                            progress.UpdateProgress(100, "Download complete. Launching installer...");
                        };

                        var task = client.DownloadFileTaskAsync(installerUrl, tempInstaller);
                        while (!task.IsCompleted)
                        {
                            Application.DoEvents();
                            System.Threading.Thread.Sleep(50);
                        }

                        if (task.IsFaulted)
                            throw task.Exception?.InnerException ?? new Exception("Download failed.");
                    }

                    progress.Close();
                }

                var psi = new ProcessStartInfo
                {
                    FileName = tempInstaller,
                    Arguments = "/S",
                    UseShellExecute = true,
                    Verb = "runas"
                };

                var proc = Process.Start(psi);
                if (proc == null)
                    throw new InvalidOperationException("Failed to start the installer process.");

                bool finished = proc.WaitForExit(180_000);
                if (!finished)
                {
                    MessageBox.Show(
                        "The installer is taking longer than expected.\n" +
                        "Please wait for it to finish, then restart the application.",
                        "Installation In Progress",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return false;
                }

                if (IsTesseractInstalled())
                {
                    MessageBox.Show(
                        "Tesseract OCR installed successfully!\n\n" +
                        "You can now use OCR to extract text from images.",
                        "Installation Complete",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return true;
                }

                MessageBox.Show(
                    "The installer finished but Tesseract could not be detected.\n\n" +
                    "Please try installing manually from:\n" +
                    "https://github.com/UB-Mannheim/tesseract/wiki",
                    "Installation Issue",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return false;
            }
            catch (Exception ex) when (ex is WebException || ex is InvalidOperationException || ex is IOException)
            {
                MessageBox.Show(
                    $"Failed to install Tesseract automatically.\n\n" +
                    $"Error: {ex.Message}\n\n" +
                    "Please install manually from:\n" +
                    "https://github.com/UB-Mannheim/tesseract/wiki",
                    "Installation Failed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return false;
            }
            finally
            {
                try
                {
                    if (File.Exists(tempInstaller))
                        File.Delete(tempInstaller);
                }
                catch (IOException ex)
                {
                    System.Diagnostics.Trace.TraceWarning("Could not delete temp installer: {0}", ex.Message);
                }
                catch (UnauthorizedAccessException ex)
                {
                    System.Diagnostics.Trace.TraceWarning("Could not delete temp installer: {0}", ex.Message);
                }
            }
        }
    }
}
