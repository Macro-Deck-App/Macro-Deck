using System.Net;
using System.Text.Json;
using MacroDeck.Sdk.Calendar;
using MacroDeck.Sdk.Logging;
using MacroDeckHost.Integrations.HomeAssistant.Protocol;
using Serilog;

namespace MacroDeckHost.Integrations.HomeAssistant.Providers;

internal sealed class HomeAssistantCalendars : IDisposable
{
	private static readonly ILogger _logger =
		IntegrationLog.For<HomeAssistantCalendars>(HomeAssistantIntegration.IntegrationId);

	private static readonly TimeSpan _lookupMargin = TimeSpan.FromDays(1);
	private static readonly TimeSpan _probeTimeout = TimeSpan.FromSeconds(3);

	private readonly HomeAssistantCalendarApi _api;
	private readonly Func<bool> _connectionSeesCalendars;
	private readonly Func<string, CancellationToken, Task> _rememberCalendars;

	private volatile Account? _account;

	public HomeAssistantCalendars(
		HomeAssistantCalendarApi api,
		Func<bool> connectionSeesCalendars,
		Func<string, CancellationToken, Task> rememberCalendars)
	{
		_api = api;
		_connectionSeesCalendars = connectionSeesCalendars;
		_rememberCalendars = rememberCalendars;
	}

	public IReadOnlyList<CalendarAccount> Accounts => _account is { } account
		&& (account.HasCalendars || _connectionSeesCalendars())
			? [new CalendarAccount { Id = account.Id, DisplayName = HomeAssistantIntegration.BrandName }]
			: [];

	public void Use(string? accountId, Uri? baseUri, string? token, bool hasCalendars)
	{
		_account = accountId is { Length: > 0 } && baseUri is not null && token is { Length: > 0 }
			? new Account(accountId, baseUri, token, hasCalendars)
			: null;
	}

	public async Task<bool?> ProbeAsync(Uri baseUri, string token, CancellationToken cancellationToken)
	{
		using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeout.CancelAfter(_probeTimeout);
		try
		{
			return (await _api.GetCalendarsAsync(baseUri, token, timeout.Token)).Count > 0;
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			return null;
		}
		catch (Exception exception) when (exception is HttpRequestException or JsonException)
		{
			_logger.Warning(exception, "Home Assistant did not answer which calendars it has");
			return null;
		}
	}

	public async Task<IReadOnlyList<CalendarInfo>> GetCalendarsAsync(
		string accountId,
		CancellationToken cancellationToken)
	{
		var account = Require(accountId);
		var calendars = await _api.GetCalendarsAsync(account.BaseUri, account.Token, cancellationToken);
		if (calendars.Count > 0 && !account.HasCalendars && MarkHasCalendars(account))
		{
			await _rememberCalendars(account.Id, cancellationToken);
		}

		return calendars;
	}

	public async Task<IReadOnlyList<CalendarEvent>> GetEventsAsync(
		string accountId,
		CalendarEventQuery query,
		CancellationToken cancellationToken)
	{
		var account = Require(accountId);
		var calendarIds = query.CalendarIds.Count > 0
			? query.CalendarIds
			: (await _api.GetCalendarsAsync(account.BaseUri, account.Token, cancellationToken))
			.Select(calendar => calendar.Id)
			.ToList();

		var events = new List<CalendarEvent>();
		HttpRequestException? lastMissing = null;
		var read = 0;
		foreach (var calendarId in calendarIds.Distinct(StringComparer.Ordinal))
		{
			try
			{
				events.AddRange(await _api.GetEventsAsync(account.BaseUri,
					account.Token,
					calendarId,
					query.From,
					query.To,
					cancellationToken));
				read++;
			}
			catch (HttpRequestException exception) when (exception.StatusCode is HttpStatusCode.BadRequest)
			{
				_logger.Warning(exception,
					"Home Assistant no longer has calendar {CalendarId}; skipping it",
					calendarId);
				lastMissing = exception;
			}
		}

		if (read == 0 && lastMissing is not null)
		{
			throw lastMissing;
		}

		return events;
	}

	public async Task<CalendarEvent?> GetEventAsync(
		string accountId,
		string calendarId,
		string eventId,
		CancellationToken cancellationToken)
	{
		var account = Require(accountId);
		if (HomeAssistantCalendarEvents.StartOf(eventId) is not { } start)
		{
			return null;
		}

		IReadOnlyList<CalendarEvent> events;
		try
		{
			events = await _api.GetEventsAsync(account.BaseUri,
				account.Token,
				calendarId,
				start - _lookupMargin,
				start + _lookupMargin,
				cancellationToken);
		}
		catch (HttpRequestException exception) when (exception.StatusCode is HttpStatusCode.BadRequest)
		{
			return null;
		}

		return events.FirstOrDefault(calendarEvent
			=> string.Equals(calendarEvent.Id, eventId, StringComparison.Ordinal));
	}

	public void Dispose()
	{
		_api.Dispose();
	}

	private Account Require(string accountId)
	{
		return _account is { } account && string.Equals(account.Id, accountId, StringComparison.Ordinal)
			? account
			: throw new InvalidOperationException($"Home Assistant has no calendar account '{accountId}'.");
	}

	private bool MarkHasCalendars(Account account)
	{
		var updated = account with { HasCalendars = true };
		return ReferenceEquals(Interlocked.CompareExchange(ref _account, updated, account), account);
	}

	private sealed record Account(string Id, Uri BaseUri, string Token, bool HasCalendars);
}
