using System.Globalization;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Sdk.Themes;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Services;
using Mediator;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Application.Themes;

public sealed class HostThemeApi(IServiceScopeFactory scopeFactory) : IThemeApi
{
	private readonly Lock _gate = new();
	private ThemeInfo? _current;

	public event EventHandler<ThemeChangedEventArgs>? Changed;

	public ThemeInfo? Current
	{
		get
		{
			if (Volatile.Read(ref _current) is { } known)
			{
				return known;
			}

			var stored = Task.Run(ReadAsync).GetAwaiter().GetResult();
			lock (_gate)
			{
				return _current ??= stored;
			}
		}
	}

	public void OnAppearanceChanged(AppearanceSettings appearance)
	{
		var theme = Describe(appearance);
		lock (_gate)
		{
			if (ThemeWire.Same(_current, theme))
			{
				return;
			}

			_current = theme;
			Changed?.Invoke(this, new ThemeChangedEventArgs(theme));
		}
	}

	public static ThemeInfo Describe(AppearanceSettings appearance)
	{
		var theme = appearance.Theme ?? BuiltInThemes.Default;
		return new ThemeInfo
		{
			Id = theme.Id,
			Name = theme.Name,
			Mode = Enum.TryParse<ThemeMode>(appearance.ThemeMode, true, out var mode) ? mode : ThemeMode.System,
			AccentColor = appearance.AccentColor,
			FontFamily = appearance.FontFamily,
			Dark = Palette(theme, ThemeModes.Dark),
			Light = Palette(theme, ThemeModes.Light),
			Metrics = theme.Metrics,
			Layout = theme.Layout
		};
	}

	private static ThemePalette? Palette(ResolvedTheme theme, string mode)
	{
		return theme.Variants.TryGetValue(mode, out var variant)
			? new ThemePalette
			{
				Colors = variant.Colors.ToDictionary(entry => entry.Key,
					entry => Literal(entry.Value),
					StringComparer.Ordinal)
			}
			: null;
	}

	private static string Literal(ThemeColor color)
	{
		if (color.Opacity >= 1)
		{
			return color.Color;
		}

		var alpha = (int)Math.Round(color.Opacity * 255, MidpointRounding.AwayFromZero);
		return color.Color + alpha.ToString("x2", CultureInfo.InvariantCulture);
	}

	private async Task<ThemeInfo> ReadAsync()
	{
		await using var scope = scopeFactory.CreateAsyncScope();
		return Describe(await scope.ServiceProvider.GetRequiredService<IAppPreferenceService>().GetAppearance());
	}
}

public sealed class HostThemeAppearanceHandler(HostThemeApi theme)
	: INotificationHandler<AppearanceChangedNotification>
{
	public ValueTask Handle(AppearanceChangedNotification notification, CancellationToken cancellationToken)
	{
		theme.OnAppearanceChanged(notification.Appearance);
		return ValueTask.CompletedTask;
	}
}
