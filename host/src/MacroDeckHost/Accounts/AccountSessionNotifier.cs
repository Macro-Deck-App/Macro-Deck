using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Accounts;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Accounts;

/// <summary>Bridges session transitions onto the UI transport. Clients re-fetch the session themselves,
/// so the notification stays empty.</summary>
public sealed class AccountSessionNotifier : IHostedService, IDisposable
{
	internal static readonly TimeSpan AvatarRevalidationInterval = TimeSpan.FromHours(1);

	private readonly IAccountSessionService _sessionService;
	private readonly IAccountAvatarCache _avatarCache;
	private readonly IUiTransport _transport;
	private readonly TimeProvider _timeProvider;
	private readonly ILogger _logger;
	private readonly CancellationTokenSource _stopping = new();

	private Task? _revalidationLoop;

	public AccountSessionNotifier(
		IAccountSessionService sessionService,
		IAccountAvatarCache avatarCache,
		IUiTransport transport,
		TimeProvider timeProvider,
		ILogger logger)
	{
		_sessionService = sessionService;
		_avatarCache = avatarCache;
		_transport = transport;
		_timeProvider = timeProvider;
		_logger = logger.ForContext<AccountSessionNotifier>();
	}

	public Task StartAsync(CancellationToken cancellationToken)
	{
		_sessionService.SessionChanged += OnSessionChanged;
		_avatarCache.VersionChanged += OnAvatarChanged;
		_revalidationLoop = Task.Run(() => RevalidatePeriodically(_stopping.Token), CancellationToken.None);

		return Task.CompletedTask;
	}

	public async Task StopAsync(CancellationToken cancellationToken)
	{
		_sessionService.SessionChanged -= OnSessionChanged;
		_avatarCache.VersionChanged -= OnAvatarChanged;
		await _stopping.CancelAsync();

		if (_revalidationLoop is { } loop)
		{
			await loop;
		}
	}

	public void Dispose()
	{
		_stopping.Dispose();
	}

	private void OnSessionChanged(object? sender, AccountSessionSnapshot snapshot)
	{
		_ = _transport.SendToGroup(UiAdminGroups.Admin, new AccountSessionChangedNotification());

		// Raised from inside the session's Publish, so the revalidation must never run on this call.
		if (snapshot.Account is not null)
		{
			_ = Task.Run(RevalidateAvatar, CancellationToken.None);
		}
	}

	private void OnAvatarChanged(object? sender, EventArgs e)
	{
		_ = _transport.SendToGroup(UiAdminGroups.Admin, new AccountSessionChangedNotification());
	}

	private async Task RevalidatePeriodically(CancellationToken cancellationToken)
	{
		while (!cancellationToken.IsCancellationRequested)
		{
			try
			{
				await Task.Delay(AvatarRevalidationInterval, _timeProvider, cancellationToken);
			}
			catch (OperationCanceledException)
			{
				return;
			}

			if (_sessionService.Current.Account is not null)
			{
				await RevalidateAvatar();
			}
		}
	}

	private async Task RevalidateAvatar()
	{
		try
		{
			await _avatarCache.Revalidate(_stopping.Token);
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception ex)
		{
			_logger.Warning(ex, "The Macro Deck account avatar could not be revalidated");
		}
	}
}
