using System.Text.Json;
using MacroDeck.Plugin.Protocol.Capabilities;
using MacroDeck.Plugin.Protocol.Capabilities.Actions;
using MacroDeck.Plugin.Protocol.Capabilities.AiAgents;
using MacroDeck.Plugin.Protocol.Capabilities.Calendar;
using MacroDeck.Plugin.Protocol.Capabilities.EmailInbox;
using MacroDeck.Plugin.Protocol.Capabilities.Migration;
using MacroDeck.Plugin.Protocol.Capabilities.MusicPlayer;
using MacroDeck.Plugin.Protocol.Capabilities.Ui;
using MacroDeck.Plugin.Protocol.Capabilities.VirtualProfiles;
using MacroDeck.Plugin.Protocol.Capabilities.Weather;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Errors;
using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Migration;
using MacroDeckHost.Application.Plugins.Capabilities;

namespace MacroDeckHost.Tests.UnitTests.Plugins;

[TestFixture]
public class RemotePluginSnapshotRefresherTests
{
	private const string PluginId = "com.example.plugin";

	[Test]
	public async Task RefreshKindAsync_for_music_player_sends_the_instances_operation_at_the_provider_local_id()
	{
		var invoker = new RecordingInvoker
		{
			Result = new MusicPlayerInstancesResult
			{
				Instances =
				[
					new MusicPlayerInstanceDto { Id = "a1", DisplayName = "Account 1", HasCatalog = true },
					new MusicPlayerInstanceDto { Id = "a2", DisplayName = "Account 2", HasDevices = true }
				]
			}
		};
		var store = new InMemorySnapshotStore();
		await store.SaveAsync(RemotePluginCapabilitySnapshot.Empty(PluginId) with
		{
			MusicPlayerProviderName = "Spotify"
		});
		var refresher = new RemotePluginSnapshotRefresher(invoker, store);

		var result = await refresher.RefreshKindAsync(PluginId, CapabilityKinds.MusicPlayer, CancellationToken.None);

		string[] expectedInstanceIds = ["a1", "a2"];
		string[] expectedCatalogIds = ["a1"];
		string[] expectedDeviceIds = ["a2"];

		Assert.Multiple(() =>
		{
			// The operation actually sent over the wire - not describe, and not the "*" placeholder
			// describe uses, because instances is not local-id-agnostic like describe is.
			Assert.That(invoker.LastRequest!.Kind, Is.EqualTo(CapabilityKinds.MusicPlayer));
			Assert.That(invoker.LastRequest.Operation, Is.EqualTo(CapabilityOperations.MusicPlayer.Instances));
			Assert.That(invoker.LastRequest.LocalId, Is.EqualTo(ProviderCapabilityId.LocalId));

			Assert.That(result.AllSucceeded, Is.True);
			Assert.That(result.Snapshot.MusicPlayerInstances.Select(i => i.Id), Is.EqualTo(expectedInstanceIds));
			Assert.That(result.Snapshot.MusicPlayerCatalogInstanceIds, Is.EqualTo(expectedCatalogIds));
			Assert.That(result.Snapshot.MusicPlayerDeviceInstanceIds, Is.EqualTo(expectedDeviceIds));

			// instances carries no provider name (unlike describe) - a targeted refresh must not clobber it.
			Assert.That(result.Snapshot.MusicPlayerProviderName, Is.EqualTo("Spotify"));
		});
	}

