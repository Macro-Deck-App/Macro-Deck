using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Events.Handlers;
using System.Text.Json;
using MacroDeck.Sdk.Devices;
using MacroDeckHost.Application.Ui.Transport.Messages.Folders;
using MacroDeckHost.Application.Ui.Transport.Messages.Widgets;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Domain.Widgets;

namespace MacroDeckHost.Tests.UnitTests.Devices.Surfaces;

/// <summary>
/// What a device is handed to render: the complete first snapshot, the effective grid it resolves to,
/// and which pinned widgets reach it.
/// </summary>
[TestFixture]
internal sealed class DeviceSurfaceProjectionTests
{
	private static readonly (string, string, int, int, int, int)[] _expectedPlacements =
	[
		("w1", WidgetTypeIds.ActionButton, 0, 0, 1, 1), ("w2", WidgetTypeIds.ActionButton, 1, 0, 2, 1)
	];

	private static readonly string?[] _expectedLabels = ["One", "Two"];

	private static readonly (string, int, int)[] _expectedFarPlacement = [("far", 4, 3)];

	private static readonly string[] _expectedSubtreePin = ["subtree"];

	private DeviceSurfaceFixture _fixture = null!;

	[SetUp]
	public void SetUp()
	{
		_fixture = new DeviceSurfaceFixture();
	}

	[TearDown]
	public void TearDown()
	{
		_fixture.Dispose();
	}

	[Test]
	public async Task The_first_snapshot_is_complete_and_costs_the_provider_no_further_calls()
	{
		_fixture.Home.Widgets.AddRange([
			DeviceSurfaceFixture.Button("w1", 0, 0, label: "One"),
			DeviceSurfaceFixture.Button("w2", 1, 0, 2, 1, "Two")
		]);

		var deviceId = await _fixture.OpenDeviceAsync();

		var surface = _fixture.Provider.Latest(deviceId);
		Assert.Multiple(() =>
		{
			Assert.That(_fixture.Provider.PushCount(deviceId), Is.EqualTo(1));
			Assert.That(surface.Revision, Is.EqualTo(1));
			Assert.That(surface.Profile,
				Is.EqualTo(new DeviceSurfaceProfile(DeviceSurfaceFixture.StudioProfileId,
					"Studio")));
			Assert.That(surface.Folder,
				Is.EqualTo(new DeviceSurfaceFolder(DeviceSurfaceFixture.HomeFolderId, "Home", null, true)));
			Assert.That(surface.Layout.LayoutReference, Is.EqualTo(DeviceSurfaceFixture.DeckLayoutReference));
			Assert.That(surface.Widgets.Select(widget
					=> (widget.Id, widget.Type, widget.PositionX, widget.PositionY, widget.Width, widget.Height)),
				Is.EqualTo(_expectedPlacements));
			Assert.That(surface.Widgets.Select(widget => widget.Appearance?.Label), Is.EqualTo(_expectedLabels));
		});
	}

	[Test]
	public async Task A_button_reaches_a_provider_with_its_label_position_and_its_extra_labels()
	{
		var plain = DeviceSurfaceFixture.Button("plain", 0, 0, label: "Plain");
		var rich = DeviceSurfaceFixture.Button("rich", 1, 0, label: "Main");
		rich.Data = """
					{"label":"Main","labelX":10,"labelY":80,
					 "extraLabels":[{"id":"a","label":"Top","labelColor":"#ff0000","fontSize":22.5,"textAlign":"left",
					                 "labelY":5},
					                {"id":"b","label":"Low","labelPosition":"bottom"}]}
					""";
		_fixture.Home.Widgets.AddRange([plain, rich]);

		var deviceId = await _fixture.OpenDeviceAsync();

		var widgets = _fixture.Provider.Latest(deviceId).Widgets.ToDictionary(widget => widget.Id);
		var appearance = widgets["rich"].Appearance!;

		Assert.Multiple(() =>
		{
			Assert.That(widgets["plain"].Appearance!.ExtraLabels, Is.Empty);
			Assert.That(widgets["plain"].Appearance!.LabelX, Is.Null);
			Assert.That(appearance.Label, Is.EqualTo("Main"));
			Assert.That(appearance.LabelX, Is.EqualTo(10));
			Assert.That(appearance.LabelY, Is.EqualTo(80));
			Assert.That(appearance.TextAlign, Is.EqualTo("left"), "the third of the box an older provider draws at");
			Assert.That(appearance.LabelPosition, Is.EqualTo("bottom"));
			Assert.That(appearance.ExtraLabels,
				Is.EqualTo(new[]
				{
					new DeviceSurfaceLabel
					{
						Text = "Top",
						Color = "#ff0000",
						FontSize = 22.5,
						X = 0,
						Y = 5
					},
					new DeviceSurfaceLabel { Text = "Low", X = 50, Y = 100 }
				}));
		});
	}

