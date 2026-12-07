using System.Text.Json.Nodes;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Secrets;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Domain.Widgets;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Widgets;

[TestFixture]
public class WidgetBatchEditServiceTests
{
	private const string Secret = "11111111-1111-1111-1111-111111111111";

	[Test]
	public async Task EverySelectedWidget_TakesTheChange_AndKeepsItsOwnOtherValues()
	{
		var edited = Button(1, """{"label":"Edited","fontSize":12}""");
		var second = Button(2, """{"label":"Second","fontSize":30,"labelColor":"#00ff00"}""");
		var third = Button(3, """{"label":"Third"}""");
		var fixture = new Fixture(edited, second, third);

		var result = await fixture.Service.ApplyAsync(edited.Id,
			[edited.Id, second.Id, third.Id],
			"""{"label":"Edited","fontSize":12}""",
			"""{"label":"Edited","fontSize":12,"backgroundColor":"#ff0000"}""");

		Assert.Multiple(() =>
		{
			Assert.That(result, Is.EqualTo(new WidgetBatchEditResult(WidgetBatchEditOutcome.Applied, false)));
			Assert.That(fixture.Widgets.Updated, Is.EquivalentTo(new[] { edited, second, third }));
			Assert.That(Text(edited, "backgroundColor"), Is.EqualTo("#ff0000"));
			Assert.That(Text(second, "backgroundColor"), Is.EqualTo("#ff0000"));
			Assert.That(Text(third, "backgroundColor"), Is.EqualTo("#ff0000"));
			Assert.That(Text(second, "label"), Is.EqualTo("Second"));
			Assert.That(Data(second)["fontSize"]!.GetValue<int>(), Is.EqualTo(30));
			Assert.That(Text(second, "labelColor"), Is.EqualTo("#00ff00"));
			Assert.That(Data(third).ContainsKey("fontSize"), Is.False);
		});
	}

	[Test]
	public async Task SelectionOfDifferentTypes_IsRefused_AndNothingIsWritten()
	{
		var button = Button(1, """{"label":"A"}""");
		var slider = Widget(2, WidgetTypeIds.Slider, """{"label":"B"}""");
		var fixture = new Fixture(button, slider);

		var result = await fixture.Service.ApplyAsync(button.Id,
			[button.Id, slider.Id],
			"""{"label":"A"}""",
			"""{"label":"A","backgroundColor":"#ff0000"}""");

		Assert.Multiple(() =>
		{
			Assert.That(result.Outcome, Is.EqualTo(WidgetBatchEditOutcome.MixedTypes));
			Assert.That(fixture.Widgets.Updated, Is.Empty);
		});
	}

	[Test]
	public async Task WidgetThatNoLongerExists_FailsTheBatch_AndNothingIsWritten()
	{
		var button = Button(1, """{"label":"A"}""");
		var fixture = new Fixture(button);

		var result = await fixture.Service.ApplyAsync(button.Id,
			[button.Id, Id(9)],
			"""{"label":"A"}""",
			"""{"label":"A","backgroundColor":"#ff0000"}""");

		Assert.Multiple(() =>
		{
			Assert.That(result.Outcome, Is.EqualTo(WidgetBatchEditOutcome.WidgetNotFound));
			Assert.That(fixture.Widgets.Updated, Is.Empty);
		});
	}

	[Test]
	public async Task NoChange_WritesNothing()
	{
		var button = Button(1, """{"label":"A"}""");
		var other = Button(2, """{"label":"B"}""");
		var fixture = new Fixture(button, other);

		var result = await fixture.Service.ApplyAsync(button.Id,
			[button.Id, other.Id],
			"""{"label":"A"}""",
			"""{"label":"A"}""");

		Assert.Multiple(() =>
		{
			Assert.That(result.Outcome, Is.EqualTo(WidgetBatchEditOutcome.NothingToApply));
			Assert.That(fixture.Widgets.Updated, Is.Empty);
		});
	}

	[Test]
	public async Task TargetWithAnOlderSchemaProblem_StillTakesAValidChange()
	{
		var edited = Button(1, """{"label":"A"}""");
		var old = Button(2, """{"label":"Old","fontSize":"big"}""");
		var fixture = new Fixture(edited, old);

		var result = await fixture.Service.ApplyAsync(edited.Id,
			[edited.Id, old.Id],
			"""{"label":"A"}""",
			"""{"label":"A","backgroundColor":"#ff0000"}""");

		Assert.Multiple(() =>
		{
			Assert.That(result.Outcome, Is.EqualTo(WidgetBatchEditOutcome.Applied));
			Assert.That(Text(old, "backgroundColor"), Is.EqualTo("#ff0000"));
		});
	}

