using System.Globalization;
using MacroDeck.Sdk.Locale;
using MacroDeckHost.Widgets.EmailInbox;

namespace MacroDeckHost.Widgets.AiAgents;

internal sealed class AiAgentFormat
{
	private readonly EmailInboxFormat _times;

	public AiAgentFormat(TimeOfDayFormat time, TimeZoneInfo timeZone)
	{
		ArgumentNullException.ThrowIfNull(time);

		Culture = time.Culture;
		_times = new EmailInboxFormat(time, timeZone);
	}

	public CultureInfo Culture { get; }

	public EmailInboxTime Time(DateTimeOffset? instant, DateTimeOffset now)
	{
		return instant is { } value ? _times.Received(value, now) : EmailInboxTime.None;
	}
}
