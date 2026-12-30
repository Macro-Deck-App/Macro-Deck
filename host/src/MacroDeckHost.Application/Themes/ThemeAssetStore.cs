using System.Security.Cryptography;
using System.Text.RegularExpressions;
using MacroDeckHost.Application.Paths;
using Serilog;

namespace MacroDeckHost.Application.Themes;

public sealed partial class ThemeAssetStore : IThemeAssetStore
{
	private const string DirectoryName = "assets";

	private readonly string _directory;
	private readonly IThemeImageProcessor _images;
	private readonly ILogger _logger;

	public ThemeAssetStore(IMacroDeckPaths paths, IThemeImageProcessor images, ILogger logger)
	{
		_directory = Path.Combine(paths.ThemesDirectory, DirectoryName);
		_images = images;
		_logger = logger.ForContext<ThemeAssetStore>();
	}

	public string? Add(ReadOnlyMemory<byte> content, ThemeAssetKind kind)
	{
		if (content.Length > ThemePackageLimits.MaxAssetBytes
			|| _images.ReadExtension(content, kind) is not { } extension)
		{
			return null;
		}

		var name = Convert.ToHexStringLower(SHA256.HashData(content.Span)) + extension;
		var path = Path.Combine(_directory, name);
		if (File.Exists(path))
		{
			// Clean-up goes by age, so an asset that is used again has to look new.
			File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
			return name;
		}

		Directory.CreateDirectory(_directory);
		var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
		try
		{
			File.WriteAllBytes(temporary, content.Span);
			File.Move(temporary, path, true);
		}
		finally
		{
			File.Delete(temporary);
		}

		return name;
	}

	public long? Size(string name)
	{
		return Find(name) is { Exists: true } file ? file.Length : null;
	}

	public byte[]? Read(string name)
	{
		return Find(name) is { Exists: true } file ? File.ReadAllBytes(file.FullName) : null;
	}

	public Stream? OpenRead(string name)
	{
		return Find(name) is { Exists: true } file ? file.OpenRead() : null;
	}

	public void RemoveUnused(IReadOnlySet<string> used, DateTime unusedSinceUtc)
	{
		if (!Directory.Exists(_directory))
		{
			return;
		}

		foreach (var file in new DirectoryInfo(_directory).EnumerateFiles()
			.Where(file => !used.Contains(file.Name) && file.LastWriteTimeUtc < unusedSinceUtc))
		{
			try
			{
				file.Delete();
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				_logger.Warning(exception, "The unused theme asset {File} cannot be removed", file.Name);
			}
		}
	}

	private FileInfo? Find(string name)
	{
		return NameRegex().IsMatch(name) ? new FileInfo(Path.Combine(_directory, name)) : null;
	}

	[GeneratedRegex(@"^[0-9a-f]{64}\.(png|jpg)\z")]
	private static partial Regex NameRegex();
}
