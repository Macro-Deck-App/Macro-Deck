using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Logging;
using MacroDeckHost.Integrations.Jira.Protocol;
using MacroDeckHost.Integrations.Jira.State;
using MacroDeckHost.Localization;
using Serilog;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Config;

namespace MacroDeckHost.Integrations.Jira.Configuration;

public sealed class JiraConfigFlow : IConfigFlow
{
	internal const string ConnectionStepId = "connection";

	internal const string WatchStepId = "watch";

	internal const string TokenPageUrl = "https://id.atlassian.com/manage-profile/security/api-tokens";

	private static readonly ILogger _logger = IntegrationLog.For<JiraConfigFlow>(JiraIntegration.IntegrationId);

	private readonly Func<JiraConnectionSettings, IJiraClient> _clientFactory;

	private JiraConnectionSettings? _settings;
	private IReadOnlyList<JiraBoard>? _boards;
	private IReadOnlyList<JiraBoardDefinition> _storedBoards = [];
	private IReadOnlyDictionary<long, string> _storedNames = new Dictionary<long, string>();

	public JiraConfigFlow()
		: this(settings => new JiraClient(settings))
	{
	}

	internal JiraConfigFlow(Func<JiraConnectionSettings, IJiraClient> clientFactory)
	{
		_clientFactory = clientFactory;
	}

	public Task<ConfigFlowResult> StartAsync(IConfigFlowContext context, CancellationToken cancellationToken)
	{
		IntegrationHttp.Use(context.Http);
		return Task.FromResult(ConfigFlowResult.Step(ConnectionStep(context)));
	}

	public async Task<ConfigFlowResult> SubmitAsync(
		string stepId,
		IReadOnlyDictionary<string, object?> input,
		IConfigFlowContext context,
		CancellationToken cancellationToken)
	{
		return stepId switch
		{
			ConnectionStepId => await SubmitConnectionAsync(input, context, cancellationToken),
			WatchStepId => await SubmitWatchAsync(input, context, cancellationToken),
			_ => ConfigFlowResult.Error(ConnectionStep(context), Strings.UnknownStep())
		};
	}

	private async Task<ConfigFlowResult> SubmitConnectionAsync(
		IReadOnlyDictionary<string, object?> input,
		IConfigFlowContext context,
		CancellationToken cancellationToken)
	{
		var name = EntryName(input, context);
		var site = JiraSite.TryBuild(input.GetValueOrDefault(JiraConfigKeys.Site) as string);
		var email = (input.GetValueOrDefault(JiraConfigKeys.Email) as string ?? string.Empty).Trim();
		var token = (input.GetValueOrDefault(JiraConfigKeys.ApiToken) as string ?? string.Empty).Trim();

		var fieldErrors = new Dictionary<string, LocalizedText>(StringComparer.Ordinal);
		if (string.IsNullOrWhiteSpace(name))
		{
			fieldErrors[JiraConfigKeys.Name] = Strings.EnterName();
		}

		if (site is null)
		{
			fieldErrors[JiraConfigKeys.Site] = Strings.EnterSite(JiraSite.ExampleUrl);
		}

		if (!IsEmail(email))
		{
			fieldErrors[JiraConfigKeys.Email] = Strings.EnterEmail();
		}

		if (token.Length == 0)
		{
			fieldErrors[JiraConfigKeys.ApiToken] = Strings.EnterApiToken();
		}

		if (fieldErrors.Count > 0 || site is null)
		{
			return ConfigFlowResult.Error(ConnectionStep(context), fieldErrors: fieldErrors);
		}

		var settings = new JiraConnectionSettings(site, email, token);
		var client = _clientFactory(settings);

		try
		{
			await client.GetMyselfAsync(cancellationToken);
		}
		catch (JiraException exception)
		{
			_logger.Warning(exception, "Jira connection test failed for {Site}", site);

			if (exception.Failure == JiraFailure.Unauthorized)
			{
				return ConfigFlowResult.Error(ConnectionStep(context),
					fieldErrors: new Dictionary<string, LocalizedText>(StringComparer.Ordinal)
					{
						[JiraConfigKeys.ApiToken] = Strings.AuthenticationFailed()
					});
			}

			return ConfigFlowResult.Error(ConnectionStep(context),
				JiraText.Failure(exception.Failure, exception.Detail));
		}

		_settings = settings;
		var storedNames = JiraWatchSettings.Text(input.GetValueOrDefault(JiraConfigKeys.BoardNames));
		_storedNames = JiraWatchSettings.ParseBoardNames(storedNames);
		_storedBoards = JiraWatchSettings.Read(null,
				null,
				JiraWatchSettings.Text(input.GetValueOrDefault(JiraConfigKeys.Board)),
				storedNames,
				null)
			.Boards;
		var storedQueries = JiraWatchSettings.Text(input.GetValueOrDefault(JiraConfigKeys.Queries));
		var storedIssues = JiraWatchSettings.ParseList(
				JiraWatchSettings.Text(input.GetValueOrDefault(JiraConfigKeys.Issues)))
			?? [];
		_boards = await ScrumBoardsAsync(client, cancellationToken);
		return ConfigFlowResult.Step(WatchStep(_boards,
			SelectedIds(_storedBoards),
			QueryDefaults(JiraWatchSettings.ParseQueries(storedQueries), storedQueries),
			storedIssues));
	}

