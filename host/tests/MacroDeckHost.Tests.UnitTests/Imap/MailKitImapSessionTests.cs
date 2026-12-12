using System.Net;
using System.Net.Sockets;
using System.Text;
using MacroDeckHost.Integrations.Imap.Configuration;
using MacroDeckHost.Integrations.Imap.Protocol;
using MailKit.Security;

namespace MacroDeckHost.Tests.UnitTests.Imap;

[TestFixture]
internal sealed class MailKitImapSessionTests
{
	private const string TooManyConnections = "NO [ALERT] Too many simultaneous connections. (Failure)";
	private const string InvalidCredentials = "NO [AUTHENTICATIONFAILED] Invalid credentials (Failure)";

	private static readonly ImapAccountSettings _settings = new("imap.example.com",
		993,
		ImapSecurity.SslTls,
		"alex@example.com",
		"secret",
		"INBOX");

	[TestCase(false)]
	[TestCase(true)]
	public async Task A_sign_in_refused_with_an_alert_is_a_refusal_carrying_the_servers_text(bool sasl)
	{
		await using var peer = new ScriptedImapPeer(sasl, TooManyConnections);

		var failure = await OpenAndCatchAsync(peer);

		Assert.Multiple(() =>
		{
			Assert.That(failure?.Failure, Is.EqualTo(ImapFailure.Refused));
			Assert.That(failure?.Message, Is.EqualTo("Too many simultaneous connections. (Failure)"));
		});
	}

	[TestCase(false)]
	[TestCase(true)]
	public async Task A_sign_in_refused_without_an_alert_is_an_authentication_failure(bool sasl)
	{
		await using var peer = new ScriptedImapPeer(sasl, InvalidCredentials);

		var failure = await OpenAndCatchAsync(peer);

		Assert.That(failure?.Failure, Is.EqualTo(ImapFailure.Authentication));
	}

	[Test]
	public async Task An_alert_after_a_successful_sign_in_still_opens_the_folder()
	{
		await using var peer = new ScriptedImapPeer(false, null, "Maintenance tonight");

		var failure = await OpenAndCatchAsync(peer);

		Assert.That(failure, Is.Null);
	}

	private static async Task<ImapSessionException?> OpenAndCatchAsync(ScriptedImapPeer peer)
	{
		await using var session = new MailKitImapSession((client, _, cancellationToken)
			=> client.ConnectAsync(peer.Connect(),
				"localhost",
				peer.Port,
				SecureSocketOptions.None,
				cancellationToken));
		try
		{
			await session.OpenAsync(_settings, CancellationToken.None);
			return null;
		}
		catch (ImapSessionException ex)
		{
			return ex;
		}
	}

	private sealed class ScriptedImapPeer : IAsyncDisposable
	{
		private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
		private readonly bool _sasl;
		private readonly string? _signInRefusal;
		private readonly string? _folderAlert;
		private readonly CancellationTokenSource _stop = new();
		private readonly Task _serving;
		private TcpClient? _client;

		public ScriptedImapPeer(bool sasl, string? signInRefusal, string? folderAlert = null)
		{
			_sasl = sasl;
			_signInRefusal = signInRefusal;
			_folderAlert = folderAlert;
			_listener.Start();
			_serving = ServeAsync(_stop.Token);
		}

		public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

		public NetworkStream Connect()
		{
			_client = new TcpClient();
			_client.Connect(IPAddress.Loopback, Port);
			return _client.GetStream();
		}

		public async ValueTask DisposeAsync()
		{
			await _stop.CancelAsync();
			_listener.Stop();
			_client?.Dispose();
			try
			{
				await _serving;
			}
			catch (Exception ex) when (ex is OperationCanceledException or IOException or SocketException)
			{
			}

			_stop.Dispose();
		}

		private async Task ServeAsync(CancellationToken cancellationToken)
		{
			using var connection = await _listener.AcceptTcpClientAsync(cancellationToken);
			await using var stream = connection.GetStream();
			using var reader = new StreamReader(stream, Encoding.ASCII);
			await using var writer = new StreamWriter(stream, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
			var capabilities = "IMAP4rev1" + (_sasl ? " AUTH=PLAIN" : string.Empty);

			await writer.WriteLineAsync($"* OK [CAPABILITY {capabilities}] ready");
			while (await reader.ReadLineAsync(cancellationToken) is { } line)
			{
				var parts = line.Split(' ', 3);
				var tag = parts[0];
				switch (parts.Length > 1 ? parts[1].ToUpperInvariant() : string.Empty)
				{
					case "CAPABILITY":
						await writer.WriteLineAsync($"* CAPABILITY {capabilities}");
						await writer.WriteLineAsync($"{tag} OK done");
						break;
					case "AUTHENTICATE":
						await writer.WriteLineAsync("+ ");
						await reader.ReadLineAsync(cancellationToken);
						await writer.WriteLineAsync($"{tag} {_signInRefusal ?? "OK signed in"}");
						break;
					case "LOGIN":
						await writer.WriteLineAsync($"{tag} {_signInRefusal ?? "OK signed in"}");
						break;
					case "LIST":
						await writer.WriteLineAsync("* LIST () \"/\" INBOX");
						await writer.WriteLineAsync($"{tag} OK done");
						break;
					case "EXAMINE":
					case "SELECT":
						if (_folderAlert is not null)
						{
							await writer.WriteLineAsync($"* OK [ALERT] {_folderAlert}");
						}

						await writer.WriteLineAsync("* 0 EXISTS");
						await writer.WriteLineAsync("* OK [UIDVALIDITY 1] valid");
						await writer.WriteLineAsync($"{tag} OK [READ-ONLY] done");
						break;
					case "LOGOUT":
						await writer.WriteLineAsync("* BYE");
						await writer.WriteLineAsync($"{tag} OK bye");
						return;
					default:
						await writer.WriteLineAsync($"{tag} OK done");
						break;
				}
			}
		}
	}
}
