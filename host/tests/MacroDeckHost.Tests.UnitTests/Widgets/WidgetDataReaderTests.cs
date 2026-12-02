using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Infrastructure.Widgets;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Widgets;

[TestFixture]
internal sealed class WidgetDataReaderTests
{
	private const string Owner = "app.macro-deck.twitch";

	private FakeFolderCache _folders = null!;
	private ProfileEntity _profile = null!;
	private WidgetDataReader _reader = null!;

	[SetUp]
	public void SetUp()
	{
		_folders = new FakeFolderCache();
		_profile = new ProfileEntity { Id = Guid.NewGuid(), Name = "Stream", DefaultColumns = 8, DefaultRows = 4 };
		_reader = new WidgetDataReader(_folders, new OneProfileCache(_profile));
	}

	[Test]
	public void A_widget_of_the_callers_own_type_is_read_as_it_is_stored()
	{
		var widget = Add(Owner + "::chat", """{"account":"111","allowModeration":false}""");

		var data = _reader.Read(Owner, widget.Id.ToString());

		Assert.Multiple(() =>
		{
			Assert.That(data?.WidgetId, Is.EqualTo(widget.Id.ToString()));
			Assert.That(data?.WidgetTypeId, Is.EqualTo(Owner + "::chat"));
			Assert.That(data?.Data.GetProperty("account").GetString(), Is.EqualTo("111"));
			Assert.That(data?.Data.GetProperty("allowModeration").GetBoolean(), Is.False);
		});
	}

	[Test]
	public void Another_providers_or_a_built_in_widget_cannot_be_read()
	{
		var foreign = Add("app.macro-deck.youtube::chat", """{"account":"UCmine"}""");
		var builtIn = Add("ActionButton", """{"label":"secret"}""");
		var lookalike = Add(Owner + "-other::chat", "{}");

		Assert.Multiple(() =>
		{
			Assert.That(_reader.Read(Owner, foreign.Id.ToString()), Is.Null);
			Assert.That(_reader.Read(Owner, builtIn.Id.ToString()), Is.Null);
			Assert.That(_reader.Read(Owner, lookalike.Id.ToString()), Is.Null);
			Assert.That(_reader.Read(Owner, Guid.NewGuid().ToString()), Is.Null);
			Assert.That(_reader.Read(Owner, "not-a-guid"), Is.Null);
		});
	}

	[Test]
	public void A_widget_of_the_callers_own_type_reports_where_it_is_placed()
	{
		var folder = AddFolder(null, 6, 2);
		var widget = AddTo(folder, new WidgetEntity { PositionX = 3, PositionY = 1, Width = 2, Height = 1 });

		var placement = _reader.Read(Owner, widget.Id.ToString())?.Placement;

		Assert.That(placement,
			Is.EqualTo(new WidgetGridPlacement
			{
				ProfileId = _profile.Id.ToString(),
				FolderId = folder.Id.ToString(),
				Column = 3,
				Row = 1,
				ColumnSpan = 2,
				RowSpan = 1,
				FolderColumns = 6,
				FolderRows = 2,
				IsPinned = false
			}));
	}

	[Test]
	public void The_folder_grid_is_resolved_through_its_parents_and_the_profile_default()
	{
		var parent = AddFolder(null, 7, null);
		var child = AddFolder(parent.Id, null, null);
		var widget = AddTo(child, new WidgetEntity());

		var placement = _reader.Read(Owner, widget.Id.ToString())?.Placement;

		Assert.Multiple(() =>
		{
			Assert.That(placement?.FolderColumns, Is.EqualTo(7));
			Assert.That(placement?.FolderRows, Is.EqualTo(4));
		});
	}

	[Test]
	public void A_pinned_widget_reports_the_folder_it_is_defined_in()
	{
		var parent = AddFolder(null, null, null);
		AddFolder(parent.Id, null, null);
		var widget = AddTo(parent, new WidgetEntity { IsPinned = true });

		var placement = _reader.Read(Owner, widget.Id.ToString())?.Placement;

		Assert.Multiple(() =>
		{
			Assert.That(placement?.FolderId, Is.EqualTo(parent.Id.ToString()));
			Assert.That(placement?.IsPinned, Is.True);
		});
	}

	[Test]
	public void Stored_data_that_is_not_an_object_reads_as_an_empty_object()
	{
		var widget = Add(Owner + "::chat", "not json");

		Assert.That(_reader.Read(Owner, widget.Id.ToString())?.Data.EnumerateObject(), Is.Empty);
	}

