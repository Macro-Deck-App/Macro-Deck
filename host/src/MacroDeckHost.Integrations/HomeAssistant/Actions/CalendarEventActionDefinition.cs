using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.HomeAssistant.Connections;
using MacroDeckHost.Integrations.HomeAssistant.Protocol;
using MacroDeckHost.Localization;

namespace MacroDeckHost.Integrations.HomeAssistant.Actions;

internal sealed class CalendarEventActionDefinition : IDynamicOptionsActionDefinition
{
	internal const string CalendarParameterName = "calendar";
	internal const string TitleParameterName = "title";
	internal const string StartsInParameterName = "startsIn";
	internal const string DurationParameterName = "duration";
	internal const string AllDayParameterName = "allDay";
	internal const string DescriptionParameterName = "description";
	internal const string LocationParameterName = "location";

	private const string CalendarDomain = "calendar";
	private const int CreateEventFeature = 1;
	private const double MinimumDurationMilliseconds = 60_000;
	private const double DefaultDurationMilliseconds = 3_600_000;

	private readonly Func<HomeAssistantConnection?> _resolver;
	private readonly TimeProvider _time;

	public CalendarEventActionDefinition(Func<HomeAssistantConnection?> resolver, TimeProvider time)
	{
		_resolver = resolver;
		_time = time;
	}

	public string Id => "create-calendar-event";

	public LocalizedText Name => AppStrings.Integrations.HomeAssistant.Actions.CalendarEvent.Name();

	public LocalizedText Description => AppStrings.Integrations.HomeAssistant.Actions.CalendarEvent.Description();

	public IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		ActionParameter.Autocomplete(CalendarParameterName,
			AppStrings.Integrations.HomeAssistant.Actions.CalendarEvent.CalendarLabel(),
			required: true),
		ActionParameter.Text(TitleParameterName,
			AppStrings.Integrations.HomeAssistant.Actions.CalendarEvent.TitleLabel(),
			required: true),
		ActionParameter.Duration(StartsInParameterName,
			AppStrings.Integrations.HomeAssistant.Actions.CalendarEvent.StartsInLabel(),
			AppStrings.Integrations.HomeAssistant.Actions.CalendarEvent.StartsInDescription(),
			0,
			defaultMilliseconds: 0),
		ActionParameter.Duration(DurationParameterName,
			AppStrings.Integrations.HomeAssistant.Actions.CalendarEvent.DurationLabel(),
			AppStrings.Integrations.HomeAssistant.Actions.CalendarEvent.DurationDescription(),
			MinimumDurationMilliseconds,
			defaultMilliseconds: DefaultDurationMilliseconds),
		ActionParameter.Toggle(AllDayParameterName,
			AppStrings.Integrations.HomeAssistant.Actions.CalendarEvent.AllDayLabel(),
			AppStrings.Integrations.HomeAssistant.Actions.CalendarEvent.AllDayDescription()),
		ActionParameter.MultilineText(DescriptionParameterName,
			AppStrings.Integrations.HomeAssistant.Actions.CalendarEvent.DescriptionLabel()),
		ActionParameter.Text(LocationParameterName,
			AppStrings.Integrations.HomeAssistant.Actions.CalendarEvent.LocationLabel())
	];

	public IActionExecutor CreateExecutor()
	{
		return new Executor(_resolver, _time);
	}

	public Task<DynamicOptionsResult> GetDynamicOptionsAsync(
		DynamicOptionsContext context,
		CancellationToken cancellationToken)
	{
		return Task.FromResult(HomeAssistantOptions.Entities(_resolver(),
			context.Filter,
			CalendarDomain,
			CanCreateEvents));
	}

	internal static bool CanCreateEvents(HomeAssistantEntityState state)
	{
		return int.TryParse(state.ReadAttribute("supported_features"),
				NumberStyles.Integer,
				CultureInfo.InvariantCulture,
				out var features)
			&& (features & CreateEventFeature) != 0;
	}

	private sealed class Executor : IActionExecutor
	{
		private readonly Func<HomeAssistantConnection?> _resolver;
		private readonly TimeProvider _time;

		public Executor(Func<HomeAssistantConnection?> resolver, TimeProvider time)
		{
			_resolver = resolver;
			_time = time;
		}

		public async Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
		{
			if (!HomeAssistantServiceCall.TryConnect(_resolver, out var connection, out var rejection))
			{
				return rejection;
			}

			if (!HomeAssistantServiceCall.TryEntity(connection,
				HomeAssistantActionValues.ReadText(context.Parameters, CalendarParameterName),
				out var entityId,
				out var rejected))
			{
				return rejected;
			}

			if (HomeAssistantActionValues.ReadText(context.Parameters, TitleParameterName) is not { } title)
			{
				return ActionResult.Failed(ActionErrorCodes.InvalidParameter,
					AppStrings.Integrations.HomeAssistant.Errors.CalendarEventTitleMissing());
			}

			var startsIn = Math.Max(0,
				HomeAssistantActionValues.ReadNumber(context.Parameters, StartsInParameterName) ?? 0);
			var duration = HomeAssistantActionValues.ReadNumber(context.Parameters, DurationParameterName)
				?? DefaultDurationMilliseconds;
			if (duration <= 0)
			{
				return ActionResult.Failed(ActionErrorCodes.InvalidParameter,
					AppStrings.Integrations.HomeAssistant.Errors.CalendarEventDurationInvalid());
			}

			var start = TimeZoneInfo.ConvertTime(_time.GetUtcNow().AddMilliseconds(startsIn), _time.LocalTimeZone);
			var data = new Dictionary<string, object?>(StringComparer.Ordinal) { ["summary"] = title };
			if (HomeAssistantActionValues.ReadBool(context.Parameters, AllDayParameterName))
			{
				var day = DateOnly.FromDateTime(start.DateTime);
				var days = Math.Max(1, (int)Math.Ceiling(TimeSpan.FromMilliseconds(duration).TotalDays));
				data["start_date"] = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
				data["end_date"] = day.AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			}
			else
			{
				data["start_date_time"] = start.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
				data["end_date_time"] = TimeZoneInfo.ConvertTime(start.AddMilliseconds(duration), _time.LocalTimeZone)
					.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
			}

			if (HomeAssistantActionValues.ReadText(context.Parameters, DescriptionParameterName) is { } description)
			{
				data["description"] = description;
			}

			if (HomeAssistantActionValues.ReadText(context.Parameters, LocationParameterName) is { } location)
			{
				data["location"] = location;
			}

			return await HomeAssistantServiceCall.ExecuteAsync(connection,
				CalendarDomain,
				"create_event",
				HomeAssistantServiceCall.Target(entityId),
				data,
				context.CancellationToken);
		}
	}
}
