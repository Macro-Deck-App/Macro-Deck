using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Status;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubStatusLine(string Key, string Title, UiText Status, UiText Impact, string Color, Uri? Url);

internal static class GitHubStatusView
{
	public static UiElement Body(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var view = new View(context);
		return GitHubWidgetParts.Tiered("status",
			() => view.Overall("small"),
			new GitHubTier("large", 1.5, 1.5, () => view.Detailed("large", 5)),
			new GitHubTier("tall", null, 1.5, () => view.Detailed("tall", 3)),
			new GitHubTier("wide", 1.5, null, () => view.Detailed("wide", 1)));
	}

	public static IReadOnlyList<GitHubStatusLine> Lines(GitHubStatusSummary? summary)
	{
		if (summary is null)
		{
			return [];
		}

		var incidents = summary.Incidents.Where(incident => incident.Status is not ("resolved" or "postmortem"))
			.Select(incident => new GitHubStatusLine("i" + incident.Id,
				incident.Name,
				IncidentStatus(incident.Status),
				Impact(incident.Impact),
				ImpactColor(incident.Impact),
				Uri.TryCreate(incident.Url, UriKind.Absolute, out var url) ? url : null));
		var components = summary.Components.Where(component => component.Status != "operational")
			.Select(component => new GitHubStatusLine("c" + component.Id,
				component.Name,
				ComponentStatus(component.Status),
				UiText.None(),
				ComponentColor(component.Status),
				null));
		return [.. incidents, .. components];
	}

	public static UiText Indicator(string? indicator)
	{
		return indicator switch
		{
			"none" => Strings.Indicator.None(),
			"minor" => Strings.Indicator.Minor(),
			"major" => Strings.Indicator.Major(),
			"critical" => Strings.Indicator.Critical(),
			"maintenance" => Strings.Maintenance(),
			_ => UiText.None()
		};
	}

	public static string IndicatorColor(string? indicator)
	{
		return indicator switch
		{
			"none" => GitHubWidgetStyle.Open,
			"minor" => GitHubWidgetStyle.Pending,
			"major" or "critical" => GitHubWidgetStyle.Closed,
			"maintenance" => GitHubWidgetStyle.Accent,
			_ => GitHubWidgetStyle.Neutral
		};
	}

	private static UiText ComponentStatus(string status)
	{
		return status switch
		{
			"degraded_performance" => Strings.Component.Degraded(),
			"partial_outage" => Strings.Component.PartialOutage(),
			"major_outage" => Strings.Component.MajorOutage(),
			"under_maintenance" => Strings.Maintenance(),
			_ => UiText.None()
		};
	}

	private static string ComponentColor(string status)
	{
		return status switch
		{
			"degraded_performance" or "partial_outage" => GitHubWidgetStyle.Pending,
			"major_outage" => GitHubWidgetStyle.Closed,
			"under_maintenance" => GitHubWidgetStyle.Accent,
			_ => GitHubWidgetStyle.Neutral
		};
	}

	private static UiText IncidentStatus(string status)
	{
		return status switch
		{
			"investigating" => Strings.Incident.Investigating(),
			"identified" => Strings.Incident.Identified(),
			"monitoring" => Strings.Incident.Monitoring(),
			_ => Strings.Incident.Update()
		};
	}

	private static UiText Impact(string? impact)
	{
		return impact switch
		{
			"minor" => Strings.Impact.Minor(),
			"major" => Strings.Impact.Major(),
			"critical" => Strings.Impact.Critical(),
			_ => UiText.None()
		};
	}

	private static string ImpactColor(string? impact)
	{
		return impact switch
		{
			"major" or "critical" => GitHubWidgetStyle.Closed,
			"minor" => GitHubWidgetStyle.Pending,
			_ => GitHubWidgetStyle.Neutral
		};
	}

	private sealed class View(GitHubWidgetViewContext context)
	{
		private GitHubStatusSummary? Summary => context.State.Value.Data<GitHubStatusSummary>(GitHubDemand.Status);

