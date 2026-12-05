using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Logging;
using MacroDeckHost.Integrations.GitHub.Auth;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Localization;
using Serilog;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Config;

namespace MacroDeckHost.Integrations.GitHub.Configuration;

public sealed class GitHubConfigFlow : IConfigFlow
{
	internal const string AccountStepId = "account";

	internal const string LinkStepId = "link";

	internal const string WatchStepId = "watch";

	internal const string TokensPageUrl = "https://github.com/settings/tokens";

	internal static readonly TimeSpan PollWindow = TimeSpan.FromSeconds(90);

	internal static readonly TimeSpan SlowDownStep = TimeSpan.FromSeconds(5);

	private static readonly ILogger _logger = IntegrationLog.For<GitHubConfigFlow>(GitHubIntegration.IntegrationId);

	private readonly Func<GitHubConnectionSettings, IGitHubClient> _clientFactory;
	private readonly Func<IGitHubDeviceFlowClient> _deviceFactory;
	private readonly Func<TimeSpan, CancellationToken, Task> _delay;

	private GitHubEndpoints _endpoints = GitHubEndpoints.GitHubCom;
	private string _clientId = GitHubDeviceFlowClient.BuiltInClientId;
	private string _scopes = string.Empty;
	private GitHubDeviceCode? _deviceCode;
	private TimeSpan _interval = TimeSpan.FromSeconds(5);
	private GitHubConnectionSettings? _connection;
	private GitHubViewer? _viewer;
	private GitHubTokenKind _tokenKind = GitHubTokenKind.OAuth;
	private string _method = GitHubConfigKeys.DeviceMethod;
	private bool _reconfiguring;

	public GitHubConfigFlow()
		: this(settings => new GitHubClient(settings.Endpoints, settings.Token),
			() => new GitHubDeviceFlowClient(),
			Task.Delay)
	{
	}

	internal GitHubConfigFlow(
		Func<GitHubConnectionSettings, IGitHubClient> clientFactory,
		Func<IGitHubDeviceFlowClient> deviceFactory,
		Func<TimeSpan, CancellationToken, Task> delay)
	{
		_clientFactory = clientFactory;
		_deviceFactory = deviceFactory;
		_delay = delay;
	}

	public Task<ConfigFlowResult> StartAsync(IConfigFlowContext context, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(context);

		IntegrationHttp.Use(context.Http);
		return Task.FromResult(ConfigFlowResult.Step(AccountStep(context)));
	}

	public async Task<ConfigFlowResult> SubmitAsync(
		string stepId,
		IReadOnlyDictionary<string, object?> input,
		IConfigFlowContext context,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(input);
		ArgumentNullException.ThrowIfNull(context);

		return stepId switch
		{
			AccountStepId => await SubmitAccountAsync(input, context, cancellationToken),
			LinkStepId when _deviceCode is not null => await PollAsync(cancellationToken),
			WatchStepId when _connection is not null => SubmitWatch(input, context),
			_ => ConfigFlowResult.Error(AccountStep(context), Strings.UnknownStep())
		};
	}

	internal static ConfigFlowStep AccountStep(IConfigFlowContext context)
	{
		return AccountStep((context as IConfigFlowEntryContext)?.EntryTitle is not null);
	}

