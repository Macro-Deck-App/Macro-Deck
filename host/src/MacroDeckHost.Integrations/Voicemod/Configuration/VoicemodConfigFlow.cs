using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Logging;
using MacroDeckHost.Integrations.Voicemod.Protocol;
using Serilog;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.Voicemod.Config;

namespace MacroDeckHost.Integrations.Voicemod.Configuration;

public sealed class VoicemodConfigFlow : IConfigFlow
{
	internal const string ApiKeyStepId = "api-key";

	internal const string DeveloperPortalUrl = "https://www.voicemod.net/developers/";

	private static readonly ILogger _logger =
		IntegrationLog.For<VoicemodConfigFlow>(VoicemodIntegration.IntegrationId);

	private static readonly TimeSpan _connectTimeout = TimeSpan.FromSeconds(10);

	private readonly Func<IVoicemodClient> _clientFactory;

	public VoicemodConfigFlow()
		: this(() => new VoicemodClient())
	{
	}

	internal VoicemodConfigFlow(Func<IVoicemodClient> clientFactory)
	{
		_clientFactory = clientFactory;
	}

	public Task<ConfigFlowResult> StartAsync(IConfigFlowContext context, CancellationToken cancellationToken)
	{
		IntegrationHttp.Use(context.Http);
		return Task.FromResult(ConfigFlowResult.Step(ApiKeyStep()));
	}

	public async Task<ConfigFlowResult> SubmitAsync(
		string stepId,
		IReadOnlyDictionary<string, object?> input,
		IConfigFlowContext context,
		CancellationToken cancellationToken)
	{
		if (stepId != ApiKeyStepId)
		{
			return ConfigFlowResult.Error(ApiKeyStep(), Strings.UnknownStep());
		}

		var clientKey = (input.GetValueOrDefault(VoicemodConfigKeys.ClientKey) as string ?? string.Empty).Trim();
		if (clientKey.Length == 0)
		{
			return ConfigFlowResult.Error(ApiKeyStep(),
				fieldErrors: new Dictionary<string, LocalizedText>(StringComparer.Ordinal)
				{
					[VoicemodConfigKeys.ClientKey] = Strings.EnterApiKeyError()
				});
		}

		var failure = await TestKeyAsync(clientKey, cancellationToken);
		if (failure is { } result)
		{
			return result;
		}

		return ConfigFlowResult.Complete("Voicemod",
			new Dictionary<string, ConfigFlowValue>(StringComparer.Ordinal)
			{
				[VoicemodConfigKeys.ClientKey] = ConfigFlowValue.Secret(clientKey)
			});
	}

	private static ConfigFlowStep ApiKeyStep()
	{
		return new ConfigFlowStep
		{
			StepId = ApiKeyStepId,
			Title = Strings.Title(),
			Description = Strings.Description(),
			Instructions =
			[
				new ConfigFlowInstruction { Text = Strings.GetApiKeyInstruction() },
				new ConfigFlowInstruction { Text = Strings.KeepVoicemodRunningInstruction() }
			],
			Links =
			[
				new ConfigFlowLink { Label = Strings.DeveloperPortalLinkLabel(), Url = DeveloperPortalUrl }
			],
			Fields =
			[
				ActionParameter.Secret(VoicemodConfigKeys.ClientKey,
					Strings.ApiKeyLabel(),
					Strings.ApiKeyDescription(),
					true)
			]
		};
	}

	private async Task<ConfigFlowResult?> TestKeyAsync(string clientKey, CancellationToken cancellationToken)
	{
		using var client = _clientFactory();
		using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeout.CancelAfter(_connectTimeout);

		try
		{
			await client.ConnectAsync(clientKey, timeout.Token);
			return null;
		}
		catch (VoicemodAuthenticationException)
		{
			return ConfigFlowResult.Error(ApiKeyStep(),
				fieldErrors: new Dictionary<string, LocalizedText>(StringComparer.Ordinal)
				{
					[VoicemodConfigKeys.ClientKey] = Strings.ApiKeyRejectedError()
				});
		}
		catch (Exception ex) when (ex is VoicemodUnavailableException
				or OperationCanceledException
			&& !cancellationToken.IsCancellationRequested)
		{
			_logger.Information(ex, "Voicemod was not reachable while checking the API key");
			return ConfigFlowResult.Error(ApiKeyStep(), Strings.NotRunningError());
		}
		finally
		{
			await client.DisconnectAsync();
		}
	}
}
