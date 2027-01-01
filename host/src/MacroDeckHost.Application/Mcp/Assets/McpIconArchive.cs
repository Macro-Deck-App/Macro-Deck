using System.Globalization;
using MacroDeckHost.Application.Icons;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Domain.Entities;
using Serilog;

namespace MacroDeckHost.Application.Mcp.Assets;

public interface IMcpIconArchive
{
	Task Store(Guid archiveId, IReadOnlyList<IconEntity> icons);

	Task Restore(Guid archiveId, IReadOnlyList<IconEntity> icons);

	void Prune(IReadOnlySet<Guid> kept);
}

public sealed class McpIconArchive : IMcpIconArchive
{
	private const string FileExtension = ".webp";

	private readonly string _directory;
	private readonly IIconStorage _storage;
	private readonly ILogger _logger;

	public McpIconArchive(IMacroDeckPaths paths, IIconStorage storage, ILogger logger)
	{
		_directory = DirectoryOf(paths);
		_storage = storage;
		_logger = logger.ForContext<McpIconArchive>();
	}

	public static string DirectoryOf(IMacroDeckPaths paths)
	{
		return Path.Combine(McpDataDirectory.Of(paths), "deleted-icons");
	}

	public async Task Store(Guid archiveId, IReadOnlyList<IconEntity> icons)
	{
		foreach (var icon in icons)
		{
			var directory = DirectoryOf(archiveId, icon.Id);
			foreach (var variant in _storage.ListVariants(icon.PackId, icon.Id))
			{
				await using var source = _storage.OpenVariant(icon.PackId, icon.Id, variant)
					?? throw new FileNotFoundException("An icon picture is missing.", variant);
				Directory.CreateDirectory(directory);
				await using var target = File.Create(Path.Combine(directory, variant + FileExtension));
				await source.CopyToAsync(target);
			}
		}
	}

	public async Task Restore(Guid archiveId, IReadOnlyList<IconEntity> icons)
	{
		foreach (var icon in icons)
		{
			var directory = DirectoryOf(archiveId, icon.Id);
			if (!Directory.Exists(directory))
			{
				continue;
			}

			foreach (var path in Directory.EnumerateFiles(directory, "*" + FileExtension))
			{
				await using var content = File.OpenRead(path);
				await _storage.WriteVariant(icon.PackId,
					icon.Id,
					Path.GetFileNameWithoutExtension(path),
					content,
					CancellationToken.None);
			}
		}
	}

	public void Prune(IReadOnlySet<Guid> kept)
	{
		if (!Directory.Exists(_directory))
		{
			return;
		}

		foreach (var directory in Directory.EnumerateDirectories(_directory)
			.Where(directory => !Guid.TryParse(Path.GetFileName(directory), out var id) || !kept.Contains(id))
			.ToList())
		{
			try
			{
				Directory.Delete(directory, true);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				_logger.Warning(exception, "Icons kept for MCP undo could not be removed");
			}
		}
	}

	private string DirectoryOf(Guid archiveId, Guid iconId)
	{
		return Path.Combine(_directory,
			archiveId.ToString("N", CultureInfo.InvariantCulture),
			iconId.ToString("N", CultureInfo.InvariantCulture));
	}
}
