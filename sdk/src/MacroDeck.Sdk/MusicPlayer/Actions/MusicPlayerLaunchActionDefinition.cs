using System.Collections.Concurrent;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using Serilog;

namespace MacroDeck.Sdk.MusicPlayer.Actions;

internal sealed class MusicPlayerLaunchActionDefinition : MusicPlayerActionDefinition, IActionDefinition
{
	private static readonly ILogger _logger = Log.ForContext<MusicPlayerLaunchActionDefinition>();

	// A run outlives the press that started it, so it needs its own bound: the plugin action invoke budget.
	private static readonly TimeSpan _runTimeout = TimeSpan.FromSeconds(30);

	private readonly MusicPlayerResolver _resolver;
	private readonly ConcurrentDictionary<string, Lazy<Task<ActionResult>>> _runs = new(StringComparer.Ordinal);

	public MusicPlayerLaunchActionDefinition(
		MusicPlayerResolver resolver,
		Func<IReadOnlyList<MusicPlayerInstance>> getInstances,
		string id)
		: base(resolver,
			getInstances,
			id,
			MacroDeckStrings.MusicPlayer.LaunchAndPlay(),
			MacroDeckStrings.MusicPlayer.LaunchAndPlayDescription(),
			[],
			NoOpCommand)
	{
		_resolver = resolver;
	}

	public ActionRiskCategory RiskCategory => ActionRiskCategory.Programs;

	public override IActionExecutor CreateExecutor()
	{
		return new Executor(this);
	}

	private static Task NoOpCommand(
		IMusicPlayer _,
		IReadOnlyDictionary<string, object> __,
		IActionInteractions? ___,
		CancellationToken ____)
	{
		return Task.CompletedTask;
	}

	private async Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
	{
		var instanceId = context.Parameters.GetValueOrDefault(MusicPlayerActions.InstanceParameterName)?.ToString();
		string key;
		IMusicPlayer? player;
		if (!string.IsNullOrEmpty(instanceId))
		{
			key = instanceId;
			player = _resolver(instanceId);
			if (player is null)
			{
				return ActionResult.Failed(ActionErrorCodes.NotFound, MacroDeckStrings.MusicPlayer.PlayerNotFound());
			}
		}
		else
		{
			key = "";
			player = _resolver(null);
			if (player is null)
			{
				return ActionResult.Failed(ActionErrorCodes.NotConfigured, "No music player is set up.");
			}
		}

		var run = new Lazy<Task<ActionResult>>(() => RunAsync(player));
		var current = _runs.GetOrAdd(key, run);
		if (ReferenceEquals(current, run))
		{
			_ = run.Value.ContinueWith(_
					=> _runs.TryRemove(new KeyValuePair<string, Lazy<Task<ActionResult>>>(key, run)),
				CancellationToken.None,
				TaskContinuationOptions.ExecuteSynchronously,
				TaskScheduler.Default);
		}

		return await current.Value.WaitAsync(context.CancellationToken);
	}

	private static async Task<ActionResult> RunAsync(IMusicPlayer player)
	{
		using var timeout = new CancellationTokenSource(_runTimeout);
		if (player is ILaunchableMusicPlayer launchable)
		{
			try
			{
				await launchable.LaunchAsync(timeout.Token);
			}
			catch (Exception ex) when (ex is not OperationCanceledException || timeout.IsCancellationRequested)
			{
				_logger.Warning(ex, "Music player could not be started");
				return ActionResult.Failed(ActionErrorCodes.ProviderError, MacroDeckStrings.MusicPlayer.LaunchFailed());
			}
		}

		try
		{
			await player.PlayAsync(timeout.Token);
			return ActionResult.Success();
		}
		catch (Exception ex) when (ex is not OperationCanceledException || timeout.IsCancellationRequested)
		{
			_logger.Warning(ex, "Music player action failed");
			return ActionResult.Failed(ActionErrorCodes.ProviderError, "The music player could not run this action.");
		}
	}

	private sealed class Executor(MusicPlayerLaunchActionDefinition owner) : IActionExecutor
	{
		public Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
		{
			return owner.ExecuteAsync(context);
		}
	}
}
