using MacroDeckHost.Integrations.Steam.Variables;
using MacroDeckHost.Integrations.Steam.Widgets;

namespace MacroDeckHost.Tests.UnitTests.Steam;

[TestFixture]
internal sealed class SteamPlaytimeTests
{
	[TestCase(9, 0.2)]
	[TestCase(21, 0.4)]
	[TestCase(87, 1.5)]
	[TestCase(90, 1.5)]
	public void Playtime_variables_round_a_half_tenth_of_an_hour_up(long minutes, double hours)
	{
		Assert.That(SteamVariables.Hours(minutes), Is.EqualTo(hours));
	}

	[TestCase(9, "0.2")]
	[TestCase(21, "0.4")]
	[TestCase(60, "1")]
	[TestCase(6030, "101")]
	public void The_account_widget_shows_the_same_rounded_playtime(long minutes, string hours)
	{
		Assert.That(SteamAccountWidgetStates.Hours(minutes), Is.EqualTo(hours));
	}
}
