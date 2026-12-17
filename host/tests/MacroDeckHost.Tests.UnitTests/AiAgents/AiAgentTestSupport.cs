using System.Text;
using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.AiAgents;
using MacroDeck.Sdk.Ui;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Model.Events;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Plugins.IconPacks;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Application.Ui.Sessions.InProcess;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;
using MacroDeckHost.Tests.UnitTests.Delegation;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using MacroDeckHost.Tests.UnitTests.Ui.Sessions;
using MacroDeckHost.Widgets.AiAgents;
using Serilog.Core;

namespace MacroDeckHost.Tests.UnitTests.AiAgents;

internal class FakeAiAgents(string id) : IIntegration, IAiAgentSessionControlProvider, IAiAgentInteractionProvider,
	IAiAgentUsageProvider
{
	public string Id { get; } = id;

	public LocalizedText Name => Id + " integration";

	public string Version => "1.0.0";

	public string ProviderName { get; init; } = string.Empty;

	public string? AccentColor { get; init; }

	public bool IsInitialized => true;

	public IReadOnlyList<IActionDefinition> Actions => [];

	public IReadOnlyList<AiAgentSession> Sessions { get; set; } = [];

	public IReadOnlyList<AiAgentRequest> Requests { get; set; } = [];

	public IReadOnlyList<AiAgentUsageAccount> Accounts { get; set; } = [];

	public Func<Task>? BeforeSessions { get; set; }

	public Func<Task>? BeforeRequests { get; set; }

	public Func<Task>? BeforeUsage { get; set; }

	public int RequestReads;

	public int UsageReads;

	public List<AiAgentResponse> Responses { get; } = [];

	public List<string> Commands { get; } = [];

	public Func<Task<AiAgentCommandResult>> Reply { get; set; } = () => Task.FromResult(AiAgentCommandResult.Accepted);

	public event EventHandler<AiAgentChangedEventArgs>? Changed;

	public async Task<IReadOnlyList<AiAgentSession>> GetSessionsAsync(CancellationToken cancellationToken)
	{
		await (BeforeSessions?.Invoke() ?? Task.CompletedTask);
		return Sessions;
	}

	public async Task<IReadOnlyList<AiAgentRequest>> GetPendingRequestsAsync(CancellationToken cancellationToken)
	{
		var requests = Requests;
		Interlocked.Increment(ref RequestReads);
		await (BeforeRequests?.Invoke() ?? Task.CompletedTask);
		return requests;
	}

	public async Task<IReadOnlyList<AiAgentUsageAccount>> GetUsageAsync(CancellationToken cancellationToken)
	{
		Interlocked.Increment(ref UsageReads);
		await (BeforeUsage?.Invoke() ?? Task.CompletedTask);
		return Accounts;
	}

	public Task<AiAgentCommandResult> RespondAsync(AiAgentResponse response, CancellationToken cancellationToken)
	{
		lock (Responses)
		{
			Responses.Add(response);
		}

		return Reply();
	}

	public Task<AiAgentCommandResult> SendPromptAsync(
		string sessionId,
		string prompt,
		CancellationToken cancellationToken)
	{
		Commands.Add($"{sessionId}:{prompt}");
		return Reply();
	}

	public Task<AiAgentCommandResult> ControlSessionAsync(
		string sessionId,
		AiAgentSessionControl control,
		CancellationToken cancellationToken)
	{
		Commands.Add($"{sessionId}:{control}");
		return Reply();
	}

	public Task InitializeAsync(IIntegrationContext context)
	{
		return Task.CompletedTask;
	}

	public Task ShutdownAsync()
	{
		return Task.CompletedTask;
	}

	public void RaiseChanged(AiAgentDataSection? section = null)
	{
		Changed?.Invoke(this, new AiAgentChangedEventArgs(section));
	}
}

internal sealed class FakeRemoteAiAgents(string id, params string[] features) : FakeAiAgents(id), IRemoteAiAgentSource
{
	public IReadOnlyList<string> AiAgentFeatures { get; } = features;

	public async Task<AiAgentRequestPage> ReadRequestsAsync(CancellationToken cancellationToken)
	{
		return new AiAgentRequestPage(await GetPendingRequestsAsync(cancellationToken), false);
	}
}

