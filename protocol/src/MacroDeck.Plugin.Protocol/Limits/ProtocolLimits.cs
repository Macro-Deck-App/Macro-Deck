using MacroDeck.Sdk.Batteries;
using MacroDeck.Sdk.Devices;

namespace MacroDeck.Plugin.Protocol.Limits;

/// <summary>
/// Every numeric limit v1 enforces, advertised at runtime in <c>PluginProtocolDescriptor</c> and
/// <c>PluginSessionResponse</c> so plugins read them rather than hard-coding them.
/// </summary>
public static class ProtocolLimits
{
	public const int MaxMessageBytes = 256 * 1024;

	/// <summary>Bounds one device icon, raw.</summary>
	public const int MaxDeviceIconBytes = DeviceIcon.MaxBytes;

	/// <summary>Bounds the raw icon bytes one <c>describe</c> or <c>devices</c> reply carries across all its
	/// devices, so the reply with base64 overhead stays below <see cref="MaxMessageBytes" />. Icons past it
	/// are left out of that reply.</summary>
	public const int MaxDeviceIconBytesPerReply = 128 * 1024;

	// Post-base64, since JSON is the mandatory encoding for asset chunks.
	public const int MaxAssetBytes = 8 * 1024 * 1024;

	public const int MaxAssetChunkBytes = 64 * 1024;

	public const int MaxInboundQueueDepth = 256;

	public const int MaxOutboundQueueDepth = 256;

	public const int QueueHighWatermark = 192;

	public const int QueueLowWatermark = 64;

	public const int MaxConcurrentInvocations = 32;

	public const int MaxDeclaredCapabilities = 512;

	public const int MaxIdempotencyKeyLength = 128;

	/// <summary>Bounds <c>PluginSessionRequest.DeclaredName</c> - attacker-controlled text from an
	/// untrusted process that the host stores and renders in the UI. Same bound as the manifest reader
	/// applies to <c>PluginManifest.Name</c>.</summary>
	public const int MaxDeclaredNameLength = 128;

	/// <summary>Bounds <c>PluginSessionRequest.DeclaredVersion</c> - attacker-controlled text from an
	/// untrusted process that the host stores and renders in the UI. Matches <c>PluginId.MaxLength</c>,
	/// generous for any real version string while still bounded.</summary>
	public const int MaxDeclaredVersionLength = 128;

	/// <summary>Bounds <c>PluginSdkUsage.SdkVersion</c> - same reasoning as
	/// <see cref="MaxDeclaredVersionLength" />, and deliberately the same value: both are version strings
	/// from an untrusted process that the host stores and renders.</summary>
	public const int MaxSdkVersionLength = 128;

	/// <summary>Bounds the build-time usage manifest a plugin reports. Generous against any real plugin's
	/// deprecated-API surface while keeping the handshake body far below
	/// <see cref="MaxMessageBytes" />; a plugin over the cap reports a truncated list rather than being
	/// rejected. Mirrored by <c>SdkUsageManifestGenerator.MaxReportedApis</c>, which cannot reference this
	/// constant because a Roslyn analyzer targets netstandard2.0.</summary>
	public const int MaxReportedDeprecatedApis = 64;

	/// <summary>Bounds one entry of that manifest - a documentation comment id, e.g.
	/// <c>M:MacroDeck.Sdk.Foo.Bar(System.String)</c>. Mirrored by
	/// <c>SdkUsageManifestGenerator.MaxApiIdLength</c>.</summary>
	public const int MaxDeprecatedApiIdLength = 256;

	/// <summary>Bounds the compatibility report the host sends back, so a plugin declaring a pathological
	/// number of capabilities cannot make the host build an unbounded response to its own request.</summary>
	public const int MaxCompatibilityFindings = 128;

	public const int MaxErrorMessageLength = 256;

	public const int MaxErrorDetailEntries = 16;

	public const int MaxJsonDepth = 32;

	public const int MaxSessionsPerPlugin = 1;