	[Test]
	public async Task A_widget_of_another_type_keeps_its_own_keys_named_like_label_positions_to_itself()
	{
		var other = DeviceSurfaceFixture.Button("other", 0, 0, label: "Gauge");
		other.Type = "acme.gauge";
		other.Data = """
					 {"label":"Gauge","textAlign":"justify","labelPosition":"below","labelX":3,"labelY":4,
					  "extraLabels":[{"id":"a","label":"Not a label"}]}
					 """;
		_fixture.Home.Widgets.Add(other);

		var deviceId = await _fixture.OpenDeviceAsync();

		var appearance = _fixture.Provider.Latest(deviceId).Widgets.Single().Appearance!;

		Assert.Multiple(() =>
		{
			Assert.That(appearance.TextAlign, Is.EqualTo("justify"));
			Assert.That(appearance.LabelPosition, Is.EqualTo("below"));
			Assert.That(appearance.LabelX, Is.Null);
			Assert.That(appearance.LabelY, Is.Null);
			Assert.That(appearance.ExtraLabels, Is.Empty);
		});
	}

	[Test]
	public async Task An_extra_label_reaches_a_provider_with_its_template_already_rendered()
	{
		var id = Guid.NewGuid();
		var button = DeviceSurfaceFixture.Button(id.ToString(), 0, 0, label: "Main");
		button.Data = """{"label":"Main","extraLabels":[{"id":"a","label":"{{ vars.cpu }} %"}]}""";
		_fixture.Home.Widgets.Add(button);
		_fixture.Labels.Set(id, string.Empty, "Main");
		_fixture.Labels.SetExtras(id, string.Empty, "42 %");

		var deviceId = await _fixture.OpenDeviceAsync();

		var appearance = _fixture.Provider.Latest(deviceId).Widgets.Single().Appearance!;
		Assert.Multiple(() =>
		{
			Assert.That(appearance.Label, Is.EqualTo("Main"));
			Assert.That(appearance.ExtraLabels.Single().Text, Is.EqualTo("42 %"));
		});
	}

	[Test]
	public async Task A_transparent_widget_background_reaches_a_provider_as_no_colour_while_a_colour_passes_through()
	{
		_fixture.Home.Widgets.AddRange([
			Weather("colored", 0, 0, "#1e88e5"),
			Weather("clear", 1, 0, "transparent")
		]);

		var deviceId = await _fixture.OpenDeviceAsync();

		var widgets = _fixture.Provider.Latest(deviceId).Widgets;
		Assert.Multiple(() =>
		{
			Assert.That(widgets.Single(widget => widget.Id == "colored").Appearance?.BackgroundColor,
				Is.EqualTo("#1e88e5"));
			Assert.That(widgets.Single(widget => widget.Id == "clear").Appearance?.BackgroundColor,
				Is.Null);
		});
	}

	[Test]
	public async Task A_widget_whose_type_has_a_default_short_press_a_deck_can_run_offers_a_press_without_any_flow()
	{
		var withDefault = DeviceSurfaceFixture.Button("lamp", 0, 0, withFlows: false);
		withDefault.Type = "com.example.lights::lamp";
		var without = DeviceSurfaceFixture.Button("meter", 1, 0, withFlows: false);
		without.Type = "com.example.lights::meter";
		_fixture.DefaultShortPress.TypesWithADeviceDefault.Add(withDefault.Type);
		_fixture.Home.Widgets.AddRange([withDefault, without]);

		var deviceId = await _fixture.OpenDeviceAsync();

		var widgets = _fixture.Provider.Latest(deviceId).Widgets;
		Assert.Multiple(() =>
		{
			Assert.That(widgets[0].SupportedInteractions, Does.Contain(DeviceInteractionKind.ShortPress));
			Assert.That(widgets[1].SupportedInteractions, Is.Empty);
		});
	}