	[Test]
	public async Task A_music_player_option_of_a_kind_this_host_does_not_know_costs_only_that_option()
	{
		var invoker = new RecordingInvoker
		{
			Result = new MusicPlayerInstancesResult
			{
				Instances =
				[
					new MusicPlayerInstanceDto
					{
						Id = "any",
						DisplayName = "Any app",
						Options =
						[
							new ActionParameterDto { Name = "cycleSeconds", Type = "Number" },
							new ActionParameterDto { Name = "hologram", Type = "Hologram" }
						]
					}
				]
			}
		};
		var refresher = new RemotePluginSnapshotRefresher(invoker, new InMemorySnapshotStore());

		var result = await refresher.RefreshKindAsync(PluginId, CapabilityKinds.MusicPlayer, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(result.AllSucceeded, Is.True);
			Assert.That(result.Snapshot.MusicPlayerInstances.Single().Options.Select(option => option.Name),
				Is.EqualTo(new[] { "cycleSeconds" }));
		});
	}

	[Test]
	public async Task RefreshKindAsync_for_calendar_rereads_the_accounts_and_preserves_the_provider_name()
	{
		var invoker = new RecordingInvoker
		{
			Result = new CalendarAccountsResult
			{
				Accounts =
				[
					new CalendarAccountDto { Id = "alice", DisplayName = "alice@example.com" },
					new CalendarAccountDto { Id = "bob", DisplayName = "bob@example.com" }
				]
			}
		};
		var store = new InMemorySnapshotStore();
		await store.SaveAsync(RemotePluginCapabilitySnapshot.Empty(PluginId) with
		{
			CalendarProviderName = "Google Calendar"
		});
		var refresher = new RemotePluginSnapshotRefresher(invoker, store);

		var result = await refresher.RefreshKindAsync(PluginId, CapabilityKinds.Calendar, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(invoker.LastRequest!.Operation, Is.EqualTo(CapabilityOperations.Calendar.Accounts));
			Assert.That(invoker.LastRequest.LocalId, Is.EqualTo(ProviderCapabilityId.LocalId));
			Assert.That(result.Snapshot.CalendarAccounts.Select(account => account.Id),
				Is.EqualTo(new[] { "alice", "bob" }));
			Assert.That(result.Snapshot.CalendarProviderName, Is.EqualTo("Google Calendar"));
		});
	}

	[Test]
	public async Task RefreshKindAsync_for_email_inboxes_rereads_the_inbox_list_and_reports_the_previous_one()
	{
		var invoker = new RecordingInvoker
		{
			Result = new EmailInboxesResult
			{
				Inboxes =
				[
					new EmailInboxDto { Id = "work", DisplayName = "Work" },
					new EmailInboxDto { Id = "home", DisplayName = "Home", Address = "me@example.com" }
				]
			}
		};
		var store = new InMemorySnapshotStore();
		await store.SaveAsync(RemotePluginCapabilitySnapshot.Empty(PluginId) with
		{
			EmailInboxProviderName = "Example Mail",
			EmailInboxes = [new MacroDeck.Sdk.Email.EmailInbox { Id = "work", DisplayName = "Work" }]
		});
		var refresher = new RemotePluginSnapshotRefresher(invoker, store);

		var result = await refresher.RefreshKindAsync(PluginId, CapabilityKinds.EmailInbox, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(invoker.LastRequest!.Operation, Is.EqualTo(CapabilityOperations.EmailInbox.Inboxes));
			Assert.That(invoker.LastRequest.LocalId, Is.EqualTo(ProviderCapabilityId.LocalId));
			Assert.That(result.Snapshot.EmailInboxes.Select(inbox => inbox.Id), Is.EqualTo(new[] { "work", "home" }));
			Assert.That(result.Snapshot.EmailInboxProviderName, Is.EqualTo("Example Mail"));
			Assert.That(result.Previous!.EmailInboxes.Select(inbox => inbox.Id), Is.EqualTo(new[] { "work" }));
		});
	}

	[Test]
	public async Task RefreshKindAsync_for_ai_agents_rereads_what_the_plugin_supports()
	{
		var invoker = new RecordingInvoker
		{
			Result = new AiAgentDescribePayload { ProviderName = "Agent", Features = ["sessions", "usage"] }
		};
		var store = new InMemorySnapshotStore();
		await store.SaveAsync(RemotePluginCapabilitySnapshot.Empty(PluginId) with { AiAgentFeatures = ["usage"] });
		var refresher = new RemotePluginSnapshotRefresher(invoker, store);

		var result = await refresher.RefreshKindAsync(PluginId,
			CapabilityKinds.AiAgentProvider,
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(invoker.LastRequest!.Operation, Is.EqualTo(CapabilityOperations.AiAgentProvider.Describe));
			Assert.That(result.Snapshot.AiAgentProviderName, Is.EqualTo("Agent"));
			Assert.That(result.Snapshot.AiAgentFeatures, Is.EqualTo(new[] { "sessions", "usage" }));
			Assert.That(result.Previous!.AiAgentFeatures, Is.EqualTo(new[] { "usage" }));
		});
	}

	[Test]
	public async Task RefreshKindAsync_for_weather_sends_the_instances_operation_and_preserves_the_provider_name()
	{
		var invoker = new RecordingInvoker
		{
			Result = new WeatherInstancesResult
			{
				Instances = [new WeatherStationInstanceDto { Id = "berlin", DisplayName = "Berlin" }]
			}
		};
		var store = new InMemorySnapshotStore();
		await store.SaveAsync(
			RemotePluginCapabilitySnapshot.Empty(PluginId) with { WeatherProviderName = "Open-Meteo" });
		var refresher = new RemotePluginSnapshotRefresher(invoker, store);

		var result = await refresher.RefreshKindAsync(PluginId, CapabilityKinds.Weather, CancellationToken.None);

		string[] expectedInstanceIds = ["berlin"];

		Assert.Multiple(() =>
		{
			Assert.That(invoker.LastRequest!.Operation, Is.EqualTo(CapabilityOperations.Weather.Instances));
			Assert.That(invoker.LastRequest.LocalId, Is.EqualTo(ProviderCapabilityId.LocalId));
			Assert.That(result.Snapshot.WeatherInstances.Select(i => i.Id), Is.EqualTo(expectedInstanceIds));
			Assert.That(result.Snapshot.WeatherProviderName, Is.EqualTo("Open-Meteo"));
		});
	}

	[Test]
	public async Task A_plugin_weather_provider_declares_its_details_action_in_describe()
	{
		var invoker = new RecordingInvoker
		{
			Result = new WeatherDescribePayload
			{
				ProviderName = "Rooftop",
				Instances = [new WeatherStationInstanceDto { Id = "roof", DisplayName = "Roof" }],
				DetailsAction = new WeatherDetailsActionDto { ActionId = "open-station", StationParameter = "station" }
			}
		};
		var refresher = new RemotePluginSnapshotRefresher(invoker, new InMemorySnapshotStore());

		var result = await refresher.RefreshAsync(PluginId, [CapabilityKinds.Weather], CancellationToken.None);

		Assert.That(result.Snapshot.WeatherDetailsAction,
			Is.EqualTo(new MacroDeck.Sdk.Weather.WeatherDetailsAction("open-station", "station")));
	}

	[Test]
	public async Task A_plugin_built_before_details_actions_declares_none()
	{
		var invoker = new RecordingInvoker
		{
			Result = JsonElement.Parse(
				"""{"providerName":"Rooftop","instances":[{"id":"roof","displayName":"Roof"}]}""")
		};
		var refresher = new RemotePluginSnapshotRefresher(invoker, new InMemorySnapshotStore());

		var result = await refresher.RefreshAsync(PluginId, [CapabilityKinds.Weather], CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(result.Snapshot.WeatherInstances.Single().Id, Is.EqualTo("roof"));
			Assert.That(result.Snapshot.WeatherDetailsAction, Is.Null);
		});
	}

	[Test]
	public async Task
		RefreshKindAsync_for_virtual_profiles_sends_the_profiles_operation_and_preserves_the_provider_name()
	{
		var invoker = new RecordingInvoker
		{
			Result = new VirtualProfilesResult
			{
				Profiles =
				[
					new VirtualProfileDescriptorDto
					{
						Id = "p1",
						Name = "Profile 1",
						Layout = new ProfileLayoutDto { Kind = "Grid", Rows = 3, Columns = 4 },
						Folders = []
					}
				]
			}
		};
		var store = new InMemorySnapshotStore();
		await store.SaveAsync(RemotePluginCapabilitySnapshot.Empty(PluginId) with
		{
			ProfileProviderName = "Home Assistant"
		});
		var refresher = new RemotePluginSnapshotRefresher(invoker, store);

		var result = await refresher.RefreshKindAsync(PluginId,
			CapabilityKinds.VirtualProfiles,
			CancellationToken.None);

		string[] expectedProfileIds = ["p1"];

		Assert.Multiple(() =>
		{
			Assert.That(invoker.LastRequest!.Operation, Is.EqualTo(CapabilityOperations.VirtualProfiles.Profiles));
			Assert.That(invoker.LastRequest.LocalId, Is.EqualTo(ProviderCapabilityId.LocalId));
			Assert.That(result.Snapshot.Profiles.Select(p => p.Id), Is.EqualTo(expectedProfileIds));
			Assert.That(result.Snapshot.ProfileProviderName, Is.EqualTo("Home Assistant"));
		});
	}

	[Test]
	public async Task A_kind_refresh_answering_what_was_applied_last_is_unchanged_and_saves_nothing()
	{
		var invoker = new RecordingInvoker { Result = Instances("a1") };
		var store = new InMemorySnapshotStore();
		var refresher = new RemotePluginSnapshotRefresher(invoker, store);

		var first = await refresher.RefreshKindAsync(PluginId, CapabilityKinds.MusicPlayer, CancellationToken.None);
		var savesAfterFirst = store.SaveCount;
		var second = await refresher.RefreshKindAsync(PluginId, CapabilityKinds.MusicPlayer, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(first.Unchanged, Is.False);
			Assert.That(savesAfterFirst, Is.EqualTo(1));
			Assert.That(second.AllSucceeded, Is.True);
			Assert.That(second.Unchanged, Is.True);
			Assert.That(second.Snapshot.MusicPlayerInstances.Select(i => i.Id), Is.EqualTo(new[] { "a1" }));
			Assert.That(store.SaveCount, Is.EqualTo(1));
		});
	}

	[Test]
	public async Task A_kind_refresh_answering_something_new_is_applied_and_saved()
	{
		var invoker = new RecordingInvoker { Result = Instances("a1") };
		var store = new InMemorySnapshotStore();
		var refresher = new RemotePluginSnapshotRefresher(invoker, store);
		await refresher.RefreshKindAsync(PluginId, CapabilityKinds.MusicPlayer, CancellationToken.None);

		invoker.Result = Instances("a1", "a2");
		var changed = await refresher.RefreshKindAsync(PluginId, CapabilityKinds.MusicPlayer, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(changed.Unchanged, Is.False);
			Assert.That(store.GetSnapshot(PluginId).MusicPlayerInstances.Select(i => i.Id),
				Is.EqualTo(new[] { "a1", "a2" }));
			Assert.That(store.SaveCount, Is.EqualTo(2));
		});
	}

	[Test]
	public async Task An_unchanged_answer_for_one_plugin_says_nothing_about_another()
	{
		var invoker = new RecordingInvoker { Result = Instances("a1") };
		var refresher = new RemotePluginSnapshotRefresher(invoker, new InMemorySnapshotStore());
		await refresher.RefreshKindAsync(PluginId, CapabilityKinds.MusicPlayer, CancellationToken.None);

		var other = await refresher.RefreshKindAsync("com.example.other",
			CapabilityKinds.MusicPlayer,
			CancellationToken.None);

		Assert.That(other.Unchanged, Is.False);
	}

	[Test]
	public async Task After_a_full_refresh_the_answer_applied_before_it_counts_as_new_again()
	{
		var invoker = new RecordingInvoker { Result = Instances("a1") };
		var store = new InMemorySnapshotStore();
		var refresher = new RemotePluginSnapshotRefresher(invoker, store);
		await refresher.RefreshKindAsync(PluginId, CapabilityKinds.MusicPlayer, CancellationToken.None);

		invoker.Result = new MusicPlayerDescribePayload { ProviderName = "Spotify", Instances = [] };
		await refresher.RefreshAsync(PluginId, [CapabilityKinds.MusicPlayer], CancellationToken.None);
		invoker.Result = Instances("a1");
		var afterReconnect
			= await refresher.RefreshKindAsync(PluginId, CapabilityKinds.MusicPlayer, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(afterReconnect.Unchanged, Is.False);
			Assert.That(store.GetSnapshot(PluginId).MusicPlayerInstances.Select(i => i.Id),
				Is.EqualTo(new[] { "a1" }));
		});
	}

	private static MusicPlayerInstancesResult Instances(params string[] ids)
	{
		return new MusicPlayerInstancesResult
		{
			Instances = [.. ids.Select(id => new MusicPlayerInstanceDto { Id = id, DisplayName = id })]
		};
	}

	[Test]
	public async Task RefreshAsync_still_uses_describe_at_the_wildcard_local_id_for_music_player()
	{
		var invoker = new RecordingInvoker
		{
			Result = new MusicPlayerDescribePayload
			{
				ProviderName = "Spotify",
				Instances = [new MusicPlayerInstanceDto { Id = "a1", DisplayName = "Account 1" }]
			}
		};
		var refresher = new RemotePluginSnapshotRefresher(invoker, new InMemorySnapshotStore());

		await refresher.RefreshAsync(PluginId, [CapabilityKinds.MusicPlayer], CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(invoker.LastRequest!.Operation, Is.EqualTo(CapabilityOperations.MusicPlayer.Describe));
			Assert.That(invoker.LastRequest.LocalId, Is.EqualTo("*"));
		});
	}

	[Test]
	public async Task RefreshKindAsync_for_a_kind_with_no_narrower_operation_falls_back_to_describe()
	{
		var invoker = new RecordingInvoker
		{
			Result = new MacroDeck.Plugin.Protocol.Capabilities.Variables.VariableCatalogPayload
			{
				DeclaredVariables = [], Variables = []
			}
		};
		var refresher = new RemotePluginSnapshotRefresher(invoker, new InMemorySnapshotStore());

		await refresher.RefreshKindAsync(PluginId, CapabilityKinds.Variables, CancellationToken.None);

		Assert.That(invoker.LastRequest!.Operation, Is.EqualTo(CapabilityOperations.Variables.Describe));
	}

	/// <summary>
	/// A migration for an application this host cannot read has nothing to translate, so an unrecognised
	/// source name costs that one entry rather than the whole capability - a plugin built against a later
	/// SDK stays usable here.
	/// </summary>
	[Test]
	public async Task Describing_migrations_keeps_the_known_sources_and_drops_the_ones_this_host_cannot_read()
	{
		var invoker = new RecordingInvoker
		{
			Result = new MigrationDescribePayload
			{
				Migrations =
				[
					new MigrationDescriptorDto
					{
						Source = "MacroDeck2",
						ClaimedActionSources = ["OBS-WebSocket Plugin"],
						ClaimedSettingsSources = ["macro deck_obs-websocket plugin"]
					},
					new MigrationDescriptorDto
					{
						Source = "SomethingThisHostHasNeverHeardOf",
						ClaimedActionSources = ["whatever"],
						ClaimedSettingsSources = []
					}
				]
			}
		};
		var refresher = new RemotePluginSnapshotRefresher(invoker, new InMemorySnapshotStore());

		var result = await refresher.RefreshKindAsync(PluginId, CapabilityKinds.Migration, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(result.AllSucceeded, Is.True);
			Assert.That(result.Snapshot.Migrations.Select(migration => migration.Source),
				Is.EqualTo(new[] { MigrationSource.MacroDeck2 }));
			Assert.That(result.Snapshot.Migrations.Single().ClaimedActionSources,
				Is.EqualTo(new[] { "OBS-WebSocket Plugin" }));
		});
	}

	[Test]
	public async Task Described_pages_reach_the_snapshot_only_with_a_page_surface_and_a_usable_unique_id()
	{
		var withSurface = await DescribeUiAsync("page",
		[
			new UiPageDescriptorDto { Id = "scripts", Title = "Scripts", IconName = "file-code" },
			new UiPageDescriptorDto { Id = "my scripts", Title = "Bad" },
			new UiPageDescriptorDto { Id = "scripts", Title = "Again" }
		]);
		var withoutSurface = await DescribeUiAsync("widget",
			[new UiPageDescriptorDto { Id = "scripts", Title = "Scripts" }]);
		var olderSdk = await DescribeUiAsync("page", null);

		Assert.Multiple(() =>
		{
			Assert.That(withSurface.UiPages.Select(page => (page.Id, page.IconName)),
				Is.EqualTo(new[] { ("scripts", (string?)"file-code") }));
			Assert.That(withoutSurface.UiPages, Is.Empty);
			Assert.That(olderSdk.UiPages, Is.Empty);
		});
	}

	private static async Task<RemotePluginCapabilitySnapshot> DescribeUiAsync(
		string surfaceKind,
		IReadOnlyList<UiPageDescriptorDto>? pages)
	{
		var invoker = new RecordingInvoker
		{
			Result = new UiDescribePayload
			{
				Surfaces = [new UiSurfaceDescriptorDto { Kind = surfaceKind, SessionMode = "exclusive" }],
				UiModelVersion = 4,
				Pages = pages
			}
		};
		var refresher = new RemotePluginSnapshotRefresher(invoker, new InMemorySnapshotStore());

		return (await refresher.RefreshKindAsync(PluginId, CapabilityKinds.Ui, CancellationToken.None)).Snapshot;
	}

	private sealed class RecordingInvoker : IPluginCapabilityInvoker
	{
		public object? Result { get; set; }

		public CapabilityInvokeRequest? LastRequest { get; private set; }

		public Task<JsonElement?> InvokeAsync(
			string pluginId,
			CapabilityInvokeRequest request,
			CancellationToken cancellationToken)
		{
			LastRequest = request;
			return Task.FromResult<JsonElement?>(JsonSerializer.SerializeToElement(Result, PluginProtocolJson.Options));
		}

		public bool TryComplete(string pluginId, ProtocolEnvelope result)
		{
			return false;
		}

		public void AbortAll(string pluginId, ProtocolError reason)
		{
		}

		public bool IsLiveActionExecute(string pluginId, string correlationId)
		{
			return false;
		}
	}

	private sealed class InMemorySnapshotStore : IRemotePluginSnapshotStore
	{
		private readonly Dictionary<string, RemotePluginCapabilitySnapshot> _byPluginId = new(StringComparer.Ordinal);

		public RemotePluginCapabilitySnapshot GetSnapshot(string pluginId)
		{
			return _byPluginId.TryGetValue(pluginId, out var snapshot)
				? snapshot
				: RemotePluginCapabilitySnapshot.Empty(pluginId);
		}

		public bool Has(string pluginId)
		{
			return _byPluginId.ContainsKey(pluginId);
		}

		public int SaveCount { get; private set; }

		public Task SaveAsync(RemotePluginCapabilitySnapshot snapshot, CancellationToken cancellationToken = default)
		{
			SaveCount++;
			_byPluginId[snapshot.PluginId] = snapshot;
			return Task.CompletedTask;
		}

		public Task RemoveAsync(string pluginId, CancellationToken cancellationToken = default)
		{
			_byPluginId.Remove(pluginId);
			return Task.CompletedTask;
		}
	}
}
