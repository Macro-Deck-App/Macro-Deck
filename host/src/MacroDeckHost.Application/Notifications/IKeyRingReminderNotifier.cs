namespace MacroDeckHost.Application.Notifications;

public interface IKeyRingReminderNotifier
{
	Task RemindIfUnprotected(CancellationToken cancellationToken = default);
}
