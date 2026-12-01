namespace MacroDeck.Sdk.Widgets;

/// <summary>Why an <see cref="IWidgetApi.SetWidgetDataAsync" /> write was refused. Nothing is stored in any
/// of these cases.</summary>
public enum WidgetDataWriteError
{
	/// <summary>The host cannot write widget data: the interface default, or a Macro Deck that predates the
	/// operation.</summary>
	Unsupported,

	/// <summary>No widget has this id.</summary>
	NotFound,

	/// <summary>The widget's type is provided by another integration or by Macro Deck itself.</summary>
	NotOwned,

	/// <summary>The data is not a JSON object, violates the type's declared data schema, or references a
	/// secret the widget did not already reference.</summary>
	InvalidData,

	/// <summary>The data is larger than the host accepts.</summary>
	TooLarge,

	/// <summary>The integration is writing widget data too quickly; try again later.</summary>
	RateLimited
}

/// <summary>Outcome of <see cref="IWidgetApi.SetWidgetDataAsync" />.</summary>
/// <param name="Success">Whether the data was stored.</param>
/// <param name="Error">Why it was not, when <paramref name="Success" /> is <c>false</c>.</param>
/// <param name="Message">The host's diagnostic text for a refusal, for logs only. Not localized.</param>
public sealed record WidgetDataWriteResult(bool Success, WidgetDataWriteError? Error, string? Message)
{
	public static WidgetDataWriteResult Succeeded()
	{
		return new WidgetDataWriteResult(true, null, null);
	}

	public static WidgetDataWriteResult Failed(WidgetDataWriteError error, string? message = null)
	{
		return new WidgetDataWriteResult(false, error, message);
	}
}
