using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.State;
using Common = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Common;
using Options = MacroDeckHost.Integrations.GitHub.Widgets.GitHubSecurityAlertsOptions;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.SecurityAlerts;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubRepositoryAlert(string Repository, GitHubSecurityAlert Alert, string Severity);

internal static class GitHubSecurityAlertsView
{
	public const string CriticalColor = "#f85149";

	public const string HighColor = "#db6d28";

	public const string MediumColor = "#d29922";

	public const string LowColor = "#8b949e";

	public const string OtherColor = "#6e7681";

	private static readonly string[] _counted = [Options.Critical, Options.High, Options.Medium, Options.Low];

	private static readonly UiLength _narrowLabelFloor = UiLength.Capped(0.07, 8.4);

	public static UiElement Body(GitHubWidgetViewContext context, Options options)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);

		var view = new View(context, options);
		return GitHubWidgetLines.Gate(() => context.State.Value.Results.Count == 0,
			() => Common.NoRepository(),
			() => GitHubWidgetParts.Tiered("alerts",
				() => view.Counter("small"),
				new GitHubTier("large", 1.5, 2.5, () => view.Combined("large", 6, true)),
				new GitHubTier("tall", 1.5, 1.5, () => view.Combined("tall", 3, false)),
				new GitHubTier("narrow", null, 1.5, () => view.Combined("narrow", 3, false, true)),
				new GitHubTier("wide", 1.5, null, () => view.Combined("wide", 1, true))));
	}

	public static IReadOnlyList<GitHubRepositoryAlert> Alerts(GitHubWidgetState state, Options options)
	{
		ArgumentNullException.ThrowIfNull(state);
		ArgumentNullException.ThrowIfNull(options);

		return
		[
			.. state.Results
				.Where(result => result.Demand.Params.Repository is not null)
				.SelectMany(result => (result.Result?.Data as GitHubList<GitHubSecurityAlert>
						?? GitHubList<GitHubSecurityAlert>.Empty)
					.Select(alert => new GitHubRepositoryAlert(result.Demand.Params.Repository!,
						alert,
						Options.Severity(alert.Severity))))
				.Where(item => options.Shows(item.Severity))
				.OrderBy(item => Options.Rank(item.Severity))
				.ThenByDescending(item => item.Alert.CreatedAt ?? DateTimeOffset.MinValue)
		];
	}

	public static IReadOnlyList<GitHubLine> Lines(GitHubWidgetState state, Options options)
	{
		ArgumentNullException.ThrowIfNull(state);
		ArgumentNullException.ThrowIfNull(options);

		var failures = state.Results
			.Where(result => result.Result is { Failure: not null, HasData: false })
			.Select(result => new GitHubLine($"failure-{result.Demand.Kind}-{result.Demand.Params.Repository}",
				Strings.Unavailable(Tool(result.Demand.Kind), result.Demand.Params.Repository ?? string.Empty),
				GitHubText.Failure(result.Result!.Failure!.Kind),
				null,
				OtherColor,
				result.Demand.Params.Repository is { } repository
					? state.Endpoints.Path(repository + "/security")
					: null));
		var alerts = Alerts(state, options)
			.Select(item => new GitHubLine(Key(item),
				Title(item.Alert),
				Strings.Detail(Tool(item.Alert.Tool), item.Repository),
				item.Alert.CreatedAt,
				Color(item.Severity),
				Uri.TryCreate(item.Alert.Url, UriKind.Absolute, out var url)
					? url
					: state.Endpoints.Path(item.Repository + "/security")));
		return [.. failures, .. alerts];
	}

	public static string Color(string severity)
	{
		return severity switch
		{
			Options.Critical => CriticalColor,
			Options.High => HighColor,
			Options.Medium => MediumColor,
			Options.Low => LowColor,
			_ => OtherColor
		};
	}

	private static string Key(GitHubRepositoryAlert item)
	{
		return string.Create(CultureInfo.InvariantCulture,
			$"{item.Alert.Tool}-{item.Repository}-{item.Alert.Number}");
	}

	private static LocalizedText Title(GitHubSecurityAlert alert)
	{
		if (alert.Summary is { Length: > 0 } summary)
		{
			return alert.Package is { Length: > 0 } package ? package + ": " + summary : summary;
		}

		return alert.Package ?? "#" + alert.Number.ToString(CultureInfo.InvariantCulture);
	}

	private static LocalizedText Tool(GitHubDemandKind kind)
	{
		return kind switch
		{
			GitHubDemandKind.CodeScanningAlerts => Strings.Tool.CodeScanning(),
			GitHubDemandKind.SecretScanningAlerts => Strings.Tool.SecretScanning(),
			_ => Strings.Tool.Dependabot()
		};
	}

	private static LocalizedText Tool(string tool)
	{
		return tool switch
		{
			"code-scanning" => Tool(GitHubDemandKind.CodeScanningAlerts),
			"secret-scanning" => Tool(GitHubDemandKind.SecretScanningAlerts),
			_ => Tool(GitHubDemandKind.DependabotAlerts)
		};
	}

	private static LocalizedText SeverityName(string severity)
	{
		return severity switch
		{
			Options.Critical => Strings.Severity.Critical(),
			Options.High => Strings.Severity.High(),
			Options.Medium => Strings.Severity.Medium(),
			Options.Low => Strings.Severity.Low(),
			_ => Strings.Severity.Other()
		};
	}

	private sealed class View(GitHubWidgetViewContext context, Options options)
	{
		private IReadOnlyList<GitHubRepositoryAlert> Current => Alerts(context.State.Value, options);

		private bool Capped
			=> context.State.Value.Results.Any(result
				=> (result.Result?.Data as GitHubList<GitHubSecurityAlert>)?.Count >= Options.Limit);

		public UiStack Counter(string key)
		{
			return GitHubWidgetParts.Counter(key,
				() => GitHubWidgetStyle.AtLeast(Current.Count, Capped),
				() => Strings.CounterLabel(),
				() => Current.Count == 0 ? options.Accent : Color(Current[0].Severity),
				OpenSecurity);
		}

		public UiStack Combined(string key, int maximum, bool times, bool narrow = false)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = GitHubWidgetStyle.Spacing,
				Fill = true,
				Children =
				[
					Counts("counts", narrow),
					GitHubWidgetLines.List("lines",
						() => Lines(context.State.Value, options),
						maximum,
						() => Strings.Empty(),
						context.Commands.Open,
						times)
				]
			};
		}

		private UiStack Counts(string key, bool narrow)
		{
			var shown = _counted.Where(options.Shows).ToList();
			UiEventHandler[] press = [UiEventHandler.On(UiComponentEvents.Press, _ => OpenSecurity())];
			if (!narrow || shown.Count <= 2)
			{
				return Row(key, shown, narrow) with { Events = press };
			}

			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = GitHubWidgetStyle.Gap,
				Events = press,
				Children =
				[
					Row("top", shown[..2], true),
					Row("bottom", shown[2..], true) with
					{
						Justify = shown.Count == 3 ? UiComponentJustify.Center : UiComponentJustify.SpaceBetween
					}
				]
			};
		}

		private UiStack Row(string key, List<string> severities, bool narrow)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Horizontal,
				Justify = UiComponentJustify.SpaceBetween,
				Gap = GitHubWidgetStyle.Gap,
				Children = [.. severities.Select(severity => Count(severity, narrow))]
			};
		}

		private UiStack Count(string severity, bool narrow)
		{
			return new UiStack
			{
				Key = severity,
				Direction = UiComponentDirections.Vertical,
				Align = UiComponentAlignments.Center,
				Children =
				[
					new UiTextRun
					{
						Key = "value",
						Text = UiText.From(() => GitHubWidgetStyle.AtLeast(Current.Count(item
								=> string.Equals(item.Severity, severity, StringComparison.Ordinal)),
							Capped)),
						Size = GitHubWidgetStyle.TitleText,
						Weight = UiComponentTextWeights.Bold,
						Color = Color(severity),
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					},
					new UiTextRun
					{
						Key = "label",
						Text = SeverityName(severity),
						Size = GitHubWidgetStyle.SmallText,
						MinSize = narrow ? _narrowLabelFloor : UiSize.None(),
						Role = UiComponentTextRoles.Muted,
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					}
				]
			};
		}

		private UiEventOutcome OpenSecurity()
		{
			var repositories = options.Repositories;
			return repositories.Count == 1
				? context.Commands.Open(context.State.Value.Endpoints.Path(repositories[0] + "/security"))
				: UiEventOutcome.Accepted;
		}
	}
}
