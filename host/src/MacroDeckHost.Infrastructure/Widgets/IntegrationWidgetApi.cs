using System.Text.Json;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Widgets;
using MacroDeck.Sdk.Widgets;

namespace MacroDeckHost.Infrastructure.Widgets;

/// <summary>
/// Binds an in-process integration's identity to the single shared <see cref="IWidgetApi" /> instance,
/// exactly as <c>IntegrationVariableApi</c> binds <c>IIntegrationRegistry</c>'s per-integration identity to
/// the variable service: <c>IntegrationInitializer</c>'s shared <c>_widgetApi</c> field has no idea who is
/// calling, so <see cref="InvalidateIconAsync" /> - which must trust only the calling integration - needs
/// the integration id bound at construction rather than threaded through every call.
/// </summary>
public sealed class IntegrationWidgetApi : IWidgetApi, IWidgetAppearanceOutcomeApi, IDisposable
{
	private readonly string _integrationId;
	private readonly IWidgetApi _inner;
	private readonly IWidgetIconInvalidator _iconInvalidator;
	private readonly IWidgetDataReader? _data;
	private readonly IWidgetDataWriter? _writer;
	private readonly Lock _gate = new();
	private EventHandler? _changed;
	private bool _disposed;

	public IntegrationWidgetApi(
		string integrationId,
		IWidgetApi inner,
		IWidgetIconInvalidator iconInvalidator,
		IWidgetDataReader? data = null,
		IWidgetDataWriter? writer = null)
	{
		_writer = writer;
		_integrationId = integrationId;
		_inner = inner;
		_iconInvalidator = iconInvalidator;
		_data = data;
	}

	public event EventHandler? WidgetsChanged
	{
		add
		{
			lock (_gate)
			{
				if (_disposed || value is null)
				{
					return;
				}

				if (_changed is null)
				{
					_inner.WidgetsChanged += OnInnerWidgetsChanged;
				}

				_changed += value;
			}
		}
		remove
		{
			lock (_gate)
			{
				if (_changed is null)
				{
					return;
				}

				_changed -= value;
				if (_changed is null)
				{
					_inner.WidgetsChanged -= OnInnerWidgetsChanged;
				}
			}
		}
	}

	public void Dispose()
	{
		lock (_gate)
		{
			if (_changed is not null)
			{
				_inner.WidgetsChanged -= OnInnerWidgetsChanged;
			}

			_disposed = true;
			_changed = null;
		}
	}

	private void OnInnerWidgetsChanged(object? sender, EventArgs e)
	{
		EventHandler? changed;
		lock (_gate)
		{
			changed = _changed;
		}

		changed?.Invoke(this, EventArgs.Empty);
	}

	public Task<WidgetDataSnapshot?> GetWidgetDataAsync(string widgetId, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(_data?.Read(_integrationId, widgetId));
	}

	public Task<OwnedWidgetList?> GetOwnedWidgetsAsync(CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(_data is null
			? null
			: new OwnedWidgetList { Widgets = _data.ListOwned(_integrationId) });
	}

	public Task<WidgetDataWriteResult> SetWidgetDataAsync(
		string widgetId,
		JsonElement data,
		CancellationToken cancellationToken = default)
	{
		return _writer?.WriteAsync(_integrationId, widgetId, data, cancellationToken)
			?? Task.FromResult(WidgetDataWriteResult.Failed(WidgetDataWriteError.Unsupported));
	}

	public IReadOnlyList<WidgetTargetInfo> GetWidgets()
	{
		return _inner.GetWidgets();
	}

	public bool Exists(string widgetId)
	{
		return _inner.Exists(widgetId);
	}

	public Task<bool> ApplyAsync(WidgetAppearanceRequest request, CancellationToken cancellationToken = default)
	{
		return _inner.ApplyAsync(request, cancellationToken);
	}

	public async Task<WidgetAppearanceOutcome> ApplyWithOutcomeAsync(
		WidgetAppearanceRequest request,
		CancellationToken cancellationToken = default)
	{
		return _inner is IWidgetAppearanceOutcomeApi outcomes
			? await outcomes.ApplyWithOutcomeAsync(request, cancellationToken)
			: await _inner.ApplyAsync(request, cancellationToken)
				? WidgetAppearanceOutcome.Changed
				: WidgetAppearanceOutcome.Unchanged;
	}

	public Task<WidgetStateWriteResult> SetStateAsync(
		string widgetId,
		string stateId,
		CancellationToken cancellationToken = default)
	{
		return _inner.SetStateAsync(widgetId, stateId, cancellationToken);
	}

	public Task<WidgetStateWriteResult> AdvanceStateAsync(
		string widgetId,
		CancellationToken cancellationToken = default)
	{
		return _inner.AdvanceStateAsync(widgetId, cancellationToken);
	}

	public Task InvalidateIconAsync(string actionId, CancellationToken cancellationToken = default)
	{
		_iconInvalidator.Invalidate(_integrationId, actionId);
		return Task.CompletedTask;
	}
}
