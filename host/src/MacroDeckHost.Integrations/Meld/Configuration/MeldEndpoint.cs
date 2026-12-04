using System.Net;

namespace MacroDeckHost.Integrations.Meld.Configuration;

internal static class MeldEndpoint
{
	public const string DefaultHost = "127.0.0.1";
	public const int DefaultPort = 13376;

	public static Uri Build(string host, int port)
	{
		var value = host.Trim();
		if (Uri.CheckHostName(value) == UriHostNameType.Unknown)
		{
			throw new UriFormatException($"'{value}' is not a host name or address.");
		}

		var builder = new UriBuilder("ws", value, port);
		return builder.Uri;
	}

	public static bool IsLoopback(string host)
	{
		var value = host.Trim();
		if (string.Equals(value, "localhost", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}

		return IPAddress.TryParse(value, out var address) && IPAddress.IsLoopback(address);
	}
}
