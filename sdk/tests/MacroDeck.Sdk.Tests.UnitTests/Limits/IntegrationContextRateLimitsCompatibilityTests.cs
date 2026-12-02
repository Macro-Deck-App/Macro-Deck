using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Decks;
using MacroDeck.Sdk.Events;
using MacroDeck.Sdk.Limits;
using MacroDeck.Sdk.Notifications;
using MacroDeck.Sdk.Scripts;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;

namespace MacroDeck.Sdk.Tests.UnitTests.Limits;

[TestFixture]
public class IntegrationContextRateLimitsCompatibilityTests
{
	[Test]
	public void A_context_written_before_rate_limits_existed_reports_every_budget_unknown()
	{
		IIntegrationContext context = new ContextWrittenBeforeRateLimits();

		Assert.Multiple(() =>
		{
			Assert.That(context.RateLimits, Is.SameAs(HostRateLimits.Unknown));
			Assert.That(context.RateLimits.HostCallbacks, Is.Null);
			Assert.That(context.RateLimits.UiResourceRegistrations, Is.Null);
		});
	}

	private sealed class ContextWrittenBeforeRateLimits : IIntegrationContext
	{
		public IVariableApi Variables => throw new NotSupportedException();

		public IUserVariableApi UserVariables => throw new NotSupportedException();

		public IIntegrationConfig Config => throw new NotSupportedException();

		public IDeckNavigator Deck => throw new NotSupportedException();

		public IScriptApi Scripts => throw new NotSupportedException();

		public IWidgetApi Widgets => throw new NotSupportedException();

		public IEventPublisher Events => throw new NotSupportedException();

		public IUserNotifier Notifications => throw new NotSupportedException();
	}
}
