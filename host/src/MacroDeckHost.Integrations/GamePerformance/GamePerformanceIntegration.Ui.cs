using System.Globalization;
using System.Text.Json;
using MacroDeck.Sdk.Ui;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Integrations.GamePerformance.Widgets;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.GamePerformance.Widget;

namespace MacroDeckHost.Integrations.GamePerformance;

public sealed partial class GamePerformanceIntegration : IWidgetTypeProvider, IUiProvider
{
	private static readonly string[] _nullableString = ["string", "null"];

	private readonly GamePerformanceUiProvider _ui;

	public IReadOnlyList<UiSurfaceDeclaration> Surfaces => _ui.Surfaces;

	public Task<IUiSession?> CreateSessionAsync(UiSessionRequest request, CancellationToken cancellationToken)
	{
		return _ui.CreateSessionAsync(request, cancellationToken);
	}

	public Task InitializeAsync(IWidgetTypeProviderContext context, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);
		return context.RegisterWidgetTypeAsync(WidgetType(), cancellationToken);
	}

	public IReadOnlyList<WidgetTypeDescriptor> GetWidgetTypes()
	{
		return [WidgetType()];
	}

	internal static WidgetTypeDescriptor WidgetType()
	{
		return new WidgetTypeDescriptor(GamePerformanceWidgetType.LocalId,
			Strings.Name(),
			Strings.Description(),
			DefaultWidgetData,
			WidgetDataSchema,
			true)
		{
			AppearanceProperties = [WidgetAppearanceProperty.BackgroundColor]
		};
	}

	private static string DefaultWidgetData
		=> JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GamePerformanceWidgetType.MetricsKey] = GamePerformanceWidgetType.DefaultMetrics,
			[GamePerformanceWidgetType.HistorySecondsKey]
				= GamePerformanceWidgetType.DefaultHistorySeconds.ToString(CultureInfo.InvariantCulture),
			[GamePerformanceWidgetType.ShowGameKey] = true
		});

	private static string WidgetDataSchema
		=> JsonSerializer.Serialize(new Dictionary<string, object>
		{
			["type"] = "object",
			["properties"] = new Dictionary<string, object>
			{
				[GamePerformanceWidgetType.MetricsKey] = new
				{
					type = "array", items = new { type = "string", @enum = GamePerformanceMetric.All }
				},
				[GamePerformanceWidgetType.HistorySecondsKey] = new
				{
					type = "string", @enum = GamePerformanceWidgetType.HistorySecondsValues
				},
				[GamePerformanceWidgetType.ShowGameKey] = new { type = "boolean" },
				[GamePerformanceWidgetType.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});
}
