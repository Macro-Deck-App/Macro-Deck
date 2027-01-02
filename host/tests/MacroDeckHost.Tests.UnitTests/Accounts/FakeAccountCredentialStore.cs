using MacroDeckHost.Application.Accounts;

namespace MacroDeckHost.Tests.UnitTests.Accounts;

internal sealed class FakeAccountCredentialStore : IAccountCredentialStore
{
	private readonly Lock _sync = new();

	private AccountCredential? _credential;
	private int _saves;
	private int _loads;
	private int _clears;

	public int SaveCount => Volatile.Read(ref _saves);

	public int LoadCount => Volatile.Read(ref _loads);

	public int ClearCount => Volatile.Read(ref _clears);

	public List<AccountCredential> Saved { get; } = [];

	/// <summary>Set by a test to hold the next <see cref="Save"/> open.</summary>
	public TaskCompletionSource? Gate { get; set; }

	public bool FailNextSave { get; set; }

	public TaskCompletionSource SaveEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

	public void Seed(AccountCredential credential)
	{
		lock (_sync)
		{
			_credential = credential;
		}
	}

	public Task<AccountCredential?> Load(CancellationToken cancellationToken = default)
	{
		Interlocked.Increment(ref _loads);
		lock (_sync)
		{
			return Task.FromResult(_credential);
		}
	}

	public async Task Save(AccountCredential credential, CancellationToken cancellationToken = default)
	{
		TaskCompletionSource? gate;
		lock (_sync)
		{
			gate = Gate;
			Gate = null;
		}

		SaveEntered.TrySetResult();

		if (gate is not null)
		{
			await gate.Task;
		}

		Interlocked.Increment(ref _saves);

		lock (_sync)
		{
			if (FailNextSave)
			{
				FailNextSave = false;
				throw new IOException("The credential store is unavailable.");
			}

			_credential = credential;
			Saved.Add(credential);
		}
	}

	public Task Clear(CancellationToken cancellationToken = default)
	{
		Interlocked.Increment(ref _clears);
		lock (_sync)
		{
			_credential = null;
		}

		return Task.CompletedTask;
	}
}