	[Test]
	public async Task A_widget_type_registered_after_the_deck_connected_still_gets_its_press_offered()
	{
		var lamp = DeviceSurfaceFixture.Button("lamp", 0, 0, withFlows: false);
		lamp.Type = "com.example.lights::lamp";
		_fixture.Home.Widgets.Add(lamp);
		var deviceId = await _fixture.OpenDeviceAsync();
		Assert.That(_fixture.Provider.Latest(deviceId).Widgets[0].SupportedInteractions, Is.Empty);

		_fixture.DefaultShortPress.TypesWithADeviceDefault.Add(lamp.Type);
		await new WidgetTypeCatalogChangedDeviceSurfaceHandler(_fixture.Service)
			.Handle(new WidgetTypeCatalogChangedNotification(), CancellationToken.None);
		await _fixture.SettleAsync();

		Assert.That(_fixture.Provider.Latest(deviceId).Widgets[0].SupportedInteractions,
			Does.Contain(DeviceInteractionKind.ShortPress));
	}

	[Test]
	public async Task A_virtual_profile_announcement_rebuilds_an_open_deck()
	{
		var deviceId = await _fixture.OpenDeviceAsync();
		Assert.That(_fixture.Provider.Latest(deviceId).Widgets, Is.Empty);

		_fixture.Home.Widgets.Add(DeviceSurfaceFixture.Button("added", 0, 0));
		await new VirtualProfilesAnnouncedDeviceSurfaceHandler(_fixture.Service)
			.Handle(new VirtualProfilesAnnouncedNotification("com.example.plugin"), CancellationToken.None);
		await _fixture.SettleAsync();

		Assert.That(_fixture.Provider.Latest(deviceId).Widgets, Has.Count.EqualTo(1));
	}

	[Test]
	public async Task A_widget_declares_the_interactions_the_host_will_accept_for_it()
	{
		_fixture.Home.Widgets.AddRange([
			DeviceSurfaceFixture.Button("pressable", 0, 0),
			DeviceSurfaceFixture.Button("inert", 1, 0, withFlows: false)
		]);

		var deviceId = await _fixture.OpenDeviceAsync();

		var widgets = _fixture.Provider.Latest(deviceId).Widgets;
		Assert.Multiple(() =>
		{
			Assert.That(widgets[0].SupportedInteractions,
				Does.Contain(DeviceInteractionKind.Press).And.Contains(DeviceInteractionKind.Release));
			Assert.That(widgets[1].SupportedInteractions, Is.Empty);
		});
	}

	[Test]
	public async Task A_countdown_and_a_stopwatch_accept_presses_without_any_flow_of_their_own()
	{
		var countdown = DeviceSurfaceFixture.Button("countdown", 0, 0, withFlows: false);
		countdown.Type = WidgetTypeIds.Countdown;
		var stopwatch = DeviceSurfaceFixture.Button("stopwatch", 1, 0, withFlows: false);
		stopwatch.Type = WidgetTypeIds.Stopwatch;
		_fixture.Home.Widgets.AddRange([countdown, stopwatch]);

		var deviceId = await _fixture.OpenDeviceAsync();

		var widgets = _fixture.Provider.Latest(deviceId).Widgets;
		Assert.Multiple(() =>
		{
			Assert.That(widgets[0].SupportedInteractions,
				Does.Contain(DeviceInteractionKind.ShortPress).And.Contains(DeviceInteractionKind.LongPress));
			Assert.That(widgets[1].SupportedInteractions,
				Does.Contain(DeviceInteractionKind.ShortPress).And.Contains(DeviceInteractionKind.LongPress));
		});
	}

	[Test]
	public async Task A_folder_with_no_grid_of_its_own_inherits_its_parents_rather_than_the_profile_default()
	{
		var deviceId = await _fixture.OpenDeviceAsync();

		await _fixture.ChangeToAsync(deviceId, DeviceSurfaceFixture.LightsFolderId);

		var layout = _fixture.Provider.Latest(deviceId).Layout;
		Assert.Multiple(() =>
		{
			Assert.That(layout.Rows, Is.EqualTo(2));
			Assert.That(layout.Columns, Is.EqualTo(3));
		});
	}

