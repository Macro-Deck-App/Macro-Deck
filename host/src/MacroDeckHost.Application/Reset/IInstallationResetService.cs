using MacroDeckHost.Domain.Common;

namespace MacroDeckHost.Application.Reset;

public enum InstallationResetError
{
	NotLocked,
	NotStored,
	ResetPending
}

public interface IInstallationResetService
{
	bool Pending { get; }

	Task<Result<InstallationResetError>> Request(CancellationToken cancellationToken = default);

	Task<Result<InstallationResetError>> Withdraw(CancellationToken cancellationToken = default);
}
