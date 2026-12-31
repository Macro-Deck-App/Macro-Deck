using System.Text.Json;
using MacroDeck.Plugin.Hosting.Integrations.HostApis;
using MacroDeck.Plugin.Hosting.Transport;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Errors;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;

namespace MacroDeck.Plugin.Hosting.Tests.UnitTests;

[TestFixture]
public class RemoteWidgetDataAndHistoryTests
{
	[Test]
	public async Task A_widgets_stored_data_arrives_as_the_host_answered_it()
	{
		var host = new ScriptedHost
		{
			Answer = (_, _) => JsonSerializer.SerializeToElement(new WidgetDataDto
				{
					WidgetId = "w1",
					WidgetTypeId = "com.example::chat",
					Data = JsonSerializer.SerializeToElement(new { allowModeration = false })
				},
				PluginProtocolJson.Options)
		};

		var data = await new RemoteWidgetApi(host,
				new PluginConnectionState(),
				new HostStateCache(new PluginConnectionState()))
			.GetWidgetDataAsync("w1");

		Assert.Multiple(() =>
		{
			Assert.That(host.Calls.Single(), Is.EqualTo((HostApis.Widgets, HostOperations.Widgets.GetData)));
			Assert.That(data?.WidgetTypeId, Is.EqualTo("com.example::chat"));
			Assert.That(data?.Data.GetProperty("allowModeration").GetBoolean(), Is.False);
		});
	}

	[Test]
	public async Task A_widgets_placement_arrives_as_the_host_answered_it()
	{
		var host = new ScriptedHost
		{
			Answer = (_, _) => JsonSerializer.SerializeToElement(new WidgetDataDto
				{
					WidgetId = "w1",
					WidgetTypeId = "com.example::board",
					Data = JsonSerializer.SerializeToElement(new { }),
					Placement = new WidgetGridPlacementDto
					{
						ProfileId = "p1",
						FolderId = "f1",
						Column = 3,
						Row = 1,
						ColumnSpan = 2,
						RowSpan = 1,
						FolderColumns = 8,
						FolderRows = 4,
						IsPinned = true
					}
				},
				PluginProtocolJson.Options)
		};

		var data = await new RemoteWidgetApi(host,
				new PluginConnectionState(),
				new HostStateCache(new PluginConnectionState()))
			.GetWidgetDataAsync("w1");

		Assert.That(data?.Placement,
			Is.EqualTo(new WidgetGridPlacement
			{
				ProfileId = "p1",
				FolderId = "f1",
				Column = 3,
				Row = 1,
				ColumnSpan = 2,
				RowSpan = 1,
				FolderColumns = 8,
				FolderRows = 4,
				IsPinned = true
			}));
	}

	[Test]
	public async Task A_macro_deck_that_predates_placement_answers_the_data_without_one()
	{
		var host = new ScriptedHost
		{
			Answer = (_, _) => JsonSerializer.SerializeToElement(new WidgetDataDto
				{
					WidgetId = "w1", WidgetTypeId = "com.example::board",
					Data = JsonSerializer.SerializeToElement(new { })
				},
				PluginProtocolJson.Options)
		};

		var data = await new RemoteWidgetApi(host,
				new PluginConnectionState(),
				new HostStateCache(new PluginConnectionState()))
			.GetWidgetDataAsync("w1");

		Assert.Multiple(() =>
		{
			Assert.That(data, Is.Not.Null);
			Assert.That(data?.Placement, Is.Null);
		});
	}

	[Test]
	public async Task A_widgets_push_raises_WidgetsChanged()
	{
		var cache = new HostStateCache(new PluginConnectionState());
		using var api = new RemoteWidgetApi(new ScriptedHost(), new PluginConnectionState(), cache);
		var raised = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		api.Lifecycle.WidgetsChanged += (_, _) => raised.TrySetResult();

		cache.Apply(WidgetsPush());
		await raised.Task.WaitAsync(TimeSpan.FromSeconds(5));

		Assert.That(raised.Task.IsCompletedSuccessfully, Is.True);
	}

	[Test]
	public async Task WidgetsChanged_handlers_subscribed_through_the_context_are_released_on_reinitialization()
	{
		var cache = new HostStateCache(new PluginConnectionState());
		using var api = new RemoteWidgetApi(new ScriptedHost(), new PluginConnectionState(), cache);
		var lifecycle = 0;
		var injected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		api.Lifecycle.WidgetsChanged += (_, _) => Interlocked.Increment(ref lifecycle);
		api.WidgetsChanged += (_, _) => injected.TrySetResult();

		api.ReleaseLifecycleHandlers();
		cache.Apply(WidgetsPush());
		await injected.Task.WaitAsync(TimeSpan.FromSeconds(5));

		Assert.That(Volatile.Read(ref lifecycle), Is.Zero);
	}

