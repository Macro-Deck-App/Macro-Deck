using MacroDeck.Sdk.Logging;
using MacroDeckHost.Integrations.Obs.Events;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OBSWebsocketDotNet;
using OBSWebsocketDotNet.Communication;
using OBSWebsocketDotNet.Types;
using Serilog;

namespace MacroDeckHost.Integrations.Obs.Protocol;

internal sealed class ObsClient : IObsClient
{
	private static readonly TimeSpan _closeEchoTimeout = TimeSpan.FromSeconds(2);

	private readonly ILogger _logger;
	private readonly TimeSpan _reachabilityTimeout;
	private readonly TimeSpan _handshakeTimeout;

	// Every category a handler below needs and nothing else. The library default is All, which also
	// carries MediaInputs, Vendors and Canvases traffic nothing here reads.
	internal const EventSubscription BaseSubscriptions = EventSubscription.General
		| EventSubscription.Config
		| EventSubscription.Scenes
		| EventSubscription.Inputs
		| EventSubscription.Filters
		| EventSubscription.Outputs
		| EventSubscription.SceneItems
		| EventSubscription.Ui;

	private readonly OBSWebsocket _obs = new();
	private int _activityHandlersAttached;
	private ConnectAttempt? _attempt;

	internal ObsClient(
		ILogger? logger = null,
		TimeSpan? reachabilityTimeout = null,
		TimeSpan? handshakeTimeout = null,
		TimeSpan? requestTimeout = null)
	{
		_logger = logger ?? IntegrationLog.For<ObsClient>(ObsIntegration.IntegrationId);
		_reachabilityTimeout = reachabilityTimeout ?? TimeSpan.FromSeconds(2);
		// Stays above the setup dialog's connect timeout, so the dialog shows its own localized message
		// instead of this client's internal reason.
		_handshakeTimeout = handshakeTimeout ?? TimeSpan.FromSeconds(10);
		_obs.EventSubscriptions = BaseSubscriptions;
		// Only safe before the first connection: on a live one the setter also arms a no-message reconnect.
		if (requestTimeout is { } timeout)
		{
			_obs.WSTimeout = timeout;
		}

		_obs.Connected += OnConnected;
		_obs.Disconnected += OnDisconnected;

		_obs.CurrentProgramSceneChanged += (_, _) => RaiseStateChanged();
		_obs.CurrentPreviewSceneChanged += (_, _) => RaiseStateChanged();
		_obs.RecordStateChanged += (_, _) => RaiseStateChanged();
		_obs.StreamStateChanged += (_, _) => RaiseStateChanged();
		_obs.ReplayBufferStateChanged += (_, _) => RaiseStateChanged();
		_obs.VirtualcamStateChanged += (_, _) => RaiseStateChanged();
		_obs.StudioModeStateChanged += (_, _) => RaiseStateChanged();
		_obs.CurrentProfileChanged += (_, _) => RaiseStateChanged();
		_obs.CurrentSceneCollectionChanged += (_, _) => RaiseStateChanged();

		_obs.InputMuteStateChanged += (_, args) =>
			InputMuteChanged?.Invoke(this, new ObsInputMuteChange(args.InputName, args.InputMuted));
		_obs.InputVolumeChanged += (_, args) => Raise(() =>
			RaiseInputAudioChanged(args.Volume.InputName, ObsInputAudioProperty.Volume));
		_obs.InputAudioTracksChanged += (_, args) =>
			RaiseInputAudioChanged(args.InputName, ObsInputAudioProperty.Tracks);
		_obs.InputAudioMonitorTypeChanged += (_, args) =>
			RaiseInputAudioChanged(args.InputName, ObsInputAudioProperty.MonitorType);
		_obs.InputAudioSyncOffsetChanged += (_, args) =>
			RaiseInputAudioChanged(args.InputName, ObsInputAudioProperty.SyncOffset);
		_obs.SceneItemEnableStateChanged += (_, args) =>
			SceneItemEnableChanged?.Invoke(this, new ObsSceneItemEnableChange(args.SceneName, args.SceneItemId));
		_obs.ReplayBufferSaved += (_, args) => ReplayBufferSaved?.Invoke(this, args.SavedReplayPath);
		_obs.RecordFileChanged += (_, args) => RecordFileChanged?.Invoke(this, args.NewOutputPath);
		_obs.ScreenshotSaved += (_, args) => ScreenshotSaved?.Invoke(this, args.SavedScreenshotPath);

		_obs.InputSettingsChanged += (_, args) => Raise(() =>
		{
			var keys = args.InputSettings?.Properties().Select(property => property.Name).ToList() ?? [];
			InputSettingsChanged?.Invoke(this, new ObsInputSettingsChange(args.InputName, keys));
		});
		_obs.SourceFilterSettingsChanged += (_, args) =>
			SourceFilterChanged?.Invoke(this, new ObsFilterChange(args.SourceName, args.FilterName));
		_obs.SourceFilterEnableStateChanged += (_, args) =>
			SourceFilterChanged?.Invoke(this, new ObsFilterChange(args.SourceName, args.FilterName));
		_obs.CustomEvent += (_, args) => Raise(() =>
			CustomEventReceived?.Invoke(this, ObsCustomEvent.Serialize(args.EventData)));

		// Deliberately never subscribed: InputVolumeMeters and SceneItemTransformChanged fire at audio
		// meter and frame rate. Nothing downstream should ever be driven by them.
	}

