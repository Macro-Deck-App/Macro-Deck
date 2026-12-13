using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.MusicPlayer;
using MacroDeck.Sdk.MusicPlayer.Actions;

namespace MacroDeck.Sdk.Tests.UnitTests.MusicPlayer;

[TestFixture]
public class MusicPlayerLaunchAndPlayTests
{
	private static readonly string[] _launchThenPlay = ["launch", "play"];
	private static readonly string[] _launchAndPlayTwice = ["launch", "play", "launch", "play"];
	private static readonly string[] _playOnly = ["play"];
	private static readonly string[] _launchOnly = ["launch"];

	[Test]
	public async Task A_closed_launchable_player_is_started_and_then_played_never_toggled()
	{
		var player = new LaunchablePlayer();
		var action = LaunchAndPlay(("music", player));

		var result = await Run(action, "music");

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(player.Calls, Is.EqualTo(_launchThenPlay));
		});
	}

	[Test]
	public async Task A_player_that_cannot_launch_is_only_played()
	{
		var player = new PlainPlayer();
		var action = LaunchAndPlay(("music", player));

		var result = await Run(action, "music");

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(player.Calls, Is.EqualTo(_playOnly));
		});
	}

	[Test]
	public async Task A_configured_player_that_is_not_available_fails_without_touching_another_player()
	{
		var other = new LaunchablePlayer();
		var action = LaunchAndPlay(("other", other));

		var result = await Run(action, "music");

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Failed));
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.NotFound));
			Assert.That(other.Calls, Is.Empty);
		});
	}

	[Test]
	public async Task An_empty_player_value_starts_the_providers_own_default_player()
	{
		var listedFirst = new LaunchablePlayer();
		var providerDefault = new LaunchablePlayer();
		var action = MusicPlayerActions.LaunchAndPlay(id => id is null ? providerDefault : listedFirst,
			() => [new MusicPlayerInstance("listed-first", "Listed first")]);

		var result = await Run(action, "");

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(providerDefault.Calls, Is.EqualTo(_launchThenPlay));
			Assert.That(listedFirst.Calls, Is.Empty);
		});
	}

	[Test]
	public async Task A_player_that_fails_to_start_reports_a_failure_and_is_not_played()
	{
		var player = new LaunchablePlayer { LaunchError = new InvalidOperationException("no app") };
		var action = LaunchAndPlay(("music", player));

		var result = await Run(action, "music");

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Failed));
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.ProviderError));
			Assert.That(player.Calls, Is.EqualTo(_launchOnly));
		});
	}

	[Test]
	public async Task A_player_that_starts_but_rejects_play_reports_a_failure()
	{
		var player = new LaunchablePlayer { PlayError = new InvalidOperationException("no session") };
		var action = LaunchAndPlay(("music", player));

		var result = await Run(action, "music");

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Failed));
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.ProviderError));
		});
	}

	[Test]
	public async Task Presses_while_a_start_is_running_join_it_instead_of_starting_or_playing_again()
	{
		var gate = new TaskCompletionSource();
		var player = new LaunchablePlayer { LaunchGate = gate.Task };
		var action = LaunchAndPlay(("music", player));

		var first = Run(action, "music");
		var second = Run(action, "music");
		gate.SetResult();
		var results = await Task.WhenAll(first, second);

		Assert.Multiple(() =>
		{
			Assert.That(results.Select(r => r.Status), Is.All.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(player.Calls, Is.EqualTo(_launchThenPlay));
		});
	}

	[Test]
	public async Task A_press_that_leaves_does_not_cancel_the_start_for_the_presses_still_waiting()
	{
		var gate = new TaskCompletionSource();
		var player = new LaunchablePlayer { LaunchGate = gate.Task };
		var action = LaunchAndPlay(("music", player));
		using var leaving = new CancellationTokenSource();

		var first = Run(action, "music", leaving.Token);
		var second = Run(action, "music");
		await leaving.CancelAsync();
		gate.SetResult();

		Assert.That(async () => await first, Throws.InstanceOf<OperationCanceledException>());
		Assert.That((await second).Status, Is.EqualTo(ActionResultStatus.Succeeded));
		Assert.That(player.Calls, Is.EqualTo(_launchThenPlay));
	}

	[Test]
	public async Task A_press_after_a_finished_start_starts_again()
	{
		var player = new LaunchablePlayer();
		var action = LaunchAndPlay(("music", player));

		await Run(action, "music");
		await Run(action, "music");

		Assert.That(player.Calls, Is.EqualTo(_launchAndPlayTwice));
	}

	[Test]
	public void Start_and_play_declares_that_it_starts_programs()
	{
		var action = LaunchAndPlay(("music", new LaunchablePlayer()));

		Assert.Multiple(() =>
		{
			Assert.That(action.Id, Is.EqualTo("launch-and-play"));
			Assert.That(action.RiskCategory, Is.EqualTo(ActionRiskCategory.Programs));
		});
	}

	[Test]
	public void The_standard_action_set_does_not_include_start_and_play()
	{
		var actions = MusicPlayerActions.Common(_ => new LaunchablePlayer(), () => []);

		Assert.Multiple(() =>
		{
			Assert.That(actions.Select(a => a.Id), Does.Not.Contain("launch-and-play"));
			Assert.That(actions.Select(a => a.RiskCategory), Is.All.EqualTo(ActionRiskCategory.None));
		});
	}

	private static IActionDefinition LaunchAndPlay(params (string Id, IMusicPlayer Player)[] players)
	{
		var instances = players.Select(p => new MusicPlayerInstance(p.Id, p.Id)).ToList();
		return MusicPlayerActions.LaunchAndPlay(id => players.FirstOrDefault(p => p.Id == id).Player, () => instances);
	}

	private static Task<ActionResult> Run(
		IActionDefinition action,
		string instanceId,
		CancellationToken cancellationToken = default)
	{
		return action.CreateExecutor()
			.ExecuteAsync(new ActionExecutionContext
			{
				Parameters = new Dictionary<string, object> { [MusicPlayerActions.InstanceParameterName] = instanceId },
				CancellationToken = cancellationToken
			});
	}

	private class PlainPlayer : IMusicPlayer
	{
		private readonly List<string> _calls = [];

		public Exception? PlayError { get; init; }

		public IReadOnlyList<string> Calls
		{
			get
			{
				lock (_calls)
				{
					return _calls.ToList();
				}
			}
		}

		public Task<MusicPlayerState> GetStateAsync(CancellationToken cancellationToken = default)
		{
			return Task.FromResult(MusicPlayerState.Disconnected);
		}

		public Task<MusicPlayerArtwork?> GetArtworkAsync(
			string artworkId,
			CancellationToken cancellationToken = default)
		{
			return Task.FromResult<MusicPlayerArtwork?>(null);
		}

		public Task PlayAsync(CancellationToken cancellationToken = default)
		{
			Record("play");
			return PlayError is null ? Task.CompletedTask : Task.FromException(PlayError);
		}

		public Task PauseAsync(CancellationToken cancellationToken = default)
		{
			Record("pause");
			return Task.CompletedTask;
		}

		public Task TogglePlayPauseAsync(CancellationToken cancellationToken = default)
		{
			Record("toggle");
			return Task.CompletedTask;
		}

		public Task NextAsync(CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}

		public Task PreviousAsync(CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}

		public Task SeekAsync(TimeSpan position, CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}

		public Task SetVolumeAsync(int volumePercent, CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}

		public Task SetShuffleAsync(bool enabled, CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}

		public Task SetRepeatModeAsync(RepeatMode mode, CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}

		protected void Record(string call)
		{
			lock (_calls)
			{
				_calls.Add(call);
			}
		}
	}

	private sealed class LaunchablePlayer : PlainPlayer, ILaunchableMusicPlayer
	{
		public Task LaunchGate { get; init; } = Task.CompletedTask;

		public Exception? LaunchError { get; init; }

		public async Task LaunchAsync(CancellationToken cancellationToken = default)
		{
			Record("launch");
			await LaunchGate.WaitAsync(cancellationToken);
			if (LaunchError is not null)
			{
				throw LaunchError;
			}
		}
	}
}
