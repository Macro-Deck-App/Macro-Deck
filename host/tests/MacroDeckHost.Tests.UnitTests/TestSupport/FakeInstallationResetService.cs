using MacroDeckHost.Application.Reset;
using MacroDeckHost.Domain.Common;

namespace MacroDeckHost.Tests.UnitTests.TestSupport;

internal sealed class FakeInstallationResetService : IInstallationResetService
{
	public bool Pending { get; set; }

	public bool WithdrawFails { get; set; }

	public Task<Result<InstallationResetError>> Request(CancellationToken cancellationToken = default)
	{
		Pending = true;

		return Task.FromResult(Result.Ok<InstallationResetError>());
	}

	public Task<Result<InstallationResetError>> Withdraw(CancellationToken cancellationToken = default)
	{
		if (WithdrawFails)
		{
			return Task.FromResult(Result.Fail(InstallationResetError.ResetPending));
		}

		Pending = false;

		return Task.FromResult(Result.Ok<InstallationResetError>());
	}
}
