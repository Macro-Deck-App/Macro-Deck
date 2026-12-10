using MacroDeck.Sdk.Widgets;
using MacroDeck.Localization;

namespace MacroDeck.Sdk.Actions;

public sealed class ActionParameter
{
	public required string Name { get; init; }

	public required ActionParameterType Type { get; init; }

	public LocalizedText Label { get; init; }

	public LocalizedText Description { get; init; }

	public LocalizedText Placeholder { get; init; }

	/// <summary>
	/// Whether the action editor adds <c>https://</c> when a URL is left without a protocol.
	/// </summary>
	public bool AutoPrefixHttps { get; init; }

	public object? DefaultValue { get; init; }

	public bool Required { get; init; }

	public bool Multiline { get; init; }

	/// <summary>
	/// Whether a <c>Color</c> parameter's picker offers a leading reset control. Off by default, so an
	/// existing colour picker does not suddenly grow a button for a default the action has no way to
	/// honor; an action opts in and reads the reset with <c>WidgetActionParameters.IsReset</c> or
	/// <see cref="MacroDeck.Sdk.Widgets.WidgetAppearanceValues.IsReset" />.
	/// </summary>
	public bool SupportsReset { get; init; }

	/// <summary>
	/// Whether a <c>Color</c> parameter accepts a translucent value. Off by default: the action then always
	/// receives an opaque <c>#rrggbb</c>, also when the user picked a Color variable whose value or modifiers
	/// carry alpha. An action that opts in may receive <c>#rrggbbaa</c>. A Macro Deck release that predates
	/// this flag ignores it.
	/// </summary>
	public bool AllowAlpha { get; init; }

	/// <summary>The value is authored literally; no variable binding is offered.</summary>
	public bool LiteralOnly { get; init; }

	/// <summary>
	/// On an event configuration parameter: whether the trigger editor offers the text comparisons
	/// <c>contains</c> and <c>startsWith</c> for it. <c>null</c>, the default, offers them on a <c>String</c>
	/// or <c>Autocomplete</c> parameter and not on a <c>DynamicChoice</c>, whose value is often an id the user
	/// never sees. Set <c>true</c> on a <c>DynamicChoice</c> whose value is the text its option shows, such as a
	/// scene name. Set <c>false</c> when the provider reads the bound value from its event bindings as an exact
	/// demand, such as a pattern to compile or a filter to watch, so a partial value would never produce an
	/// occurrence. A Macro Deck release that predates this setting ignores it.
	/// </summary>
	public bool? TextFilterOperators { get; init; }

	public string? ValidationRegex { get; init; }

	public int? MaxLength { get; init; }

	public double? Min { get; init; }

	public double? Max { get; init; }

	public double? Step { get; init; }

	public bool ShowSlider { get; init; }

	public IReadOnlyList<ActionParameterOption>? Options { get; init; }

	public bool DynamicOptions { get; init; }

	public string? OptionsSourceId { get; init; }

	/// <summary>
	/// Whether a <c>WidgetTarget</c> parameter offers <see cref="WidgetTargets.Self" />. Defaults to
	/// <c>true</c>, which is what a widget's own flow wants; a configuration surface has no owning widget
	/// to mean, so it turns this off and the picker demands a concrete widget.
	/// </summary>
	public bool AllowSelf { get; init; } = true;

	/// <summary>
	/// Restricts a <c>WidgetTarget</c> parameter to the named widget types, matched against
	/// <see cref="MacroDeck.Sdk.Widgets.WidgetTargetInfo.Type" />. Empty means every widget is offered.
	/// </summary>
	public IReadOnlyList<string> WidgetTypes { get; init; } = [];

	public IReadOnlyList<string>? FileExtensions { get; init; }

	public string? Language { get; init; }

	/// <summary>
	/// The text the editor inserts at the cursor when the user picks a variable for a <c>Code</c> parameter,
	/// with <c>{name}</c> standing for the variable's name, e.g. <c>MacroDeck.GetVar("{name}")</c>. Null
	/// offers no variable insertion. Other parameter types ignore it, and so does a Macro Deck desktop release
	/// that predates it. Inserting only edits the code text: the host does not render a <c>Code</c> value as a
	/// template.
	/// </summary>
	public string? VariableInsertFormat { get; init; }

	public IReadOnlyList<ActionParameter>? Children { get; init; }

	public ActionParameter? ItemTemplate { get; init; }

