using System.Globalization;
using System.Security.Cryptography;
using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Application.Secrets;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Accounts;

public sealed class SecretServiceAccountCredentialStore : IAccountCredentialStore
{
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly AccountEndpoints _endpoints;
	private readonly ILogger _logger;

	public SecretServiceAccountCredentialStore(
		IServiceScopeFactory scopeFactory,
		AccountEndpoints endpoints,
		ILogger logger)
	{
		_scopeFactory = scopeFactory;
		_endpoints = endpoints;
		_logger = logger.ForContext<SecretServiceAccountCredentialStore>();
	}

	public async Task<AccountCredential?> Load(CancellationToken cancellationToken = default)
	{
		// ISecretService and IAppPreferenceRepository are scoped over the DbContext, so every operation
		// owns a scope of its own rather than capturing one in this singleton.
		using var scope = _scopeFactory.CreateScope();
		var preferences = scope.ServiceProvider.GetRequiredService<IAppPreferenceRepository>();
		var secrets = scope.ServiceProvider.GetRequiredService<ISecretService>();

		var secretId = await ReadSecretId(preferences);
		if (secretId is null)
		{
			return null;
		}

		// A refresh token from another issuer can never be redeemed here, and must not be sent to try.
		if (await ReadValue(preferences, AppPreferenceService.AccountCredentialIssuerKey) != _endpoints.Issuer)
		{
			_logger.Information("Dropped a Macro Deck account credential issued by a previous identity provider");
			await DropPointer(preferences, secrets, secretId.Value);
			return null;
		}

		string? refreshToken;
		try
		{
			refreshToken = await secrets.Resolve(secretId.Value);
		}
		catch (CryptographicException)
		{
			// A rotated or lost Data Protection key leaves the stored ciphertext unreadable forever; the
			// pointer is dropped so the session reports itself signed out instead of failing every load.
			refreshToken = null;
		}

		if (string.IsNullOrEmpty(refreshToken))
		{
			_logger.Warning("The stored Macro Deck account credential could not be resolved and was dropped");
			await DropPointer(preferences, secrets, secretId.Value);
			return null;
		}

		var subject = await ReadValue(preferences, AppPreferenceService.AccountCredentialSubjectKey);
		if (subject is null)
		{
			await DropPointer(preferences, secrets, secretId.Value);
			return null;
		}

		return new AccountCredential(refreshToken,
			subject,
			await ReadValue(preferences, AppPreferenceService.AccountCredentialCachedDisplayNameKey),
			await ReadValue(preferences, AppPreferenceService.AccountCredentialCachedPictureUrlKey),
			await ReadTimestamp(preferences) ?? DateTimeOffset.UnixEpoch);
	}

	public async Task Save(AccountCredential credential, CancellationToken cancellationToken = default)
	{
		using var scope = _scopeFactory.CreateScope();
		var preferences = scope.ServiceProvider.GetRequiredService<IAppPreferenceRepository>();
		var secrets = scope.ServiceProvider.GetRequiredService<ISecretService>();

		var secretId = await ReadSecretId(preferences);
		if (secretId is null || !await secrets.Replace(secretId.Value, credential.RefreshToken))
		{
			var created = await secrets.Create(credential.RefreshToken, SecretKind.ConnectCredential);
			await preferences.SetValue(AppPreferenceService.AccountCredentialSecretIdKey, created.ToString("D"));
		}

		await preferences.SetValue(AppPreferenceService.AccountCredentialIssuerKey, _endpoints.Issuer);
		await preferences.SetValue(AppPreferenceService.AccountCredentialSubjectKey, credential.Subject);
		await preferences.SetValue(AppPreferenceService.AccountCredentialCachedDisplayNameKey,
			credential.CachedDisplayName ?? string.Empty);
		await preferences.SetValue(AppPreferenceService.AccountCredentialCachedPictureUrlKey,
			credential.CachedPictureUrl ?? string.Empty);
		await preferences.SetValue(AppPreferenceService.AccountCredentialIssuedAtKey,
			credential.IssuedAtUtc.ToString("O", CultureInfo.InvariantCulture));
	}

	public async Task Clear(CancellationToken cancellationToken = default)
	{
		using var scope = _scopeFactory.CreateScope();
		var preferences = scope.ServiceProvider.GetRequiredService<IAppPreferenceRepository>();
		var secrets = scope.ServiceProvider.GetRequiredService<ISecretService>();

		var secretId = await ReadSecretId(preferences);
		if (secretId is not null)
		{
			await secrets.Delete(secretId.Value);
		}

		await preferences.SetValue(AppPreferenceService.AccountCredentialSecretIdKey, string.Empty);
		await preferences.SetValue(AppPreferenceService.AccountCredentialSubjectKey, string.Empty);
		await preferences.SetValue(AppPreferenceService.AccountCredentialCachedDisplayNameKey, string.Empty);
		await preferences.SetValue(AppPreferenceService.AccountCredentialCachedPictureUrlKey, string.Empty);
		await preferences.SetValue(AppPreferenceService.AccountCredentialIssuedAtKey, string.Empty);
		await preferences.SetValue(AppPreferenceService.AccountCredentialIssuerKey, string.Empty);
	}

	private static async Task DropPointer(
		IAppPreferenceRepository preferences,
		ISecretService secrets,
		Guid secretId)
	{
		await secrets.Delete(secretId);
		await preferences.SetValue(AppPreferenceService.AccountCredentialSecretIdKey, string.Empty);
		await preferences.SetValue(AppPreferenceService.AccountCredentialSubjectKey, string.Empty);
		await preferences.SetValue(AppPreferenceService.AccountCredentialCachedDisplayNameKey, string.Empty);
		await preferences.SetValue(AppPreferenceService.AccountCredentialCachedPictureUrlKey, string.Empty);
		await preferences.SetValue(AppPreferenceService.AccountCredentialIssuedAtKey, string.Empty);
		await preferences.SetValue(AppPreferenceService.AccountCredentialIssuerKey, string.Empty);
	}

	private static async Task<Guid?> ReadSecretId(IAppPreferenceRepository preferences)
	{
		var value = await ReadValue(preferences, AppPreferenceService.AccountCredentialSecretIdKey);

		return Guid.TryParse(value, out var parsed) ? parsed : null;
	}

	private static async Task<string?> ReadValue(IAppPreferenceRepository preferences, string key)
	{
		var value = (await preferences.GetByKey(key))?.Value;

		return string.IsNullOrEmpty(value) ? null : value;
	}

	private static async Task<DateTimeOffset?> ReadTimestamp(IAppPreferenceRepository preferences)
	{
		return DateTimeOffset.TryParse(await ReadValue(preferences, AppPreferenceService.AccountCredentialIssuedAtKey),
			CultureInfo.InvariantCulture,
			DateTimeStyles.RoundtripKind,
			out var parsed)
			? parsed
			: null;
	}
}