	private async Task<ConfigFlowResult> SubmitWatchAsync(
		IReadOnlyDictionary<string, object?> input,
		IConfigFlowContext context,
		CancellationToken cancellationToken)
	{
		if (_settings is null)
		{
			return ConfigFlowResult.Error(ConnectionStep(context), Strings.UnknownStep());
		}

		var client = _clientFactory(_settings);
		var fieldErrors = new Dictionary<string, LocalizedText>(StringComparer.Ordinal);

		var rawQueries = JiraWatchSettings.Text(input.GetValueOrDefault(JiraConfigKeys.Queries));
		var queries = JiraWatchSettings.ParseQueries(rawQueries);
		if (queries is null)
		{
			fieldErrors[JiraConfigKeys.Queries] = Strings.QueriesInvalid();
		}
		else if (queries.FirstOrDefault(query => query.Name.Length == 0) is not null)
		{
			fieldErrors[JiraConfigKeys.Queries] = Strings.QueryNameMissing();
		}
		else if (queries.FirstOrDefault(query => query.Jql.Length == 0) is { } empty)
		{
			fieldErrors[JiraConfigKeys.Queries] = Strings.QueryJqlMissing(empty.Name);
		}

		var issues
			= JiraWatchSettings.ParseList(JiraWatchSettings.Text(input.GetValueOrDefault(JiraConfigKeys.Issues)));
		if (issues?.FirstOrDefault(key => JiraWatchSettings.NormalizeIssueKey(key) is null) is { } invalid)
		{
			fieldErrors[JiraConfigKeys.Issues] = Strings.IssueKeyInvalid(invalid);
		}

		var boards = SelectedBoards(JiraWatchSettings.Text(input.GetValueOrDefault(JiraConfigKeys.Board)),
			out var unknownBoard);
		if (unknownBoard is not null)
		{
			fieldErrors[JiraConfigKeys.Board] = Strings.BoardNotListed(unknownBoard);
		}

		var interval = JiraWatchSettings.Text(input.GetValueOrDefault(JiraConfigKeys.RefreshInterval));
		if (!string.IsNullOrWhiteSpace(interval)
			&& (!double.TryParse(interval, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
				|| seconds < JiraWatchSettings.MinimumRefreshInterval.TotalSeconds))
		{
			fieldErrors[JiraConfigKeys.RefreshInterval] = Strings.RefreshIntervalTooShort(
				JiraWatchSettings.MinimumRefreshInterval.TotalSeconds.ToString(CultureInfo.InvariantCulture));
		}

		if (fieldErrors.Count > 0 || queries is null)
		{
			return ConfigFlowResult.Error(
				WatchStep(_boards, SelectedIds(boards), QueryDefaults(queries, rawQueries), issues ?? []),
				fieldErrors: fieldErrors);
		}

		foreach (var query in queries)
		{
			try
			{
				await client.CountAsync(query.Jql, cancellationToken);
			}
			catch (JiraException exception) when (exception.Failure == JiraFailure.Rejected)
			{
				return ConfigFlowResult.Error(
					WatchStep(_boards, SelectedIds(boards), QueryDefaults(queries, rawQueries), issues ?? []),
					fieldErrors: new Dictionary<string, LocalizedText>(StringComparer.Ordinal)
					{
						[JiraConfigKeys.Queries] = string.IsNullOrWhiteSpace(exception.Detail)
							? Strings.QueryRejectedPlain(query.Name)
							: Strings.QueryRejected(query.Name, exception.Detail)
					});
			}
			catch (JiraException exception)
			{
				_logger.Warning(exception, "Validating the Jira query {Query} failed", query.Name);
				return ConfigFlowResult.Error(
					WatchStep(_boards, SelectedIds(boards), QueryDefaults(queries, rawQueries), issues ?? []),
					JiraText.Failure(exception.Failure, exception.Detail));
			}
		}

		return ConfigFlowResult.Complete(EntryName(input, context),
			new Dictionary<string, ConfigFlowValue>(StringComparer.Ordinal)
			{
				[JiraConfigKeys.Site] = ConfigFlowValue.Plain(JiraSite.Origin(_settings.Site)),
				[JiraConfigKeys.Email] = ConfigFlowValue.Plain(_settings.Email),
				[JiraConfigKeys.Board] = ConfigFlowValue.Plain(JiraWatchSettings.SerializeBoards(boards)),
				[JiraConfigKeys.BoardNames] = ConfigFlowValue.Plain(JiraWatchSettings.SerializeBoardNames(boards))
			});
	}

	private static object? QueryDefaults(IReadOnlyList<JiraQueryDefinition>? queries, string? raw)
	{
		if (queries is null)
		{
			return raw;
		}

		var map = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var query in queries)
		{
			map[query.Name] = query.Jql;
		}

		return map;
	}