	public event EventHandler? Connected;

	public event EventHandler<string?>? Disconnected;

	public event EventHandler? StateChanged;

	public event EventHandler<ObsInputMuteChange>? InputMuteChanged;

	public event EventHandler<string>? ReplayBufferSaved;

	public event EventHandler<string>? RecordFileChanged;

	public event EventHandler<string>? ScreenshotSaved;

	public event EventHandler<ObsInputSettingsChange>? InputSettingsChanged;

	public event EventHandler<ObsFilterChange>? SourceFilterChanged;

	public event EventHandler<ObsInputFlagChange>? InputActiveChanged;

	public event EventHandler<ObsInputFlagChange>? InputShowingChanged;

	public event EventHandler<ObsInputAudioChange>? InputAudioChanged;

	public event EventHandler<ObsSceneItemEnableChange>? SceneItemEnableChanged;

	public event EventHandler<string>? CustomEventReceived;

	internal EventSubscription EventSubscriptions => _obs.EventSubscriptions;

	public bool IsConnected => _obs.IsConnected;

	public void Connect(string url, string? password)
	{
		_ = ConnectCoreAsync(url, password);
	}

	public void Disconnect()
	{
		if (_obs.IsConnected)
		{
			_obs.Disconnect();
		}
	}

	public ObsStatus QueryStatus()
	{
		var attempt = Volatile.Read(ref _attempt);
		try
		{
			return ReadFullStatus();
		}
		catch (ErrorResponseException ex) when (ex.ErrorCode == ObsRequestException.TimedOut)
		{
			_ = DropSessionAsync(attempt);
			throw new ObsRequestException(ex.ErrorCode, ex.Message);
		}
	}