internal sealed class AiAgentWorld : IDisposable
{
	public const string Client = "client-1";

	public AiAgentWorld(params IIntegration[] integrations)
	{
		Integrations = new ConfigurableIntegrationRegistry(integrations);
		Registry = new AiAgentRegistry(Integrations, Signal);
		Hub = new AiAgentHub(Registry, Ledger, Signal, Time, Logger.None);
		Policy = new AiAgentWidgetCommandPolicy(Widgets);
		Coordinator = new AiAgentCoordinator(Hub, Registry, Ledger, Lock, Policy, Time, Logger.None);
		Provider = new AiAgentUiProvider(Hub,
			Coordinator,
			Policy,
			new AiAgentDialogs(Interactions, Logger.None),
			new UiResourceStore(),
			Time,
			CalendarWidgetHarness.ScopeFactory(),
			TestLocalization.SampleText,
			Logger.None,
			TimeZoneInfo.Utc,
			Integrations,
			PluginIcons);
		WidgetId = Widgets.Add(AiAgentWidgetTypes.Overview, new { });
	}

	public FakeTimeProvider Time { get; } = new() { Now = AiAgentTesting.Noon };

	public FakePluginIcons PluginIcons { get; } = new();

	public ConfigurableIntegrationRegistry Integrations { get; }

	public AiAgentSyncSignal Signal { get; } = new();

	public AiAgentRequestLedger Ledger { get; } = new();

	public AiAgentRegistry Registry { get; }

	public AiAgentHub Hub { get; }

	public FakeHostLockState Lock { get; } = new();

	public FakeWidgetData Widgets { get; } = new();

	public AiAgentWidgetCommandPolicy Policy { get; }

	public AiAgentCoordinator Coordinator { get; }

	public RecordingUiInteractionsFactory Interactions { get; } = new();

	public AiAgentUiProvider Provider { get; }

	public Guid WidgetId { get; }

	public Task SyncAsync(string? integrationId = null, AiAgentDataSection? section = null)
	{
		return PumpAsync(integrationId is null ? Hub.RefreshAllAsync() : Hub.RefreshAsync(integrationId, section));
	}

	public async Task PumpAsync(Task task)
	{
		await PumpUntilAsync(() => task.IsCompleted, "The AI agent data was never read.");
		await task;
	}

	public async Task PumpUntilAsync(Func<bool> condition, string failure)
	{
		var deadline = DateTime.UtcNow.AddSeconds(10);

		while (!condition())
		{
			Assert.That(DateTime.UtcNow, Is.LessThan(deadline), failure);

			if (Time.ActiveDueTimes.Any(due => due <= Time.Now + AiAgentHub.CoalesceWindow))
			{
				Time.Advance(AiAgentHub.CoalesceWindow);
			}

			await Task.Delay(1);
		}
	}

	public Task<AiAgentCommandReport> RespondAsync(string requestRef, AiAgentResponseKind kind)
	{
		return Coordinator.RespondAsync(WidgetId, requestRef, new AiAgentAnswer(kind));
	}

	public async Task<IUiSession> OpenWidgetAsync(string widgetType, object data, bool sample = false)
	{
		return (await Provider.CreateSessionAsync(new UiSessionRequest
			{
				Surface = CalendarWidgetHarness.WidgetSurface(widgetType, data, sample),
				UiModelVersion = 1
			},
			CancellationToken.None))!;
	}

	public async Task<IUiSession> OpenDialogAsync(string viewId, string target, Guid? widgetId = null)
	{
		return (await Provider.CreateSessionAsync(new UiSessionRequest
			{
				Surface = new UiSurface
				{
					Kind = UiSurfaceKinds.Dialog,
					SessionMode = UiSessionModes.Exclusive,
					Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
					{
						[UiDialogSurfaceAttributes.ModalId] = JsonSerializer.SerializeToElement("modal-1"),
						[UiDialogSurfaceAttributes.ViewId] = JsonSerializer.SerializeToElement(viewId),
						[UiDialogSurfaceAttributes.Data] = JsonSerializer.SerializeToElement(new
							{ widgetId = (widgetId ?? WidgetId).ToString(), @ref = target })
					}
				},
				UiModelVersion = 1
			},
			CancellationToken.None))!;
	}

