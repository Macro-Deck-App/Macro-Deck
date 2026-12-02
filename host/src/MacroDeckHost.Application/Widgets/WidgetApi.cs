using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Application.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Application.Widgets;

public sealed class WidgetApi : IWidgetApi, IWidgetAppearanceOutcomeApi
{
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly WidgetListChanges? _changes;

	public WidgetApi(IServiceScopeFactory scopeFactory, WidgetListChanges? changes = null)
	{
		_scopeFactory = scopeFactory;
		_changes = changes;
	}

	public event EventHandler? WidgetsChanged
	{
		add
		{
			if (_changes is not null)
			{
				_changes.Changed += value;
			}
		}
		remove
		{
			if (_changes is not null)
			{
				_changes.Changed -= value;
			}
		}
	}

	public IReadOnlyList<WidgetTargetInfo> GetWidgets()
	{
		using var scope = _scopeFactory.CreateScope();
		return scope.ServiceProvider.GetRequiredService<IWidgetAppearanceService>().GetWidgets();
	}

	public bool Exists(string widgetId)
	{
		using var scope = _scopeFactory.CreateScope();
		return scope.ServiceProvider.GetRequiredService<IWidgetAppearanceService>().Exists(widgetId);
	}

	public async Task<bool> ApplyAsync(
		WidgetAppearanceRequest request,
		CancellationToken cancellationToken = default)
	{
		await using var scope = _scopeFactory.CreateAsyncScope();
		return await scope.ServiceProvider.GetRequiredService<IWidgetAppearanceService>()
			.ApplyAsync(request, cancellationToken);
	}

	public async Task<WidgetAppearanceOutcome> ApplyWithOutcomeAsync(
		WidgetAppearanceRequest request,
		CancellationToken cancellationToken = default)
	{
		await using var scope = _scopeFactory.CreateAsyncScope();
		return await scope.ServiceProvider.GetRequiredService<IWidgetAppearanceService>()
			.ApplyWithOutcomeAsync(request, cancellationToken);
	}

	public async Task<WidgetStateWriteResult> SetStateAsync(
		string widgetId,
		string stateId,
		CancellationToken cancellationToken = default)
	{
		if (!Guid.TryParse(widgetId, out var id))
		{
			return WidgetStateWriteResult.Failed(WidgetStateWriteError.NotFound);
		}

		await using var scope = _scopeFactory.CreateAsyncScope();
		return await scope.ServiceProvider.GetRequiredService<IActionButtonStateService>()
			.SetAsync(id, stateId, cancellationToken);
	}

	public async Task<WidgetStateWriteResult> AdvanceStateAsync(
		string widgetId,
		CancellationToken cancellationToken = default)
	{
		if (!Guid.TryParse(widgetId, out var id))
		{
			return WidgetStateWriteResult.Failed(WidgetStateWriteError.NotFound);
		}

		await using var scope = _scopeFactory.CreateAsyncScope();
		return await scope.ServiceProvider.GetRequiredService<IActionButtonStateService>()
			.AdvanceAsync(id, StateChangeFlowDispatch.Inline, cancellationToken);
	}
}
