using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Sdk.AiAgents;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Localization;
using MacroDeckHost.Widgets.Configuration;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.AiAgents;

namespace MacroDeckHost.Widgets.AiAgents;

internal static class AiAgentWidgetConfigViews
{
	private const UiWidgetAppearanceFields Appearance = UiWidgetAppearanceFields.Border
		| UiWidgetAppearanceFields.BackgroundColor
		| UiWidgetAppearanceFields.TransparentBackground
		| UiWidgetAppearanceFields.ColorVariables;

	private static readonly string[] _kinds =
	[
		AiAgentSessionKinds.Chat,
		AiAgentSessionKinds.Coding,
		AiAgentSessionKinds.Autonomous,
		AiAgentSessionKinds.BackgroundTask,
		AiAgentWidgetTypes.OtherKind
	];

	public static UiElement Overview(JsonElement data, AiAgentSnapshot snapshot)
	{
		var settings = AiAgentOverviewSettings.Parse(data);

		return Page(data,
			Strings.Overview.Name(),
			true,
			ProvidersInput(settings.Providers,
				snapshot,
				provider => provider.HasSessions || provider.HasInteractions),
			AgentsInput(settings.Agents, snapshot),
			new UiBooleanInput
			{
				Key = AiAgentWidgetTypes.ShowFinishedKey,
				Label = Strings.Config.ShowFinished(),
				Binding = Bind.To(new UiState<bool>(settings.ShowFinished))
			},
			AllowAnswersInput(settings.AllowAnswers));
	}

	public static UiElement Session(JsonElement data, AiAgentSnapshot snapshot)
	{
		var settings = AiAgentSessionSettings.Parse(data);
		var mode = new UiState<string>(settings.IsChosen
			? AiAgentWidgetTypes.SessionModeChosen
			: AiAgentWidgetTypes.SessionModeFilter);

		return Page(data,
			Strings.Session.Name(),
			false,
			new UiChoiceInput
			{
				Key = AiAgentWidgetTypes.SessionModeKey,
				Label = Strings.Config.SessionMode(),
				Binding = Bind.To(mode),
				Options = UiValue.Of<IReadOnlyList<UiOption>>([
					UiOption.Of(AiAgentWidgetTypes.SessionModeFilter, Strings.Config.SessionModeFilter()),
					UiOption.Of(AiAgentWidgetTypes.SessionModeChosen, Strings.Config.SessionModeChosen())
				])
			},
			new UiChoiceInput
			{
				Key = AiAgentWidgetTypes.SessionKey,
				Label = Strings.Config.Session(),
				Binding = Bind.To(new UiState<string>(settings.Session)),
				Options = UiValue.Of(WithSaved([settings.Session],
				[
					.. snapshot.Sessions.Select(entry => Named(entry.Ref,
						entry.Session.Title,
						entry.ProviderName))
				])),
				VisibleWhen = When(mode, AiAgentWidgetTypes.SessionModeChosen)
			},
			ProvidersInput(settings.Providers, snapshot, provider => provider.HasSessions) with
			{
				VisibleWhen = When(mode, AiAgentWidgetTypes.SessionModeFilter)
			},
			AgentsInput(settings.Agents, snapshot) with
			{
				VisibleWhen = When(mode, AiAgentWidgetTypes.SessionModeFilter)
			},
			MultiSelect(AiAgentWidgetTypes.KindsKey,
					Strings.Config.Kinds(),
					settings.Kinds,
					[.. _kinds.Select(kind => new UiOption { Value = kind, Label = AiAgentText.Kind(kind) })]) with
				{
					VisibleWhen = When(mode, AiAgentWidgetTypes.SessionModeFilter)
				},
			MultiSelect(AiAgentWidgetTypes.StatusesKey,
					Strings.Config.Statuses(),
					settings.Statuses,
					[
						.. Enum.GetValues<AiAgentSessionStatus>()
							.Where(status => status != AiAgentSessionStatus.Unknown)
							.Select(status => new UiOption
								{ Value = status.ToString(), Label = AiAgentText.Status(status) })
					]) with
				{
					VisibleWhen = When(mode, AiAgentWidgetTypes.SessionModeFilter)
				},
			new UiStringInput
			{
				Key = AiAgentWidgetTypes.ProjectKey,
				Label = Strings.Config.Project(),
				Description = Strings.Config.ProjectDescription(),
				Binding = Bind.To(new UiState<string>(settings.Project)),
				VisibleWhen = When(mode, AiAgentWidgetTypes.SessionModeFilter)
			},
			AllowAnswersInput(settings.AllowAnswers));
	}