	private ObsStatus ReadFullStatus()
	{
		var status = new ObsStatus();

		status = status with
		{
			CurrentScene = ReadStatus(() => _obs.GetCurrentProgramScene(), status.CurrentScene),
			CurrentProfile = ReadStatus(() => _obs.GetProfileList().CurrentProfileName, status.CurrentProfile),
			CurrentSceneCollection = ReadStatus(() => _obs.GetCurrentSceneCollection(), status.CurrentSceneCollection)
		};

		var record = ReadStatus(() => _obs.GetRecordStatus(), null);
		if (record is not null)
		{
			status = status with
			{
				IsRecording = record.IsRecording,
				RecordingPaused = record.IsRecordingPaused,
				RecordingTimecode = record.RecordTimecode,
				RecordBytes = record.RecordingBytes
			};
		}

		var stream = ReadStatus(() => _obs.GetStreamStatus(), null);
		if (stream is not null)
		{
			status = status with
			{
				IsStreaming = stream.IsActive,
				StreamingTimecode = stream.TimeCode,
				StreamBytes = stream.BytesSent,
				StreamSkippedFrames = stream.SkippedFrames,
				StreamTotalFrames = stream.TotalFrames
			};
		}

		var virtualCam = ReadStatus(() => _obs.GetVirtualCamStatus(), null);
		if (virtualCam is not null)
		{
			status = status with { VirtualCamActive = virtualCam.IsActive };
		}

		status = status with
		{
			ReplayBufferActive = ReadStatus(() => _obs.GetReplayBufferStatus(), status.ReplayBufferActive),
			StudioModeActive = ReadStatus(() => _obs.GetStudioModeEnabled(), status.StudioModeActive)
		};

		if (status.StudioModeActive)
		{
			status = status with
			{
				PreviewScene = ReadStatus(() => _obs.GetCurrentPreviewScene(), status.PreviewScene)
			};
		}

		var stats = ReadStatus(() => _obs.GetStats(), null);
		if (stats is not null)
		{
			status = status with
			{
				Fps = stats.FPS,
				CpuUsage = stats.CpuUsage,
				EncoderSkippedFrames = stats.OutputSkippedFrames,
				EncoderTotalFrames = stats.OutputTotalFrames
			};
		}

		var video = ReadStatus(() => _obs.GetVideoSettings(), null);
		if (video is not null && video.FpsDenominator > 0)
		{
			status = status with { MaxFps = video.FpsNumerator / (double)video.FpsDenominator };
		}

		return status;
	}

	public IReadOnlyList<string> GetSceneNames()
	{
		var scenes = Try(() => _obs.GetSceneList(), null);
		return scenes?.Scenes.Select(s => s.Name).ToList() ?? [];
	}

	public IReadOnlyList<string> GetSceneItemNames(string sceneName)
	{
		var items = Try(() => _obs.GetSceneItemList(sceneName), null);
		return items?.Select(i => i.SourceName).ToList() ?? [];
	}

	public string? GetSceneItemSourceName(string sceneName, int sceneItemId)
	{
		return Try<string?>(() => _obs.GetSceneItemSource(sceneName, sceneItemId)?.SourceName, null);
	}

	public IReadOnlyList<string> GetGroupNames()
	{
		return Try(() => _obs.GetGroupList(), null) ?? [];
	}

	public IReadOnlyList<string> GetGroupItemNames(string groupName)
	{
		// The library's typed GetGroupSceneItemList throws on every response, so read the raw request.
		var response = Try(() => _obs.SendRequest("GetGroupSceneItemList", new JObject { ["sceneName"] = groupName }),
			null);
		return response?["sceneItems"] is JArray items
			? items.Select(i => i.Value<string>("sourceName")).OfType<string>().ToList()
			: [];
	}

	public IReadOnlyList<string> GetInputNames()
	{
		var inputs = Try(() => _obs.GetInputList(), null);
		return inputs?.Select(i => i.InputName).ToList() ?? [];
	}

	public IReadOnlyList<string> GetSourceNames()
	{
		return GetSceneNames().Concat(GetInputNames()).Distinct(StringComparer.Ordinal).ToList();
	}

	public IReadOnlyList<string> GetSourceFilterNames(string sourceName)
	{
		var filters = Try(() => _obs.GetSourceFilterList(sourceName), null);
		return filters?.Select(f => f.Name).ToList() ?? [];
	}

	public IReadOnlyList<string> GetProfileNames()
	{
		var profiles = Try(() => _obs.GetProfileList(), null);
		return profiles?.Profiles.ToList() ?? [];
	}

