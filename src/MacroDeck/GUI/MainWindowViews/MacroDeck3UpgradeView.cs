using Serilog;
using SuchByte.MacroDeck.DataTypes.FileDownloader;
using SuchByte.MacroDeck.DataTypes.Updater;
using SuchByte.MacroDeck.Extension;
using SuchByte.MacroDeck.GUI.CustomControls;
using SuchByte.MacroDeck.Language;
using SuchByte.MacroDeck.Services;

namespace SuchByte.MacroDeck.GUI.MainWindowViews;

public class MacroDeck3UpgradeView : UserControl
{
    private static readonly ILogger Logger = Log.ForContext(typeof(MacroDeck3UpgradeView));

    private readonly Strings _strings = LanguageManager.Strings;
    private readonly ButtonPrimary _btnAction;
    private readonly Label _lblStatus;
    private readonly LinkLabel _linkSecondary;

    private CancellationTokenSource? _download;
    private MacroDeckRelease? _release;
    private string? _installedExecutable;

    public bool IsBusy { get; private set; }

    public MacroDeck3UpgradeView()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.FromArgb(45, 45, 45);
        ForeColor = Color.White;
        Size = new Size(1140, 611);
        Dock = DockStyle.Fill;

        var logo = new PictureBox
        {
            Image = MacroDeck3Branding.LoadLogo(),
            SizeMode = PictureBoxSizeMode.Zoom,
            Location = new Point(0, 0),
            Size = new Size(96, 96)
        };

        var title = new Label
        {
            Text = _strings.UpgradeTitle,
            Font = new Font("Tahoma", 20F, FontStyle.Bold),
            Location = new Point(114, 0),
            Size = new Size(926, 42),
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };

        var intro = new Label
        {
            Text = _strings.UpgradeIntro,
            Font = new Font("Tahoma", 11F),
            ForeColor = Color.Gainsboro,
            Location = new Point(116, 46),
            Size = new Size(924, 60),
            UseMnemonic = false
        };

        _btnAction = new ButtonPrimary
        {
            Font = new Font("Tahoma", 12F),
            HoverColor = Colors.AccentColorLight,
            Location = new Point(300, 380),
            Size = new Size(440, 52),
            WriteProgress = false
        };
        _btnAction.Click += BtnAction_Click;

        _lblStatus = new Label
        {
            Font = new Font("Tahoma", 9.75F),
            ForeColor = Color.Gainsboro,
            Location = new Point(120, 440),
            Size = new Size(800, 44),
            TextAlign = ContentAlignment.MiddleCenter,
            UseMnemonic = false
        };

        _linkSecondary = new LinkLabel
        {
            Font = new Font("Tahoma", 9.75F),
            LinkColor = Color.DeepSkyBlue,
            ActiveLinkColor = Color.DeepSkyBlue,
            Location = new Point(120, 488),
            Size = new Size(800, 24),
            TextAlign = ContentAlignment.MiddleCenter,
            UseMnemonic = false
        };
        _linkSecondary.LinkClicked += LinkSecondary_LinkClicked;

        var content = new Panel
        {
            Anchor = AnchorStyles.None,
            Size = new Size(1040, 520)
        };
        content.Controls.AddRange([
            logo,
            title,
            intro,
            BuildCard(0, _strings.UpgradeSimpleTitle, _strings.UpgradeSimpleText),
            BuildCard(1, _strings.UpgradeSideBySideTitle, _strings.UpgradeSideBySideText),
            BuildCard(2, _strings.UpgradeMigrationTitle, _strings.UpgradeMigrationText),
            _btnAction,
            _lblStatus,
            _linkSecondary
        ]);

        var center = new TableLayoutPanel { ColumnCount = 1, RowCount = 1, Dock = DockStyle.Fill };
        center.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        center.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        center.Controls.Add(content, 0, 0);

