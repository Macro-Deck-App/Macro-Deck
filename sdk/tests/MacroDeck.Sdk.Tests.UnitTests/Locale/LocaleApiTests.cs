using System.Globalization;
using MacroDeck.Sdk.Locale;

namespace MacroDeck.Sdk.Tests.UnitTests.Locale;

[TestFixture]
public class LocaleApiTests
{
	[Test]
	public async Task An_implementer_that_predates_the_language_answers_the_process_ui_culture()
	{
		ILocaleApi locale = new TimeFormatOnly();
		var previous = CultureInfo.CurrentUICulture;
		CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pt-BR");
		try
		{
			Assert.That((await locale.GetLanguageAsync()).Name, Is.EqualTo("pt-BR"));
		}
		finally
		{
			CultureInfo.CurrentUICulture = previous;
		}
	}

	[Test]
	public void An_implementer_that_predates_the_language_accepts_and_ignores_LanguageChanged_handlers()
	{
		ILocaleApi locale = new TimeFormatOnly();
		EventHandler<LanguageChangedEventArgs> handler = (_, _) =>
		{
		};

		Assert.DoesNotThrow(() =>
		{
			locale.LanguageChanged += handler;
			locale.LanguageChanged -= handler;
		});
	}

	[Test]
	public async Task The_local_locale_of_a_context_that_cannot_ask_macro_deck_answers_the_process_ui_culture()
	{
		ILocaleApi locale = LocalLocaleApi.Instance;

		Assert.That(await locale.GetLanguageAsync(), Is.EqualTo(CultureInfo.CurrentUICulture));
	}

	private sealed class TimeFormatOnly : ILocaleApi
	{
		public Task<TimeOfDayFormat> GetTimeOfDayFormatAsync(CancellationToken cancellationToken = default)
		{
			return Task.FromResult(new TimeOfDayFormat(CultureInfo.InvariantCulture, HourCycles.H23));
		}
	}
}
