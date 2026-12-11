using MacroDeckHost.Application.Network.Diagnostics;
using Serilog;

namespace MacroDeckHost.Infrastructure.Network.Firewall;

internal sealed class HostFirewallInspector : IHostFirewallInspector
{
	private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

	private readonly ILogger _logger = Log.ForContext<HostFirewallInspector>();

	public async Task<HostFirewallFacts> Inspect(string programPath, CancellationToken cancellationToken)
	{
		using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeout.CancelAfter(_timeout);

		try
		{
			if (OperatingSystem.IsWindows())
			{
				return new HostFirewallFacts
				{
					Windows = await Task.Run(WindowsFirewallReader.Read, timeout.Token).WaitAsync(timeout.Token)
				};
			}

			if (OperatingSystem.IsMacOS())
			{
				return new HostFirewallFacts { MacOs = await MacOsFirewallReader.Read(programPath, timeout.Token) };
			}

			if (OperatingSystem.IsLinux())
			{
				return new HostFirewallFacts { Linux = await LinuxFirewallReader.Read(timeout.Token) };
			}

			return HostFirewallFacts.NotSupported;
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			_logger.Warning("Reading the firewall state took longer than {Timeout}", _timeout);
			return HostFirewallFacts.CouldNotBeRead;
		}
		catch (Exception e) when (e is not OperationCanceledException)
		{
			_logger.Warning(e, "Could not read the firewall state");
			return HostFirewallFacts.CouldNotBeRead;
		}
	}
}
