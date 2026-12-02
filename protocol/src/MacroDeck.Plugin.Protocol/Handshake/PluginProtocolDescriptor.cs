using MacroDeck.Sdk.Limits;

namespace MacroDeck.Plugin.Protocol.Handshake;

/// <summary>
/// The response of the unauthenticated <c>GET /api/plugins/protocol</c> discovery endpoint: supported
/// versions, capability kinds, limits and timeouts, so a plugin can decide whether and how to register
/// before it holds any credential.
/// </summary>
public sealed record PluginProtocolDescriptor
{
	public required IReadOnlyList<int> SupportedVersions { get; init; }

	public required IReadOnlyList<string> CapabilityKinds { get; init; }

	public required PluginProtocolLimitsDescriptor Limits { get; init; }

	public required PluginProtocolTimeoutsDescriptor Timeouts { get; init; }

	/// <summary>Absent means the host does not support interactive pairing. Not required, so an older
	/// host that omits it still deserialises - this property must never become a compatibility
	/// break for existing plugins.</summary>
	public PluginPairingDescriptor? Pairing { get; init; }

	/// <summary>Absent means the host does not report anything about enrolment. Not required, so an
	/// older host that omits it still deserialises - this property must never become a compatibility
	/// break for existing plugins.</summary>
	public PluginEnrollmentDescriptor? Enrollment { get; init; }
}

/// <summary>The enrolment block of <see cref="PluginProtocolDescriptor" />: what a plugin holding a
/// Developer token can expect from <c>POST /api/plugins/registration</c> before it tries.</summary>
public sealed record PluginEnrollmentDescriptor
{
	/// <summary>Whether the host would accept an enrolment right now. Developer Mode is a live setting
	/// a user can flip at any time, and a host with it switched off refuses both enrolment and session
	/// creation for a plugin holding a development credential. Null means the host does not report it,
	/// so a caller must attempt the request to find out; not required, so an older host that omits it
	/// still deserialises - this property must never become a compatibility break for existing
	/// plugins.</summary>
	public bool? DeveloperModeEnabled { get; init; }
}

/// <summary>Wire copy of <c>Limits.ProtocolLimits</c>, so a plugin reads the limits instead of
/// hard-coding them.</summary>
public sealed record PluginProtocolLimitsDescriptor
{
	public required int MaxMessageBytes { get; init; }

	public required int MaxAssetBytes { get; init; }

	public required int MaxAssetChunkBytes { get; init; }

	public required int MaxInboundQueueDepth { get; init; }

	public required int MaxOutboundQueueDepth { get; init; }

	public required int QueueHighWatermark { get; init; }

	public required int QueueLowWatermark { get; init; }

	public required int MaxConcurrentInvocations { get; init; }

	public required int MaxDeclaredCapabilities { get; init; }

	public required int MaxIdempotencyKeyLength { get; init; }

	public required int MaxErrorMessageLength { get; init; }

	public required int MaxErrorDetailEntries { get; init; }

	public required int MaxJsonDepth { get; init; }

	public required int MaxSessionsPerPlugin { get; init; }

	public required int MaxLogEventsPerBatch { get; init; }

	public required int MaxLogMessageLength { get; init; }

	public required int MaxLogPropertiesPerEvent { get; init; }

	public required int MaxLogPropertyNameLength { get; init; }

	public required int MaxLogPropertyValueLength { get; init; }

	public required int MaxLogSourceContextLength { get; init; }

	public required int MaxLogExceptionLength { get; init; }

	public required int MaxLogExceptionDepth { get; init; }

	public required int MaxLogInboundQueueDepth { get; init; }

	public required int MaxLogEventsPerSecond { get; init; }

	public required int MaxLogEventBurst { get; init; }

	/// <summary>The UI-session limits. Not required, so a plugin on a newer protocol package still
	/// deserialises an older host's response that omits them - these properties must never become a
	/// compatibility break for existing plugins.</summary>
	public int? MaxUiTreeBytes { get; init; }

	public int? MaxUiPatchBytes { get; init; }

	public int? MaxUiNodesPerTree { get; init; }

	public int? MaxUiUpdatesPerSecond { get; init; }

	public int? MaxUiUpdateBurst { get; init; }

