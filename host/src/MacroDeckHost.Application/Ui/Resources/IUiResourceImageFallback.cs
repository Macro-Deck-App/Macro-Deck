namespace MacroDeckHost.Application.Ui.Resources;

public interface IUiResourceImageFallback
{
	Task<UiResourceContent?> GetAsync(UiResourceContent webp, CancellationToken cancellationToken);
}