	// Bound log.publish ingestion. The rate is deliberately conservative because the host's file sink
	// caps retained files at 14 with no size limit - one unbounded file per day - so an unthrottled
	// plugin could fill the disk and drown the host's own entries.
	public const int MaxLogEventsPerBatch = 64;

	public const int MaxLogMessageLength = 4096;

	public const int MaxLogPropertiesPerEvent = 32;

	public const int MaxLogPropertyNameLength = 64;

	public const int MaxLogPropertyValueLength = 512;

	public const int MaxLogSourceContextLength = 128;

	public const int MaxLogExceptionLength = 8192;

	public const int MaxLogExceptionDepth = 5;

	public const int MaxLogInboundQueueDepth = 256;

	public const int MaxLogEventsPerSecond = 20;

	/// <summary>Bounds the cultures one plugin may declare, so a plugin cannot make the host issue an
	/// unbounded number of catalog round-trips on a language change.</summary>
	public const int MaxLocalizationCultures = 64;

	/// <summary>Bounds one culture's catalog. Generous against any real plugin's string count while
	/// keeping a catalog reply within <see cref="MaxMessageBytes" /> at typical key and value lengths.</summary>
	public const int MaxLocalizationEntries = 2000;

	/// <summary>Bounds a localization key - a dotted name such as <c>Configuration.Title</c>.</summary>
	public const int MaxLocalizationKeyLength = 128;

	/// <summary>Bounds one localized value. Attacker-controlled text from an untrusted process that the
	/// host caches and every connected client renders, so it is bounded well below a message.</summary>
	public const int MaxLocalizationValueLength = 4096;

	public const int MaxLogEventBurst = 500;

	/// <summary>Bounds one serialized UI tree. Deliberately below <see cref="MaxMessageBytes" /> so a
	/// tree plus its envelope always fits one frame; a provider whose tree does not fit gets
	/// <c>PAYLOAD_TOO_LARGE</c> rather than a malformed-envelope close.</summary>
	public const int MaxUiTreeBytes = 192 * 1024;

	/// <summary>Bounds one serialized UI patch. A patch approaching a whole tree means the provider
	/// should have re-snapshotted instead.</summary>
	public const int MaxUiPatchBytes = 64 * 1024;

	public const int MaxUiNodesPerTree = 2000;

	public const int MaxUiUpdatesPerSecond = 30;

	public const int MaxUiUpdateBurst = 90;

	/// <summary>Bounds a <c>UiResource</c>'s declared <c>byteLength</c> in a plugin's tree, and the bytes the
	/// host's resource store accepts for one resource a plugin registers - capped on registration so a
	/// declaration inside a tree can never promise more than the host would actually serve.</summary>
	public const int MaxUiResourceBytes = 2 * 1024 * 1024;

	/// <summary>Bounds the bytes all of one plugin's registered UI resources hold together. Registering
	/// under a name the plugin already uses replaces that resource, so only the replacement counts.</summary>
	public const int MaxUiResourceBytesPerPlugin = 48 * 1024 * 1024;

	/// <summary>Bounds how many UI resources one plugin may have registered at once.</summary>
	public const int MaxUiResourcesPerPlugin = 1024;

	public const int MaxUiAttachmentsPerSession = 16;

	/// <summary>
	/// Bounds the UI sessions one provider may have open, and with them how much patch traffic it can direct at
	/// the shared inbound queue, which is <see cref="MaxInboundQueueDepth" /> deep for the whole connection.
	/// Does not bound widget and preview surfaces - see <see cref="MaxUiWidgetSessionsPerProvider" />.
	///
	/// <para>
	/// Counted in two separate pools. <c>folder</c> and <c>screensaver</c> surfaces, which each device shows
	/// on its own, are counted per provider per viewer (the session's owning device). Every other surface,
	/// such as <c>config</c>, <c>dialog</c> and <c>page</c>, is counted per provider across all viewers.
	/// </para>
	/// </summary>
	public const int MaxUiSessionsPerProvider = 8;