	[Test]
	public async Task ChangeTheSchemaRejects_WritesNoWidget_AndClonesNoSecret()
	{
		var edited = Button(1, """{"label":"A"}""");
		var other = Button(2, """{"label":"B"}""");
		var fixture = new Fixture(edited, other);

		var result = await fixture.Service.ApplyAsync(edited.Id,
			[edited.Id, other.Id],
			"""{"label":"A"}""",
			WithSecret("""{"label":"A","fontSize":"big","note":{"$secret":"SECRET"}}"""));

		Assert.Multiple(() =>
		{
			Assert.That(result.Outcome, Is.EqualTo(WidgetBatchEditOutcome.Rejected));
			Assert.That(fixture.Widgets.Updated, Is.Empty);
			Assert.That(fixture.Secrets.Cloned, Is.Empty);
		});
	}

	[Test]
	public async Task SecretInAnAddedAction_IsClonedForEveryOtherWidget_AndStaysOnTheEditedOne()
	{
		var edited = Button(1, """{"label":"A","flows":[]}""");
		var second = Button(2, """{"label":"B","flows":[]}""");
		var third = Button(3, """{"label":"C","flows":[]}""");
		var fixture = new Fixture(edited, second, third);

		var result = await fixture.Service.ApplyAsync(edited.Id,
			[edited.Id, second.Id, third.Id],
			"""{"label":"A","flows":[]}""",
			WithSecret("""
					   {"label":"A","flows":[{"triggerId":"onShortPress","triggerType":"onShortPress","children":[
					   {"id":"n1","parameters":[{"id":"token","value":{"$secret":"SECRET"}}]}]}]}
					   """));

		var references = new[] { edited, second, third }
			.Select(widget => SecretReferences.Extract(widget.Data).Single())
			.ToList();
		Assert.Multiple(() =>
		{
			Assert.That(result.Outcome, Is.EqualTo(WidgetBatchEditOutcome.Applied));
			Assert.That(references[0], Is.EqualTo(Guid.Parse(Secret)));
			Assert.That(references, Is.Unique);
			Assert.That(fixture.Secrets.Cloned, Has.Count.EqualTo(2));
			Assert.That(fixture.Secrets.Scrubbed, Is.Empty);
		});
	}

	[Test]
	public async Task FailedWrite_IsReported_AndItsSecretClonesAreRemoved()
	{
		var edited = Button(1, """{"label":"A","flows":[]}""");
		var second = Button(2, """{"label":"B","flows":[]}""");
		var fixture = new Fixture(edited, second);
		fixture.Widgets.FailWrites = true;

		var result = await fixture.Service.ApplyAsync(edited.Id,
			[edited.Id, second.Id],
			"""{"label":"A","flows":[]}""",
			WithSecret("""
					   {"label":"A","flows":[{"triggerId":"onShortPress","triggerType":"onShortPress","children":[
					   {"id":"n1","parameters":[{"id":"token","value":{"$secret":"SECRET"}}]}]}]}
					   """));

		Assert.Multiple(() =>
		{
			Assert.That(result.Outcome, Is.EqualTo(WidgetBatchEditOutcome.WriteFailed));
			Assert.That(fixture.Secrets.Scrubbed, Is.EquivalentTo(fixture.Secrets.Cloned));
			Assert.That(fixture.Secrets.Scrubbed, Has.None.EqualTo(Guid.Parse(Secret)));
		});
	}

	private static string WithSecret(string json)
	{
		return json.Replace("SECRET", Secret, StringComparison.Ordinal);
	}

	private static Guid Id(int number)
	{
		return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
	}

	private static WidgetEntity Button(int number, string data)
	{
		return Widget(number, WidgetTypeIds.ActionButton, data);
	}

	private static WidgetEntity Widget(int number, string type, string data)
	{
		return new WidgetEntity { Id = Id(number), Type = type, Data = JsonNode.Parse(data)!.ToJsonString() };
	}

	private static JsonObject Data(WidgetEntity widget)
	{
		return JsonNode.Parse(widget.Data!)!.AsObject();
	}

	private static string? Text(WidgetEntity widget, string key)
	{
		return Data(widget)[key]?.GetValue<string>();
	}

	private sealed class Fixture
	{
		public Fixture(params WidgetEntity[] widgets)
		{
			var folder = new FolderEntity
			{
				Id = Guid.NewGuid(),
				ProfileId = Guid.NewGuid(),
				Name = "Home",
				Order = 0,
				Widgets = [.. widgets]
			};

			var registry = new WidgetTypeRegistry(new RecordingMediator());
			Widgets = new RecordingWidgetService();
			Secrets = new RecordingSecrets();
			Service = new WidgetBatchEditService(new SingleFolderCache(folder),
				Widgets,
				new WidgetDataWriteLock(),
				new WidgetDataSchemaProvider(registry),
				Secrets,
				Secrets,
				new LoggerConfiguration().CreateLogger());
		}

		public RecordingWidgetService Widgets { get; }
		public RecordingSecrets Secrets { get; }
		public WidgetBatchEditService Service { get; }
	}

	private sealed class RecordingSecrets : IWidgetSecretCloner, IWidgetSecretScrubber
	{
		public List<Guid> Cloned { get; } = [];

		public List<Guid> Scrubbed { get; } = [];

