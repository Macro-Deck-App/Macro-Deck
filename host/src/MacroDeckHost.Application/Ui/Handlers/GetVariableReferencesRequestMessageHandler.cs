using MacroDeck.Localization;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages;
using MacroDeckHost.Application.Ui.Transport.Messages.Variables;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Application.Variables.References;
using MacroDeckHost.Localization;

namespace MacroDeckHost.Application.Ui.Handlers;

public class GetVariableReferencesRequestMessageHandler
	: IUiTransportMessageHandler<GetVariableReferencesRequest, GetVariableReferencesResponse>
{
	private readonly VariableRegistry _registry;
	private readonly IVariableReferenceFinder _finder;
	private readonly IProfileCache _profileCache;
	private readonly IFolderCache _folderCache;
	private readonly IAppPreferenceService _preferences;
	private readonly StartupReadiness _readiness;

	public GetVariableReferencesRequestMessageHandler(
		VariableRegistry registry,
		IVariableReferenceFinder finder,
		IProfileCache profileCache,
		IFolderCache folderCache,
		IAppPreferenceService preferences,
		StartupReadiness readiness)
	{
		_registry = registry;
		_finder = finder;
		_profileCache = profileCache;
		_folderCache = folderCache;
		_preferences = preferences;
		_readiness = readiness;
	}

	public async ValueTask<GetVariableReferencesResponse> Handle(
		GetVariableReferencesRequest request,
		CancellationToken cancellationToken)
	{
		if (!Guid.TryParse(request.Id, out var id))
		{
			return Failed("ValidationError", AppStrings.Errors.Variables.InvalidId());
		}

		await _readiness.WhenReady.WaitAsync(cancellationToken);

		var target = _registry.GetById(id);
		if (target is null)
		{
			return Failed("NotFound", AppStrings.Errors.Variables.NotFound());
		}

		var appearance = await _preferences.GetAppearance();
		var sites = _finder.Find(target, appearance.AccentColorSource);
		var profileNames = _profileCache.GetAll().ToDictionary(profile => profile.Id, profile => profile.Name);

		return new GetVariableReferencesResponse
		{
			Success = true,
			References = [.. sites.Select(site => ToDto(site, profileNames))]
		};
	}

	private VariableUsage ToDto(VariableReferenceSite site, Dictionary<Guid, string> profileNames)
	{
		return new VariableUsage
		{
			Kind = site.Kind.ToString().ToLowerInvariant(),
			Id = site.Id?.ToString(),
			Name = site.Name,
			WidgetType = site.WidgetType,
			Column = site.Column,
			Row = site.Row,
			ProfileId = site.ProfileId?.ToString(),
			ProfileName = site.ProfileId is { } profileId && profileNames.TryGetValue(profileId, out var profileName)
				? profileName
				: null,
			FolderId = site.FolderId?.ToString(),
			FolderName = site.FolderId is { } folderId ? _folderCache.GetFolderById(folderId)?.Name : null
		};
	}

	private static GetVariableReferencesResponse Failed(string code, LocalizedText message)
	{
		return new GetVariableReferencesResponse
		{
			Success = false,
			Error = new TransportError { Code = code, Message = message }
		};
	}
}
