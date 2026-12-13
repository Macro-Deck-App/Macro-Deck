using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using MacroDeck.Sdk.Calendar;

namespace MacroDeckHost.Integrations.HomeAssistant.Protocol;

internal sealed class HomeAssistantCalendarApi : IDisposable
{
	private static readonly TimeSpan _defaultTimeout = TimeSpan.FromSeconds(15);

	private readonly HttpClient _http;

	public HomeAssistantCalendarApi()
		: this(IntegrationHttp.CreateClient(_defaultTimeout))
	{
	}

	internal HomeAssistantCalendarApi(HttpClient http)
	{
		_http = http;
	}

	public async Task<IReadOnlyList<CalendarInfo>> GetCalendarsAsync(
		Uri baseUri,
		string token,
		CancellationToken cancellationToken)
	{
		using var document = await GetJsonAsync(new Uri(baseUri, "api/calendars"), token, cancellationToken);

		var calendars = new List<CalendarInfo>();
		if (document.RootElement.ValueKind != JsonValueKind.Array)
		{
			return calendars;
		}

		foreach (var entry in document.RootElement.EnumerateArray())
		{
			if (ReadString(entry, "entity_id") is not { Length: > 0 } entityId)
			{
				continue;
			}

			calendars.Add(new CalendarInfo
			{
				Id = entityId,
				Name = ReadString(entry, "name") is { Length: > 0 } name ? name : entityId
			});
		}

		return calendars;
	}

	public async Task<IReadOnlyList<CalendarEvent>> GetEventsAsync(
		Uri baseUri,
		string token,
		string calendarId,
		DateTimeOffset from,
		DateTimeOffset to,
		CancellationToken cancellationToken)
	{
		var path = "api/calendars/"
			+ Uri.EscapeDataString(calendarId)
			+ "?start="
			+ Uri.EscapeDataString(FormatInstant(from))
			+ "&end="
			+ Uri.EscapeDataString(FormatInstant(to));
		using var document = await GetJsonAsync(new Uri(baseUri, path), token, cancellationToken);

		var events = new List<CalendarEvent>();
		if (document.RootElement.ValueKind != JsonValueKind.Array)
		{
			return events;
		}

		foreach (var entry in document.RootElement.EnumerateArray())
		{
			if (HomeAssistantCalendarEvents.Parse(entry, calendarId) is { } calendarEvent)
			{
				events.Add(calendarEvent);
			}
		}

		return events;
	}

	public void Dispose()
	{
		_http.Dispose();
	}

	private async Task<JsonDocument> GetJsonAsync(Uri uri, string token, CancellationToken cancellationToken)
	{
		using var request = new HttpRequestMessage(HttpMethod.Get, uri);
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
		request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

		using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
		response.EnsureSuccessStatusCode();

		await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
		return await JsonDocument.ParseAsync(stream, default, cancellationToken).ConfigureAwait(false);
	}

	private static string FormatInstant(DateTimeOffset value)
	{
		return value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
	}

	private static string? ReadString(JsonElement element, string name)
	{
		return element.ValueKind == JsonValueKind.Object
			&& element.TryGetProperty(name, out var value)
			&& value.ValueKind == JsonValueKind.String
				? value.GetString()
				: null;
	}
}
