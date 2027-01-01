using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using SuchByte.MacroDeck.DataTypes.FileDownloader;

namespace SuchByte.MacroDeck.Utils;

public class FileDownloader
{
    // A single shared client is reused for every download so we don't pay the connection
    // (DNS + TLS handshake) cost on every icon/file request and don't exhaust sockets.
    private static readonly HttpClient HttpClient = new();

    public static async Task DownloadFileAsync(string url,
        string destinationFileName,
        IProgress<DownloadProgressInfo>? progress = null,
        CancellationToken? cancellationToken = null)
    {
        var token = cancellationToken ?? CancellationToken.None;
        if (File.Exists(destinationFileName))
        {
            File.Delete(destinationFileName);
        }

        using var response = await HttpClient.GetAsync(url,
            HttpCompletionOption.ResponseHeadersRead,
            token);
        response.EnsureSuccessStatusCode();

        await using Stream contentStream = await response.Content.ReadAsStreamAsync(token),
            fileStream = new FileStream(destinationFileName,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                8192,
                true);
        var totalBytes = response.Content.Headers.ContentLength ?? -1L;
        var bytesDownloaded = 0L;
        var buffer = new byte[8192];
        int bytesRead;

        var stopwatch = new Stopwatch();
        stopwatch.Start();

        while ((bytesRead = await contentStream.ReadAsync(buffer, token)) != 0)
        {
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), token);
            bytesDownloaded += bytesRead;

            if (progress == null || totalBytes == -1)
            {
                continue;
            }

            var downloadSpeed = bytesDownloaded / stopwatch.Elapsed.TotalSeconds;
            progress.Report(new DownloadProgressInfo
            {
                TotalBytes = totalBytes,
                DownloadedBytes = bytesDownloaded,
                DownloadSpeed = downloadSpeed,
                Percentage = (int)Math.Round((double)bytesDownloaded / totalBytes * 100)
            });
        }

        stopwatch.Stop();
    }

    public static async Task<MemoryStream> DownloadImageAsync(string url, CancellationToken cancellationToken)
    {
        using var response = await HttpClient.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();

        var imageStream = new MemoryStream();
        await response.Content.CopyToAsync(imageStream, cancellationToken);
        imageStream.Position = 0;

        return imageStream;
    }

    public static async Task<T?> GetFromJsonAsync<T>(string url, CancellationToken cancellationToken)
    {
        return await HttpClient.GetFromJsonAsync<T>(url, cancellationToken);
    }
}