	public Task<IUiSession> OpenRequestAsync(string requestRef, Guid? widgetId = null)
	{
		return OpenDialogAsync(AiAgentDialogs.RequestViewId, requestRef, widgetId);
	}

	public void Dispose()
	{
		Coordinator.Dispose();
		Hub.Dispose();
		Registry.Dispose();
	}
}

internal sealed class FakeIconAgents(string id) : FakeAiAgents(id), IIntegrationIconProvider
{
	public string IconMimeType => "image/svg+xml";

	public string Svg { get; init; } = "<svg xmlns=\"http://www.w3.org/2000/svg\"/>";

	public byte[] GetIcon()
	{
		return Encoding.UTF8.GetBytes(Svg);
	}
}

internal sealed class FakePluginIcons : IPluginIconUiResources
{
	public Dictionary<(string PluginId, string Key, string Name), UiResource> Icons { get; } = [];

	public Task<PluginIconResourceResult> GetHandleAsync(
		string pluginId,
		string key,
		string name,
		CancellationToken cancellationToken)
	{
		return Task.FromResult(Icons.TryGetValue((pluginId, key, name), out var handle)
			? new PluginIconResourceResult(PluginIconResourceStatus.Found, handle)
			: new PluginIconResourceResult(PluginIconResourceStatus.NotFound));
	}

	public Task<PluginIconResourceResult> GetHandleAsync(Guid iconId, CancellationToken cancellationToken)
	{
		return Task.FromResult(new PluginIconResourceResult(PluginIconResourceStatus.NotFound));
	}

	public Task<UiResourceContent?> TryGetAsync(string resourceId, CancellationToken cancellationToken)
	{
		return Task.FromResult<UiResourceContent?>(null);
	}
}

internal sealed class FakeWidgetData : IWidgetDataReader
{
	private readonly Dictionary<string, WidgetDataSnapshot> _widgets = new(StringComparer.Ordinal);

	public Guid Add(string widgetType, object data)
	{
		var id = Guid.NewGuid();
		Set(id, widgetType, data);
		return id;
	}

	public void Set(Guid id, string widgetType, object data)
	{
		_widgets[id.ToString()] = new WidgetDataSnapshot(id.ToString(),
			widgetType,
			JsonSerializer.SerializeToElement(data));
	}

	public void Remove(Guid id)
	{
		_widgets.Remove(id.ToString());
	}

	public WidgetDataSnapshot? Read(string ownerId, string widgetId)
	{
		return _widgets.GetValueOrDefault(widgetId);
	}

	public IReadOnlyList<OwnedWidget> ListOwned(string ownerId)
	{
		return [];
	}
}

internal static class AiAgentTesting
{
	public static readonly DateTimeOffset Noon = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

	public static AiAgentSession Session(string id, AiAgentSessionStatus status = AiAgentSessionStatus.Running)
	{
		return new AiAgentSession { Id = id, Title = "Session " + id, Status = status };
	}

	public static AiAgentRequest Request(
		string id,
		AiAgentRequestKind kind = AiAgentRequestKind.Approval,
		params string[] options)
	{
		return new AiAgentRequest
		{
			Id = id,
			Kind = kind,
			Title = "Request " + id,
			Options = [.. options.Select(option => new AiAgentRequestOption { Id = option, Label = "Pick " + option })]
		};
	}

	public static AiAgentUsageAccount Account(string id, params AiAgentUsageLimit[] limits)
	{
		return new AiAgentUsageAccount { Id = id, Name = "Account " + id, Limits = limits };
	}

	public static void PressAs(IUiSession session, string nodeId, string client = AiAgentWorld.Client)
	{
		((IOriginAwareUiSession)session).Dispatch(new UiEvent { NodeId = nodeId, Name = UiComponentEvents.Press },
			client);
	}

	public static void Type(IUiSession session, UiNode field, string text)
	{
		session.Dispatch(new UiEvent
		{
			NodeId = field.Id,
			Name = UiComponentEvents.Change,
			Data = JsonSerializer.SerializeToElement(text)
		});
	}

	public static bool IsInteractive(UiNode node)
	{
		return node.Properties.TryGetValue(UiComponentProperties.Events, out var events)
			&& events.GetArrayLength() > 0;
	}
}