	public static UiElement Usage(JsonElement data, AiAgentSnapshot snapshot)
	{
		var settings = AiAgentUsageSettings.Parse(data);

		return Page(data,
			Strings.Usage.Name(),
			true,
			MultiSelect(AiAgentWidgetTypes.AccountsKey,
				Strings.Config.Accounts(),
				settings.Accounts,
				[
					.. snapshot.Accounts.Select(entry => Named(entry.Ref,
						entry.Account.Name,
						entry.ProviderName))
				]),
			ValueInput(settings.ShowsRemaining));
	}

	public static UiElement UsageLimit(JsonElement data, AiAgentSnapshot snapshot)
	{
		var settings = AiAgentUsageLimitSettings.Parse(data);

		return Page(data,
			Strings.UsageLimit.Name(),
			true,
			new UiChoiceInput
			{
				Key = AiAgentWidgetTypes.LimitKey,
				Label = Strings.Config.Limit(),
				Binding = Bind.To(new UiState<string>(settings.Limit)),
				Options = UiValue.Of<IReadOnlyList<UiOption>>([
					new UiOption { Value = string.Empty, Label = Strings.Config.FirstLimit() },
					.. WithSaved([settings.Limit],
					[
						.. snapshot.Accounts.SelectMany(account => account.Limits.Select(limit
							=> Named(limit.Ref,
								limit.Limit.Name,
								AiAgentSnapshot.Join(account.Account.Name, snapshot.ScopeOf(limit)))))
					])
				])
			},
			new UiChoiceInput
			{
				Key = AiAgentWidgetTypes.StyleKey,
				Label = Strings.Config.Style(),
				Binding = Bind.To(new UiState<string>(settings.IsBar
					? AiAgentWidgetTypes.StyleBar
					: AiAgentWidgetTypes.StyleRing)),
				Options = UiValue.Of<IReadOnlyList<UiOption>>([
					UiOption.Of(AiAgentWidgetTypes.StyleRing, Strings.Config.StyleRing()),
					UiOption.Of(AiAgentWidgetTypes.StyleBar, Strings.Config.StyleBar())
				])
			},
			ValueInput(settings.ShowsRemaining));
	}

	private static UiWidgetConfiguration Page(
		JsonElement data,
		LocalizedText name,
		bool hasFlows,
		params IReadOnlyList<UiElement> inputs)
	{
		var page = new UiWidgetConfiguration
		{
			Key = "root",
			Properties = new UiWidgetProperties
			{
				Key = "properties",
				Children =
				[
					new UiHeading { Key = "ai-agent-heading", Text = name },
					.. inputs,
					new UiColorInput
					{
						Key = AiAgentWidgetTypes.AccentColorKey,
						Label = AppStrings.Widgets.History.AccentColor(),
						Binding = Bind.To(new UiState<string>(
							WidgetConfigJson.ReadString(data, AiAgentWidgetTypes.AccentColorKey) ?? string.Empty)),
						SupportsReset = true
					},
					UiWidgetAppearance.Section(data, Appearance)
				]
			}
		};

		return hasFlows
			? page with
			{
				Editor = WidgetConfigFragments.FlowsEditor(new UiState<JsonElement>(WidgetConfigJson.ReadFlows(data)))
			}
			: page;
	}