	[Test]
	public async Task A_macro_deck_without_widget_data_answers_none()
	{
		var host = new ScriptedHost { Failure = Unsupported() };

		var data = await new RemoteWidgetApi(host,
				new PluginConnectionState(),
				new HostStateCache(new PluginConnectionState()))
			.GetWidgetDataAsync("w1");

		Assert.That(data, Is.Null);
	}

	[Test]
	public async Task The_owned_widget_list_arrives_as_the_host_answered_it()
	{
		var host = new ScriptedHost
		{
			Answer = (_, _) => JsonSerializer.SerializeToElement(new WidgetsListOwnedResult
				{
					Widgets =
					[
						new OwnedWidgetDto { WidgetId = "w1", WidgetTypeId = "com.example::board" },
						new OwnedWidgetDto { WidgetId = "w2", WidgetTypeId = "com.example::dice" }
					],
					Truncated = true
				},
				PluginProtocolJson.Options)
		};

		var owned = await Widgets(host).GetOwnedWidgetsAsync();

		Assert.Multiple(() =>
		{
			Assert.That(host.Calls.Single(), Is.EqualTo((HostApis.Widgets, HostOperations.Widgets.ListOwned)));
			Assert.That(owned?.Widgets.Select(widget => (widget.WidgetId, widget.WidgetTypeId)),
				Is.EqualTo(new[] { ("w1", "com.example::board"), ("w2", "com.example::dice") }));
			Assert.That(owned?.IsTruncated, Is.True);
		});
	}

	[Test]
	public async Task A_macro_deck_without_the_owned_widget_list_answers_not_known()
	{
		var host = new ScriptedHost { Failure = Unsupported() };

		var owned = await Widgets(host).GetOwnedWidgetsAsync();

		Assert.That(owned, Is.Null);
	}

	[Test]
	public async Task The_owned_widget_list_is_reachable_through_the_context_view()
	{
		var host = new ScriptedHost
		{
			Answer = (_, _) => JsonSerializer.SerializeToElement(new WidgetsListOwnedResult { Widgets = [] },
				PluginProtocolJson.Options)
		};

		var owned = await Widgets(host).Lifecycle.GetOwnedWidgetsAsync();

		Assert.That(owned?.Widgets, Is.Empty);
	}