	public int? MaxUiResourceBytes { get; init; }

	public int? MaxUiResourceBytesPerPlugin { get; init; }

	public int? MaxUiResourcesPerPlugin { get; init; }

	public int? MaxUiAttachmentsPerSession { get; init; }

	public int? MaxUiSessionsPerProvider { get; init; }

	public int? MaxUiWidgetSessionsPerProvider { get; init; }

	/// <summary>How many colours one plugin may watch. Absent from a host that predates the <c>colors</c>
	/// host api.</summary>
	public int? MaxColorWatches { get; init; }

	/// <summary>The <c>widget-types</c> limits: the sustained rate and burst of <c>register</c> and
	/// <c>unregister</c> calls, and how many widget types one plugin may have registered. Absent from a host
	/// that charges those calls to the per-plugin callback throttle and has no such quota.</summary>
	public int? MaxWidgetTypeRegistrationsPerSecond { get; init; }

	public int? MaxWidgetTypeRegistrationBurst { get; init; }

	public int? MaxWidgetTypesPerPlugin { get; init; }

	/// <summary>The per-plugin rate budgets: the general callback throttle, UI resource and music player
	/// artwork registration, widget data writes, video stream calls and messaging calls. Absent from a host
	/// that does not advertise them; the budgets may still apply there.</summary>
	public int? MaxHostCallbacksPerSecond { get; init; }

	public int? MaxHostCallbackBurst { get; init; }

	public int? MaxUiResourceRegistrationsPerSecond { get; init; }

	public int? MaxUiResourceRegistrationBurst { get; init; }

	public int? MaxMusicPlayerArtworkRegistrationsPerSecond { get; init; }

	public int? MaxMusicPlayerArtworkRegistrationBurst { get; init; }

	public int? MaxWidgetDataWritesPerSecond { get; init; }

	public int? MaxWidgetDataWriteBurst { get; init; }

	public int? MaxVideoStreamCallsPerSecond { get; init; }

	public int? MaxVideoStreamCallBurst { get; init; }

	public int? MaxMessagingCallsPerSecond { get; init; }

	public int? MaxMessagingCallBurst { get; init; }

	/// <summary>The rate budgets this descriptor advertises, in the shape <c>IIntegrationContext.RateLimits</c>
	/// reports them. A budget missing either its burst or its rate is <c>null</c>.</summary>
	public HostRateLimits ToHostRateLimits()
	{
		return new HostRateLimits
		{
			HostCallbacks = RateLimit(MaxHostCallbackBurst, MaxHostCallbacksPerSecond),
			UiResourceRegistrations = RateLimit(MaxUiResourceRegistrationBurst, MaxUiResourceRegistrationsPerSecond),
			MusicPlayerArtworkRegistrations = RateLimit(MaxMusicPlayerArtworkRegistrationBurst,
				MaxMusicPlayerArtworkRegistrationsPerSecond),
			WidgetDataWrites = RateLimit(MaxWidgetDataWriteBurst, MaxWidgetDataWritesPerSecond),
			WidgetTypeRegistrations = RateLimit(MaxWidgetTypeRegistrationBurst, MaxWidgetTypeRegistrationsPerSecond),
			VideoStreamCalls = RateLimit(MaxVideoStreamCallBurst, MaxVideoStreamCallsPerSecond),
			MessagingCalls = RateLimit(MaxMessagingCallBurst, MaxMessagingCallsPerSecond)
		};
	}

	private static HostRateLimit? RateLimit(int? burst, int? perSecond)
	{
		return burst is { } capacity && perSecond is { } rate ? new HostRateLimit(capacity, rate) : null;
	}
}

/// <summary>Wire copy of <c>Limits.ProtocolTimeouts</c>.</summary>
public sealed record PluginProtocolTimeoutsDescriptor
{
	public required TimeSpan Handshake { get; init; }

	public required TimeSpan DefaultRequest { get; init; }

	public required TimeSpan CapabilityInvoke { get; init; }

	public required TimeSpan AssetUpload { get; init; }

	public required TimeSpan KeepAliveInterval { get; init; }

	public required TimeSpan KeepAliveTimeout { get; init; }

	public required TimeSpan SessionResumeWindow { get; init; }

	public required TimeSpan GracefulClose { get; init; }
}
