using MacroDeckHost.Application.Variables;
using MacroDeckHost.Domain.Enums;

namespace MacroDeckHost.Tests.UnitTests.Variables;

public sealed class VariableValueSerializerTests
{
	[Test]
	public void Binary_numbers_are_stored_with_their_significant_digits_not_their_binary_noise()
	{
		Assert.Multiple(() =>
		{
			Assert.That(VariableValueSerializer.Serialize(VariableType.Numeric, 0.1 + 0.2, null), Is.EqualTo("0.3"));
			Assert.That(VariableValueSerializer.Serialize(VariableType.Numeric, 0.1f, null), Is.EqualTo("0.1"));
			Assert.That(VariableValueSerializer.Serialize(VariableType.Numeric, 1e-5, null), Is.EqualTo("0.00001"));
			Assert.That(VariableValueSerializer.Serialize(VariableType.Numeric, 2.5, 2), Is.EqualTo("2.50"));
		});
	}
}