		public UiStack Overall(string key)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Justify = UiComponentJustify.Center,
				Align = UiComponentAlignments.Center,
				Gap = GitHubWidgetStyle.Gap,
				Fill = true,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => Open(FirstUrl()))],
				Children =
				[
					new UiModifier
					{
						Key = "light",
						Frame = new UiFrame { Width = GitHubWidgetStyle.Logo, Height = GitHubWidgetStyle.Logo },
						Child = new UiShape
						{
							Key = "shape",
							Shape = UiComponentShapes.Circle,
							Color = UiValue.From(() => IndicatorColor(Summary?.Indicator))
						}
					},
					IndicatorText("indicator", 2)
				]
			};
		}

		public UiStack Detailed(string key, int maximum)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = GitHubWidgetStyle.Spacing,
				Fill = true,
				Children =
				[
					new UiStack
					{
						Key = "overall",
						Direction = UiComponentDirections.Horizontal,
						Align = UiComponentAlignments.Center,
						Gap = GitHubWidgetStyle.Gap,
						Events = [UiEventHandler.On(UiComponentEvents.Press, _ => Open(null))],
						Children =
						[
							GitHubWidgetFrame.Dot("dot", () => IndicatorColor(Summary?.Indicator)),
							IndicatorText("indicator", 1)
						]
					},
					new UiRepeat<GitHubStatusLine>
					{
						Key = "lines",
						Items = UiValue.From<IReadOnlyList<GitHubStatusLine>>(() => [.. Lines(Summary).Take(maximum)]),
						KeySelector = line => GitHubWidgetParts.NodeKey(line.Key),
						Template = (line, _) => Line(GitHubWidgetParts.NodeKey(line.Key))
					}
				]
			};
		}

		private UiTextRun IndicatorText(string key, int lines)
		{
			return new UiTextRun
			{
				Key = key,
				Text = UiText.Optional(() => Indicator(Summary?.Indicator)),
				Size = GitHubWidgetStyle.Text,
				MinSize = GitHubWidgetStyle.SmallText,
				Weight = UiComponentTextWeights.SemiBold,
				Role = UiComponentTextRoles.Primary,
				Align = lines > 1 ? UiValue.Of(UiComponentAlignments.Center) : UiValue.None<string>(),
				MaxLines = lines
			};
		}

		private UiStack Line(string key)
		{
			GitHubStatusLine? Find()
			{
				return Lines(Summary)
					.FirstOrDefault(line => string.Equals(GitHubWidgetParts.NodeKey(line.Key),
						key,
						StringComparison.Ordinal));
			}

			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				Gap = GitHubWidgetStyle.Gap,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => Open(Find()?.Url))],
				Children =
				[
					GitHubWidgetFrame.Dot("dot", () => Find()?.Color),
					new UiStack
					{
						Key = "content",
						Direction = UiComponentDirections.Vertical,
						Fill = true,
						Children =
						[
							new UiTextRun
							{
								Key = "title",
								Text = UiText.From(() => Find()?.Title),
								Size = GitHubWidgetStyle.Text,
								MinSize = GitHubWidgetStyle.SmallText,
								Role = UiComponentTextRoles.Primary,
								MaxLines = 1
							},
							new UiStack
							{
								Key = "detail",
								Direction = UiComponentDirections.Horizontal,
								Gap = GitHubWidgetStyle.Gap,
								Children =
								[
									new UiTextRun
									{
										Key = "state",
										Text = UiText.Optional(() => Find()?.Status ?? UiText.None()),
										Size = GitHubWidgetStyle.SmallText,
										Role = UiComponentTextRoles.Secondary,
										MaxLines = 1
									},
									new UiTextRun
									{
										Key = "impact",
										Text = UiText.Optional(() => Find()?.Impact ?? UiText.None()),
										Size = GitHubWidgetStyle.SmallText,
										Role = UiComponentTextRoles.Muted,
										MaxLines = 1
									}
								]
							}
						]
					}
				]
			};
		}

		private Uri? FirstUrl()
		{
			return Lines(Summary) is { Count: > 0 } lines ? lines[0].Url : null;
		}

		private UiEventOutcome Open(Uri? url)
		{
			return context.Commands.Open(url ?? GitHubStatusClient.StatusPage);
		}
	}
}