	[Test]
	public async Task Each_grid_value_is_resolved_independently_up_the_chain()
	{
		var deviceId = await _fixture.OpenDeviceAsync();

		await _fixture.ChangeToAsync(deviceId, DeviceSurfaceFixture.ScenesFolderId);

		var layout = _fixture.Provider.Latest(deviceId).Layout;
		Assert.Multiple(() =>
		{
			Assert.That(layout.Rows, Is.EqualTo(4));
			Assert.That(layout.Columns, Is.EqualTo(3));
			Assert.That(layout.WidgetSpacing, Is.EqualTo(2));
			Assert.That(layout.WidgetBorderRadius, Is.EqualTo(12));
			Assert.That(layout.BackgroundColor, Is.EqualTo("#101010"));
		});
	}

	[Test]
	public async Task A_background_is_the_folders_own_or_the_profile_default_and_is_never_inherited()
	{
		// The client resolves a background from the folder itself and then the profile default alone -
		// unlike rows, columns, spacing and radius, which walk the chain on both sides. A device and a
		// browser render the same folder, so the device must not inherit one either.
		_fixture.Home.BackgroundColor = "#ababab";
		var deviceId = await _fixture.OpenDeviceAsync();

		await _fixture.ChangeToAsync(deviceId, DeviceSurfaceFixture.LightsFolderId);
		var inherited = _fixture.Provider.Latest(deviceId).Layout.BackgroundColor;

		await _fixture.ChangeToAsync(deviceId, DeviceSurfaceFixture.HomeFolderId);
		var own = _fixture.Provider.Latest(deviceId).Layout.BackgroundColor;

		Assert.Multiple(() =>
		{
			Assert.That(inherited, Is.EqualTo("#101010"));
			Assert.That(own, Is.EqualTo("#ababab"));
		});
	}

	[Test]
	public async Task The_layout_reference_is_echoed_verbatim_and_never_reconciled_with_the_grid()
	{
		var deviceId = await _fixture.OpenDeviceAsync();

		var layout = _fixture.Provider.Latest(deviceId).Layout;
		Assert.Multiple(() =>
		{
			Assert.That(layout.LayoutReference, Is.EqualTo(DeviceSurfaceFixture.DeckLayoutReference));
			Assert.That(layout.Rows, Is.EqualTo(2));
			Assert.That(layout.Columns, Is.EqualTo(3));
		});
	}

	[Test]
	public async Task A_grid_larger_than_the_device_is_delivered_whole_rather_than_clipped()
	{
		_fixture.Home.Rows = 4;
		_fixture.Home.Columns = 5;
		_fixture.Home.Widgets.Add(DeviceSurfaceFixture.Button("far", 4, 3));

		var deviceId = await _fixture.OpenDeviceAsync();

		var surface = _fixture.Provider.Latest(deviceId);
		Assert.Multiple(() =>
		{
			Assert.That(surface.Layout.Rows, Is.EqualTo(4));
			Assert.That(surface.Layout.Columns, Is.EqualTo(5));
			Assert.That(surface.Widgets.Select(widget => (widget.Id, widget.PositionX, widget.PositionY)),
				Is.EqualTo(_expectedFarPlacement));
			Assert.That(_fixture.Service.IsOpen(deviceId), Is.True);
		});
	}

	[Test]
	public async Task A_profile_pinned_widget_reaches_a_folder_in_another_branch_under_its_own_identity()
	{
		_fixture.Home.Widgets.Add(DeviceSurfaceFixture.Button("pinned",
			2,
			1,
			isPinned: true,
			pinScope: PinScope.Profile));

		var deviceId = await _fixture.OpenDeviceAsync();
		await _fixture.ChangeToAsync(deviceId, DeviceSurfaceFixture.ScenesFolderId);

		var widget = _fixture.Provider.Latest(deviceId).Widgets.Single();
		Assert.Multiple(() =>
		{
			Assert.That(widget.Id, Is.EqualTo("pinned"));
			Assert.That(widget.PositionX, Is.EqualTo(2));
			Assert.That(widget.PositionY, Is.EqualTo(1));
			Assert.That(widget.IsPinned, Is.True);
		});
	}