	/// <summary>
	/// Bounds the <c>widget</c> and <c>preview</c> surfaces one provider may have open for one viewer (the
	/// session's owning device), counted separately from <see cref="MaxUiSessionsPerProvider" />.
	///
	/// <para>
	/// A widget session is per widget per viewer rather than per provider, so a provider that supplies a
	/// widget type carries as many sessions as there are tiles of it on screen - a single folder holds
	/// dozens - while a configuration or dialog surface is one at a time. Counting both against one number
	/// would either refuse a plugin its own deck or lift the bound off the surfaces it was earned on. The
	/// same deck open on several devices therefore gives a provider up to this many sessions per device.
	/// </para>
	/// </summary>
	public const int MaxUiWidgetSessionsPerProvider = 128;

	/// <summary>Bounds one <c>discover</c> page, so a provider cannot return tens of thousands of
	/// resources in a single message.</summary>
	public const int MaxVariableCatalogPageSize = 200;

	/// <summary>Bounds how many resources one plugin's variable working set may cover at once.</summary>
	public const int MaxVariableSubscriptions = 1024;

	/// <summary>Bounds how many colours one plugin may watch through the <c>colors</c> host api, counted
	/// across all of its integrations.</summary>
	public const int MaxColorWatches = 1024;

	/// <summary>The longest colour value, in characters, Macro Deck reads as a Color variable reference.
	/// A longer value is not a reference.</summary>
	public const int MaxColorReferenceLength = 1024;

	/// <summary>The most modifier steps a Color variable reference may chain. A value with more is not a
	/// reference.</summary>
	public const int MaxColorReferenceSteps = 32;

	/// <summary>Bounds one <c>value</c> push. The host's callback throttle bounds the rate of host
	/// callbacks; this bounds the size of one.</summary>
	public const int MaxVariableValuesPerBatch = 128;

	/// <summary>Most definition ids one <c>variables/refresh</c> may name.</summary>
	public const int MaxVariableRefreshDefinitionIds = 1024;

	/// <summary>Most bindings one <c>variables/bind</c> may record.</summary>
	public const int MaxVariableBindingsPerCall = 512;

	/// <summary>Bounds the serialized result of a <c>calendar</c> <c>events</c> or <c>event</c> reply, below
	/// <see cref="MaxMessageBytes" /> so the reply plus its envelope fits one frame. An <c>events</c> reply
	/// that would exceed it drops its latest events and says so in <c>Truncated</c>.</summary>
	public const int MaxCalendarReplyBytes = 192 * 1024;

	/// <summary>Bounds a calendar event's title, a calendar's name and a participant's name and email.
	/// Longer text is cut.</summary>
	public const int MaxCalendarTitleLength = 256;

	/// <summary>Bounds a calendar event's location. Longer text is cut.</summary>
	public const int MaxCalendarLocationLength = 512;

	/// <summary>Bounds a calendar event's meeting URL. A longer URL is dropped rather than cut, since a cut
	/// URL no longer works.</summary>
	public const int MaxCalendarMeetingUrlLength = 2048;

	/// <summary>Bounds the description an <c>event</c> reply carries. Longer text is cut.</summary>
	public const int MaxCalendarDescriptionLength = 16 * 1024;

	/// <summary>Bounds the participants an <c>event</c> reply carries. Further participants are
	/// dropped.</summary>
	public const int MaxCalendarParticipants = 100;

	/// <summary>The most battery devices one plugin may have published at a time.</summary>
	public const int MaxBatteryDevicesPerProvider = BatteryLimits.MaxDevicesPerProvider;

	/// <summary>Bounds a battery device's provider-local id.</summary>
	public const int MaxBatteryDeviceIdLength = BatteryLimits.MaxIdLength;

	/// <summary>Bounds a battery device's name.</summary>
	public const int MaxBatteryDeviceNameLength = BatteryLimits.MaxNameLength;

	/// <summary>Bounds a battery device's kind.</summary>
	public const int MaxBatteryDeviceKindLength = BatteryLimits.MaxKindLength;

