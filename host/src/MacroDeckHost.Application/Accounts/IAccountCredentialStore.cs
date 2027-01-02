namespace MacroDeckHost.Application.Accounts;

public sealed record AccountCredential(
	string RefreshToken,
	string Subject,
	string? CachedDisplayName,
	string? CachedPictureUrl,
	DateTimeOffset IssuedAtUtc);

public interface IAccountCredentialStore
{
	Task<AccountCredential?> Load(CancellationToken cancellationToken = default);

	Task Save(AccountCredential credential, CancellationToken cancellationToken = default);

	Task Clear(CancellationToken cancellationToken = default);
}