	[Test]
	public async Task A_subtree_pinned_widget_reaches_only_the_folders_below_its_own()
	{
		_fixture.Lights.Widgets.Add(DeviceSurfaceFixture.Button("subtree",
			0,
			0,
			isPinned: true,
			pinScope: PinScope.Subtree));

		var deviceId = await _fixture.OpenDeviceAsync();

		await _fixture.ChangeToAsync(deviceId, DeviceSurfaceFixture.ScenesFolderId);
		var inScenes = _fixture.Provider.Latest(deviceId).Widgets.Select(widget => widget.Id).ToArray();

		await _fixture.ChangeToAsync(deviceId, DeviceSurfaceFixture.AudioFolderId);
		var inAudio = _fixture.Provider.Latest(deviceId).Widgets.Select(widget => widget.Id).ToArray();

		Assert.Multiple(() =>
		{
			Assert.That(inScenes, Is.EqualTo(_expectedSubtreePin));
			Assert.That(inAudio, Is.Empty);
		});
	}

	[Test]
	public async Task A_pinned_widget_appears_once_in_the_folder_it_lives_in()
	{
		_fixture.Home.Widgets.Add(DeviceSurfaceFixture.Button("pinned",
			0,
			0,
			isPinned: true,
			pinScope: PinScope.Profile));

		var deviceId = await _fixture.OpenDeviceAsync();

		Assert.That(_fixture.Provider.Latest(deviceId).Widgets.Count(widget => widget.Id == "pinned"),
			Is.EqualTo(1));
	}

	[Test]
	public async Task A_device_with_no_assigned_profile_shows_the_first_profile()
	{
		var deviceId = await _fixture.OpenDeviceAsync("DeckA", null);

		var surface = _fixture.Provider.Latest(deviceId);
		Assert.Multiple(() =>
		{
			Assert.That(_fixture.Service.IsOpen(deviceId), Is.True);
			Assert.That(surface.Profile?.Id, Is.EqualTo(DeviceSurfaceFixture.StudioProfileId));
			Assert.That(surface.Folder?.Id, Is.EqualTo(DeviceSurfaceFixture.HomeFolderId));
		});
	}

	[Test]
	public async Task A_dangling_assigned_profile_shows_the_first_profile()
	{
		var deviceId = await _fixture.OpenDeviceAsync("DeckA", "deleted-profile");

		Assert.That(_fixture.Provider.Latest(deviceId).Profile?.Id, Is.EqualTo(DeviceSurfaceFixture.StudioProfileId));
	}

	[Test]
	public async Task Deleting_the_assigned_profile_moves_an_open_device_to_the_first_profile()
	{
		_fixture.Home.Widgets.Add(DeviceSurfaceFixture.Button("w1", 0, 0));
		var deviceId = await _fixture.OpenDeviceAsync("DeckA", DeviceSurfaceFixture.StageProfileId);

		await _fixture.MutateAsync(() =>
		{
			_fixture.Profiles.RemoveProfile(DeviceSurfaceFixture.StageProfileId);
			_fixture.Devices.Devices.Single(device => device.Id == deviceId).StartupProfileId = null;
		});

		var surface = _fixture.Provider.Latest(deviceId);
		Assert.Multiple(() =>
		{
			Assert.That(surface.Revision, Is.GreaterThan(1));
			Assert.That(surface.Profile?.Id, Is.EqualTo(DeviceSurfaceFixture.StudioProfileId));
			Assert.That(surface.Widgets.Select(widget => widget.Id), Is.EqualTo(new[] { "w1" }));
		});
	}

	[Test]
	public async Task A_device_gets_an_empty_surface_only_when_there_is_no_profile_at_all()
	{
		_fixture.Profiles.RemoveProfile(DeviceSurfaceFixture.StudioProfileId);
		_fixture.Profiles.RemoveProfile(DeviceSurfaceFixture.StageProfileId);

		var deviceId = await _fixture.OpenDeviceAsync("DeckA", null);

		var surface = _fixture.Provider.Latest(deviceId);
		Assert.Multiple(() =>
		{
			Assert.That(_fixture.Service.IsOpen(deviceId), Is.True);
			Assert.That(surface.Revision, Is.EqualTo(1));
			Assert.That(surface.Profile, Is.Null);
			Assert.That(surface.Folder, Is.Null);
			Assert.That(surface.Widgets, Is.Empty);
		});
	}