	/// <summary>Bounds the serialized result of an <c>email-inbox</c> <c>describe</c>, <c>inboxes</c> or
	/// <c>snapshot</c> reply, below <see cref="MaxMessageBytes" /> so the reply plus its envelope fits one
	/// frame. A <c>snapshot</c> reply that would exceed it drops its oldest messages and says so in
	/// <c>Truncated</c>.</summary>
	public const int MaxEmailInboxReplyBytes = 192 * 1024;

	/// <summary>Bounds a message subject and an inbox status message. Longer text is cut.</summary>
	public const int MaxEmailSubjectLength = 512;

	/// <summary>Bounds a message preview. Longer text is cut.</summary>
	public const int MaxEmailPreviewLength = 280;

	/// <summary>Bounds a sender's name and address and an inbox's display name and address. Longer text
	/// is cut.</summary>
	public const int MaxEmailSenderLength = 320;

	/// <summary>Bounds the inboxes a <c>describe</c> or <c>inboxes</c> reply carries. Further inboxes are
	/// dropped.</summary>
	public const int MaxEmailInboxes = 32;

	/// <summary>Bounds the messages a <c>snapshot</c> reply carries, and the <c>maxMessages</c> a host may
	/// ask for.</summary>
	public const int MaxEmailMessages = 50;

	/// <summary>Bounds the serialized result of an <c>ai-agent-provider</c> <c>sessions</c>, <c>requests</c>
	/// or <c>usage</c> reply, below <see cref="MaxMessageBytes" /> so the reply plus its envelope fits one
	/// frame. A reply that would exceed it leaves entries out and says so in <c>Truncated</c>.</summary>
	public const int MaxAiAgentReplyBytes = 192 * 1024;

	/// <summary>Bounds the sessions a <c>sessions</c> reply carries. Those with the oldest activity are
	/// left out.</summary>
	public const int MaxAiAgentSessions = 100;

	/// <summary>Bounds the requests a <c>requests</c> reply carries. The newest are left out.</summary>
	public const int MaxAiAgentRequests = 50;

	/// <summary>Bounds the options of one request. Further options are dropped and the request is marked as
	/// shortened.</summary>
	public const int MaxAiAgentRequestOptions = 20;

	/// <summary>Bounds the accounts a <c>usage</c> reply carries.</summary>
	public const int MaxAiAgentUsageAccounts = 32;

	/// <summary>Bounds the limits of one usage account.</summary>
	public const int MaxAiAgentUsageLimits = 32;

	/// <summary>Bounds names, titles, labels, kinds and units of an AI agent provider. Longer text is
	/// cut.</summary>
	public const int MaxAiAgentNameLength = 200;

	/// <summary>Bounds descriptions, activities, paths and status messages of an AI agent provider. Longer
	/// text is cut.</summary>
	public const int MaxAiAgentTextLength = 1000;

	/// <summary>Bounds the message of a request. Longer text is cut and the request is marked as
	/// shortened.</summary>
	public const int MaxAiAgentRequestMessageLength = 8000;

	/// <summary>Bounds the text a user may answer or prompt with. Longer text is refused, never
	/// cut.</summary>
	public const int MaxAiAgentInputLength = 8000;

	/// <summary>Bounds the serialized widget list of one <c>widgets</c>/<c>list-owned</c> reply, below
	/// <see cref="MaxMessageBytes" /> so the reply plus its envelope fits one frame. A list that would exceed
	/// it leaves the remaining widgets out and says so in <c>Truncated</c>.</summary>
	public const int MaxOwnedWidgetListBytes = 192 * 1024;

	/// <summary>Bounds the data one <c>widgets</c>/<c>set-data</c> may store, in UTF-8 bytes of its JSON.
	/// Larger data is refused with <c>PAYLOAD_TOO_LARGE</c>.</summary>
	public const int MaxWidgetDataBytes = 64 * 1024;

