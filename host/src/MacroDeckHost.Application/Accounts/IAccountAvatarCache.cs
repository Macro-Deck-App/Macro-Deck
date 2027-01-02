namespace MacroDeckHost.Application.Accounts;

public sealed record AccountAvatar(Stream Content, string ContentType);

public interface IAccountAvatarCache
{
	event EventHandler? VersionChanged;

	string? Version { get; }

	/// <summary>
	/// Opens the signed-in account's avatar, fetching and caching it on first use. Returns null when the
	/// account has no picture claim or the upstream image is gone - never a placeholder.
	/// </summary>
	Task<AccountAvatar?> GetAvatar(CancellationToken cancellationToken = default);

	Task Revalidate(CancellationToken cancellationToken = default);
}