	private IReadOnlyList<JiraBoardDefinition> SelectedBoards(string? raw, out string? unknown)
	{
		unknown = null;
		if (_boards is null)
		{
			// Without a board listing the field is not shown, so the boards set up before stay as they are.
			return _storedBoards;
		}

		var selected = new HashSet<long>();
		foreach (var value in JiraWatchSettings.ParseList(raw) ?? [])
		{
			if (JiraWatchSettings.ParseBoard(value) is { } id && _boards.Any(board => board.Id == id))
			{
				selected.Add(id);
			}
			else if (!string.Equals(value, JiraConfigKeys.NoBoard, StringComparison.Ordinal))
			{
				unknown ??= value;
			}
		}

		// A board keeps the name it was set up with, so a rename in Jira does not rename its variables.
		return
		[
			.. _boards.Where(board => selected.Contains(board.Id))
				.Select(board
					=> new JiraBoardDefinition(board.Id, _storedNames.GetValueOrDefault(board.Id) ?? board.Name))
		];
	}

	private static IReadOnlyList<long> SelectedIds(IReadOnlyList<JiraBoardDefinition> boards)
	{
		return [.. boards.Select(board => board.Id)];
	}

	internal static async Task<IReadOnlyList<JiraBoard>?> ScrumBoardsAsync(
		IJiraClient client,
		CancellationToken cancellationToken)
	{
		try
		{
			return await client.GetBoardsAsync("scrum", cancellationToken);
		}
		catch (JiraException exception)
		{
			// A site without Jira Software has no Agile API at all; that only means there are no boards to offer.
			if (exception.Failure != JiraFailure.NotFound)
			{
				_logger.Warning(exception, "Listing the Jira boards failed");
			}

			return null;
		}
	}

