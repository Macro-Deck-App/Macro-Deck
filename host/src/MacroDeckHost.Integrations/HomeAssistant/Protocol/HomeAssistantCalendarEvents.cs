using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MacroDeck.Sdk.Calendar;

namespace MacroDeckHost.Integrations.HomeAssistant.Protocol;

internal static class HomeAssistantCalendarEvents
{
	private const string StartFormat = "yyyyMMdd'T'HHmmss'Z'";

	private const int StampLength = 16;

	public static CalendarEvent? Parse(JsonElement entry, string calendarId)
	{
		if (entry.ValueKind != JsonValueKind.Object
			|| ReadTime(entry, "start") is not { } start
			|| ReadTime(entry, "end") is not { } end)
		{
			return null;
		}

		var title = ReadString(entry, "summary") ?? string.Empty;
		var location = ReadString(entry, "location");

		return new CalendarEvent
		{
			Id = BuildId(start.Value, ReadString(entry, "uid"), ReadString(entry, "recurrence_id"), title, end.Value),
			CalendarId = calendarId,
			Title = title,
			Start = start.Value,
			End = end.Value,
			IsAllDay = start.IsDate,
			Location = location,
			Description = ReadString(entry, "description"),
			MeetingUrl = Uri.TryCreate(location, UriKind.Absolute, out var url)
				&& (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps)
					? url.AbsoluteUri
					: null
		};
	}

	public static DateTimeOffset? StartOf(string eventId)
	{
		return eventId.Length >= StampLength
			&& DateTimeOffset.TryParseExact(eventId[..StampLength],
				StartFormat,
				CultureInfo.InvariantCulture,
				DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
				out var start)
				? start
				: null;
	}

	private static string BuildId(
		DateTimeOffset start,
		string? uid,
		string? recurrenceId,
		string title,
		DateTimeOffset end)
	{
		var stamp = start.UtcDateTime.ToString(StartFormat, CultureInfo.InvariantCulture);
		if (uid is { Length: > 0 })
		{
			return recurrenceId is { Length: > 0 } ? $"{stamp}_{uid}_{recurrenceId}" : $"{stamp}_{uid}";
		}

		var key = string.Join('\n',
			title,
			start.ToString("O", CultureInfo.InvariantCulture),
			end.ToString("O", CultureInfo.InvariantCulture));
		var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
		return $"{stamp}_{hash[..16]}";
	}

	private static EventTime? ReadTime(JsonElement entry, string name)
	{
		if (!entry.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Object)
		{
			return null;
		}

		if (ReadString(value, "dateTime") is { } dateTime
			&& DateTimeOffset.TryParse(dateTime, CultureInfo.InvariantCulture, DateTimeStyles.None, out var instant))
		{
			return new EventTime(instant, false);
		}

		if (ReadString(value, "date") is { } date
			&& DateOnly.TryParseExact(date,
				"yyyy-MM-dd",
				CultureInfo.InvariantCulture,
				DateTimeStyles.None,
				out var day))
		{
			return new EventTime(new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), true);
		}

		return null;
	}

	private static string? ReadString(JsonElement element, string name)
	{
		return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
			? value.GetString()
			: null;
	}

	private readonly record struct EventTime(DateTimeOffset Value, bool IsDate);
}