	internal static ConfigFlowStep AccountStep(bool reconfiguring)
	{
		var fields = new List<ActionParameter>();
		if (!reconfiguring)
		{
			fields.Add(ActionParameter.Text(GitHubConfigKeys.Name,
				AppStrings.Integrations.Detail.ConfigurationNameLabel(),
				placeholder: Strings.NamePlaceholder(),
				required: true));
		}

		var methods = new List<ActionParameterOption>();
		if (reconfiguring)
		{
			methods.Add(new ActionParameterOption
			{
				Value = GitHubConfigKeys.KeepMethod,
				Label = Strings.MethodKeep()
			});
		}

		methods.Add(new ActionParameterOption
		{
			Value = GitHubConfigKeys.DeviceMethod,
			Label = Strings.MethodDevice()
		});
		methods.Add(new ActionParameterOption
		{
			Value = GitHubConfigKeys.TokenMethod,
			Label = Strings.MethodToken()
		});

		fields.AddRange([
			ActionParameter.Choice(GitHubConfigKeys.Method,
				methods,
				Strings.MethodLabel(),
				Strings.MethodDescription(),
				reconfiguring ? GitHubConfigKeys.KeepMethod : GitHubConfigKeys.DeviceMethod,
				true),
			ActionParameter.Secret(GitHubConfigKeys.Token, Strings.TokenLabel(), Strings.TokenDescription())
				.OnlyWhen(GitHubConfigKeys.Method, GitHubConfigKeys.TokenMethod),
			ActionParameter.Toggle(GitHubConfigKeys.PrivateRepositories,
					Strings.PrivateRepositoriesLabel(),
					Strings.PrivateRepositoriesDescription())
				.OnlyWhen(GitHubConfigKeys.Method, GitHubConfigKeys.DeviceMethod),
			ActionParameter.Toggle(GitHubConfigKeys.WriteActions,
					Strings.WriteActionsLabel(),
					Strings.WriteActionsDescription())
				.OnlyWhen(GitHubConfigKeys.Method, GitHubConfigKeys.DeviceMethod),
			ActionParameter.Toggle(GitHubConfigKeys.SecurityAlerts,
					Strings.SecurityAlertsLabel(),
					Strings.SecurityAlertsDescription())
				.OnlyWhen(GitHubConfigKeys.Method, GitHubConfigKeys.DeviceMethod),
			ActionParameter.Toggle(GitHubConfigKeys.Projects, Strings.ProjectsLabel(), Strings.ProjectsDescription())
				.OnlyWhen(GitHubConfigKeys.Method, GitHubConfigKeys.DeviceMethod)
		]);

		return new ConfigFlowStep
		{
			StepId = AccountStepId,
			Title = Strings.AccountTitle(),
			Description = Strings.AccountDescription(),
			Links = [new ConfigFlowLink { Label = Strings.TokenLinkLabel(), Url = TokensPageUrl }],
			Fields = fields,
			AdvancedFields =
			[
				ActionParameter.Text(GitHubConfigKeys.EnterpriseUrl,
					Strings.EnterpriseUrlLabel(),
					Strings.EnterpriseUrlDescription(),
					GitHubEndpoints.ExampleEnterpriseUrl),
				ActionParameter.Text(GitHubConfigKeys.ClientId, Strings.ClientIdLabel(), Strings.ClientIdDescription())
			]
		};
	}

	internal static ConfigFlowStep WatchStep()
	{
		return new ConfigFlowStep
		{
			StepId = WatchStepId,
			Title = Strings.WatchTitle(),
			Description = Strings.WatchDescription(),
			Fields =
			[
				ActionParameter.Array(GitHubConfigKeys.Repositories,
					ActionParameter.Text("repository", Strings.RepositoryItemLabel(), placeholder: "owner/name"),
					Strings.RepositoriesLabel(),
					Strings.RepositoriesDescription()),
				ActionParameter.Array(GitHubConfigKeys.Workflows,
					ActionParameter.Object("workflow",
						[
							ActionParameter.Text(GitHubConfigKeys.WorkflowRepository,
								Strings.WorkflowRepositoryLabel(),
								placeholder: "owner/name"),
							ActionParameter.Text(GitHubConfigKeys.WorkflowFile,
								Strings.WorkflowFileLabel(),
								Strings.WorkflowFileDescription(),
								"ci.yml")
						],
						Strings.WorkflowItemLabel()),
					Strings.WorkflowsLabel(),
					Strings.WorkflowsDescription())
			],
			AdvancedFields =
			[
				ActionParameter.Choice(GitHubConfigKeys.RefreshMultiplier,
					[
						new ActionParameterOption { Value = "1", Label = Strings.RefreshNormal() },
						new ActionParameterOption { Value = "2", Label = Strings.RefreshHalf() },
						new ActionParameterOption { Value = "4", Label = Strings.RefreshQuarter() }
					],
					Strings.RefreshLabel(),
					Strings.RefreshDescription(),
					"1")
			]
		};
	}

