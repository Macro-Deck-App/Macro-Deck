using System.Diagnostics;
using System.Text;
using MacroDeckHost.Integrations.Voicemod.Protocol;

namespace MacroDeckHost.Tests.UnitTests.Voicemod;

internal sealed class FakeVoicemodClient : IVoicemodClient
{
	private readonly Lock _lock = new();
	private readonly List<(string Action, IReadOnlyDictionary<string, object?>? Payload)> _sent = [];

	public event EventHandler<VoicemodMessage>? MessageReceived;

	public event EventHandler<string?>? Disconnected;

	public Exception? ConnectException { get; set; }

	public string? ClientKey { get; private set; }

	public bool IsConnected { get; private set; }

	public bool Disposed { get; private set; }

	public IReadOnlyList<(string Action, IReadOnlyDictionary<string, object?>? Payload)> Sent
	{
		get
		{
			lock (_lock)
			{
				return [.. _sent];
			}
		}
	}

	public IEnumerable<string> SentActions => Sent.Select(message => message.Action);

	public Task ConnectAsync(string clientKey, CancellationToken cancellationToken)
	{
		ClientKey = clientKey;
		if (ConnectException is { } exception)
		{
			return Task.FromException(exception);
		}

		IsConnected = true;
		return Task.CompletedTask;
	}

	public Task SendAsync(
		string action,
		IReadOnlyDictionary<string, object?>? payload = null,
		CancellationToken cancellationToken = default)
	{
		if (!IsConnected)
		{
			throw new VoicemodUnavailableException("not connected");
		}

		lock (_lock)
		{
			_sent.Add((action, payload));
		}

		return Task.CompletedTask;
	}

	public void Push(string json)
	{
		MessageReceived?.Invoke(this, VoicemodMessage.Parse(Encoding.UTF8.GetBytes(json))!);
	}

	public void Drop()
	{
		IsConnected = false;
		Disconnected?.Invoke(this, "dropped");
	}

	public Task DisconnectAsync()
	{
		IsConnected = false;
		return Task.CompletedTask;
	}

	public void Dispose()
	{
		IsConnected = false;
		Disposed = true;
	}

	public static async Task WaitForAsync(Func<bool> condition, string because)
	{
		var stopwatch = Stopwatch.StartNew();
		while (!condition() && stopwatch.Elapsed < TimeSpan.FromSeconds(5))
		{
			await Task.Delay(10);
		}

		Assert.That(condition(), Is.True, $"Timed out waiting for {because}.");
	}
}
