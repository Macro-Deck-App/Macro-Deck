using System.Diagnostics;
using System.Runtime.Versioning;
using MacroDeckHost.Integrations.System.Metrics;

namespace MacroDeckHost.Tests.UnitTests.MacOS.System;

[Platform("MacOsX")]
public class SystemMetricsMacOsTests
{
	private const long ConcurrentDiskChurnBytes = 256L * 1024 * 1024;
	private const double BytesPerGigabyte = 1024d * 1024d * 1024d;
	private const long PageSize = 16384;
	private const long TotalMemoryBytes = 48L * 1024 * 1024 * 1024;

	[Test]
	public async Task Factory_creates_macos_service_that_reads_total_memory_and_reports_gpu_support()
	{
		var metrics = SystemMetricsServiceFactory.Create();
		using (metrics as IDisposable)
		{
			Assert.That(metrics.IsSupported, Is.True);
			Assert.That(metrics.IsGpuSupported, Is.True);

			var memory = await metrics.GetMemoryAsync();

			Assert.That(memory, Is.Not.Null);
			Assert.Multiple(() =>
			{
				Assert.That(memory!.TotalBytes, Is.GreaterThan(0));
				Assert.That(memory.AvailableBytes, Is.InRange(0, memory.TotalBytes));
			});
		}
	}

	[Test]
	[SupportedOSPlatform("macos")]
	public void Used_memory_is_the_sum_of_app_wired_and_compressed_memory()
	{
		var statistics = VmStatistics(5.5, 17.6, 17.6, 3.38, 3.9, 21.92, 0);

		var memory = MacOsSystemMetricsService.ToMemoryInfo(statistics, TotalMemoryBytes, PageSize);

		Assert.Multiple(() =>
		{
			Assert.That(memory.TotalBytes, Is.EqualTo(TotalMemoryBytes));
			Assert.That(memory.UsedBytes / BytesPerGigabyte, Is.EqualTo(29.2).Within(0.01));
			Assert.That(memory.UsedBytes * 100d / memory.TotalBytes, Is.EqualTo(61).Within(0.5));
		});
	}

	[Test]
	[SupportedOSPlatform("macos")]
	public void Used_memory_does_not_depend_on_page_aging_or_the_file_cache()
	{
		var mostlyActive = VmStatistics(18, 20, 2, 4, 4, 20, 0);
		var mostlyInactive = VmStatistics(18, 2, 20, 4, 4, 20, 0);
		var largeFileCache = VmStatistics(8, 15, 17, 4, 4, 20, 0);

		var used = new[] { mostlyActive, mostlyInactive, largeFileCache }
			.Select(statistics => MacOsSystemMetricsService.ToMemoryInfo(statistics, TotalMemoryBytes, PageSize))
			.Select(memory => memory.UsedBytes / BytesPerGigabyte);

		Assert.That(used, Is.All.EqualTo(28).Within(0.01));
	}

	[TestCase(20, 5, 23)]
	[TestCase(1, 2, 8)]
	[TestCase(60, 0, 48)]
	[SupportedOSPlatform("macos")]
	public void Purgeable_memory_is_not_used_and_the_result_stays_within_the_total(
		double anonymous,
		double purgeable,
		double expectedUsed)
	{
		var statistics = VmStatistics(10, 10, 10, 4, 4, anonymous, purgeable);

		var memory = MacOsSystemMetricsService.ToMemoryInfo(statistics, TotalMemoryBytes, PageSize);

		Assert.That(memory.UsedBytes / BytesPerGigabyte, Is.EqualTo(expectedUsed).Within(0.01));
	}

	private static uint[] VmStatistics(
		double free,
		double active,
		double inactive,
		double wired,
		double compressor,
		double anonymous,
		double purgeable)
	{
		var statistics = new uint[38];
		statistics[0] = Pages(free);
		statistics[1] = Pages(active);
		statistics[2] = Pages(inactive);
		statistics[3] = Pages(wired);
		statistics[22] = Pages(purgeable);
		statistics[32] = Pages(compressor);
		statistics[35] = Pages(anonymous);
		return statistics;
	}

	private static uint Pages(double gigabytes)
	{
		return (uint)(gigabytes * BytesPerGigabyte / PageSize);
	}

	[Test]
	[SupportedOSPlatform("macos")]
	public async Task The_gpu_reading_matches_what_ioreg_reports()
	{
		var ioreg = await RunIoRegAsync();
		var reportsModel = ioreg.Contains("\"model\"", StringComparison.Ordinal);
		var reportsUtilization = ioreg.Contains("\"Device Utilization %\"", StringComparison.Ordinal);

		var sample = MacOsGpuInterop.ReadAccelerator();

		Assert.Multiple(() =>
		{
			Assert.That(sample.Name is not null, Is.EqualTo(reportsModel));
			if (sample.Name is not null)
			{
				Assert.That(ioreg, Does.Contain(sample.Name));
			}

			Assert.That(sample.UsagePercent is not null, Is.EqualTo(reportsUtilization));
			if (sample.UsagePercent is { } usage)
			{
				Assert.That(usage, Is.InRange(0.0, 100.0));
			}
		});
	}

	private static async Task<string> RunIoRegAsync()
	{
		var startInfo = new ProcessStartInfo("ioreg")
		{
			RedirectStandardOutput = true,
			UseShellExecute = false
		};
		foreach (var argument in new[] { "-r", "-d", "1", "-w", "0", "-c", "IOAccelerator" })
		{
			startInfo.ArgumentList.Add(argument);
		}

		using var process = Process.Start(startInfo)!;
		var output = await process.StandardOutput.ReadToEndAsync();
		await process.WaitForExitAsync();
		return output;
	}

	[Test]
	public async Task The_startup_disk_is_listed_with_its_finder_usage_and_activity()
	{
		var metrics = SystemMetricsServiceFactory.Create();
		using (metrics as IDisposable)
		{
			await metrics.GetDisksAsync();
			await Task.Delay(TimeSpan.FromSeconds(1.6));
			var data = new DriveInfo("/System/Volumes/Data");
			var dataUsedBytes = data.TotalSize - data.TotalFreeSpace;
			var startup = (await metrics.GetDisksAsync()).SingleOrDefault(disk => disk.MountPoint == "/");

			Assert.That(startup, Is.Not.Null);
			Assert.Multiple(() =>
			{
				Assert.That(startup!.Name, Is.Not.Empty.And.Not.EqualTo("/"));
				Assert.That(startup.FileSystem, Is.EqualTo("apfs"));
				Assert.That(startup.TotalBytes, Is.GreaterThan(0));
				// Other processes write and delete files between the two samples; allow that churn.
				Assert.That(startup.UsedBytes, Is.GreaterThanOrEqualTo(dataUsedBytes - ConcurrentDiskChurnBytes));
				Assert.That(startup.Activity, Is.Not.Null);
			});
		}
	}

	[Test]
	public async Task System_volumes_hidden_in_finder_are_not_listed()
	{
		var metrics = SystemMetricsServiceFactory.Create();
		using (metrics as IDisposable)
		{
			var disks = await metrics.GetDisksAsync();

			Assert.That(disks.Select(disk => disk.MountPoint), Has.None.StartsWith("/System/Volumes/"));
		}
	}
}