	private async Task<ConfigFlowResult> SubmitAccountAsync(
		IReadOnlyDictionary<string, object?> input,
		IConfigFlowContext context,
		CancellationToken cancellationToken)
	{
		_reconfiguring = (context as IConfigFlowEntryContext)?.EntryTitle is not null;
		var fieldErrors = new Dictionary<string, LocalizedText>(StringComparer.Ordinal);
		if (!_reconfiguring && string.IsNullOrWhiteSpace(EntryName(input, context)))
		{
			fieldErrors[GitHubConfigKeys.Name] = Strings.EnterName();
		}

		var method = GitHubAccountSettings.Text(input.GetValueOrDefault(GitHubConfigKeys.Method))?.Trim() switch
		{
			GitHubConfigKeys.TokenMethod => GitHubConfigKeys.TokenMethod,
			GitHubConfigKeys.KeepMethod => GitHubConfigKeys.KeepMethod,
			_ => GitHubConfigKeys.DeviceMethod
		};

		var enterprise = GitHubAccountSettings.Text(input.GetValueOrDefault(GitHubConfigKeys.EnterpriseUrl));
		switch (GitHubEndpoints.TryParseEnterprise(enterprise, out var origin))
		{
			case GitHubEnterpriseUrlError.Invalid:
				fieldErrors[GitHubConfigKeys.EnterpriseUrl] = Strings.EnterpriseUrlInvalid();
				break;
			case GitHubEnterpriseUrlError.NotHttps:
				fieldErrors[GitHubConfigKeys.EnterpriseUrl] = Strings.EnterpriseUrlNotHttps();
				break;
		}

		var endpoints = origin is null ? GitHubEndpoints.GitHubCom : GitHubEndpoints.ForEnterprise(origin);
		var clientId = GitHubAccountSettings.Text(input.GetValueOrDefault(GitHubConfigKeys.ClientId))?.Trim()
			?? string.Empty;

		// The built-in OAuth app is registered on github.com only; a GitHub Enterprise Server needs its own.
		if (endpoints.IsEnterprise && method == GitHubConfigKeys.DeviceMethod && clientId.Length == 0)
		{
			fieldErrors[GitHubConfigKeys.ClientId] = Strings.ClientIdRequiredForEnterprise();
		}

		var token = GitHubAccountSettings.Text(input.GetValueOrDefault(GitHubConfigKeys.Token))?.Trim()
			?? string.Empty;
		if (method != GitHubConfigKeys.DeviceMethod && token.Length == 0)
		{
			fieldErrors[GitHubConfigKeys.Token] = method == GitHubConfigKeys.KeepMethod
				? Strings.NoStoredToken()
				: Strings.EnterToken();
		}

		if (fieldErrors.Count > 0)
		{
			return ConfigFlowResult.Error(AccountStep(context), default, fieldErrors);
		}

		_method = method;
		_tokenKind = method switch
		{
			GitHubConfigKeys.DeviceMethod => GitHubTokenKind.OAuth,
			GitHubConfigKeys.KeepMethod
				when GitHubAccountSettings.Text(input.GetValueOrDefault(GitHubConfigKeys.TokenKind)) is { } stored
				=> GitHubTokenKinds.Parse(stored),
			_ => GitHubTokenKinds.Detect(token)
		};
		_endpoints = endpoints;
		_clientId = clientId.Length > 0 ? clientId : GitHubDeviceFlowClient.BuiltInClientId;
		_scopes = GitHubScopes.Join(GitHubScopes.For(new GitHubScopeOptions(
			GitHubAccountSettings.ParseBool(input.GetValueOrDefault(GitHubConfigKeys.PrivateRepositories)),
			GitHubAccountSettings.ParseBool(input.GetValueOrDefault(GitHubConfigKeys.WriteActions)),
			GitHubAccountSettings.ParseBool(input.GetValueOrDefault(GitHubConfigKeys.SecurityAlerts)),
			GitHubAccountSettings.ParseBool(input.GetValueOrDefault(GitHubConfigKeys.Projects)))));

		if (method == GitHubConfigKeys.DeviceMethod)
		{
			return await RequestDeviceCodeAsync(false, cancellationToken);
		}

		return await VerifyAsync(token, null, AccountStep(_reconfiguring), cancellationToken);
	}

	private async Task<ConfigFlowResult> RequestDeviceCodeAsync(
		bool expired,
		CancellationToken cancellationToken)
	{
		try
		{
			_deviceCode = await _deviceFactory().RequestCodeAsync(_endpoints, _clientId, _scopes, cancellationToken);
			_interval = _deviceCode.Interval;
			return ConfigFlowResult.Step(LinkStep(_deviceCode, expired));
		}
		catch (GitHubException exception)
		{
			_logger.Warning(exception, "Could not start the GitHub device login");
			_deviceCode = null;
			return ConfigFlowResult.Error(AccountStep(_reconfiguring),
				exception.Kind == GitHubFailureKind.Invalid
					? Strings.DeviceFlowRejected()
					: GitHubText.Failure(exception.Kind));
		}
	}

