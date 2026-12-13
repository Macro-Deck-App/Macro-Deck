using MacroDeckHost.Infrastructure.Keyboard;
using MacroDeckHost.Platform.Keyboard;

namespace MacroDeckHost.Tests.UnitTests.Keyboard;

[TestFixture]
public class ActiveKeyboardLayoutSourceTests
{
	private const uint KeysymY = 0x79;
	private const uint KeysymZ = 0x7A;

	[Test]
	public void The_layout_is_read_for_the_letter_digit_and_punctuation_keys_only()
	{
		var watcher = new FakeWatcher();

		using var source = new ActiveKeyboardLayoutSource(watcher);

		Assert.Multiple(() =>
		{
			Assert.That(watcher.Started, Is.True);
			Assert.That(watcher.RequestedCodes, Is.SupersetOf(new[] { 2, 11, 16, 21, 39, 44, 86 }));
			Assert.That(watcher.RequestedCodes, Does.Not.Contain(29).And.Not.Contain(1).And.Not.Contain(59));
		});
	}

	[Test]
	public void A_layout_switch_is_reported_once_and_an_unchanged_layout_not_at_all()
	{
		var watcher = new FakeWatcher { Layout = new Dictionary<int, uint> { [21] = KeysymY } };
		using var source = new ActiveKeyboardLayoutSource(watcher);
		var changes = 0;
		source.Changed += () => changes++;

		watcher.RaiseChanged();
		watcher.Layout = new Dictionary<int, uint> { [21] = KeysymZ };
		watcher.RaiseChanged();
		watcher.RaiseChanged();

		Assert.Multiple(() =>
		{
			Assert.That(changes, Is.EqualTo(1));
			Assert.That(source.Current![21], Is.EqualTo(KeysymZ));
		});
	}

	[Test]
	public void Losing_the_x_server_reports_no_layout()
	{
		var watcher = new FakeWatcher { Layout = new Dictionary<int, uint> { [21] = KeysymZ } };
		using var source = new ActiveKeyboardLayoutSource(watcher);
		var changes = 0;
		source.Changed += () => changes++;

		watcher.Layout = null;
		watcher.RaiseChanged();

		Assert.Multiple(() =>
		{
			Assert.That(changes, Is.EqualTo(1));
			Assert.That(source.Current, Is.Null);
		});
	}

	[Test]
	public void A_platform_without_a_layout_watcher_is_unsupported_and_never_starts_one()
	{
		var watcher = new FakeWatcher { IsSupported = false };

		using var source = new ActiveKeyboardLayoutSource(watcher);

		Assert.Multiple(() =>
		{
			Assert.That(source.IsSupported, Is.False);
			Assert.That(source.Current, Is.Null);
			Assert.That(watcher.Started, Is.False);
		});
	}

	private sealed class FakeWatcher : IKeyboardLayoutWatcher
	{
		public bool IsSupported { get; init; } = true;

		public bool Started { get; private set; }

		public IReadOnlyDictionary<int, uint>? Layout { get; set; } = new Dictionary<int, uint>();

		public IReadOnlyList<int> RequestedCodes { get; private set; } = [];

		public event Action? Changed;

		public void Start()
		{
			Started = true;
		}

		public IReadOnlyDictionary<int, uint>? Read(IReadOnlyList<int> evdevCodes)
		{
			RequestedCodes = evdevCodes;
			return Layout;
		}

		public void RaiseChanged()
		{
			Changed?.Invoke();
		}

		public void Dispose()
		{
		}
	}
}
