using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Activity;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubActivityWidget : IGitHubWidgetDefinition
{
	public const string Id = "github-activity";

	private static readonly string[] _nullableString = ["string", "null"];

	private readonly TimeProvider _time;

	public GitHubActivityWidget(TimeProvider? time = null)
	{
		_time = time ?? TimeProvider.System;
	}

	public string LocalId => Id;

	public WidgetTypeDescriptor Descriptor()
	{
		return new WidgetTypeDescriptor(Id,
			Strings.Name(),
			Strings.Description(),
			DefaultData(),
			Schema(),
			true)
		{
			AppearanceProperties = [WidgetAppearanceProperty.BackgroundColor]
		};
	}

	public IReadOnlyList<GitHubDemand> Demands(JsonElement data, GitHubAccountSnapshot? account)
	{
		return [GitHubActivityOptions.Parse(data).Demand()];
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = GitHubActivityOptions.Parse(context.Data);
		var state = context.State;
		return GitHubWidgetFrame.Build(context,
			() => options.Title is { } title ? (UiText)title : Strings.Name(),
			() => GitHubActivityView.Profile(state.Value, options),
			() => GitHubActivityView.Body(context, options, _time));
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		return GitHubActivityConfigView.Build(data, accounts);
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = GitHubActivityOptions.Parse(data);
		var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
		var days = new List<GitHubContributionDay>();
		for (var offset = options.Days - 1; offset >= 0; offset--)
		{
			var date = today.AddDays(-offset);
			var noise = (offset * 7 + offset / 5) % 11;
			var count = offset < 9 ? 2 + offset % 4 : Math.Max(0, noise - 5);
			days.Add(new GitHubContributionDay(date, count, Math.Min(4, (count + 1) / 2), null));
		}

		return GitHubWidgetState.Sample((options.Demand(),
			new GitHubContributions(days.Sum(day => day.Count), GitHubList.From(days))));
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GitHubWidgetKeys.AccountKey] = string.Empty,
			[GitHubWidgetKeys.TitleKey] = string.Empty,
			[GitHubActivityOptions.UserKey] = string.Empty,
			[GitHubActivityOptions.RangeKey] = GitHubActivityOptions.YearRange
		});
	}

	private static string Schema()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			["type"] = "object",
			["properties"] = new Dictionary<string, object>
			{
				[GitHubWidgetKeys.AccountKey] = new { type = "string" },
				[GitHubWidgetKeys.TitleKey] = new { type = "string" },
				[GitHubActivityOptions.UserKey] = new { type = "string" },
				[GitHubActivityOptions.RangeKey] = new { type = "string", @enum = GitHubActivityOptions.Ranges },
				[GitHubWidgetKeys.AccentColorKey] = new { type = _nullableString },
				[GitHubWidgetKeys.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});
	}
}