	private async Task<ConfigFlowResult> PollAsync(CancellationToken cancellationToken)
	{
		var deviceCode = _deviceCode!;
		var client = _deviceFactory();
		var waited = TimeSpan.Zero;

		while (true)
		{
			GitHubDevicePoll poll;
			try
			{
				poll = await client.PollAsync(_endpoints, _clientId, deviceCode.DeviceCode, cancellationToken);
			}
			catch (GitHubException exception)
			{
				_logger.Warning(exception, "Polling the GitHub device login failed");
				return ConfigFlowResult.Error(LinkStep(deviceCode), GitHubText.Failure(exception.Kind));
			}

			switch (poll.Status)
			{
				case GitHubDevicePollStatus.Success when poll.AccessToken is { } token:
					var granted = poll.Scopes is null ? null : GitHubGrantedScopes.Of(poll.Scopes.Split(','));
					return await VerifyAsync(token, granted, LinkStep(deviceCode), cancellationToken);
				case GitHubDevicePollStatus.Denied:
					_deviceCode = null;
					return ConfigFlowResult.Error(RetryStep(), Strings.RequestDeclined());
				case GitHubDevicePollStatus.Expired:
					return await RequestDeviceCodeAsync(true, cancellationToken);
				case GitHubDevicePollStatus.Rejected:
					_logger.Warning("GitHub rejected the device login: {Error}", poll.Error);
					_deviceCode = null;
					return ConfigFlowResult.Error(RetryStep(), Strings.DeviceFlowRejected());
				case GitHubDevicePollStatus.SlowDown:
					_interval = poll.Interval is { } interval && interval > _interval
						? interval
						: _interval + SlowDownStep;
					break;
			}

			if (waited + _interval > PollWindow)
			{
				return ConfigFlowResult.Step(WaitingStep(deviceCode));
			}

			await _delay(_interval, cancellationToken);
			waited += _interval;
		}
	}

	private async Task<ConfigFlowResult> VerifyAsync(
		string token,
		GitHubGrantedScopes? granted,
		ConfigFlowStep retry,
		CancellationToken cancellationToken)
	{
		var settings = new GitHubConnectionSettings(_endpoints, token);
		try
		{
			var viewer = (await _clientFactory(settings).GetViewerAsync(cancellationToken)).Data;
			_viewer = viewer.Scopes.Known || granted is null ? viewer : viewer with { Scopes = granted };
		}
		catch (GitHubException exception)
		{
			_logger.Warning(exception, "Validating the GitHub token against {Api} failed", _endpoints.Api);
			if (exception.Kind is not (GitHubFailureKind.Unauthorized or GitHubFailureKind.MissingPermission))
			{
				return ConfigFlowResult.Error(retry, GitHubText.Failure(exception.Kind));
			}

			if (retry.StepId != AccountStepId || _method != GitHubConfigKeys.TokenMethod)
			{
				return ConfigFlowResult.Error(retry, Strings.TokenRejected());
			}

			return ConfigFlowResult.Error(retry,
				default,
				new Dictionary<string, LocalizedText>(StringComparer.Ordinal)
				{
					[GitHubConfigKeys.Token] = Strings.TokenRejected()
				});
		}

		_connection = settings;
		return ConfigFlowResult.Step(WatchStep());
	}