	/// <summary>
	/// Shows this parameter only while a sibling holds one of the listed values. Null means always
	/// visible. Set it with <see cref="OnlyWhen" /> rather than through an object initializer, so the
	/// static factories stay usable.
	/// </summary>
	public ParameterVisibility? VisibleWhen
	{
		get => _visibleWhen;
		init => _visibleWhen = value;
	}

	private ParameterVisibility? _visibleWhen;

	/// <summary>
	/// Returns a copy of this parameter that the editor shows only while
	/// <paramref name="parameterName" /> holds one of <paramref name="values" />. Chained onto a
	/// factory call, e.g.
	/// <c>ActionParameter.Text("headerName", ...).OnlyWhen("authType", "header")</c>.
	///
	/// See <see cref="ParameterVisibility" /> for the semantics - in particular that a hidden
	/// parameter is still sent to the action and still keeps the value the user typed.
	/// </summary>
	public ActionParameter OnlyWhen(string parameterName, params string[] values)
	{
		// A shallow copy is safe: every member is a string, a boxed primitive, or an immutable list.
		var copy = (ActionParameter)MemberwiseClone();
		copy._visibleWhen = new ParameterVisibility(parameterName, values);
		return copy;
	}

	/// <summary>
	/// Whether the user can type into a <c>Choice</c> or <c>DynamicChoice</c> parameter's field to filter its
	/// options by label. Typed text alone is never stored: the value stays one of the options and the field
	/// shows the picked option's label. Other parameter types ignore it, and so does a Macro Deck release that
	/// predates it, which draws the plain select. Set it with
	/// <see cref="AsSearchable" /> rather than through an object initializer, so the static factories stay
	/// usable.
	/// </summary>
	public bool Searchable
	{
		get => _searchable;
		init => _searchable = value;
	}

	private bool _searchable;

	/// <summary>
	/// Returns a copy of this parameter whose field the user can type into to filter a long list of options:
	/// <c>ActionParameter.DynamicChoice("counter", ...).AsSearchable()</c>. See <see cref="Searchable" />.
	/// </summary>
	public ActionParameter AsSearchable()
	{
		var copy = (ActionParameter)MemberwiseClone();
		copy._searchable = true;
		return copy;
	}

	/// <summary>
	/// Whether the host renders the items of an <c>Array</c> parameter before the action receives them: a
	/// string item is rendered as a Liquid template and an item bound to a variable becomes that variable's
	/// value, as for the host's other templated parameters. Other items are passed unchanged. Off by default,
	/// so an array keeps receiving its items exactly as the user entered them; a Macro Deck release that
	/// predates this flag ignores it. Set it with <see cref="WithTemplatedItems" /> rather than through an
	/// object initializer, so the static factories stay usable.
	/// </summary>
	public bool TemplatedItems
	{
		get => _templatedItems;
		init => _templatedItems = value;
	}

	private bool _templatedItems;

	/// <summary>
	/// Returns a copy of this <c>Array</c> parameter whose items the host renders before the action runs:
	/// <c>ActionParameter.Array("arguments", ActionParameter.Text("argument")).WithTemplatedItems()</c>. See
	/// <see cref="TemplatedItems" />.
	/// </summary>
	public ActionParameter WithTemplatedItems()
	{
		var copy = (ActionParameter)MemberwiseClone();
		copy._templatedItems = true;
		return copy;
	}

