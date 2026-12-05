using System.Collections.Concurrent;
using System.Text.Json;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Decks;
using MacroDeck.Sdk.Events;
using MacroDeck.Sdk.Notifications;
using MacroDeck.Sdk.Scripts;
using MacroDeck.Sdk.Storage;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Integrations.FileSystem;
using MacroDeckHost.Integrations.FileSystem.Native;
using MacroDeckHost.Tests.UnitTests.AutoHotkey;
using MacroDeckHost.Tests.UnitTests.Clipboard;

namespace MacroDeckHost.Tests.UnitTests.FileSystem;

internal sealed class FakeTrash : ITrash
{
	public TrashOutcome Outcome { get; set; } = TrashOutcome.Moved;

	public List<string> Requested { get; } = [];

	public Task<TrashOutcome> MoveToTrashAsync(string path, CancellationToken cancellationToken)
	{
		Requested.Add(path);
		if (Outcome == TrashOutcome.Moved)
		{
			if (PathIdentity.IsLink(path) && OperatingSystem.IsWindows() && Directory.Exists(path))
			{
				Directory.Delete(path, false);
			}
			else if (PathIdentity.IsLink(path))
			{
				File.Delete(path);
			}
			else if (Directory.Exists(path))
			{
				Directory.Delete(path, true);
			}
			else
			{
				File.Delete(path);
			}
		}

		return Task.FromResult(Outcome);
	}
}

internal sealed class FakeFileSystemContext : IIntegrationContext, IEventPublisher
{
	private IReadOnlyList<EventBinding> _bindings = [];

	public event Action? BindingsChanged;

	public IIntegrationConfig Config => throw new NotSupportedException();

	public FakeClipboardVariables OwnVariables { get; } = new();

	public IVariableApi Variables => OwnVariables;

	public FakeUserVariables Written { get; } = new();

	public IUserVariableApi UserVariables => Written;

	public ConcurrentQueue<(string EventId, IReadOnlyDictionary<string, object?> Payload)> Published { get; } = new();

	public IDeckNavigator Deck => throw new NotSupportedException();

	public IScriptApi Scripts => throw new NotSupportedException();

	public IWidgetApi Widgets => throw new NotSupportedException();

	public IEventPublisher Events => this;

	public IIntegrationStorage Storage { get; set; } = new InMemoryStorage();

	public IUserNotifier Notifications => throw new NotSupportedException();

	public static EventBinding Binding(string eventId, string folder, string filter = "*", bool recursive = false)
	{
		return new EventBinding
		{
			EventId = eventId,
			Parameters = new Dictionary<string, EventBindingValue>(StringComparer.Ordinal)
			{
				["folder"] = new(JsonSerializer.SerializeToElement(folder), "=="),
				["filter"] = new(JsonSerializer.SerializeToElement(filter), "=="),
				["recursive"] = new(JsonSerializer.SerializeToElement(recursive), "==")
			}
		};
	}

	public void Bind(params EventBinding[] bindings)
	{
		_bindings = bindings;
		BindingsChanged?.Invoke();
	}

	public void Variable(string name, VariableType type)
	{
		Written.Values[name] = (type, null);
	}

	public string? ValueOf(string name)
	{
		return Written.Values.TryGetValue(name, out var value) ? value.Value : null;
	}

	public void Publish(string eventId, IReadOnlyDictionary<string, object?>? parameters = null)
	{
		Published.Enqueue((eventId, parameters ?? new Dictionary<string, object?>()));
	}

	public IReadOnlyList<EventBinding> GetBindings()
	{
		return _bindings;
	}
}

internal sealed class TempFolder : IDisposable
{
	public TempFolder()
	{
		Root = Path.Join(Path.GetTempPath(), "md-fs-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(Root);
		Root = new DirectoryInfo(Root).FullName;
	}

	public string Root { get; }

	public string Combine(params string[] parts)
	{
		return Path.Join([Root, .. parts]);
	}

	public string Write(string relative, string content = "")
	{
		var path = Combine(relative);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, content);
		return path;
	}

	public string Link(string relative, string target)
	{
		var path = Combine(relative);
		try
		{
			Directory.CreateSymbolicLink(path, target);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			Assert.Ignore("Symbolic links cannot be created here: " + exception.Message);
		}

		return path;
	}

	public void Dispose()
	{
		try
		{
			Directory.Delete(Root, true);
		}
		catch (IOException)
		{
		}
	}
}

internal static class FileSystemActions
{
	public static Task<ActionResult> RunAsync(
		FileSystemIntegration integration,
		string actionId,
		params (string Name, object Value)[] parameters)
	{
		var action = integration.Actions.Single(candidate => candidate.Id == actionId);
		return action.CreateExecutor()
			.ExecuteAsync(new ActionExecutionContext
			{
				Parameters = parameters.ToDictionary(parameter => parameter.Name, parameter => parameter.Value)
			});
	}
}
