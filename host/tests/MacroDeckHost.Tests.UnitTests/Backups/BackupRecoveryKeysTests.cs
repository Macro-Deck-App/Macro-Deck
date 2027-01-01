using System.Security.Cryptography;
using MacroDeckHost.Application.Backups;

namespace MacroDeckHost.Tests.UnitTests.Backups;

[TestFixture]
public class BackupRecoveryKeysTests
{
	[Test]
	public void RoundTripsAnExportedKeyBackToTheSameBytes()
	{
		var key = RandomNumberGenerator.GetBytes(BackupRecoveryKeys.KeyBytes);

		Assert.That(Parse(BackupRecoveryKeys.Export(key)), Is.EqualTo(key));
	}

	[Test]
	public void ParsesAPasteWithDifferentCasingNoSeparatorsAndSurroundingWhitespace()
	{
		var key = RandomNumberGenerator.GetBytes(BackupRecoveryKeys.KeyBytes);
		var exported = BackupRecoveryKeys.Export(key);

		Assert.That(Parse("  \n\t" + exported.Replace("-", string.Empty).ToLowerInvariant() + "  \n"), Is.EqualTo(key));
	}

	[Test]
	public void ParsesOAndIAndLTypedInPlaceOfZeroAndOne()
	{
		var key = RandomNumberGenerator.GetBytes(BackupRecoveryKeys.KeyBytes);
		var confused = new string([
			.. BackupRecoveryKeys.Export(key)
				.Select((ch, index) => ch switch
				{
					'0' => 'O',
					'1' => index % 2 == 0 ? 'I' : 'L',
					_ => ch
				})
		]);

		Assert.That(Parse(confused), Is.EqualTo(key));
	}

	// Crockford indices of M,D,B,K,1 are 20,13,11,19,1, so these leading bytes make the encoded key start
	// with the very characters used as the format prefix.
	[Test]
	public void ParsesAKeyWhoseOwnEncodingStartsWithThePrefixCharacters()
	{
		var key = new byte[BackupRecoveryKeys.KeyBytes];
		key[0] = 0xA3;
		key[1] = 0x57;
		key[2] = 0x30;
		key[3] = 0x80;

		var withoutPrefix = BackupRecoveryKeys.Export(key)["MDBK1-".Length..].Replace("-", string.Empty);

		Assert.That(Parse(withoutPrefix), Is.EqualTo(key));
	}

	[Test]
	public void RefusesATranscriptionErrorInsteadOfReturningAnotherKey()
	{
		var exported = BackupRecoveryKeys.Export(RandomNumberGenerator.GetBytes(BackupRecoveryKeys.KeyBytes))
			.ToCharArray();
		exported[6] = exported[6] == '0' ? '1' : '0';

		Assert.That(BackupRecoveryKeys.TryParse(new string(exported), out _), Is.False);
	}

	[TestCase(null)]
	[TestCase("")]
	[TestCase("   \n\t")]
	[TestCase("!!! @@@ ### ???")]
	public void RefusesTextThatIsNotAKeyInsteadOfThrowing(string? text)
	{
		Assert.That(BackupRecoveryKeys.TryParse(text, out _), Is.False);
	}

	private static byte[] Parse(string text)
	{
		Assert.That(BackupRecoveryKeys.TryParse(text, out var key), Is.True);

		return key;
	}
}