	public static ActionParameter Text(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		LocalizedText placeholder = default,
		string? defaultValue = null,
		bool required = false,
		string? validationRegex = null,
		int? maxLength = null)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.String,
			Label = label,
			Description = description,
			Placeholder = placeholder,
			DefaultValue = defaultValue,
			Required = required,
			ValidationRegex = validationRegex,
			MaxLength = maxLength
		};
	}

	public static ActionParameter MultilineText(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		LocalizedText placeholder = default,
		string? defaultValue = null,
		bool required = false,
		int? maxLength = null)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.String,
			Multiline = true,
			Label = label,
			Description = description,
			Placeholder = placeholder,
			DefaultValue = defaultValue,
			Required = required,
			MaxLength = maxLength
		};
	}

	public static ActionParameter Number(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		double? min = null,
		double? max = null,
		double? step = null,
		double? defaultValue = null,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Number,
			Label = label,
			Description = description,
			Min = min,
			Max = max,
			Step = step,
			DefaultValue = defaultValue,
			Required = required
		};
	}

	public static ActionParameter Slider(
		string name,
		double min,
		double max,
		LocalizedText label = default,
		LocalizedText description = default,
		double? step = null,
		double? defaultValue = null)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Number,
			ShowSlider = true,
			Label = label,
			Description = description,
			Min = min,
			Max = max,
			Step = step,
			DefaultValue = defaultValue
		};
	}

	public static ActionParameter Toggle(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		bool defaultValue = false,
		bool literalOnly = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Boolean,
			Label = label,
			Description = description,
			DefaultValue = defaultValue,
			LiteralOnly = literalOnly
		};
	}

	public static ActionParameter Password(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Password,
			Label = label,
			Description = description,
			Required = required
		};
	}

	public static ActionParameter Secret(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Secret,
			Label = label,
			Description = description,
			Required = required
		};
	}

	public static ActionParameter Choice(
		string name,
		IReadOnlyList<ActionParameterOption> options,
		LocalizedText label = default,
		LocalizedText description = default,
		string? defaultValue = null,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Choice,
			Options = options,
			Label = label,
			Description = description,
			DefaultValue = defaultValue,
			Required = required
		};
	}

	/// <summary>
	/// A pick list whose options the host resolves at edit time.
	/// </summary>
	/// <param name="placeholder">
	/// What an empty value means, e.g. "First available" or "Any player". Give this to every optional
	/// dynamic choice: the options are only fetched when the list is first opened, so until then the
	/// editor has no label for the current value and an empty field would otherwise read as "you still
	/// have to choose something" for a parameter that is already doing the right thing.
	/// </param>
	public static ActionParameter DynamicChoice(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		string? optionsSourceId = null,
		LocalizedText placeholder = default,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.DynamicChoice,
			DynamicOptions = optionsSourceId is null,
			OptionsSourceId = optionsSourceId,
			Label = label,
			Description = description,
			Placeholder = placeholder,
			Required = required
		};
	}

	public static ActionParameter Autocomplete(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		IReadOnlyList<ActionParameterOption>? options = null,
		string? optionsSourceId = null,
		LocalizedText placeholder = default,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Autocomplete,
			Options = options,
			DynamicOptions = options is null && optionsSourceId is null,
			OptionsSourceId = optionsSourceId,
			Label = label,
			Description = description,
			Placeholder = placeholder,
			Required = required
		};
	}

	public static ActionParameter MultiSelect(
		string name,
		IReadOnlyList<ActionParameterOption>? options = null,
		LocalizedText label = default,
		LocalizedText description = default,
		string? optionsSourceId = null,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.MultiSelect,
			Options = options,
			DynamicOptions = options is null && optionsSourceId is null,
			OptionsSourceId = optionsSourceId,
			Label = label,
			Description = description,
			Required = required
		};
	}

	public static ActionParameter Color(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		string? defaultValue = null,
		bool supportsReset = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Color,
			Label = label,
			Description = description,
			DefaultValue = defaultValue,
			SupportsReset = supportsReset
		};
	}

	public static ActionParameter File(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		IReadOnlyList<string>? fileExtensions = null,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.File,
			FileExtensions = fileExtensions,
			Label = label,
			Description = description,
			Required = required
		};
	}

	public static ActionParameter Folder(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Folder,
			Label = label,
			Description = description,
			Required = required
		};
	}

	public static ActionParameter Hotkey(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Hotkey,
			Label = label,
			Description = description,
			Required = required
		};
	}

	public static ActionParameter Duration(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		double? min = null,
		double? max = null,
		double? defaultMilliseconds = null,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Duration,
			Label = label,
			Description = description,
			Min = min,
			Max = max,
			DefaultValue = defaultMilliseconds,
			Required = required
		};
	}

	public static ActionParameter DateTime(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.DateTime,
			Label = label,
			Description = description,
			Required = required
		};
	}

	public static ActionParameter Json(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		string? defaultValue = null,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Json,
			Label = label,
			Description = description,
			DefaultValue = defaultValue,
			Required = required
		};
	}

	public static ActionParameter Code(
		string name,
		string language,
		LocalizedText label = default,
		LocalizedText description = default,
		string? defaultValue = null,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Code,
			Language = language,
			Label = label,
			Description = description,
			DefaultValue = defaultValue,
			Required = required
		};
	}

	public static ActionParameter KeyValue(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.KeyValue,
			Label = label,
			Description = description,
			Required = required
		};
	}

