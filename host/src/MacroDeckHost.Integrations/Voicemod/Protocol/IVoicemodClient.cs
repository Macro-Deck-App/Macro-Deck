namespace MacroDeckHost.Integrations.Voicemod.Protocol;

internal interface IVoicemodClient : IDisposable
{
	event EventHandler<VoicemodMessage>? MessageReceived;

	event EventHandler<string?>? Disconnected;

	bool IsConnected { get; }

	Task ConnectAsync(string clientKey, CancellationToken cancellationToken);

	Task SendAsync(
		string action,
		IReadOnlyDictionary<string, object?>? payload = null,
		CancellationToken cancellationToken = default);

	Task DisconnectAsync();
}

internal sealed class VoicemodAuthenticationException(int? code) : Exception("Voicemod rejected the API key.")
{
	public int? Code { get; } = code;
}

internal sealed class VoicemodUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