	/// <summary>The sustained rate of <c>widgets</c>/<c>set-data</c> calls one plugin may make. Every accepted
	/// write persists the profile and reaches every connected client, so the bound is deliberately low.</summary>
	public const int MaxWidgetDataWritesPerSecond = 2;

	/// <summary>The burst of <c>widgets</c>/<c>set-data</c> calls one plugin may make above
	/// <see cref="MaxWidgetDataWritesPerSecond" />. Further calls are refused with <c>RATE_LIMITED</c>.</summary>
	public const int MaxWidgetDataWriteBurst = 5;

	/// <summary>The sustained rate of <c>widget-types</c> calls, <c>register</c> and <c>unregister</c> together,
	/// one plugin may make. They are charged to this budget instead of the per-plugin callback throttle.</summary>
	public const int MaxWidgetTypeRegistrationsPerSecond = 32;

	/// <summary>The burst of <c>widget-types</c> calls one plugin may make above
	/// <see cref="MaxWidgetTypeRegistrationsPerSecond" />. Further calls are refused with
	/// <c>RATE_LIMITED</c>.</summary>
	public const int MaxWidgetTypeRegistrationBurst = 256;

	/// <summary>How many widget types one plugin may have registered at a time. Registering a new id beyond it
	/// is refused with <c>WIDGET_TYPE_QUOTA_EXCEEDED</c>; replacing a registered type is not.</summary>
	public const int MaxWidgetTypesPerPlugin = 1024;

	/// <summary>The sustained rate of host callbacks one plugin may make that no budget of their own covers.
	/// Further calls are refused with <c>RATE_LIMITED</c>.</summary>
	public const int MaxHostCallbacksPerSecond = 10;

	/// <summary>The burst of host callbacks one plugin may make above
	/// <see cref="MaxHostCallbacksPerSecond" />.</summary>
	public const int MaxHostCallbackBurst = 20;

	/// <summary>The sustained rate of <c>ui</c> <c>register-resource</c>, <c>remove-resource</c> and
	/// <c>register-music-player-artwork</c> calls, together, one plugin may make. They are charged to this
	/// budget instead of the per-plugin callback throttle.</summary>
	public const int MaxUiResourceRegistrationsPerSecond = 64;

	/// <summary>The burst of UI resource calls one plugin may make above
	/// <see cref="MaxUiResourceRegistrationsPerSecond" />, enough to register a full
	/// <see cref="MaxUiResourcesPerPlugin" /> quota twice over.</summary>
	public const int MaxUiResourceRegistrationBurst = 2 * MaxUiResourcesPerPlugin;

	/// <summary>The sustained rate of <c>ui</c> <c>register-music-player-artwork</c> calls one plugin may make,
	/// charged on top of <see cref="MaxUiResourceRegistrationsPerSecond" />.</summary>
	public const int MaxMusicPlayerArtworkRegistrationsPerSecond = 4;

	/// <summary>The burst of <c>register-music-player-artwork</c> calls one plugin may make above
	/// <see cref="MaxMusicPlayerArtworkRegistrationsPerSecond" />.</summary>
	public const int MaxMusicPlayerArtworkRegistrationBurst = 16;

	/// <summary>The sustained rate of <c>video-streams</c> calls one plugin may make. They are charged to this
	/// budget instead of the per-plugin callback throttle.</summary>
	public const int MaxVideoStreamCallsPerSecond = 32;

	/// <summary>The burst of <c>video-streams</c> calls one plugin may make above
	/// <see cref="MaxVideoStreamCallsPerSecond" />.</summary>
	public const int MaxVideoStreamCallBurst = 64;

	/// <summary>The sustained rate of <c>messaging</c> <c>publish</c>, <c>send</c> and <c>request</c> calls,
	/// together, one plugin may make. They are charged to this budget instead of the per-plugin callback
	/// throttle.</summary>
	public const int MaxMessagingCallsPerSecond = 50;

	/// <summary>The burst of <c>messaging</c> calls one plugin may make above
	/// <see cref="MaxMessagingCallsPerSecond" />.</summary>
	public const int MaxMessagingCallBurst = 100;
}