	public IReadOnlyList<string> GetSceneCollectionNames()
	{
		return Try(() => _obs.GetSceneCollectionList(), null) ?? [];
	}

	public IReadOnlyList<string> GetOutputNames()
	{
		var response = TranslateOutputErrors("GetOutputList",
			string.Empty,
			() => _obs.SendRequest("GetOutputList", new JObject()));
		return response?["outputs"] is JArray outputs
			? outputs.Select(o => o.Value<string>("outputName"))
				.OfType<string>()
				.Distinct(StringComparer.Ordinal)
				.ToList()
			: [];
	}

	public void SetCurrentScene(string sceneName)
	{
		Request(() => _obs.SetCurrentProgramScene(sceneName));
	}

	public void SetPreviewScene(string sceneName)
	{
		Request(() => _obs.SetCurrentPreviewScene(sceneName));
	}

	public void SetCurrentProfile(string profileName)
	{
		Request(() => _obs.SetCurrentProfile(profileName));
	}

	public void SetCurrentSceneCollection(string sceneCollectionName)
	{
		Request(() => _obs.SetCurrentSceneCollection(sceneCollectionName));
	}

	public void StartRecord()
	{
		Request(() => _obs.StartRecord());
	}

	public void StopRecord()
	{
		Request(() => _obs.StopRecord());
	}

	public void ToggleRecord()
	{
		Request(() => _obs.ToggleRecord());
	}

	public void ToggleRecordPause()
	{
		Request(() => _obs.ToggleRecordPause());
	}

	public void StartStream()
	{
		Request(() => _obs.StartStream());
	}

	public void StopStream()
	{
		Request(() => _obs.StopStream());
	}

	public void ToggleStream()
	{
		Request(() => _obs.ToggleStream());
	}

	public void StartVirtualCam()
	{
		Request(() => _obs.StartVirtualCam());
	}

	public void StopVirtualCam()
	{
		Request(() => _obs.StopVirtualCam());
	}

	public void ToggleVirtualCam()
	{
		Request(() => _obs.ToggleVirtualCam());
	}

	public void StartReplayBuffer()
	{
		Request(() => _obs.StartReplayBuffer());
	}

	public void StopReplayBuffer()
	{
		Request(() => _obs.StopReplayBuffer());
	}

	public void ToggleReplayBuffer()
	{
		Request(() => _obs.ToggleReplayBuffer());
	}

	public void SaveReplayBuffer()
	{
		Request(() => _obs.SaveReplayBuffer());
	}

	public void SplitRecordFile()
	{
		Request(_obs.SplitRecordFile);
	}

	public void CreateRecordChapter(string? chapterName)
	{
		Request(() => _obs.SendRequest("CreateRecordChapter",
			string.IsNullOrWhiteSpace(chapterName) ? null : new JObject { ["chapterName"] = chapterName }));
	}

	public void SetRecordDirectory(string directory)
	{
		Request(() => _obs.SetRecordDirectory(directory));
	}

	public void StartOutput(string outputName)
	{
		TranslateOutputErrors("StartOutput", outputName, () => _obs.StartOutput(outputName));
	}

	public void StopOutput(string outputName)
	{
		TranslateOutputErrors("StopOutput", outputName, () => _obs.StopOutput(outputName));
	}

	public void ToggleOutput(string outputName)
	{
		TranslateOutputErrors("ToggleOutput", outputName, () => _obs.ToggleOutput(outputName));
	}

	public bool GetOutputActive(string outputName)
	{
		return TranslateOutputErrors("GetOutputStatus", outputName, () => _obs.GetOutputStatus(outputName).IsActive);
	}

	public bool GetSourceVisible(string sceneName, string sourceName)
	{
		return _obs.GetSceneItemEnabled(sceneName, _obs.GetSceneItemId(sceneName, sourceName, 0));
	}

