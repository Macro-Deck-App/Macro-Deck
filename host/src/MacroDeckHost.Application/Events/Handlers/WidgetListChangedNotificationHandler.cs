using MacroDeckHost.Application.Widgets;
using Mediator;

namespace MacroDeckHost.Application.Events.Handlers;

public sealed class WidgetListChangedNotificationHandler :
	INotificationHandler<WidgetCreatedNotification>,
	INotificationHandler<WidgetUpdatedNotification>,
	INotificationHandler<WidgetDeletedNotification>,
	INotificationHandler<WidgetPositionsUpdatedNotification>,
	INotificationHandler<WidgetsCreatedNotification>,
	INotificationHandler<WidgetsUpdatedNotification>,
	INotificationHandler<WidgetsDeletedNotification>,
	INotificationHandler<FolderCreatedNotification>,
	INotificationHandler<FolderUpdatedNotification>,
	INotificationHandler<FolderDeletedNotification>,
	INotificationHandler<FoldersReorderedNotification>,
	INotificationHandler<ProfileUpdatedNotification>,
	INotificationHandler<ProfileDeletedNotification>,
	INotificationHandler<WidgetTypeCatalogChangedNotification>
{
	private readonly WidgetListChanges _changes;

	public WidgetListChangedNotificationHandler(WidgetListChanges changes)
	{
		_changes = changes;
	}

	public ValueTask Handle(WidgetCreatedNotification notification, CancellationToken cancellationToken)
	{
		return Raise();
	}

	public ValueTask Handle(WidgetUpdatedNotification notification, CancellationToken cancellationToken)
	{
		return Raise();
	}

	public ValueTask Handle(WidgetDeletedNotification notification, CancellationToken cancellationToken)
	{
		return Raise();
	}

	public ValueTask Handle(WidgetPositionsUpdatedNotification notification, CancellationToken cancellationToken)
	{
		return Raise();
	}

	public ValueTask Handle(WidgetsCreatedNotification notification, CancellationToken cancellationToken)
	{
		return Raise();
	}

	public ValueTask Handle(WidgetsUpdatedNotification notification, CancellationToken cancellationToken)
	{
		return Raise();
	}

	public ValueTask Handle(WidgetsDeletedNotification notification, CancellationToken cancellationToken)
	{
		return Raise();
	}

	public ValueTask Handle(FolderCreatedNotification notification, CancellationToken cancellationToken)
	{
		return Raise();
	}

	public ValueTask Handle(FolderUpdatedNotification notification, CancellationToken cancellationToken)
	{
		return Raise();
	}

	public ValueTask Handle(FolderDeletedNotification notification, CancellationToken cancellationToken)
	{
		return Raise();
	}

	public ValueTask Handle(FoldersReorderedNotification notification, CancellationToken cancellationToken)
	{
		return Raise();
	}

	public ValueTask Handle(ProfileUpdatedNotification notification, CancellationToken cancellationToken)
	{
		return Raise();
	}

	public ValueTask Handle(ProfileDeletedNotification notification, CancellationToken cancellationToken)
	{
		return Raise();
	}

	public ValueTask Handle(WidgetTypeCatalogChangedNotification notification, CancellationToken cancellationToken)
	{
		return Raise();
	}

	private ValueTask Raise()
	{
		_changes.Raise();
		return ValueTask.CompletedTask;
	}
}