	[Test]
	public async Task An_integration_reads_through_its_own_widget_api_only_what_it_owns()
	{
		var own = Add(Owner + "::stats", "{}");
		var foreign = Add("app.macro-deck.youtube::stats", "{}");
		var api = new IntegrationWidgetApi(Owner, new WidgetApi(null!), new NoIconInvalidator(), _reader);
		var withoutReader = new IntegrationWidgetApi(Owner, new WidgetApi(null!), new NoIconInvalidator());

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(await api.GetWidgetDataAsync(own.Id.ToString()), Is.Not.Null);
			Assert.That(await api.GetWidgetDataAsync(foreign.Id.ToString()), Is.Null);
			Assert.That(await withoutReader.GetWidgetDataAsync(own.Id.ToString()), Is.Null);
		});
	}

	[Test]
	public void The_owned_list_holds_only_the_callers_widgets_and_follows_a_delete_and_a_type_change()
	{
		var folder = AddFolder(null, null, null);
		var kept = AddTo(folder, new WidgetEntity());
		var deleted = AddTo(folder, new WidgetEntity());
		var retyped = AddTo(folder, new WidgetEntity());
		Add("app.macro-deck.youtube::chat", "{}");
		Add("ActionButton", "{}");
		Add(Owner + "-other::chat", "{}");

		var before = _reader.ListOwned(Owner);
		folder.Widgets.Remove(deleted);
		retyped.Type = "ActionButton";
		var after = _reader.ListOwned(Owner);

		Assert.Multiple(() =>
		{
			Assert.That(before.Select(widget => widget.WidgetId),
				Is.EquivalentTo(new[] { kept.Id.ToString(), deleted.Id.ToString(), retyped.Id.ToString() }));
			Assert.That(before.Select(widget => widget.WidgetTypeId), Is.All.EqualTo(Owner + "::board"));
			Assert.That(after.Select(widget => widget.WidgetId), Is.EqualTo(new[] { kept.Id.ToString() }));
		});
	}

	[Test]
	public async Task An_integration_lists_its_own_widgets_and_a_host_without_a_reader_answers_not_known()
	{
		var folder = AddFolder(null, null, null);
		var own = AddTo(folder, new WidgetEntity());
		Add("app.macro-deck.youtube::stats", "{}");
		var api = new IntegrationWidgetApi(Owner, new WidgetApi(null!), new NoIconInvalidator(), _reader);
		var withoutReader = new IntegrationWidgetApi(Owner, new WidgetApi(null!), new NoIconInvalidator());

		var owned = await api.GetOwnedWidgetsAsync();
		var unknown = await withoutReader.GetOwnedWidgetsAsync();

		Assert.Multiple(() =>
		{
			Assert.That(owned?.Widgets.Select(widget => widget.WidgetId), Is.EqualTo(new[] { own.Id.ToString() }));
			Assert.That(owned?.IsTruncated, Is.False);
			Assert.That(unknown, Is.Null);
		});
	}

	private FolderEntity AddFolder(Guid? parentId, int? columns, int? rows)
	{
		var folder = new FolderEntity
		{
			Id = Guid.NewGuid(),
			Name = "folder",
			Order = 0,
			ProfileId = _profile.Id,
			ParentId = parentId,
			Columns = columns,
			Rows = rows
		};
		_folders.AddFolder(folder);
		return folder;
	}

	private static WidgetEntity AddTo(FolderEntity folder, WidgetEntity widget)
	{
		widget.Id = Guid.NewGuid();
		widget.FolderId = folder.Id;
		widget.Type = Owner + "::board";
		widget.Data = "{}";
		folder.Widgets.Add(widget);
		return widget;
	}

	private WidgetEntity Add(string type, string data)
	{
		var widget = new WidgetEntity { Id = Guid.NewGuid(), Type = type, Data = data };
		_folders.AddWidget(widget);
		return widget;
	}

	private sealed class OneProfileCache(ProfileEntity profile) : IProfileCache
	{
		public bool HadUnreadableProfiles => false;

		public ProfileEntity? GetById(Guid id)
		{
			return id == profile.Id ? profile : null;
		}

		public List<ProfileEntity> GetAll()
		{
			return [profile];
		}

		public Task InitializeCache()
		{
			return Task.CompletedTask;
		}

		public Task AddOrUpdate(ProfileEntity entity)
		{
			return Task.CompletedTask;
		}

		public Task<IReadOnlyList<ProfileEntity>> ApplyOrders(IReadOnlyDictionary<Guid, int> orders)
		{
			return Task.FromResult<IReadOnlyList<ProfileEntity>>([]);
		}

		public Task AddOrUpdateAggregate(ProfileEntity entity, IReadOnlyCollection<FolderEntity> folders)
		{
			return Task.CompletedTask;
		}

		public Task<IReadOnlyList<FolderEntity>> Remove(Guid id)
		{
			return Task.FromResult<IReadOnlyList<FolderEntity>>([]);
		}
	}

	private sealed class NoIconInvalidator : IWidgetIconInvalidator
	{
		public void Invalidate(string ownerId, string actionId)
		{
		}
	}
}
