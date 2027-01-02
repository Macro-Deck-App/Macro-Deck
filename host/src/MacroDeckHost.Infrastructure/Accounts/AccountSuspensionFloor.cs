using System.Globalization;
using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Infrastructure.Accounts;

public sealed class AccountSuspensionFloor : IAccountSuspensionFloor
{
	private readonly IServiceScopeFactory _scopeFactory;

	public AccountSuspensionFloor(IServiceScopeFactory scopeFactory)
	{
		_scopeFactory = scopeFactory;
	}

	public async Task<DateTimeOffset?> Read(CancellationToken cancellationToken = default)
	{
		using var scope = _scopeFactory.CreateScope();
		var preferences = scope.ServiceProvider.GetRequiredService<IAppPreferenceRepository>();
		var value = (await preferences.GetByKey(AppPreferenceService.AccountSuspensionRetryNotBeforeKey))?.Value;

		return DateTimeOffset.TryParse(value,
			CultureInfo.InvariantCulture,
			DateTimeStyles.RoundtripKind,
			out var parsed)
			? parsed
			: null;
	}

	public async Task Write(DateTimeOffset notBefore, CancellationToken cancellationToken = default)
	{
		using var scope = _scopeFactory.CreateScope();
		var preferences = scope.ServiceProvider.GetRequiredService<IAppPreferenceRepository>();

		await preferences.SetValue(AppPreferenceService.AccountSuspensionRetryNotBeforeKey,
			notBefore.ToString("O", CultureInfo.InvariantCulture));
	}
}