		public Task<string?> CloneReferencedSecrets(string? widgetData)
		{
			var result = widgetData;
			foreach (var original in SecretReferences.Extract(widgetData))
			{
				var clone = Guid.NewGuid();
				Cloned.Add(clone);
				result = result!.Replace(original.ToString(), clone.ToString(), StringComparison.Ordinal);
			}

			return Task.FromResult(result);
		}

		public Task ScrubReferencedSecrets(string? widgetData)
		{
			Scrubbed.AddRange(SecretReferences.Extract(widgetData));
			return Task.CompletedTask;
		}

		public Task ScrubUnreferencedSecrets(
			IEnumerable<string?> removedWidgetData,
			IEnumerable<string?> remainingWidgetData)
		{
			throw new NotSupportedException();
		}
	}

	private sealed class RecordingWidgetService : IWidgetService
	{
		public Task<Result<WidgetEntity, WidgetError>> UpdateData(
			Guid widgetId,
			string data,
			WidgetUpdateSource source)
		{
			throw new NotSupportedException();
		}

		public List<WidgetEntity> Updated { get; } = [];

		public bool FailWrites { get; set; }

		public Task<Result<WidgetEntity, WidgetError>> Update(WidgetEntity widget)
		{
			if (FailWrites)
			{
				return Task.FromResult(Result.Fail<WidgetEntity, WidgetError>(WidgetError.NotFound));
			}

			Updated.Add(widget);
			return Task.FromResult(Result.Ok<WidgetEntity, WidgetError>(widget));
		}

		public Task<Result<WidgetEntity, WidgetError>> Create(
			Guid folderId,
			WidgetEntity widget,
			Guid? sourceWidgetId = null)
		{
			throw new NotSupportedException();
		}

		public Task<Result<List<WidgetEntity>, WidgetError>> UpdatePositions(
			Guid folderId,
			IReadOnlyList<WidgetPlacement> placements)
		{
			throw new NotSupportedException();
		}

		public Task<Result<WidgetError>> Delete(Guid widgetId, Guid folderId)
		{
			throw new NotSupportedException();
		}

		public Task<Result<WidgetEntity, WidgetError>> SetPinned(
			Guid folderId,
			Guid widgetId,
			bool pinned,
			PinScope? scope = null)
		{
			throw new NotSupportedException();
		}

		public Task<Result<List<WidgetEntity>, WidgetError>> CreateMany(
			Guid folderId,
			IReadOnlyList<WidgetEntity> widgets,
			IReadOnlyList<Guid>? replaceIds = null,
			IReadOnlyList<Guid?>? sourceWidgetIds = null)
		{
			throw new NotSupportedException();
		}

		public Task<Result<WidgetError>> DeleteMany(Guid folderId, IReadOnlyList<Guid> widgetIds)
		{
			throw new NotSupportedException();
		}

		public Task<Result<List<WidgetEntity>, WidgetError>> SetPinnedMany(
			Guid folderId,
			IReadOnlyList<Guid> widgetIds,
			bool pinned,
			PinScope? scope = null)
		{
			throw new NotSupportedException();
		}
	}

	private sealed class SingleFolderCache : IFolderCache
	{
		private readonly FolderEntity _folder;

		public SingleFolderCache(FolderEntity folder)
		{
			_folder = folder;
		}

		public List<FolderEntity> GetAllFolders()
		{
			return [_folder];
		}

		public FolderEntity? GetFolderById(Guid id)
		{
			return id == _folder.Id ? _folder : null;
		}

		public Task InitializeCache()
		{
			return Task.CompletedTask;
		}

		public List<FolderEntity> GetFoldersByParentId(Guid? parentId)
		{
			return [_folder];
		}

		public List<FolderEntity> GetFoldersByProfileId(Guid profileId)
		{
			return [_folder];
		}

		public Task AddOrUpdate(FolderEntity folder)
		{
			return Task.CompletedTask;
		}

		public Task AddOrUpdateRange(IReadOnlyCollection<FolderEntity> folders)
		{
			return Task.CompletedTask;
		}

		public Task<FolderSubtreeRemoval> RemoveSubtree(Guid rootId)
		{
			return Task.FromResult(new FolderSubtreeRemoval(false, [], []));
		}

		public void AddWidget(Guid folderId, WidgetEntity widget)
		{
		}

		public void AddWidgets(Guid folderId, IReadOnlyList<WidgetEntity> widgets)
		{
		}

		public void UpdateWidget(Guid folderId, WidgetEntity widget)
		{
		}

		public void UpdateWidgets(Guid folderId, IReadOnlyList<WidgetEntity> widgets)
		{
		}

		public void UpdateWidgetPositions(Guid folderId, IReadOnlyList<WidgetPlacement> placements)
		{
		}

		public void RemoveWidget(Guid folderId, Guid widgetId)
		{
		}

		public void RemoveWidgets(Guid folderId, IReadOnlyList<Guid> widgetIds)
		{
		}

		public void ReplaceWidgets(Guid folderId, IReadOnlyList<Guid> removeIds, IReadOnlyList<WidgetEntity> addWidgets)
		{
		}
	}
}
