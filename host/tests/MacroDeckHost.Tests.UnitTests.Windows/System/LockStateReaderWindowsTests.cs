using System.Runtime.Versioning;
using MacroDeckHost.Platform.Lock;

namespace MacroDeckHost.Tests.UnitTests.Windows.System;

[Platform("Win")]
[SupportedOSPlatform("windows")]
public class LockStateReaderWindowsTests
{
	[Test]
	public void Factory_returns_a_supported_reader()
	{
		var reader = LockStateReaderFactory.Create();

		Assert.Multiple(() =>
		{
			Assert.That(reader, Is.InstanceOf<WindowsLockStateReader>());
			Assert.That(reader.IsSupported, Is.True);
			Assert.That(reader.UnsupportedReason, Is.Null);
		});
	}

	[Test]
	public void IsLocked_returns_a_value_without_throwing()
	{
		var reader = LockStateReaderFactory.Create();

		bool? locked = null;
		Assert.DoesNotThrow(() => locked = reader.IsLocked());

		Assert.That(locked, Is.Not.Null);
		TestContext.Out.WriteLine($"IsLocked: {locked}");
	}

	[Test]
	public void A_locked_session_reads_locked_while_the_input_desktop_can_still_be_opened()
	{
		var reader = new WindowsLockStateReader(() => true, () => false);

		Assert.That(reader.IsLocked(), Is.True);
	}

	[TestCase(false)]
	[TestCase(null)]
	public void The_secure_desktop_reads_locked_whatever_the_session_reports(bool? sessionLocked)
	{
		var reader = new WindowsLockStateReader(() => sessionLocked, () => true);

		Assert.That(reader.IsLocked(), Is.True);
	}

	[TestCase(false)]
	[TestCase(null)]
	public void An_open_input_desktop_reads_unlocked_unless_the_session_is_locked(bool? sessionLocked)
	{
		var reader = new WindowsLockStateReader(() => sessionLocked, () => false);

		Assert.That(reader.IsLocked(), Is.False);
	}

	[Test]
	public void The_real_session_does_not_read_locked_while_its_input_desktop_can_be_opened()
	{
		if (WindowsLockStateReader.ReadInputDesktopUnavailable())
		{
			Assert.Ignore("This session has no input desktop to open, so locked is the correct reading here.");
		}

		Assert.Multiple(() =>
		{
			Assert.That(WindowsLockStateReader.ReadSessionLocked(), Is.Not.True);
			Assert.That(new WindowsLockStateReader().IsLocked(), Is.False);
		});
	}
}