        Controls.Add(center);
        ResumeLayout(true);
    }

    protected override async void OnParentChanged(EventArgs e)
    {
        base.OnParentChanged(e);
        if (Parent == null || IsBusy)
        {
            return;
        }

        ShowIdle();
        await ShowLatestVersion();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _download?.Cancel();
        }

        base.Dispose(disposing);
    }

    private static RoundedPanel BuildCard(int index, string title, string text)
    {
        var card = new RoundedPanel
        {
            BackColor = Color.FromArgb(60, 60, 60),
            Location = new Point(index * 352, 126),
            Size = new Size(336, 230)
        };
        card.Controls.Add(new Label
        {
            Text = title,
            Font = new Font("Tahoma", 12F, FontStyle.Bold),
            Location = new Point(16, 14),
            Size = new Size(304, 44),
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        });
        card.Controls.Add(new Label
        {
            Text = text,
            Font = new Font("Tahoma", 10F),
            ForeColor = Color.Gainsboro,
            Location = new Point(16, 64),
            Size = new Size(304, 156),
            UseMnemonic = false
        });
        return card;
    }

    private void ShowIdle(string? status = null)
    {
        _installedExecutable = MacroDeck3UpgradeService.FindInstalledExecutable();
        _btnAction.Enabled = true;
        _btnAction.Spinner = false;
        _btnAction.Progress = 0;
        _btnAction.Text = _installedExecutable == null ? _strings.DownloadAndInstall : _strings.UpgradeOpen;
        _lblStatus.Text = status ?? (_installedExecutable == null ? "" : _strings.UpgradeInstalled);
        _linkSecondary.Text = _strings.UpgradeOpenWebsite;
        _linkSecondary.Visible = _installedExecutable == null;
    }

    private async Task ShowLatestVersion()
    {
        if (_installedExecutable != null)
        {
            return;
        }

        try
        {
            _release = await MacroDeck3UpgradeService.GetLatestReleaseAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            Logger.Warning(ex, "Failed to look up the latest Macro Deck release");
            return;
        }

        if (!IsDisposed && !IsBusy && _installedExecutable == null)
        {
            _lblStatus.Text = string.Format(_strings.UpgradeLatestVersion, _release.Version);
        }
    }

    private async void BtnAction_Click(object? sender, EventArgs e)
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            if (_installedExecutable != null)
            {
                MacroDeck3UpgradeService.Start(_installedExecutable);
                return;
            }

            await DownloadAndInstall();
            if (!IsDisposed)
            {
                ShowIdle();
            }
        }
        catch (OperationCanceledException) when (_download is { IsCancellationRequested: true })
        {
            if (!IsDisposed)
            {
                ShowIdle();
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to upgrade to the newest generation of Macro Deck");
            if (!IsDisposed)
            {
                ShowIdle(_strings.UpgradeFailed);
            }
        }
        finally
        {
            IsBusy = false;
            _download?.Dispose();
            _download = null;
        }
    }

    private async Task DownloadAndInstall()
    {
        IsBusy = true;
        _download = new CancellationTokenSource();
        _btnAction.Enabled = false;
        _btnAction.Text = _strings.Preparing;
        _lblStatus.Text = "";
        _linkSecondary.Text = _strings.UpgradeCancel;

        _release = await MacroDeck3UpgradeService.GetLatestReleaseAsync(_download.Token);
        var installerPath = await MacroDeck3UpgradeService.DownloadInstallerAsync(_release,
            new Progress<DownloadProgressInfo>(ShowDownloadProgress),
            _download.Token);

        _linkSecondary.Visible = false;
        _btnAction.Progress = 0;
        _btnAction.Spinner = true;
        _btnAction.Text = _strings.Installing;
        _lblStatus.Text = "";
        await MacroDeck3UpgradeService.InstallAsync(installerPath);
    }

    private void ShowDownloadProgress(DownloadProgressInfo progress)
    {
        if (IsDisposed || !IsBusy || _btnAction.Spinner || _btnAction.Progress == progress.Percentage)
        {
            return;
        }

        _btnAction.Progress = progress.Percentage;
        _btnAction.Text = $"{progress.Percentage}%";
        _lblStatus.Text = $"{progress.DownloadedBytes.ConvertBytesToMegabytes():0.#} MB / " +
            $"{progress.TotalBytes.ConvertBytesToMegabytes():0.#} MB";
    }

    private void LinkSecondary_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
    {
        if (IsBusy)
        {
            _download?.Cancel();
            return;
        }

        MacroDeck3UpgradeService.OpenDownloadPage();
    }
}