	private static UiMultiSelectInput ProvidersInput(
		IReadOnlyList<string> selected,
		AiAgentSnapshot snapshot,
		Func<AiAgentProviderEntry, bool> offers)
	{
		return MultiSelect(AiAgentWidgetTypes.ProvidersKey,
				Strings.Config.Providers(),
				selected,
				[
					.. snapshot.Providers.Where(offers)
						.Select(provider => new UiOption { Value = provider.IntegrationId, Label = provider.Name })
				]) with
			{
				Description = snapshot.Providers.Count == 0
					? Strings.Config.NoProvidersHint()
					: Strings.Config.LeaveEmpty()
			};
	}

	private static UiMultiSelectInput AgentsInput(IReadOnlyList<string> selected, AiAgentSnapshot snapshot)
	{
		return MultiSelect(AiAgentWidgetTypes.AgentsKey,
			Strings.Config.Agents(),
			selected,
			[
				.. snapshot.Sessions
					.Where(entry => entry.Session.AgentName is { Length: > 0 })
					.DistinctBy(entry => entry.Session.AgentName)
					.Select(entry
						=> new UiOption { Value = entry.Session.AgentName!, Label = entry.Session.AgentName! })
			]);
	}

	private static UiBooleanInput AllowAnswersInput(bool value)
	{
		return new UiBooleanInput
		{
			Key = AiAgentWidgetTypes.AllowAnswersKey,
			Label = Strings.Config.AllowAnswers(),
			Description = Strings.Config.AllowAnswersDescription(),
			Binding = Bind.To(new UiState<bool>(value))
		};
	}

	private static UiChoiceInput ValueInput(bool showsRemaining)
	{
		return new UiChoiceInput
		{
			Key = AiAgentWidgetTypes.ValueKey,
			Label = Strings.Config.Value(),
			Binding = Bind.To(new UiState<string>(showsRemaining
				? AiAgentWidgetTypes.ValueRemaining
				: AiAgentWidgetTypes.ValueUsed)),
			Options = UiValue.Of<IReadOnlyList<UiOption>>([
				UiOption.Of(AiAgentWidgetTypes.ValueUsed, Strings.Config.ValueUsed()),
				UiOption.Of(AiAgentWidgetTypes.ValueRemaining, Strings.Config.ValueRemaining())
			])
		};
	}

	private static UiMultiSelectInput MultiSelect(
		string key,
		LocalizedText label,
		IReadOnlyList<string> selected,
		IReadOnlyList<UiOption> options)
	{
		return new UiMultiSelectInput
		{
			Key = key,
			Label = label,
			Description = Strings.Config.LeaveEmpty(),
			Binding = Bind.To(new UiState<IReadOnlyList<string>>(selected)),
			Options = UiValue.Of(WithSaved(selected, options))
		};
	}

	// A saved choice stays selectable while its provider is away, or saving the page would silently drop it.
	private static IReadOnlyList<UiOption> WithSaved(IReadOnlyList<string> saved, IReadOnlyList<UiOption> options)
	{
		return
		[
			.. options,
			.. saved.Where(value => value.Length > 0 && options.All(option => option.Value != value))
				.Select(value => new UiOption { Value = value, Label = Strings.Config.Missing() })
		];
	}

	private static UiOption Named(string value, LocalizedText name, LocalizedText source)
	{
		return new UiOption
		{
			Value = value,
			Label = name.IsEmpty ? source
				: source.IsEmpty ? name
				: Strings.Config.Option(name, source)
		};
	}

	private static UiVisibleWhen When(UiState<string> mode, string value)
	{
		return new UiVisibleWhen
		{
			ParameterName = AiAgentWidgetTypes.SessionModeKey,
			Values = [value],
			SiblingValue = () => mode.Value
		};
	}
}