	private ConfigFlowResult SubmitWatch(IReadOnlyDictionary<string, object?> input, IConfigFlowContext context)
	{
		var fieldErrors = new Dictionary<string, LocalizedText>(StringComparer.Ordinal);
		var repositories = GitHubAccountSettings.ParseRepositories(
			GitHubAccountSettings.Text(input.GetValueOrDefault(GitHubConfigKeys.Repositories)),
			out var invalidRepository);
		if (repositories is null || invalidRepository is not null)
		{
			fieldErrors[GitHubConfigKeys.Repositories] = Strings.RepositoryInvalid(invalidRepository ?? string.Empty);
		}

		var workflows = GitHubAccountSettings.ParseWorkflows(
			GitHubAccountSettings.Text(input.GetValueOrDefault(GitHubConfigKeys.Workflows)),
			out var invalidWorkflow);
		if (workflows is null || invalidWorkflow is not null)
		{
			fieldErrors[GitHubConfigKeys.Workflows] = Strings.WorkflowInvalid(invalidWorkflow ?? string.Empty);
		}

		if (fieldErrors.Count > 0 || repositories is null || workflows is null)
		{
			return ConfigFlowResult.Error(WatchStep(), default, fieldErrors);
		}

		var multiplier = GitHubAccountSettings.ParseMultiplier(
			GitHubAccountSettings.Text(input.GetValueOrDefault(GitHubConfigKeys.RefreshMultiplier)));
		var connection = _connection!;
		var viewer = _viewer!;

		return ConfigFlowResult.Complete(EntryName(input, context),
			new Dictionary<string, ConfigFlowValue>(StringComparer.Ordinal)
			{
				[GitHubConfigKeys.Method] = ConfigFlowValue.Plain(_method),
				[GitHubConfigKeys.Token] = ConfigFlowValue.Secret(connection.Token),
				[GitHubConfigKeys.EnterpriseUrl]
					= ConfigFlowValue.Plain(connection.Endpoints.EnterpriseOrigin ?? string.Empty),
				[GitHubConfigKeys.ClientId] = ConfigFlowValue.Plain(
					string.Equals(_clientId, GitHubDeviceFlowClient.BuiltInClientId, StringComparison.Ordinal)
						? string.Empty
						: _clientId),
				[GitHubConfigKeys.Login] = ConfigFlowValue.Plain(viewer.Login),
				[GitHubConfigKeys.Scopes] = ConfigFlowValue.Plain(viewer.Scopes.Serialize()),
				[GitHubConfigKeys.TokenKind] = ConfigFlowValue.Plain(GitHubTokenKinds.Serialize(_tokenKind)),
				[GitHubConfigKeys.Repositories]
					= ConfigFlowValue.Plain(GitHubAccountSettings.SerializeRepositories(repositories)),
				[GitHubConfigKeys.Workflows]
					= ConfigFlowValue.Plain(GitHubAccountSettings.SerializeWorkflows(workflows)),
				[GitHubConfigKeys.RefreshMultiplier]
					= ConfigFlowValue.Plain(multiplier.ToString(CultureInfo.InvariantCulture))
			});
	}

	private static ConfigFlowStep LinkStep(GitHubDeviceCode deviceCode, bool expired = false)
	{
		var minutes = Math.Max(1, (int)Math.Round(deviceCode.ExpiresIn.TotalMinutes));
		return new ConfigFlowStep
		{
			StepId = LinkStepId,
			Title = Strings.LinkTitle(),
			Description = expired ? Strings.LinkDescriptionExpired(minutes) : Strings.LinkDescription(minutes),
			Instructions = Instructions(deviceCode),
			Links = [new ConfigFlowLink { Label = Strings.OpenGitHubLinkLabel(), Url = deviceCode.VerificationUri }],
			Fields = []
		};
	}

	private static ConfigFlowStep WaitingStep(GitHubDeviceCode deviceCode)
	{
		return new ConfigFlowStep
		{
			StepId = LinkStepId,
			Title = Strings.WaitingTitle(),
			Description = Strings.WaitingDescription(),
			Instructions = Instructions(deviceCode),
			Links = [new ConfigFlowLink { Label = Strings.OpenGitHubLinkLabel(), Url = deviceCode.VerificationUri }],
			Fields = []
		};
	}

	private ConfigFlowStep RetryStep()
	{
		return AccountStep(_reconfiguring);
	}

	private static IReadOnlyList<ConfigFlowInstruction> Instructions(GitHubDeviceCode deviceCode)
	{
		return
		[
			new ConfigFlowInstruction { Text = Strings.OpenGitHubInstruction() },
			new ConfigFlowInstruction
			{
				Text = Strings.EnterCodeInstruction(),
				Values = [new ConfigFlowCopyValue { Label = Strings.DeviceCodeLabel(), Value = deviceCode.UserCode }]
			},
			new ConfigFlowInstruction { Text = Strings.ApproveInstruction() },
			new ConfigFlowInstruction { Text = Strings.ContinueInstruction() }
		];
	}

	private static string EntryName(IReadOnlyDictionary<string, object?> input, IConfigFlowContext context)
	{
		return (context as IConfigFlowEntryContext)?.EntryTitle
			?? (GitHubAccountSettings.Text(input.GetValueOrDefault(GitHubConfigKeys.Name)) ?? string.Empty).Trim();
	}
}