	private static string EntryName(IReadOnlyDictionary<string, object?> input, IConfigFlowContext context)
	{
		return (context as IConfigFlowEntryContext)?.EntryTitle
			?? (input.GetValueOrDefault(JiraConfigKeys.Name) as string ?? string.Empty).Trim();
	}

	private static bool IsEmail(string email)
	{
		var at = email.IndexOf('@', StringComparison.Ordinal);
		return at > 0 && at < email.Length - 1 && !email.Any(char.IsWhiteSpace);
	}

	private static ConfigFlowStep ConnectionStep(IConfigFlowContext context)
	{
		var fields = new List<ActionParameter>();
		if ((context as IConfigFlowEntryContext)?.EntryTitle is null)
		{
			fields.Add(ActionParameter.Text(JiraConfigKeys.Name,
				AppStrings.Integrations.Detail.ConfigurationNameLabel(),
				placeholder: Strings.NamePlaceholder(),
				required: true));
		}

		fields.AddRange([
			ActionParameter.Text(JiraConfigKeys.Site,
				Strings.SiteLabel(),
				Strings.SiteDescription(),
				JiraSite.ExampleUrl,
				required: true),
			ActionParameter.Text(JiraConfigKeys.Email,
				Strings.EmailLabel(),
				Strings.EmailDescription(),
				Strings.EmailPlaceholder(),
				required: true),
			ActionParameter.Secret(JiraConfigKeys.ApiToken,
				Strings.ApiTokenLabel(),
				Strings.ApiTokenDescription(),
				true)
		]);

		return new ConfigFlowStep
		{
			StepId = ConnectionStepId,
			Title = Strings.ConnectionTitle(),
			Description = Strings.ConnectionDescription(),
			Links = [new ConfigFlowLink { Label = Strings.TokenLinkLabel(), Url = TokenPageUrl }],
			Fields = fields
		};
	}

	internal static ConfigFlowStep WatchStep(
		IReadOnlyList<JiraBoard>? boards,
		IReadOnlyList<long> selected,
		object? queries,
		IReadOnlyList<string> issues)
	{
		var fields = new List<ActionParameter>
		{
			new()
			{
				Name = JiraConfigKeys.Queries,
				Type = ActionParameterType.KeyValue,
				Label = Strings.QueriesLabel(),
				Description = Strings.QueriesDescription(),
				DefaultValue = queries
			},
			new()
			{
				Name = JiraConfigKeys.Issues,
				Type = ActionParameterType.Array,
				ItemTemplate = ActionParameter.Text("issue",
					Strings.IssueItemLabel(),
					placeholder: JiraWatchSettings.ExampleIssueKey),
				Label = Strings.IssuesLabel(),
				Description = Strings.IssuesDescription(),
				DefaultValue = issues.ToArray()
			}
		};

		if (boards is not null)
		{
			fields.Add(new ActionParameter
			{
				Name = JiraConfigKeys.Board,
				Type = ActionParameterType.MultiSelect,
				Options =
				[
					.. boards.Select(board => new ActionParameterOption
					{
						Value = JiraWatchSettings.BoardValue(board.Id),
						Label = board.Name
					})
				],
				Label = Strings.BoardLabel(),
				Description = Strings.BoardDescription(),
				DefaultValue = boards.Where(board => selected.Contains(board.Id))
					.Select(board => JiraWatchSettings.BoardValue(board.Id))
					.ToArray()
			});
		}

		return new ConfigFlowStep
		{
			StepId = WatchStepId,
			Title = Strings.WatchTitle(),
			Description = Strings.WatchDescription(),
			Fields = fields,
			AdvancedFields =
			[
				ActionParameter.Number(JiraConfigKeys.RefreshInterval,
					Strings.RefreshIntervalLabel(),
					Strings.RefreshIntervalDescription(),
					JiraWatchSettings.MinimumRefreshInterval.TotalSeconds,
					step: 1,
					defaultValue: JiraWatchSettings.DefaultRefreshInterval.TotalSeconds)
			]
		};
	}
}