	public void SetSourceVisible(string sceneName, string sourceName, bool visible)
	{
		Request(() =>
		{
			var itemId = _obs.GetSceneItemId(sceneName, sourceName, 0);
			_obs.SetSceneItemEnabled(sceneName, itemId, visible);
		});
	}

	public void ToggleSourceVisible(string sceneName, string sourceName)
	{
		Request(() =>
		{
			var itemId = _obs.GetSceneItemId(sceneName, sourceName, 0);
			var enabled = _obs.GetSceneItemEnabled(sceneName, itemId);
			_obs.SetSceneItemEnabled(sceneName, itemId, !enabled);
		});
	}

	public bool GetInputMuted(string inputName)
	{
		return _obs.GetInputMute(inputName);
	}

	public void SetInputMute(string inputName, bool muted)
	{
		Request(() => _obs.SetInputMute(inputName, muted));
	}

	public void ToggleInputMute(string inputName)
	{
		Request(() => _obs.ToggleInputMute(inputName));
	}

	public float GetInputVolume(string inputName)
	{
		var volume = 0f;
		Request(() => volume = _obs.GetInputVolume(inputName).VolumeMul);
		return volume;
	}

	public void SetInputVolume(string inputName, float volumeMultiplier)
	{
		Request(() => _obs.SetInputVolume(inputName, volumeMultiplier, false));
	}

	public bool GetSourceFilterEnabled(string sourceName, string filterName)
	{
		return _obs.GetSourceFilter(sourceName, filterName).IsEnabled;
	}

	public void SetSourceFilterEnabled(string sourceName, string filterName, bool enabled)
	{
		Request(() => _obs.SetSourceFilterEnabled(sourceName, filterName, enabled));
	}

	public void ToggleSourceFilterEnabled(string sourceName, string filterName)
	{
		Request(() =>
		{
			var enabled = _obs.GetSourceFilter(sourceName, filterName).IsEnabled;
			_obs.SetSourceFilterEnabled(sourceName, filterName, !enabled);
		});
	}

	public void SetStudioMode(bool enabled)
	{
		Request(() => _obs.SetStudioModeEnabled(enabled));
	}

	public string GetInputAudioMonitorType(string inputName)
	{
		return _obs.GetInputAudioMonitorType(inputName);
	}

	public void SetInputAudioMonitorType(string inputName, string monitorType)
	{
		_obs.SetInputAudioMonitorType(inputName, monitorType);
	}

	// obs-websocket reports the offset in nanoseconds; every value OBS itself produces is a whole
	// millisecond in nanoseconds, so plain integer division is exact and keeps a negative offset negative.
	public int GetInputAudioSyncOffsetMilliseconds(string inputName)
	{
		return _obs.GetInputAudioSyncOffset(inputName) / 1_000_000;
	}

	public ObsAudioTracks GetInputAudioTracks(string inputName)
	{
		var tracks = _obs.GetInputAudioTracks(inputName);
		return new ObsAudioTracks([
			tracks.IsTrack1Active,
			tracks.IsTrack2Active,
			tracks.IsTrack3Active,
			tracks.IsTrack4Active,
			tracks.IsTrack5Active,
			tracks.IsTrack6Active
		]);
	}

	public ObsSourceActivity GetSourceActive(string sourceName)
	{
		var active = _obs.GetSourceActive(sourceName);
		return new ObsSourceActivity(active.VideoActive, active.VideoShowing);
	}

	// InputSettings.Settings is a Newtonsoft JObject - obs-websocket-dotnet's own dependency, not one this
	// project takes on. Returning its raw text instead of the JObject keeps Newtonsoft entirely out of
	// this project's surface; callers parse it with System.Text.Json like every other JSON this project
	// handles.
	public string GetInputSettings(string inputName)
	{
		return _obs.GetInputSettings(inputName).Settings.ToString();
	}

	public string GetInputDefaultSettings(string inputName)
	{
		return _obs.GetInputDefaultSettings(_obs.GetInputSettings(inputName).InputKind).ToString();
	}

