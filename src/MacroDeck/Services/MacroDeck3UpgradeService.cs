using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using Serilog;
using SuchByte.MacroDeck.DataTypes.FileDownloader;
using SuchByte.MacroDeck.DataTypes.Updater;
using SuchByte.MacroDeck.StartupConfig;
using SuchByte.MacroDeck.Utils;

namespace SuchByte.MacroDeck.Services;

/// <summary>
/// Finds, downloads and installs the newest generation of Macro Deck next to this installation.
/// </summary>
public static class MacroDeck3UpgradeService
{
    public const string DownloadPageUrl = "https://macro-deck.app/download";

    private const string ReleaseFeedUrl = "https://updater.macro-deck.app/releases/latest-windows.json";
    private const string InstallerHost = "github.com";
    private const string InstallerPathPrefix = "/Macro-Deck-App/Macro-Deck/releases/download/";
    private const string Publisher = "Manuel Mayer";
    private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Macro Deck";

    // Shows the installer's progress without any questions and starts Macro Deck afterwards.
    private const string InstallerArguments = "/P /R";

    private static readonly ILogger Logger = Log.ForContext(typeof(MacroDeck3UpgradeService));

    public static async Task<MacroDeckRelease> GetLatestReleaseAsync(CancellationToken cancellationToken)
    {
        var manifest = await FileDownloader.GetFromJsonAsync<JsonElement>(ReleaseFeedUrl, cancellationToken);
        return ParseManifest(manifest);
    }

    public static MacroDeckRelease ParseManifest(JsonElement manifest)
    {
        var version = manifest.GetProperty("version").GetString();
        var url = manifest.GetProperty("platforms").GetProperty("windows-x86_64").GetProperty("url").GetString();

        if (string.IsNullOrWhiteSpace(version) ||
            !Uri.TryCreate(url, UriKind.Absolute, out var installerUrl) ||
            !IsTrustedInstallerUrl(installerUrl))
        {
            throw new InvalidOperationException("The release feed does not point to an official Macro Deck installer");
        }

        return new MacroDeckRelease(version, installerUrl);
    }

    public static async Task<string> DownloadInstallerAsync(MacroDeckRelease release,
        IProgress<DownloadProgressInfo> progress,
        CancellationToken cancellationToken)
    {
        var path = Path.Combine(ApplicationPaths.TempDirectoryPath, "macro-deck-upgrade.exe");
        await FileDownloader.DownloadFileAsync(release.InstallerUrl.AbsoluteUri, path, progress, cancellationToken);
        return path;
    }

    public static async Task InstallAsync(string installerPath)
    {
        using var process = await Task.Run(() => StartVerifiedInstaller(installerPath));
        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"The installer exited with code {process.ExitCode}");
        }

        Logger.Information("The newest generation of Macro Deck was installed");
    }

    public static string? FindInstalledExecutable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(UninstallKeyPath);
        var directory = (key?.GetValue("InstallLocation") as string)?.Trim('"');
        if (string.IsNullOrWhiteSpace(directory))
        {
            return null;
        }

        var executable = Path.Combine(directory, "MacroDeck.exe");
        return File.Exists(executable) ? executable : null;
    }

    public static void Start(string executablePath)
    {
        Process.Start(new ProcessStartInfo(executablePath) { UseShellExecute = true })?.Dispose();
    }

    public static void OpenDownloadPage()
    {
        Process.Start(new ProcessStartInfo(DownloadPageUrl) { UseShellExecute = true })?.Dispose();
    }

    private static bool IsTrustedInstallerUrl(Uri url)
    {
        return url.Scheme == Uri.UriSchemeHttps &&
            url.Host == InstallerHost &&
            url.IsDefaultPort &&
            url.AbsolutePath.StartsWith(InstallerPathPrefix, StringComparison.Ordinal) &&
            url.AbsolutePath.EndsWith("-setup.exe", StringComparison.Ordinal);
    }

    private static Process StartVerifiedInstaller(string installerPath)
    {
        // The open handle keeps the file from being replaced between the check and the start.
        using var fileLock = new FileStream(installerPath, FileMode.Open, FileAccess.Read, FileShare.Read);

        if (!AuthenticodeVerifier.IsSignedBy(installerPath, Publisher))
        {
            throw new InvalidOperationException("The installer is not signed by the Macro Deck publisher");
        }

        return Process.Start(new ProcessStartInfo(installerPath, InstallerArguments) { UseShellExecute = false }) ??
            throw new InvalidOperationException("The installer could not be started");
    }
}
