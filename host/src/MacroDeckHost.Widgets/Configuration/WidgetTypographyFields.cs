using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Localization;

namespace MacroDeckHost.Widgets.Configuration;

internal sealed class WidgetTypographyFields
{
	private const int MaxFamilyOptions = 150;

	private const int FamilyFilterDebounceMilliseconds = 150;

	private readonly IFontCatalog _fonts;
	private readonly List<string> _families;
	private readonly Dictionary<string, string> _previewFaces;

	public WidgetTypographyFields(IFontCatalog fonts)
	{
		ArgumentNullException.ThrowIfNull(fonts);

		_fonts = fonts;
		_families = fonts.GetFaces()
			.Select(face => face.Family)
			.Distinct(StringComparer.Ordinal)
			.OrderBy(family => family, StringComparer.OrdinalIgnoreCase)
			.ToList();
		_previewFaces = fonts.GetFaces()
			.Where(face => face.RemoteRenderable)
			.GroupBy(face => face.Family, StringComparer.Ordinal)
			.ToDictionary(group => group.Key,
				group => group
					.OrderBy(face => face.Slant == FontFaceIdentity.UprightSlant ? 0 : 1)
					.ThenBy(face => Math.Abs(face.Weight - FontFaceIdentity.RegularWeight))
					.ThenBy(face => Math.Abs(face.Width - FontFaceIdentity.NormalWidth))
					.First()
					.FaceId,
				StringComparer.Ordinal);
	}

	public IReadOnlyList<UiElement> Build(
		UiBinding<string> fontFaceIdBinding,
		Func<string> currentFontFaceId,
		Action<string> setFontFaceId,
		string sizeKey,
		UiBinding<double> sizeBinding,
		double minSize,
		double maxSize)
	{
		var familyFilter = new UiState<string>(string.Empty);

		return
		[
			// Family is not a stored key, only fontFaceId is: the transient input is skipped by the draft
			// composer, and picking a family stores that family's first face.
			new UiChoiceInput
			{
				Key = "fontFamily",
				Transient = true,
				Label = AppStrings.Widgets.Appearance.Font.FontLabel(),
				Description = _families.Count > MaxFamilyOptions
					? AppStrings.Widgets.Appearance.Font.TypeToFindMore()
					: default,
				Searchable = true,
				FilterDebounceMilliseconds = FamilyFilterDebounceMilliseconds,
				// A face missing from the catalogue reports its raw id, so choosing Inherited still clears it.
				Binding = Bind.Custom(() =>
					{
						var faceId = currentFontFaceId();
						var family = FamilyOf(faceId);

						return family.Length == 0 ? faceId : family;
					},
					family =>
					{
						var faces = FacesForFamily(family);
						setFontFaceId(faces.Count > 0 ? faces[0].FaceId : string.Empty);
					}),
				Options = UiValue.From(() => FamilyOptions(familyFilter.Value, FamilyOf(currentFontFaceId()))),
				Events =
				[
					UiEventHandler.On(UiConfigEvents.Filter,
						data => familyFilter.Value = data.TryGetString(out var text) ? text.Trim() : string.Empty),
					UiEventHandler.On(UiConfigEvents.Open, () => familyFilter.Value = string.Empty)
				]
			},
			new UiConfigStack
			{
				Key = "label-appearance-row",
				Direction = "horizontal",
				Wrap = false,
				Children =
				[
					new UiChoiceInput
					{
						Key = "fontFaceId",
						Label = AppStrings.Widgets.Appearance.Font.StyleLabel(),
						Binding = fontFaceIdBinding,
						Disabled = UiValue.From(() => FacesForFamily(FamilyOf(currentFontFaceId())).Count == 0),
						Options = UiValue.From(() =>
							(IReadOnlyList<UiOption>)FacesForFamily(FamilyOf(currentFontFaceId()))
								.Select(face => UiOption.Of(face.FaceId, face.StyleName))
								.ToList()),
						RowWeight = 2
					},
					new UiNumberInput
					{
						Key = sizeKey,
						Label = AppStrings.Widgets.Appearance.Font.SizeLabel(),
						Binding = sizeBinding,
						Min = minSize,
						Max = maxSize,
						RowWeight = 1
					}
				]
			}
		];
	}

	// Options travel inside the tree and each filter result in one patch, both with fixed byte limits, so
	// the list is a bounded page and the filter event reaches the remaining families.
	private IReadOnlyList<UiOption> FamilyOptions(string filter, string selectedFamily)
	{
		var families = _families
			.Where(family => filter.Length == 0 || family.Contains(filter, StringComparison.OrdinalIgnoreCase))
			.Take(MaxFamilyOptions)
			.ToList();
		if (selectedFamily.Length > 0 && !families.Contains(selectedFamily, StringComparer.Ordinal))
		{
			families.Add(selectedFamily);
		}

		return
		[
			new UiOption { Value = string.Empty, Label = AppStrings.Forms.InheritableSetting.Inherited() },
			.. families.Select(FamilyOption)
		];
	}

	private UiOption FamilyOption(string family)
	{
		return _previewFaces.TryGetValue(family, out var previewFaceId)
			? UiOption.Of(family, family) with
			{
				Metadata = new Dictionary<string, string> { ["fontFaceId"] = previewFaceId }
			}
			: UiOption.Of(family, family);
	}

	private string FamilyOf(string faceId)
	{
		return string.IsNullOrEmpty(faceId)
			? string.Empty
			: _fonts.GetFaces()
				.FirstOrDefault(face => string.Equals(face.FaceId, faceId, StringComparison.Ordinal))
				?.Family
			?? string.Empty;
	}

	private List<FontFaceInfo> FacesForFamily(string family)
	{
		return string.IsNullOrEmpty(family)
			? []
			: _fonts.GetFaces().Where(face => string.Equals(face.Family, family, StringComparison.Ordinal)).ToList();
	}
}