	public void SetInputSettings(string inputName, string settingsJson)
	{
		Request(() => _obs.SetInputSettings(inputName, ParseSettings(settingsJson), true));
	}

	// Newtonsoft turns ISO-8601 looking strings into dates by default and writes them back reformatted,
	// so text a user sends to a text source would not arrive verbatim.
	internal static JObject ParseSettings(string settingsJson)
	{
		using var reader = new JsonTextReader(new StringReader(settingsJson))
		{
			DateParseHandling = DateParseHandling.None,
			FloatParseHandling = FloatParseHandling.Double
		};
		return JObject.Load(reader);
	}

	// obs-websocket-dotnet's ConnectAsync is void and starts the underlying Websocket.Client via a
	// fire-and-forget StartOrFail(); a refused connection (OBS closed) faults that unobserved task,
	// which the finalizer rethrows as an UnobservedTaskException. Probing reachability first lets us
	// skip the connect in the common "OBS not running" case, so the faulting task is never started.
	// Reported failures surface through the Disconnected event, matching the IObsClient contract, so
	// ObsConnection schedules its normal reconnect. This method never throws, so the fire-and-forget
	// call in Connect cannot itself produce an unobserved exception.
	private async Task ConnectCoreAsync(string url, string? password)
	{
		var attempt = new ConnectAttempt();
		Volatile.Write(ref _attempt, attempt);
		try
		{
			AttachActivityHandlers();

			if (!await ObsReachabilityProbe.IsReachableAsync(url, _reachabilityTimeout).ConfigureAwait(false))
			{
				Disconnected?.Invoke(this, "unreachable");
				return;
			}

			_obs.ConnectAsync(url, password ?? string.Empty);
			await AwaitHandshakeAsync(attempt).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			_logger.Debug(ex, "OBS connect attempt failed");
			Disconnected?.Invoke(this, ex.Message);
		}
	}