	[Test]
	public async Task Assigning_a_profile_to_a_device_showing_the_first_profile_switches_to_it()
	{
		var deviceId = await _fixture.OpenDeviceAsync("DeckA", null);

		await _fixture.MutateAsync(() => _fixture.Devices.Devices.Single(device => device.Id == deviceId)
			.StartupProfileId = DeviceSurfaceFixture.StageProfileId);

		Assert.That(_fixture.Provider.Latest(deviceId).Profile?.Id, Is.EqualTo(DeviceSurfaceFixture.StageProfileId));
	}

	[Test]
	public async Task An_assigned_profile_that_becomes_available_replaces_the_first_profile()
	{
		const string virtualProfileId = "com.example.integration::live";
		var deviceId = await _fixture.OpenDeviceAsync("DeckA", virtualProfileId);
		var before = _fixture.Provider.Latest(deviceId).Profile?.Id;

		await _fixture.MutateAsync(() =>
		{
			_fixture.Profiles.AddProfile(virtualProfileId, "Live");
			_fixture.SetFolders(virtualProfileId,
				new Folder { Id = "live-home", Name = "Live", ProfileId = virtualProfileId, IsDefault = true });
		});

		var surface = _fixture.Provider.Latest(deviceId);
		Assert.Multiple(() =>
		{
			Assert.That(before, Is.EqualTo(DeviceSurfaceFixture.StudioProfileId));
			Assert.That(surface.Profile?.Id, Is.EqualTo(virtualProfileId));
			Assert.That(surface.Folder?.Id, Is.EqualTo("live-home"));
		});
	}

	[Test]
	public async Task Navigating_back_into_the_first_profile_after_leaving_it_lands_where_navigated()
	{
		const string virtualProfileId = "com.example.integration::live";
		var deviceId = await _fixture.OpenDeviceAsync("DeckA", virtualProfileId);
		await _fixture.ChangeToAsync(deviceId,
			DeviceSurfaceFixture.StageHomeFolderId,
			DeviceSurfaceFixture.StageProfileId);
		await _fixture.MutateAsync(() =>
		{
			_fixture.Profiles.AddProfile(virtualProfileId, "Live");
			_fixture.SetFolders(virtualProfileId,
				new Folder { Id = "live-home", Name = "Live", ProfileId = virtualProfileId, IsDefault = true });
		});

		await _fixture.ChangeToAsync(deviceId,
			DeviceSurfaceFixture.LightsFolderId,
			DeviceSurfaceFixture.StudioProfileId);

		var surface = _fixture.Provider.Latest(deviceId);
		Assert.Multiple(() =>
		{
			Assert.That(surface.Profile?.Id, Is.EqualTo(DeviceSurfaceFixture.StudioProfileId));
			Assert.That(surface.Folder?.Id, Is.EqualTo(DeviceSurfaceFixture.LightsFolderId));
		});
	}

	[Test]
	public async Task Navigating_away_from_the_first_profile_is_kept_across_rebuilds()
	{
		var deviceId = await _fixture.OpenDeviceAsync("DeckA", null);

		await _fixture.ChangeToAsync(deviceId,
			DeviceSurfaceFixture.StageHomeFolderId,
			DeviceSurfaceFixture.StageProfileId);
		await _fixture.MutateAsync(() =>
		{
		});

		Assert.That(_fixture.Provider.Latest(deviceId).Profile?.Id, Is.EqualTo(DeviceSurfaceFixture.StageProfileId));
	}

	private static Widget Weather(string id, int x, int y, string backgroundColor)
	{
		return new Widget
		{
			Id = id,
			Type = WidgetTypeIds.Weather,
			PositionX = x,
			PositionY = y,
			Width = 1,
			Height = 1,
			Data = JsonSerializer.Serialize(new { backgroundColor })
		};
	}
}
