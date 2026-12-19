using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using System.Security.Principal;
using MacroDeck.Sdk.Logging;
using Serilog;

namespace MacroDeckHost.Integrations.GamePerformance.Native;

[SupportedOSPlatform("windows")]
internal sealed class WindowsPerformanceLogUsers : IPerformanceLogUsers
{
	private const string GroupSid = "S-1-5-32-559";
	private const int ErrorCancelled = 1223;
	private const int NerrSuccess = 0;
	private const uint LgIncludeIndirect = 1;
	private const uint MaxPreferredLength = uint.MaxValue;

	private static readonly ILogger _logger
		= IntegrationLog.For<WindowsPerformanceLogUsers>(GamePerformanceIntegration.IntegrationId);

	public bool IsMemberOnRecord()
	{
		return GroupName() is { } group
			&& CurrentUser() is { } user
			&& LocalGroups(user).Contains(LocalName(group), StringComparer.OrdinalIgnoreCase);
	}

	public async Task<PermissionGrant> GrantAsync(CancellationToken cancellationToken)
	{
		if (GroupName() is not { } group || CurrentUser() is not { } user || !IsSafe(group) || !IsSafe(user))
		{
			return PermissionGrant.Failed;
		}

		var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "net.exe"))
		{
			Arguments = $"localgroup \"{LocalName(group)}\" \"{user}\" /add",
			UseShellExecute = true,
			Verb = "runas",
			WindowStyle = ProcessWindowStyle.Hidden
		};

		try
		{
			using var process = Process.Start(start);
			if (process is null)
			{
				return PermissionGrant.Failed;
			}

			await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

			// net.exe also fails when the account already is a member, which is the outcome asked for.
			return process.ExitCode == 0 || IsMemberOnRecord() ? PermissionGrant.Added : PermissionGrant.Failed;
		}
		catch (Win32Exception exception) when (exception.NativeErrorCode == ErrorCancelled)
		{
			return PermissionGrant.Declined;
		}
		catch (Win32Exception exception)
		{
			_logger.Warning(exception, "Adding the account to Performance Log Users failed");
			return PermissionGrant.Failed;
		}
	}

	private static string? GroupName()
	{
		try
		{
			return new SecurityIdentifier(GroupSid).Translate(typeof(NTAccount)).Value;
		}
		catch (SystemException)
		{
			return null;
		}
	}

	private static string? CurrentUser()
	{
		try
		{
			using var identity = WindowsIdentity.GetCurrent();
			return identity.Name is { Length: > 0 } name ? name : null;
		}
		catch (SecurityException)
		{
			return null;
		}
	}

	private static string LocalName(string account)
	{
		var separator = account.IndexOf('\\', StringComparison.Ordinal);
		return separator < 0 ? account : account[(separator + 1)..];
	}

	// The names go into a command line, so anything that could end or escape a quoted argument is refused.
	private static bool IsSafe(string value)
	{
		return value.IndexOfAny(['"', '\r', '\n', '\0']) < 0;
	}

	private static List<string> LocalGroups(string user)
	{
		var status = NetUserGetLocalGroups(null,
			user,
			0,
			LgIncludeIndirect,
			out var buffer,
			MaxPreferredLength,
			out var entries,
			out _);
		try
		{
			if (status != NerrSuccess || buffer == nint.Zero)
			{
				return [];
			}

			var groups = new List<string>((int)entries);
			for (var index = 0; index < entries; index++)
			{
				if (Marshal.PtrToStringUni(Marshal.ReadIntPtr(buffer, index * nint.Size)) is { } name)
				{
					groups.Add(name);
				}
			}

			return groups;
		}
		finally
		{
			if (buffer != nint.Zero)
			{
				_ = NetApiBufferFree(buffer);
			}
		}
	}

	[DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
	private static extern int NetUserGetLocalGroups(
		string? serverName,
		string userName,
		uint level,
		uint flags,
		out nint buffer,
		uint preferredMaximumLength,
		out uint entriesRead,
		out uint totalEntries);

	[DllImport("netapi32.dll")]
	private static extern int NetApiBufferFree(nint buffer);
}
