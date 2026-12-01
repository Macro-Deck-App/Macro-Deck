using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Ui.Handlers;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Profiles;
using MacroDeckHost.Application.Variables.Colors;

namespace MacroDeckHost.Application.Layouts;

public sealed class DeviceLayoutConstraintRefresher
{
	private readonly DeviceLayoutConstraintTracker _tracker;
	private readonly IProfileCache _profiles;
	private readonly IUiTransport _uiTransport;
	private readonly IColorReferenceResolver _colors;

	public DeviceLayoutConstraintRefresher(
		DeviceLayoutConstraintTracker tracker,
		IProfileCache profiles,
		IUiTransport uiTransport,
		IColorReferenceResolver colors)
	{
		_tracker = tracker;
		_profiles = profiles;
		_uiTransport = uiTransport;
		_colors = colors;
	}

	public async Task RefreshAsync(CancellationToken cancellationToken = default)
	{
		var changedProfileIds = await _tracker.RefreshAsync(cancellationToken);

		foreach (var profileId in changedProfileIds)
		{
			if (!Guid.TryParse(profileId, out var id) || _profiles.GetById(id) is not { } profile)
			{
				continue;
			}

			var evt = new ProfileUpdatedEvent
				{ Profile = ProfileDtoMapper.MapJsonProfile(profile, _tracker.Get(profileId), _colors) };
			await _uiTransport.SendToGroup(UiAdminGroups.Admin, evt, cancellationToken);
		}
	}
}
