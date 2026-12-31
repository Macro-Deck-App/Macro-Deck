using System.Globalization;
using System.Text.Json;
using MacroDeck.Plugin.Hosting;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Plugin.Testing.Fakes;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Locale;
using MacroDeck.Sdk.Storage;

namespace MacroDeck.Plugin.Testing.Tests.UnitTests;

[TestFixture]
public class A37StorageLocaleAndHttpFakeTests
{
	private static readonly string[] _french = ["fr-FR"];
	private static readonly string[] _japanese = ["ja-JP"];

	[Test]
	public async Task A_seeded_damaged_key_reads_as_unreadable_until_it_is_written()
	{
		var storage = new FakeIntegrationStorage();
		storage.SetUnreadable("state.json");

		var before = await storage.ReadAsync("state.json");
		await storage.WriteAsync("state.json", "{}");
		var after = await storage.ReadAsync("state.json");

		Assert.Multiple(() =>
		{
			Assert.That(before.Status, Is.EqualTo(IntegrationStorageReadStatus.Unreadable));
			Assert.That(after.Content, Is.EqualTo("{}"));
		});
	}

	[Test]
	public async Task A_copy_the_validator_refuses_reads_as_unreadable()
	{
		var storage = new FakeIntegrationStorage();
		storage.Set("state.json", "not json");

		var read = await storage.ReadAsync("state.json", content => content.StartsWith('{'));

		Assert.That(read.Status, Is.EqualTo(IntegrationStorageReadStatus.Unreadable));
	}

	[Test]
	public async Task The_fake_refuses_the_keys_macro_deck_refuses()
	{
		await Assert.ThrowsAsync<ArgumentException>(() => new FakeIntegrationStorage().WriteAsync("../escape", "{}"));
	}

	[Test]
	public async Task An_integration_under_the_harness_uses_the_contexts_storage_locale_and_user_agent()
	{
		var integration = new RecordingIntegration();
		await using var harness = PluginTestHarness.Create(builder => builder.RegisterIntegration(_ => integration));
		harness.Context.Storage.Set("greeting.txt", "hello");
		harness.Context.Locale.TimeOfDayFormat
			= new TimeOfDayFormat(CultureInfo.GetCultureInfo("en-US"), HourCycles.H12);
		harness.Context.Http.UserAgent = "Test/1.0";

		await harness.InitializeIntegrationsAsync();

		Assert.Multiple(() =>
		{
			Assert.That(integration.Greeting, Is.EqualTo("hello"));
			Assert.That(integration.Time, Does.Match(@"^3:05\sPM$"));
			Assert.That(integration.UserAgent, Is.EqualTo("Test/1.0"));
			Assert.That(harness.Context.Storage.Get("seen.txt"), Is.EqualTo("yes"));
		});
	}

	[Test]
	public async Task The_fakes_language_is_the_time_formats_culture_until_set_and_a_change_is_raised_once()
	{
		var locale = new FakeLocaleApi
			{ TimeOfDayFormat = new TimeOfDayFormat(CultureInfo.GetCultureInfo("de-DE"), HourCycles.H23) };
		ILocaleApi api = locale;
		var raised = new List<string>();
		api.LanguageChanged += (_, args) => raised.Add(args.Language.Name);

		var before = await api.GetLanguageAsync();
		locale.ChangeLanguage(CultureInfo.GetCultureInfo("fr-FR"));
		locale.ChangeLanguage(CultureInfo.GetCultureInfo("fr-FR"));
		var after = await api.GetLanguageAsync();

		Assert.Multiple(() =>
		{
			Assert.That(before.Name, Is.EqualTo("de-DE"));
			Assert.That(after.Name, Is.EqualTo("fr-FR"));
			Assert.That(raised, Is.EqualTo(_french));
		});
	}

	[Test]
	public async Task An_integration_under_the_harness_reads_the_language_and_hears_it_change()
	{
		var integration = new LanguageIntegration();
		await using var harness = PluginTestHarness.Create(builder => builder.RegisterIntegration(_ => integration));
		harness.Context.Locale.Language = CultureInfo.GetCultureInfo("de-DE");

		await harness.InitializeIntegrationsAsync();
		harness.Context.Locale.ChangeLanguage(CultureInfo.GetCultureInfo("ja-JP"));

		Assert.Multiple(() =>
		{
			Assert.That(integration.Initial, Is.EqualTo("de-DE"));
			Assert.That(integration.Changes, Is.EqualTo(_japanese));
		});
	}

	[Test]
	public async Task The_test_host_answers_the_language_request_with_the_language_and_not_the_time_format()
	{
		var integration = new LanguageIntegration();
		await using var host = await MacroDeckTestHost.StartAsync();
		var builder = MacroDeckPlugin.CreatePlugin();
		builder.RegisterIntegration(_ => integration);
		await using var plugin = await host.HostAsync(builder);
		await host.WaitForSessionAsync();

		var deadline = DateTime.UtcNow.AddSeconds(10);
		while (integration.Initial is null && DateTime.UtcNow < deadline)
		{
			await Task.Delay(20);
		}

		var request = host.Messages.OfType(MessageTypes.HostInvoke)
			.Single(message => message.Envelope.Payload!.Value
					.Deserialize<HostInvokePayload>(PluginProtocolJson.Options)!.Operation
				== HostOperations.Locale.Language);
		var answer = host.Messages.WithCorrelationId(request.Envelope.Id)
			.Single(message => message.Envelope.Type == MessageTypes.HostResult)
			.Envelope.Payload!.Value.Deserialize<HostResultPayload>(PluginProtocolJson.Options)!.Data!.Value;

		Assert.Multiple(() =>
		{
			Assert.That(answer.TryGetProperty("culture", out _), Is.True);
			Assert.That(answer.TryGetProperty("hourCycle", out _), Is.False);
		});
	}

	private sealed class LanguageIntegration : IPluginIntegration
	{
		public string? Initial { get; private set; }

		public List<string> Changes { get; } = [];

		public IReadOnlyList<IActionDefinition> Actions => [];

		public async Task InitializeAsync(IIntegrationContext context)
		{
			context.Locale.LanguageChanged += (_, args) => Changes.Add(args.Language.Name);
			Initial = (await context.Locale.GetLanguageAsync()).Name;
		}

		public Task ShutdownAsync()
		{
			return Task.CompletedTask;
		}
	}

	private sealed class RecordingIntegration : IPluginIntegration
	{
		public string? Greeting { get; private set; }

		public string? Time { get; private set; }

		public string? UserAgent { get; private set; }

		public IReadOnlyList<IActionDefinition> Actions => [];

		public async Task InitializeAsync(IIntegrationContext context)
		{
			Greeting = (await context.Storage.ReadAsync("greeting.txt")).Content;
			await context.Storage.WriteAsync("seen.txt", "yes");
			Time = (await context.Locale.GetTimeOfDayFormatAsync()).Format(new TimeOnly(15, 5));
			UserAgent = context.Http.UserAgent;
		}

		public Task ShutdownAsync()
		{
			return Task.CompletedTask;
		}
	}
}
