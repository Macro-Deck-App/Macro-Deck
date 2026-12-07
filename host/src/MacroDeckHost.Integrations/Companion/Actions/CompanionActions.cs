using System.Globalization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Companion;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Localization;

namespace MacroDeckHost.Integrations.Companion.Actions;

internal static class CompanionActions
{
	internal const string BrightnessParameter = "brightness";
	internal const string OrientationParameter = "orientation";
	internal const string UrlParameter = "url";
	internal const string TextParameter = "text";
	internal const string FlashlightParameter = "flashlight";

	private const string FlashlightOn = "on";
	private const string FlashlightOff = "off";
	private const string FlashlightToggle = "toggle";

	private const string Automatic = CompanionOrientations.Automatic;
	private const string Portrait = CompanionOrientations.Portrait;
	private const string Landscape = CompanionOrientations.Landscape;

	public static IReadOnlyList<IActionDefinition> Create(
		CompanionTargetResolver resolver,
		Func<IVariableApi?> variables,
		Func<IUserVariableApi?> userVariables)
	{
		return
		[
			new CompanionAction("set-brightness",
				AppStrings.Integrations.Companion.Actions.SetBrightness.Name(),
				AppStrings.Integrations.Companion.Actions.SetBrightness.Description(),
				[
					ActionParameter.Slider(BrightnessParameter,
						0,
						100,
						AppStrings.Integrations.Companion.Variables.ScreenBrightnessPercent(),
						step: 1,
						defaultValue: 100)
				],
				resolver,
				parameters => ReadPercent(parameters.GetValueOrDefault(BrightnessParameter)) is { } percent
					? CompanionDeviceCommand.SetBrightness(percent)
					: null,
				CompanionRequirement.App),
			new CompanionAction("set-orientation",
				AppStrings.Integrations.Companion.Actions.SetOrientation.Name(),
				AppStrings.Integrations.Companion.Actions.SetOrientation.Description(),
				[
					ActionParameter.Choice(OrientationParameter,
						[
							new ActionParameterOption
								{ Value = Automatic, Label = AppStrings.Integrations.Companion.Options.Automatic() },
							new ActionParameterOption
								{ Value = Portrait, Label = AppStrings.Integrations.Companion.Options.Portrait() },
							new ActionParameterOption
								{ Value = Landscape, Label = AppStrings.Integrations.Companion.Options.Landscape() }
						],
						AppStrings.Integrations.Companion.Variables.Orientation(),
						defaultValue: Automatic)
				],
				resolver,
				parameters =>
					parameters.GetValueOrDefault(OrientationParameter) is string orientation
						and (Automatic or Portrait or Landscape)
						? CompanionDeviceCommand.SetOrientation(orientation)
						: null,
				CompanionRequirement.App),
			new CompanionAction("vibrate",
				AppStrings.Integrations.Companion.Actions.Vibrate.Name(),
				AppStrings.Integrations.Companion.Actions.Vibrate.Description(),
				[],
				resolver,
				_ => CompanionDeviceCommand.Vibrate,
				CompanionRequirement.App),
			new CompanionAction("screen-on",
				AppStrings.Integrations.Companion.Actions.ScreenOn.Name(),
				AppStrings.Integrations.Companion.Actions.ScreenOn.Description(),
				[],
				resolver,
				_ => CompanionDeviceCommand.ScreenOn,
				CompanionRequirement.Of(CompanionCapabilities.ScreenOn)),
			new CompanionAction("screen-off",
				AppStrings.Integrations.Companion.Actions.ScreenOff.Name(),
				AppStrings.Integrations.Companion.Actions.ScreenOff.Description(),
				[],
				resolver,
				_ => CompanionDeviceCommand.ScreenOff,
				CompanionRequirement.Of(CompanionCapabilities.ScreenOff)),
			new CompanionAction("focus-host",
				AppStrings.Integrations.Companion.Actions.FocusHost.Name(),
				AppStrings.Integrations.Companion.Actions.FocusHost.Description(),
				[],
				resolver,
				_ => CompanionDeviceCommand.Focus,
				CompanionRequirement.Of(CompanionCapabilities.Focus)),
			new CompanionAction("open-url",
				AppStrings.Integrations.Companion.Actions.OpenUrl.Name(),
				AppStrings.Integrations.Companion.Actions.OpenUrl.Description(),
				[
					ActionParameter.Url(UrlParameter,
						AppStrings.Integrations.Companion.Params.Url(),
						AppStrings.Integrations.System.Actions.SupportsVariablesHint("{{ vars.name }}"),
						"https://example.com",
						true,
						true)
				],
				resolver,
				parameters => ReadWebUrl(parameters.GetValueOrDefault(UrlParameter)) is { } url
					? CompanionDeviceCommand.OpenUrl(url)
					: null,
				CompanionRequirement.Of(CompanionCapabilities.OpenUrl)),
			new CompanionAction("set-clipboard",
				AppStrings.Integrations.Companion.Actions.SetClipboard.Name(),
				AppStrings.Integrations.Companion.Actions.SetClipboard.Description(),
				[
					ActionParameter.MultilineText(TextParameter,
						AppStrings.Integrations.Companion.Params.ClipboardText(),
						AppStrings.Integrations.System.Actions.SupportsVariablesHint("{{ vars.name }}"),
						required: true,
						maxLength: CompanionDeviceCommand.MaximumClipboardTextLength)
				],
				resolver,
				parameters => parameters.GetValueOrDefault(TextParameter) is string
				{
					Length: > 0 and <= CompanionDeviceCommand.MaximumClipboardTextLength
				} text
					? CompanionDeviceCommand.SetClipboardText(text)
					: null,
				CompanionRequirement.Of(CompanionCapabilities.Clipboard)),
			new CompanionAction("set-flashlight",
				AppStrings.Integrations.Companion.Actions.SetFlashlight.Name(),
				AppStrings.Integrations.Companion.Actions.SetFlashlight.Description(),
				[
					ActionParameter.Choice(FlashlightParameter,
						[
							new ActionParameterOption
							{
								Value = FlashlightToggle, Label = AppStrings.Integrations.Companion.Options.Toggle()
							},
							new ActionParameterOption
								{ Value = FlashlightOn, Label = AppStrings.Integrations.Companion.Options.On() },
							new ActionParameterOption
								{ Value = FlashlightOff, Label = AppStrings.Integrations.Companion.Options.Off() }
						],
						AppStrings.Integrations.Companion.Params.Flashlight(),
						defaultValue: FlashlightToggle)
				],
				resolver,
				parameters => parameters.GetValueOrDefault(FlashlightParameter) switch
				{
					FlashlightOn => CompanionDeviceCommand.SetFlashlight(CompanionFlashlightMode.On),
					FlashlightOff => CompanionDeviceCommand.SetFlashlight(CompanionFlashlightMode.Off),
					FlashlightToggle or null => CompanionDeviceCommand.SetFlashlight(CompanionFlashlightMode.Toggle),
					_ => null
				},
				CompanionRequirement.Of(CompanionCapabilities.Flashlight)),
			new CompanionAction("start-screensaver",
				AppStrings.Integrations.Companion.Actions.StartScreensaver.Name(),
				AppStrings.Integrations.Companion.Actions.StartScreensaver.Description(),
				[],
				resolver,
				_ => CompanionDeviceCommand.StartScreensaver,
				CompanionRequirement.Of(CompanionCapabilities.Screensaver)),
			new CompanionAction("stop-screensaver",
				AppStrings.Integrations.Companion.Actions.StopScreensaver.Name(),
				AppStrings.Integrations.Companion.Actions.StopScreensaver.Description(),
				[],
				resolver,
				_ => CompanionDeviceCommand.StopScreensaver,
				CompanionRequirement.Of(CompanionCapabilities.Screensaver)),
			new TakeScreenshotAction(resolver, variables, userVariables)
		];
	}

	private static Uri? ReadWebUrl(object? raw)
	{
		return raw is string text
			&& Uri.TryCreate(text.Trim(), UriKind.Absolute, out var url)
			&& (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps)
				? url
				: null;
	}

	private static int? ReadPercent(object? raw)
	{
		double? value = raw switch
		{
			int i => i,
			long l => l,
			double d => d,
			float f => f,
			decimal m => (double)m,
			string s when double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) =>
				parsed,
			_ => null
		};
		return value is >= 0d and <= 100d ? (int)Math.Round(value.Value) : null;
	}
}
