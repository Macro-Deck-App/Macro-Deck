using MacroDeckHost.Application.Accounts;

namespace MacroDeckHost.Tests.UnitTests.Accounts;

internal sealed class FakeAccountSuspensionFloor : IAccountSuspensionFloor
{
	public DateTimeOffset? NotBefore { get; set; }

	public Task<DateTimeOffset?> Read(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(NotBefore);
	}

	public Task Write(DateTimeOffset notBefore, CancellationToken cancellationToken = default)
	{
		NotBefore = notBefore;
		return Task.CompletedTask;
	}
}
