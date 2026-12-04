using System.Globalization;

namespace MacroDeckHost.Application.Variables;

// .NET 11 converts float and double to decimal with every binary digit; numeric variables keep the
// 15 (double) and 7 (float) significant digits the conversion produced before.
public static class FloatingPointDecimal
{
	public static decimal FromDouble(double value)
	{
		return Parse(value, "G15");
	}

	public static decimal FromSingle(float value)
	{
		return Parse(value, "G7");
	}

	private static decimal Parse(double value, string format)
	{
		if (!double.IsFinite(value))
		{
			throw new OverflowException();
		}

		return decimal.Parse(value.ToString(format, CultureInfo.InvariantCulture),
			NumberStyles.Float,
			CultureInfo.InvariantCulture);
	}
}
