using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Plugin.Protocol.Versioning;

namespace MacroDeck.Plugin.Protocol.Handshake;

/// <summary>
/// The one projection of <see cref="ProtocolVersions"/>/<see cref="CapabilityKinds"/>/
/// <see cref="ProtocolLimits"/>/<see cref="ProtocolTimeouts"/> into their wire descriptors. Used by
/// both the discovery endpoint and the session response, so the mapping never drifts into two copies.
/// </summary>
public static class ProtocolDescriptorFactory
{
	public static PluginProtocolDescriptor CreateProtocolDescriptor()
	{
		return new PluginProtocolDescriptor
		{
			SupportedVersions = ProtocolVersions.Supported,
			CapabilityKinds = CapabilityKinds.All,
			Limits = CreateLimitsDescriptor(),
			Timeouts = CreateTimeoutsDescriptor()
		};
	}

	public static PluginProtocolLimitsDescriptor CreateLimitsDescriptor()
	{
		return new PluginProtocolLimitsDescriptor
		{
			MaxMessageBytes = ProtocolLimits.MaxMessageBytes,
			MaxAssetBytes = ProtocolLimits.MaxAssetBytes,
			MaxAssetChunkBytes = ProtocolLimits.MaxAssetChunkBytes,
			MaxInboundQueueDepth = ProtocolLimits.MaxInboundQueueDepth,
			MaxOutboundQueueDepth = ProtocolLimits.MaxOutboundQueueDepth,
			QueueHighWatermark = ProtocolLimits.QueueHighWatermark,
			QueueLowWatermark = ProtocolLimits.QueueLowWatermark,
			MaxConcurrentInvocations = ProtocolLimits.MaxConcurrentInvocations,
			MaxDeclaredCapabilities = ProtocolLimits.MaxDeclaredCapabilities,
			MaxIdempotencyKeyLength = ProtocolLimits.MaxIdempotencyKeyLength,
			MaxErrorMessageLength = ProtocolLimits.MaxErrorMessageLength,
			MaxErrorDetailEntries = ProtocolLimits.MaxErrorDetailEntries,
			MaxJsonDepth = ProtocolLimits.MaxJsonDepth,
			MaxSessionsPerPlugin = ProtocolLimits.MaxSessionsPerPlugin,
			MaxLogEventsPerBatch = ProtocolLimits.MaxLogEventsPerBatch,
			MaxLogMessageLength = ProtocolLimits.MaxLogMessageLength,
			MaxLogPropertiesPerEvent = ProtocolLimits.MaxLogPropertiesPerEvent,
			MaxLogPropertyNameLength = ProtocolLimits.MaxLogPropertyNameLength,
			MaxLogPropertyValueLength = ProtocolLimits.MaxLogPropertyValueLength,
			MaxLogSourceContextLength = ProtocolLimits.MaxLogSourceContextLength,
			MaxLogExceptionLength = ProtocolLimits.MaxLogExceptionLength,
			MaxLogExceptionDepth = ProtocolLimits.MaxLogExceptionDepth,
			MaxLogInboundQueueDepth = ProtocolLimits.MaxLogInboundQueueDepth,
			MaxLogEventsPerSecond = ProtocolLimits.MaxLogEventsPerSecond,
			MaxLogEventBurst = ProtocolLimits.MaxLogEventBurst,
			MaxUiTreeBytes = ProtocolLimits.MaxUiTreeBytes,
			MaxUiPatchBytes = ProtocolLimits.MaxUiPatchBytes,
			MaxUiNodesPerTree = ProtocolLimits.MaxUiNodesPerTree,
			MaxUiUpdatesPerSecond = ProtocolLimits.MaxUiUpdatesPerSecond,
			MaxUiUpdateBurst = ProtocolLimits.MaxUiUpdateBurst,
			MaxUiResourceBytes = ProtocolLimits.MaxUiResourceBytes,
			MaxUiResourceBytesPerPlugin = ProtocolLimits.MaxUiResourceBytesPerPlugin,
			MaxUiResourcesPerPlugin = ProtocolLimits.MaxUiResourcesPerPlugin,
			MaxUiAttachmentsPerSession = ProtocolLimits.MaxUiAttachmentsPerSession,
			MaxUiSessionsPerProvider = ProtocolLimits.MaxUiSessionsPerProvider,
			MaxUiWidgetSessionsPerProvider = ProtocolLimits.MaxUiWidgetSessionsPerProvider,
			MaxColorWatches = ProtocolLimits.MaxColorWatches,
			MaxWidgetTypeRegistrationsPerSecond = ProtocolLimits.MaxWidgetTypeRegistrationsPerSecond,
			MaxWidgetTypeRegistrationBurst = ProtocolLimits.MaxWidgetTypeRegistrationBurst,
			MaxWidgetTypesPerPlugin = ProtocolLimits.MaxWidgetTypesPerPlugin,
			MaxHostCallbacksPerSecond = ProtocolLimits.MaxHostCallbacksPerSecond,
			MaxHostCallbackBurst = ProtocolLimits.MaxHostCallbackBurst,
			MaxUiResourceRegistrationsPerSecond = ProtocolLimits.MaxUiResourceRegistrationsPerSecond,
			MaxUiResourceRegistrationBurst = ProtocolLimits.MaxUiResourceRegistrationBurst,
			MaxMusicPlayerArtworkRegistrationsPerSecond = ProtocolLimits.MaxMusicPlayerArtworkRegistrationsPerSecond,
			MaxMusicPlayerArtworkRegistrationBurst = ProtocolLimits.MaxMusicPlayerArtworkRegistrationBurst,
			MaxWidgetDataWritesPerSecond = ProtocolLimits.MaxWidgetDataWritesPerSecond,
			MaxWidgetDataWriteBurst = ProtocolLimits.MaxWidgetDataWriteBurst,
			MaxVideoStreamCallsPerSecond = ProtocolLimits.MaxVideoStreamCallsPerSecond,
			MaxVideoStreamCallBurst = ProtocolLimits.MaxVideoStreamCallBurst,
			MaxMessagingCallsPerSecond = ProtocolLimits.MaxMessagingCallsPerSecond,
			MaxMessagingCallBurst = ProtocolLimits.MaxMessagingCallBurst
		};
	}

	public static PluginProtocolTimeoutsDescriptor CreateTimeoutsDescriptor()
	{
		return new PluginProtocolTimeoutsDescriptor
		{
			Handshake = ProtocolTimeouts.Handshake,
			DefaultRequest = ProtocolTimeouts.DefaultRequest,
			CapabilityInvoke = ProtocolTimeouts.CapabilityInvoke,
			AssetUpload = ProtocolTimeouts.AssetUpload,
			KeepAliveInterval = ProtocolTimeouts.KeepAliveInterval,
			KeepAliveTimeout = ProtocolTimeouts.KeepAliveTimeout,
			SessionResumeWindow = ProtocolTimeouts.SessionResumeWindow,
			GracefulClose = ProtocolTimeouts.GracefulClose
		};
	}
}
