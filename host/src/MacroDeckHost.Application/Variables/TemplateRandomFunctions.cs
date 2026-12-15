using Scriban;
using Scriban.Functions;
using Scriban.Parsing;

namespace MacroDeckHost.Application.Variables;

internal static class TemplateRandomFunctions
{
	public static object Random(TemplateContext context, SourceSpan span, int minValue, int maxValue)
	{
		((VariableTemplateContext)context).ReadsRandom = true;
		return MathFunctions.Random(context, span, minValue, maxValue);
	}

	public static string Uuid(TemplateContext context)
	{
		((VariableTemplateContext)context).ReadsRandom = true;
		return MathFunctions.Uuid();
	}
}