#pragma warning disable CA1720 // Benennung folgt dem Parametertyp
	public static ActionParameter Object(
		string name,
		IReadOnlyList<ActionParameter> children,
		LocalizedText label = default,
		LocalizedText description = default)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Object,
			Children = children,
			Label = label,
			Description = description
		};
	}
#pragma warning restore CA1720

	public static ActionParameter Array(
		string name,
		ActionParameter itemTemplate,
		LocalizedText label = default,
		LocalizedText description = default)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Array,
			ItemTemplate = itemTemplate,
			Label = label,
			Description = description
		};
	}

	public static ActionParameter IpAddress(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.IpAddress,
			Label = label,
			Description = description,
			Required = required
		};
	}

	public static ActionParameter Url(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		LocalizedText placeholder = default,
		bool required = false,
		bool autoPrefixHttps = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Url,
			Label = label,
			Description = description,
			Placeholder = placeholder,
			Required = required,
			AutoPrefixHttps = autoPrefixHttps
		};
	}

	public static ActionParameter Icon(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Icon,
			Label = label,
			Description = description,
			Required = required
		};
	}

	public static ActionParameter Image(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Image,
			Label = label,
			Description = description,
			Required = required
		};
	}

	/// <summary>
	/// A multi-step keyboard sequence (key combos, text, delays, key down/up) edited by the dedicated
	/// sequence editor. The value is a JSON object matching the keyboard sequence model.
	/// </summary>
	public static ActionParameter KeyboardSequence(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.KeyboardSequence,
			Label = label,
			Description = description,
			Required = required
		};
	}

	/// <summary>
	/// A single key combination (modifiers + key) edited with the keyboard combo editor (record a key
	/// or pick a supported key from a dropdown, plus modifier toggles).
	/// </summary>
	public static ActionParameter KeyboardCombo(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		bool required = false)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.KeyboardCombo,
			Label = label,
			Description = description,
			Required = required
		};
	}

	/// <summary>
	/// Picks the widget an action acts on. The stored value is either a widget id or
	/// <see cref="WidgetTargets.Self" />, which resolves to
	/// <see cref="ActionExecutionContext.OwnerWidgetId" /> at run time.
	///
	/// The editor renders <c>$self</c> as a "This widget" chip while the flow belongs to a widget and
	/// as an empty picker everywhere else, because a script and an automation have no widget to mean
	/// - which is why <paramref name="required" /> defaults to true.
	/// </summary>
	public static ActionParameter WidgetTarget(
		string name,
		LocalizedText label = default,
		LocalizedText description = default,
		bool required = true)
	{
		return WidgetTarget(name,
			new WidgetTargetOptions
			{
				Label = label,
				Description = description,
				Required = required
			});
	}

	/// <summary>
	/// Picks a widget, with the selection rules spelled out. An overload rather than more optional
	/// parameters on the four-argument form, which a plugin compiled against an older SDK still calls.
	///
	/// With <see cref="WidgetTargetOptions.AllowSelf" /> off there is no owning widget to fall back on,
	/// so the default value is empty and the user has to choose one.
	/// </summary>
	public static ActionParameter WidgetTarget(string name, WidgetTargetOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.WidgetTarget,
			OptionsSourceId = WidgetOptionsSources.Widgets,
			DefaultValue = options.AllowSelf ? WidgetTargets.Self : null,
			Label = options.Label,
			Description = options.Description,
			Required = options.Required,
			AllowSelf = options.AllowSelf,
			WidgetTypes = options.WidgetTypes
		};
	}
}

/// <summary>The selection rules of a widget-target parameter - see
/// <see cref="ActionParameter.WidgetTarget(string, WidgetTargetOptions)" />.</summary>
public sealed record WidgetTargetOptions
{
	public LocalizedText Label { get; init; }

	public LocalizedText Description { get; init; }

	/// <summary>Defaults to <c>true</c>, matching the four-argument factory.</summary>
	public bool Required { get; init; } = true;

	/// <summary>Whether <see cref="WidgetTargets.Self" /> is offered. Defaults to <c>true</c>.</summary>
	public bool AllowSelf { get; init; } = true;

	/// <summary>Widget type names the choice is limited to. Empty means every widget.</summary>
	public IReadOnlyList<string> WidgetTypes { get; init; } = [];
}
