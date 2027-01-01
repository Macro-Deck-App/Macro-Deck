using System.Text;
using MacroDeckHost.Application.Themes;

namespace MacroDeckHost.Application.Mcp.Assets;

public sealed class McpThemeAssetHolders : IThemeAssetHolders
{
	private readonly IMcpJournal _journal;

	public McpThemeAssetHolders(IMcpJournal journal)
	{
		_journal = journal;
	}

	public IReadOnlySet<string>? HeldAssets()
	{
		if (!_journal.TryReadBatches(out var batches))
		{
			return null;
		}

		return batches.Where(batch => !batch.Undone)
			.SelectMany(batch => batch.Items)
			.Where(item => item.Entity == McpEntities.Theme)
			.Select(item => item.Before is { } before
				? ThemeDocumentReader.Read(Encoding.UTF8.GetBytes(before.GetRawText())).Document
				: null)
			.OfType<ThemeDocument>()
			.SelectMany(ThemeAssets.Uses)
			.Select(use => use.File)
			.ToHashSet(StringComparer.Ordinal);
	}
}
