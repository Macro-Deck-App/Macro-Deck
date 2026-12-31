namespace MacroDeckHost.Application.Notifications;

public interface IRecoveryKeyChangeNotifier
{
	Task NotifyIfChanged(CancellationToken cancellationToken = default);
}
