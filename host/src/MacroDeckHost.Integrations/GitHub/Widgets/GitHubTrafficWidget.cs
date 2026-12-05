using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Traffic;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubTrafficWidget : IGitHubWidgetDefinition
{
	public const string Id = "github-traffic";

	private static readonly string[] _nullableString = ["string", "null"];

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
		return GitHubTrafficOptions.Parse(data).Demands();
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = Effective(GitHubTrafficOptions.Parse(context.Data), context.State.Value);
		return GitHubTrafficView.Tile(context,
			options,
			() => options.Title ?? options.Repository ?? (UiText)Strings.Name(),
			() => options.Repository is { } repository
				? context.State.Value.Endpoints.Path(repository + "/graphs/traffic")
				: null);
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var repository
			= new UiState<string>(GitHubWidgetData.String(data, GitHubTrafficOptions.RepositoryKey) ?? string.Empty);
		var chart = new UiState<string>(GitHubTrafficOptions.Parse(data).Chart);

		return new UiWidgetConfiguration
		{
			Key = "root",
			Properties = new UiWidgetProperties
			{
				Key = "properties",
				Children =
				[
					new UiHeading { Key = "heading", Text = Strings.Name() },
					GitHubWidgetConfig.Account(data, accounts),
					GitHubWidgetConfig.Title(data),
					new UiStringInput
					{
						Key = GitHubTrafficOptions.RepositoryKey,
						Label = Strings.Config.Repository(),
						Description = Strings.Config.RepositoryDescription(),
						Placeholder = "octocat/hello-world",
						Binding = Bind.To(repository)
					},
					new UiChoiceInput
					{
						Key = GitHubTrafficOptions.ChartKey,
						Label = Strings.Config.Chart(),
						Description = Strings.Config.ChartDescription(),
						Binding = Bind.To(chart),
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							.. GitHubTrafficOptions.Charts.Select(option
								=> UiOption.Of(option, GitHubTrafficView.ChartLabel(option)))
						])
					},
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Accent),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = Effective(GitHubTrafficOptions.Parse(data), null);

		var today = DateOnly.FromDateTime(DateTime.UtcNow);
		long[] views = [42, 57, 38, 61, 75, 49, 33, 28, 66, 80, 72, 58, 64, 91];
		long[] clones = [3, 5, 2, 4, 7, 3, 1, 2, 6, 8, 5, 4, 6, 9];
		return GitHubWidgetState.Sample((options.Views, Traffic(views, today)),
			(options.Clones, Traffic(clones, today)));
	}

	private static GitHubTrafficOptions Effective(GitHubTrafficOptions options, GitHubWidgetState? state)
	{
		return options.Repository is not null || state is { Results.Count: 0 }
			? options
			: options with { Repository = "octocat/hello-world" };
	}

	private static GitHubTraffic Traffic(long[] counts, DateOnly today)
	{
		var days = counts.Select((count, index) => new GitHubTrafficDay(today.AddDays(index - counts.Length + 1),
				count,
				Math.Max(1, count / 3)))
			.ToList();
		return new GitHubTraffic(days.Sum(day => day.Count), days.Sum(day => day.Uniques), GitHubList.From(days));
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GitHubWidgetKeys.AccountKey] = string.Empty,
			[GitHubWidgetKeys.TitleKey] = string.Empty,
			[GitHubTrafficOptions.RepositoryKey] = string.Empty,
			[GitHubTrafficOptions.ChartKey] = GitHubTrafficOptions.ViewsChart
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
				[GitHubTrafficOptions.RepositoryKey] = new { type = "string" },
				[GitHubTrafficOptions.ChartKey] = new { type = "string", @enum = GitHubTrafficOptions.Charts },
				[GitHubWidgetKeys.AccentColorKey] = new { type = _nullableString },
				[GitHubWidgetKeys.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});
	}
}
