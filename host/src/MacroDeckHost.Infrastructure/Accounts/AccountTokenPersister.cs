using MacroDeckHost.Application.Accounts;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Accounts;

/// <summary>
/// Serialises credential writes onto a single FIFO tail so a rotation can never overtake the rotation
/// before it. A queued write is never abandoned or cancelled: dropping a rotation mid-write is what
/// loses a refresh token permanently.
/// </summary>
public sealed class AccountTokenPersister : IDisposable
{
	private readonly IAccountCredentialStore _store;
	private readonly ILogger _logger;
	private readonly Lock _sync = new();

	private Task _tail = Task.CompletedTask;
	private bool _accepting = true;

	public AccountTokenPersister(IAccountCredentialStore store, ILogger logger)
	{
		_store = store;
		_logger = logger.ForContext<AccountTokenPersister>();
	}

	public Task<bool> EnqueueAndWaitAsync(AccountCredential credential)
	{
		lock (_sync)
		{
			if (!_accepting)
			{
				_logger.Warning("Ignoring a Macro Deck account credential rotation after persistence stopped");
				return Task.FromResult(false);
			}

			var mine = PersistAfterAsync(_tail, credential);
			_tail = mine;
			return mine;
		}
	}

	public Task<bool> EnqueueClearAndWaitAsync()
	{
		lock (_sync)
		{
			var mine = ClearAfterAsync(_tail);
			_tail = mine;
			return mine;
		}
	}

	public async Task FlushAsync()
	{
		Task tail;
		lock (_sync)
		{
			tail = _tail;
		}

		await tail;
	}

	public async Task CompleteAsync()
	{
		Task tail;
		lock (_sync)
		{
			_accepting = false;
			tail = _tail;
		}

		await tail;
	}

	public void Dispose()
	{
		lock (_sync)
		{
			_accepting = false;
		}
	}

	private async Task<bool> PersistAfterAsync(Task predecessor, AccountCredential credential)
	{
		// Callers enqueue while holding their own lock; the write must never start on their thread.
		await Task.Yield();
		await predecessor;

		try
		{
			await _store.Save(credential, CancellationToken.None);
			return true;
		}
		catch (Exception ex)
		{
			_logger.Error(ex, "Failed to persist the rotated Macro Deck account credential");
			return false;
		}
	}

	private async Task<bool> ClearAfterAsync(Task predecessor)
	{
		await Task.Yield();
		await predecessor;

		try
		{
			await _store.Clear(CancellationToken.None);
			return true;
		}
		catch (Exception ex)
		{
			_logger.Error(ex, "Failed to clear the stored Macro Deck account credential");
			return false;
		}
	}
}
