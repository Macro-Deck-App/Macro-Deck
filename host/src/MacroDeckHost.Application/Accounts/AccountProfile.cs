namespace MacroDeckHost.Application.Accounts;

public sealed record AccountProfile(
	string Subject,
	string DisplayName,
	string? PictureUrl,
	string? CreatorUsername,
	IReadOnlyList<string> Roles);