	// obs-websocket-dotnet has no Hello timeout, and it reports the socket closed here later on another
	// thread: that report is awaited before the failure is raised so it cannot end the next attempt.
	private async Task AwaitHandshakeAsync(ConnectAttempt attempt)
	{
		var handshake = attempt.Handshake.Task;
		await ((Task)handshake).WaitAsync(_handshakeTimeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
		if (handshake.IsCompleted || !attempt.Handshake.TrySetResult(false))
		{
			return;
		}

		_logger.Debug("OBS did not complete the handshake within {Timeout}s", _handshakeTimeout.TotalSeconds);
		_obs.Disconnect();
		await attempt.Closed.Task.WaitAsync(_closeEchoTimeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
		Disconnected?.Invoke(this, "handshake timed out");
	}

	// The library never times out an open socket that stopped answering. Pending requests of a socket that
	// closed on its own still time out later, so only the first of the two ends the attempt.
	private async Task DropSessionAsync(ConnectAttempt? attempt)
	{
		try
		{
			if (attempt is null
				|| attempt != Volatile.Read(ref _attempt)
				|| attempt.Handshake.Task is not { IsCompletedSuccessfully: true, Result: true }
				|| !_obs.IsConnected
				|| !attempt.TryEnd())
			{
				return;
			}

			_logger.Debug("OBS stopped answering requests; dropping the session");
			_obs.Disconnect();
			await attempt.Closed.Task.WaitAsync(_closeEchoTimeout)
				.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
			if (attempt == Volatile.Read(ref _attempt))
			{
				Disconnected?.Invoke(this, "OBS stopped answering requests");
			}
		}
		catch (Exception ex)
		{
			_logger.Debug(ex, "Dropping the OBS session failed");
		}
	}

	private ConnectAttempt? AbandonedAttempt()
	{
		var attempt = Volatile.Read(ref _attempt);

		return attempt is null || attempt.Handshake.TrySetResult(true) || attempt.Handshake.Task.Result
			? null
			: attempt;
	}

	// These two are high-volume in obs-websocket: attaching a handler is what opts in, so it happens once
	// and only when a connection is actually attempted.
	private void AttachActivityHandlers()
	{
		if (Interlocked.Exchange(ref _activityHandlersAttached, 1) != 0)
		{
			return;
		}

		_obs.InputActiveStateChanged += (_, args) =>
			InputActiveChanged?.Invoke(this, new ObsInputFlagChange(args.InputName, args.VideoActive));
		_obs.InputShowStateChanged += (_, args) =>
			InputShowingChanged?.Invoke(this, new ObsInputFlagChange(args.InputName, args.VideoShowing));
	}

	private void RaiseInputAudioChanged(string inputName, ObsInputAudioProperty property)
	{
		InputAudioChanged?.Invoke(this, new ObsInputAudioChange(inputName, property));
	}

	private void Raise(Action raise)
	{
		try
		{
			raise();
		}
		catch (Exception ex)
		{
			_logger.Debug(ex, "OBS event handler failed");
		}
	}

	private void OnConnected(object? sender, EventArgs e)
	{
		if (AbandonedAttempt() is not null)
		{
			return;
		}

		Connected?.Invoke(this, EventArgs.Empty);
	}

	private void OnDisconnected(object? sender, ObsDisconnectionInfo e)
	{
		if (AbandonedAttempt() is { } abandoned)
		{
			abandoned.Closed.TrySetResult();
			return;
		}

		if (Volatile.Read(ref _attempt) is { } attempt && !attempt.TryEnd())
		{
			attempt.Closed.TrySetResult();
			return;
		}

		Disconnected?.Invoke(this, e.DisconnectReason);
	}

	private void RaiseStateChanged()
	{
		StateChanged?.Invoke(this, EventArgs.Empty);
	}

	private static void Request(Action request)
	{
		try
		{
			request();
		}
		catch (ErrorResponseException ex)
		{
			throw new ObsRequestException(ex.ErrorCode, ex.Message);
		}
	}

	// obs-websocket answers 204 to a request type it does not know (a server older than 5.7) and 600 to a
	// name it cannot find.
	private static T TranslateOutputErrors<T>(string request, string outputName, Func<T> call)
	{
		try
		{
			return call();
		}
		catch (ErrorResponseException ex) when (ex.ErrorCode == 204)
		{
			throw new ObsRequestUnsupportedException(request);
		}
		catch (ErrorResponseException ex) when (ex.ErrorCode == 600)
		{
			throw new ObsOutputNotFoundException(outputName);
		}
	}

	private static void TranslateOutputErrors(string request, string outputName, Action call)
	{
		TranslateOutputErrors(request,
			outputName,
			() =>
			{
				call();
				return true;
			});
	}

	// obs-websocket answers 207 to every request while OBS starts or loads a scene collection. A status
	// pieced together from those fallbacks would read as everything stopped, so the whole read is abandoned.
	private T ReadStatus<T>(Func<T> read, T fallback)
	{
		try
		{
			return read();
		}
		catch (ErrorResponseException ex) when (ex.ErrorCode == ObsRequestException.NotReady)
		{
			throw new ObsNotReadyException(ex);
		}
		catch (Exception ex) when (ex is not ErrorResponseException { ErrorCode: ObsRequestException.TimedOut })
		{
			_logger.Debug(ex, "OBS query failed; using fallback value");
			return fallback;
		}
	}

	private T Try<T>(Func<T> read, T fallback)
	{
		try
		{
			return read();
		}
		catch (Exception ex)
		{
			_logger.Debug(ex, "OBS query failed; using fallback value");
			return fallback;
		}
	}

	private sealed class ConnectAttempt
	{
		private int _ended;

		public TaskCompletionSource<bool> Handshake { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public TaskCompletionSource Closed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public bool TryEnd()
		{
			return Interlocked.Exchange(ref _ended, 1) == 0;
		}
	}
}
