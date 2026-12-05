using System.Globalization;
using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.Ui;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Project;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubProjectWidget : IGitHubWidgetDefinition
{
	public const string Id = "github-project";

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
		return GitHubProjectOptions.Parse(data).Demand is { } demand ? [demand] : [];
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = Effective(GitHubProjectOptions.Parse(context.Data), context.State.Value);
		var state = context.State;
		return GitHubWidgetFrame.Build(context,
			() => options.Title ?? Project(state.Value, options)?.Title ?? (UiText)Strings.Name(),
			() => Project(state.Value, options)?.Url is { } url && Uri.TryCreate(url, UriKind.Absolute, out var parsed)
				? parsed
				: null,
			() => GitHubProjectView.Body(context, options));
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var number
			= new UiState<double>(GitHubWidgetData.Int(data, GitHubProjectOptions.NumberKey, 1, 1, int.MaxValue));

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
					Text(data,
						GitHubProjectOptions.OwnerKey,
						Strings.Config.Owner(),
						Strings.Config.OwnerDescription(),
						"octo-org"),
					new UiNumberInput
					{
						Key = GitHubProjectOptions.NumberKey,
						Label = Strings.Config.Number(),
						Description = Strings.Config.NumberDescription(),
						Binding = Bind.To(number),
						Min = 1,
						Step = 1
					},
					Text(data,
						GitHubProjectOptions.StatusKey,
						Strings.Config.Status(),
						Strings.Config.StatusDescription(),
						"In Progress"),
					Text(data,
						GitHubProjectOptions.DoneStatusKey,
						Strings.Config.DoneStatus(),
						Strings.Config.DoneStatusDescription(),
						GitHubProjectOptions.DefaultDoneStatus),
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Accent),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = Effective(GitHubProjectOptions.Parse(data), null);

		var done = options.DoneStatus;
		GitHubProjectItem[] items =
		[
			Item(1, WidgetText.Resolve(Strings.Sample.FirstItem(), culture), options.Status ?? "In Progress"),
			Item(2, WidgetText.Resolve(Strings.Sample.SecondItem(), culture), options.Status ?? "In Progress"),
			Item(3, WidgetText.Resolve(Strings.Sample.ThirdItem(), culture), "Todo"),
			Item(4, WidgetText.Resolve(Strings.Sample.FourthItem(), culture), done),
			Item(5, WidgetText.Resolve(Strings.Sample.FifthItem(), culture), done)
		];
		return GitHubWidgetState.Sample((options.Demand!,
			new GitHubProject(WidgetText.Resolve(Strings.Name(), culture),
				"https://github.com/orgs/octo-org/projects/1",
				items.Length,
				GitHubList.From(items))));
	}

	private static GitHubProjectItem Item(long number, string title, string status)
	{
		var text = number.ToString(CultureInfo.InvariantCulture);
		return new GitHubProjectItem
		{
			Id = "PVTI_" + text,
			Title = title,
			Type = "ISSUE",
			Status = status,
			Number = number,
			Repository = "octocat/hello-world",
			Url = "https://github.com/octocat/hello-world/issues/" + text,
			State = "OPEN"
		};
	}

	private static GitHubProjectOptions Effective(GitHubProjectOptions options, GitHubWidgetState? state)
	{
		return options.Demand is not null || state is { Results.Count: 0 } ? options : options with { Number = 1 };
	}

	private static GitHubProject? Project(GitHubWidgetState state, GitHubProjectOptions options)
	{
		return options.Demand is { } demand ? state.Data<GitHubProject>(demand) : null;
	}

	private static UiStringInput Text(
		JsonElement data,
		string key,
		UiText label,
		UiText description,
		string placeholder)
	{
		var value = new UiState<string>(GitHubWidgetData.String(data, key) ?? string.Empty);

		return new UiStringInput
		{
			Key = key,
			Label = label,
			Description = description,
			Placeholder = placeholder,
			Binding = Bind.To(value)
		};
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GitHubWidgetKeys.AccountKey] = string.Empty,
			[GitHubWidgetKeys.TitleKey] = string.Empty,
			[GitHubProjectOptions.OwnerKey] = string.Empty,
			[GitHubProjectOptions.NumberKey] = 1,
			[GitHubProjectOptions.StatusKey] = string.Empty,
			[GitHubProjectOptions.DoneStatusKey] = GitHubProjectOptions.DefaultDoneStatus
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
				[GitHubProjectOptions.OwnerKey] = new { type = "string" },
				[GitHubProjectOptions.NumberKey] = new { type = "integer", minimum = 1 },
				[GitHubProjectOptions.StatusKey] = new { type = "string" },
				[GitHubProjectOptions.DoneStatusKey] = new { type = "string" },
				[GitHubWidgetKeys.AccentColorKey] = new { type = _nullableString },
				[GitHubWidgetKeys.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});
	}
}