	[Test]
	public async Task A_widget_data_write_sends_the_widget_and_its_data_to_the_host()
	{
		var host = new ScriptedHost();

		var result = await Widgets(host).SetWidgetDataAsync("w1", JsonSerializer.SerializeToElement(new { count = 2 }));

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(host.Calls.Single(), Is.EqualTo((HostApis.Widgets, HostOperations.Widgets.SetData)));
			Assert.That(host.Arguments.Single(), Is.EqualTo("""{"widgetId":"w1","data":{"count":2}}"""));
		});
	}

	[TestCase(ProtocolErrorCodes.CapabilityUnsupported, WidgetDataWriteError.Unsupported)]
	[TestCase(ProtocolErrorCodes.WidgetNotFound, WidgetDataWriteError.NotFound)]
	[TestCase(ProtocolErrorCodes.WidgetNotOwned, WidgetDataWriteError.NotOwned)]
	[TestCase(ProtocolErrorCodes.WidgetDataInvalid, WidgetDataWriteError.InvalidData)]
	[TestCase(ProtocolErrorCodes.PayloadTooLarge, WidgetDataWriteError.TooLarge)]
	[TestCase(ProtocolErrorCodes.RateLimited, WidgetDataWriteError.RateLimited)]
	public async Task A_refused_widget_data_write_reports_why(string code, WidgetDataWriteError expected)
	{
		var host = new ScriptedHost { Failure = HostInvocationException.CreateNonRetryable(code, "/count: too small") };

		var result = await Widgets(host)
			.SetWidgetDataAsync("w1", JsonSerializer.SerializeToElement(new { count = -1 }));

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.False);
			Assert.That(result.Error, Is.EqualTo(expected));
			Assert.That(result.Message, Is.EqualTo("/count: too small"));
		});
	}

	[Test]
	public async Task A_widget_data_write_that_fails_for_another_reason_throws_as_every_host_call_does()
	{
		var host = new ScriptedHost
		{
			Failure = HostInvocationException.CreateNonRetryable(ProtocolErrorCodes.InternalError, "disk")
		};

		await Assert.ThrowsAsync<HostInvocationException>(()
			=> Widgets(host).SetWidgetDataAsync("w1", JsonSerializer.SerializeToElement(new { count = 1 })));
	}

	private static RemoteWidgetApi Widgets(ScriptedHost host)
	{
		return new RemoteWidgetApi(host, new PluginConnectionState(), new HostStateCache(new PluginConnectionState()));
	}

	[Test]
	public async Task A_history_window_reads_the_hosts_samples_and_closes_its_window_when_disposed()
	{
		var host = new ScriptedHost
		{
			Answer = (_, operation) => operation switch
			{
				HostOperations.Variables.HistoryOpen => JsonSerializer.SerializeToElement(
					new VariablesHistoryOpenResult { WindowId = "window-1" },
					PluginProtocolJson.Options),
				HostOperations.Variables.HistoryRead => JsonSerializer.SerializeToElement(
					new VariablesHistoryReadResult { Values = [1, null, 3] },
					PluginProtocolJson.Options),
				_ => null
			}
		};

		var window = await new RemoteVariableApi(host).OpenHistoryAsync("viewer_count", 40);
		var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		window.Changed += (_, _) => changed.TrySetResult();
		if (window.Values.Count == 0)
		{
			await changed.Task.WaitAsync(TimeSpan.FromSeconds(5));
		}

		var values = window.Values;
		await window.DisposeAsync();

		Assert.Multiple(() =>
		{
			Assert.That(values, Is.EqualTo(new double?[] { 1, null, 3 }));
			Assert.That(host.Calls[0], Is.EqualTo((HostApis.Variables, HostOperations.Variables.HistoryOpen)));
			Assert.That(host.Calls[^1], Is.EqualTo((HostApis.Variables, HostOperations.Variables.HistoryClose)));
		});
	}

	[Test]
	public async Task A_macro_deck_without_variable_history_reports_it_as_unsupported()
	{
		var host = new ScriptedHost { Failure = Unsupported() };

		var exception = await Assert.ThrowsAsync<VariableHistoryException>(()
			=> new RemoteVariableApi(host).OpenHistoryAsync("viewer_count", 40));

		Assert.That(exception!.ErrorCode, Is.EqualTo(VariableHistoryErrorCode.Unsupported));
	}

	[Test]
	public async Task A_name_that_is_not_the_plugins_own_variable_is_reported_as_not_owned()
	{
		var host = new ScriptedHost
		{
			Failure = HostInvocationException.CreateNonRetryable(ProtocolErrorCodes.InvalidPayload, "not yours")
		};

		var exception = await Assert.ThrowsAsync<VariableHistoryException>(()
			=> new RemoteVariableApi(host).OpenHistoryAsync("someone_elses_count", 40));

		Assert.That(exception!.ErrorCode, Is.EqualTo(VariableHistoryErrorCode.NotOwned));
	}

	private static ProtocolEnvelope WidgetsPush()
	{
		return new ProtocolEnvelope
		{
			Type = MessageTypes.HostState,
			Id = Guid.NewGuid().ToString(),
			Payload = JsonSerializer.SerializeToElement(new HostStatePayload
				{
					Api = HostApis.Widgets, Data = JsonSerializer.SerializeToElement(Array.Empty<object>())
				},
				PluginProtocolJson.Options)
		};
	}

	private static HostInvocationException Unsupported()
	{
		return HostInvocationException.CreateNonRetryable(ProtocolErrorCodes.CapabilityUnsupported, "no");
	}

	private sealed class ScriptedHost : IHostInvoker
	{
		private readonly Lock _gate = new();
		private readonly List<(string Api, string Operation)> _calls = [];
		private readonly List<string> _arguments = [];

		public IReadOnlyList<string> Arguments
		{
			get
			{
				lock (_gate)
				{
					return [.. _arguments];
				}
			}
		}

		public Func<string, string, JsonElement?> Answer { get; init; } = (_, _) => null;

		public Exception? Failure { get; init; }

		public IReadOnlyList<(string Api, string Operation)> Calls
		{
			get
			{
				lock (_gate)
				{
					return [.. _calls];
				}
			}
		}

		public Task<JsonElement?> InvokeAsync(
			string api,
			string operation,
			object? arguments,
			CancellationToken cancellationToken)
		{
			lock (_gate)
			{
				_calls.Add((api, operation));
				_arguments.Add(JsonSerializer.Serialize(arguments, PluginProtocolJson.Options));
			}

			return Failure is { } failure
				? Task.FromException<JsonElement?>(failure)
				: Task.FromResult(Answer(api, operation));
		}

		public bool TryComplete(ProtocolEnvelope result)
		{
			return false;
		}
	}
}
