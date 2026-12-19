using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.GamePerformance.Config;

namespace MacroDeckHost.Integrations.GamePerformance.Configuration;

internal sealed class GamePerformanceConfigFlow : IConfigFlow
{
	private const string SettingsStepId = "settings";
	private const string ExcludedProgramItem = "program";

	private readonly Func<CancellationToken, Task<GamePerformanceSettings?>> _load;
	private readonly Func<GamePerformanceSettings, CancellationToken, Task> _save;

	public GamePerformanceConfigFlow(
		Func<CancellationToken, Task<GamePerformanceSettings?>> load,
		Func<GamePerformanceSettings, CancellationToken, Task> save)
	{
		_load = load;
		_save = save;
	}

	public async Task<ConfigFlowResult> StartAsync(IConfigFlowContext context, CancellationToken cancellationToken)
	{
		return ConfigFlowResult.Step(Step(await _load(cancellationToken).ConfigureAwait(false)));
	}

	public async Task<ConfigFlowResult> SubmitAsync(
		string stepId,
		IReadOnlyDictionary<string, object?> input,
		IConfigFlowContext context,
		CancellationToken cancellationToken)
	{
		var stored = await _load(cancellationToken).ConfigureAwait(false);
		if (stepId != SettingsStepId)
		{
			return ConfigFlowResult.Error(Step(stored), Strings.UnknownStep());
		}

		if (stored is null)
		{
			return ConfigFlowResult.Error(Step(stored), Strings.EnableFirst());
		}

		var watchProcess = string.Equals(Text(input, GamePerformanceConfigKeys.Mode),
			GamePerformanceConfigKeys.ProcessMode,
			StringComparison.Ordinal);
		var processName = GamePerformanceSettings.NormalizeProcessName(Text(input,
			GamePerformanceConfigKeys.ProcessName));
		if (watchProcess && processName is null)
		{
			return ConfigFlowResult.Error(Step(stored),
				fieldErrors: new Dictionary<string, LocalizedText>(StringComparer.Ordinal)
				{
					[GamePerformanceConfigKeys.ProcessName] = Strings.ProcessNameRequired()
				});
		}

		var settings = new GamePerformanceSettings(watchProcess ? processName : null,
			bool.TryParse(Text(input, GamePerformanceConfigKeys.IncludeWindowed), out var windowed) && windowed,
			GamePerformanceSettings.NormalizeProgramList(Texts(input, GamePerformanceConfigKeys.ExcludedPrograms)));
		await _save(settings, cancellationToken).ConfigureAwait(false);
		return ConfigFlowResult.CompleteWithoutEntry();
	}

	private static string? Text(IReadOnlyDictionary<string, object?> input, string key)
	{
		return input.GetValueOrDefault(key) switch
		{
			null => null,
			string text => text,
			var other => other.ToString()
		};
	}

	private static IEnumerable<string?> Texts(IReadOnlyDictionary<string, object?> input, string key)
	{
		return input.GetValueOrDefault(key) switch
		{
			string text when text.TrimStart().StartsWith('[') => JsonItems(text),
			string text => [text],
			_ => []
		};
	}

	private static IEnumerable<string?> JsonItems(string text)
	{
		try
		{
			using var document = JsonDocument.Parse(text);
			return document.RootElement.ValueKind == JsonValueKind.Array
				?
				[
					.. document.RootElement.EnumerateArray()
						.Select(item => item.ValueKind == JsonValueKind.String ? item.GetString() : null)
				]
				: [];
		}
		catch (JsonException)
		{
			return [text];
		}
	}

	private static ConfigFlowStep Step(GamePerformanceSettings? stored)
	{
		var settings = stored ?? GamePerformanceSettings.Automatic;
		return new ConfigFlowStep
		{
			StepId = SettingsStepId,
			Title = Strings.Title(),
			Description = Strings.Description(),
			Instructions = stored is null ? [new ConfigFlowInstruction { Text = Strings.EnableFirst() }] : [],
			Fields =
			[
				ActionParameter.Choice(GamePerformanceConfigKeys.Mode,
					[
						new ActionParameterOption
						{
							Value = GamePerformanceConfigKeys.AutomaticMode, Label = Strings.ModeAutomatic()
						},
						new ActionParameterOption
						{
							Value = GamePerformanceConfigKeys.ProcessMode, Label = Strings.ModeProcess()
						}
					],
					Strings.Mode(),
					defaultValue: settings.WatchesProcess
						? GamePerformanceConfigKeys.ProcessMode
						: GamePerformanceConfigKeys.AutomaticMode),
				new ActionParameter
				{
					Name = GamePerformanceConfigKeys.ProcessName,
					Type = ActionParameterType.String,
					Label = Strings.ProcessName(),
					Description = Strings.ProcessNameDescription(),
					Placeholder = Strings.ProcessNamePlaceholder(),
					DefaultValue = settings.ProcessName
				}.OnlyWhen(GamePerformanceConfigKeys.Mode, GamePerformanceConfigKeys.ProcessMode),
				ActionParameter.Toggle(GamePerformanceConfigKeys.IncludeWindowed,
						Strings.IncludeWindowed(),
						Strings.IncludeWindowedDescription(),
						settings.IncludeWindowed)
					.OnlyWhen(GamePerformanceConfigKeys.Mode, GamePerformanceConfigKeys.AutomaticMode),
				new ActionParameter
				{
					Name = GamePerformanceConfigKeys.ExcludedPrograms,
					Type = ActionParameterType.Array,
					ItemTemplate = ActionParameter.Text(ExcludedProgramItem, Strings.ExcludedProgramPlaceholder()),
					Label = Strings.ExcludedPrograms(),
					Description = Strings.ExcludedProgramsDescription(),
					DefaultValue = settings.ExcludedPrograms.ToArray()
				}.OnlyWhen(GamePerformanceConfigKeys.Mode, GamePerformanceConfigKeys.AutomaticMode)
			]
		};
	}
}
