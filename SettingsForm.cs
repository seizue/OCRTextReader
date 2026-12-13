using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace OCRTextReader
{
    public sealed class SettingsForm : Form
    {
        private static readonly Color BackgroundColor = Color.FromArgb(40, 48, 51);
        private static readonly Color PanelColor = Color.FromArgb(50, 58, 61);
        private static readonly Color TextColor = Color.FromArgb(224, 224, 224);
        private static readonly Color AccentColor = Color.MediumSeaGreen;

        private readonly Label lblTitle;
        private readonly Label lblStatus;
        private readonly Label lblPath;
        private readonly Label lblVersion;
        private readonly Label lblLatest;
        private readonly Label lblLanguages;
        private readonly Button btnInstallUpdate;
        private readonly Button btnRefresh;
        private readonly LinkLabel lnkManualDownload;

        public SettingsForm()
        {
            lblTitle = new Label
            {
                Text = "Settings",
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = TextColor,
                AutoSize = true,
                Location = new Point(20, 16)
            };

            var grpTesseract = new GroupBox
            {
                Text = "  Tesseract OCR (required for text extraction)  ",
                ForeColor = TextColor,
                BackColor = PanelColor,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Location = new Point(20, 55),
                Size = new Size(440, 250)
            };

            lblStatus = MakeLabel(new Point(15, 35), "Status: checking...");
            lblVersion = MakeLabel(new Point(15, 60), "Installed version: -");
            lblLatest = MakeLabel(new Point(15, 85), "Latest version: checking...");
            lblPath = MakeLabel(new Point(15, 110), "Install path: -");
            lblPath.MaximumSize = new Size(405, 0);
            lblLanguages = MakeLabel(new Point(15, 140), "Languages: -");
            lblLanguages.MaximumSize = new Size(405, 0);

            btnInstallUpdate = new Button
            {
                Text = "INSTALL / UPDATE TESSERACT",
                FlatStyle = FlatStyle.Flat,
                BackColor = AccentColor,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Size = new Size(200, 32),
                Location = new Point(15, 175)
            };
            btnInstallUpdate.FlatAppearance.BorderSize = 0;
            btnInstallUpdate.Click += BtnInstallUpdate_Click;

            btnRefresh = new Button
            {
                Text = "Refresh Status",
                FlatStyle = FlatStyle.Flat,
                BackColor = PanelColor,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9F),
                Size = new Size(120, 32),
                Location = new Point(225, 175)
            };
            btnRefresh.FlatAppearance.BorderSize = 0;
            btnRefresh.Click += (s, e) => RefreshStatus();

            lnkManualDownload = new LinkLabel
            {
                Text = "Download manually from GitHub",
                LinkColor = Color.DeepSkyBlue,
                ActiveLinkColor = Color.LightSkyBlue,
                VisitedLinkColor = Color.DeepSkyBlue,
                Font = new Font("Segoe UI", 8.5F),
                AutoSize = true,
                Location = new Point(15, 215)
            };
            lnkManualDownload.LinkClicked += (s, e) =>
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://github.com/UB-Mannheim/tesseract/wiki",
                    UseShellExecute = true
                });

            grpTesseract.Controls.Add(lblStatus);
            grpTesseract.Controls.Add(lblVersion);
            grpTesseract.Controls.Add(lblLatest);
            grpTesseract.Controls.Add(lblPath);
            grpTesseract.Controls.Add(lblLanguages);
            grpTesseract.Controls.Add(btnInstallUpdate);
            grpTesseract.Controls.Add(btnRefresh);
            grpTesseract.Controls.Add(lnkManualDownload);

            var lblNote = new Label
            {
                Text = "Installing or updating requires administrator privileges.\n" +
                       "The latest release is downloaded automatically from GitHub.",
                ForeColor = Color.Gray,
                Font = new Font("Segoe UI", 8F),
                AutoSize = true,
                Location = new Point(20, 315)
            };

            var btnClose = new Button
            {
                Text = "Close",
                FlatStyle = FlatStyle.Flat,
                BackColor = PanelColor,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9F),
                Size = new Size(100, 30),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                Location = new Point(360, 310),
                DialogResult = DialogResult.Cancel
            };
            btnClose.FlatAppearance.BorderSize = 0;

            Controls.Add(lblTitle);
            Controls.Add(grpTesseract);
            Controls.Add(lblNote);
            Controls.Add(btnClose);

            BackColor = BackgroundColor;
            ForeColor = TextColor;
            Text = "Settings - OCRTextReader";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(480, 360);
            CancelButton = btnClose;

            Shown += (s, e) => RefreshStatus();
        }

        private static Label MakeLabel(Point location, string text)
        {
            return new Label
            {
                Text = text,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9F),
                AutoSize = true,
                Location = location
            };
        }

        private void RefreshStatus()
        {
            bool installed = TesseractInstaller.IsTesseractInstalled();

            if (installed)
            {
                string version = TesseractInstaller.GetInstalledVersion();
                lblStatus.Text = "Status: Installed";
                lblStatus.ForeColor = AccentColor;
                lblVersion.Text = "Installed version: " + (version ?? "unknown");
                lblPath.Text = "Install path: " + (TesseractInstaller.GetInstallDirectory() ?? "-");
                lblPath.MaximumSize = new Size(405, 0);

                var languages = TesseractInstaller.GetInstalledLanguages();
                lblLanguages.Text = "Languages: " +
                    (languages.Length == 0 ? "-" : string.Join(", ", languages));
                lblLanguages.MaximumSize = new Size(405, 0);

                btnInstallUpdate.Text = "UPDATE TESSERACT";
            }
            else
            {
                lblStatus.Text = "Status: Not installed";
                lblStatus.ForeColor = Color.Salmon;
                lblVersion.Text = "Installed version: -";
                lblPath.Text = "Install path: -";
                lblLanguages.Text = "Languages: -";
                btnInstallUpdate.Text = "INSTALL TESSERACT";
            }

            string latest = TesseractInstaller.GetLatestVersion();
            lblLatest.Text = "Latest version: " + (latest ?? "unavailable (offline?)");

            if (installed && latest != null)
            {
                string installedVersion = TesseractInstaller.GetInstalledVersion();
                bool upToDate = installedVersion != null &&
                    string.Equals(installedVersion.TrimStart('v'), latest.TrimStart('v'),
                        StringComparison.OrdinalIgnoreCase);

                lblLatest.Text += upToDate ? "  (up to date)" : "  (update available)";
                lblLatest.ForeColor = upToDate ? AccentColor : Color.Khaki;
            }
        }

        private void BtnInstallUpdate_Click(object sender, EventArgs e)
        {
            btnInstallUpdate.Enabled = false;
            btnRefresh.Enabled = false;
            Cursor = Cursors.WaitCursor;

            try
            {
                bool wasInstalled = TesseractInstaller.IsTesseractInstalled();
                bool success = TesseractInstaller.InstallOrUpdate();

                if (success)
                {
                    RefreshStatus();
                    if (!wasInstalled)
                    {
                        MessageBox.Show(
                            "Tesseract OCR installed successfully!\n\n" +
                            "You can now use OCR to extract text from images.",
                            "Installation Complete",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                    }
                }
            }
            finally
            {
                btnInstallUpdate.Enabled = true;
                btnRefresh.Enabled = true;
                Cursor = Cursors.Default;
                RefreshStatus();
            }
        }
    }
}
