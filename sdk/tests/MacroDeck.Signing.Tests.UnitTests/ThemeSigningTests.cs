using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using MacroDeck.Plugin.Packaging.Manifest;
using MacroDeck.Signing.Certificates;
using MacroDeck.Signing.Keys;
using MacroDeck.Signing.Packages;
using MacroDeck.Signing.TestSupport;

namespace MacroDeck.Signing.Tests.UnitTests;

[TestFixture]
internal sealed class ThemeSigningTests
{
	private const int MaxEntries = 512;
	private const int MaxManifestBytes = 256 * 1024;

	private static readonly IPluginManifestReader _manifestReader = new PluginManifestReader();

	private string _directory = null!;

	[SetUp]
	public void SetUp()
	{
		_directory = Directory.CreateTempSubdirectory("macrodeck-theme-signing-").FullName;
	}

	[TearDown]
	public void TearDown()
	{
		if (Directory.Exists(_directory))
		{
			Directory.Delete(_directory, true);
		}
	}

	[TestCase(false)]
	[TestCase(true)]
	public async Task A_theme_signs_and_then_verifies_as_a_theme(bool withIssuer)
	{
		var signed = await Sign(CreateTheme(1, 0), withIssuer);

		var verified = await Verify(signed.Output);

		Assert.Multiple(() =>
		{
			Assert.That(signed.Result.Success, Is.True, signed.Result.Message);
			Assert.That(verified.Success, Is.True, verified.Message);
			Assert.That(verified.Format, Is.EqualTo(SignablePackageFormat.Theme));
		});
	}

	[Test]
	public async Task A_theme_with_a_changed_picture_fails_verification()
	{
		var signed = await Sign(CreateTheme(1, 0), false);
		PackageArchiveFixtures.ReplaceEntry(signed.Output, "assets/0.png", "image-X");

		var verified = await Verify(signed.Output);

		Assert.That(verified.Error, Is.EqualTo(SigningError.FileDigestMismatch));
	}

	[TestCase("author")]
	[TestCase("version")]
	[TestCase("name")]
	public async Task A_theme_with_changed_attribution_fails_verification(string property)
	{
		var signed = await Sign(CreateTheme(1, 0), false);
		var manifest = JsonNode.Parse(PackageArchiveFixtures.ReadEntryText(signed.Output, "manifest.json"))!;
		manifest[property] = "changed";
		PackageArchiveFixtures.WriteEntryText(signed.Output, "manifest.json", manifest.ToJsonString());

		var verified = await Verify(signed.Output);

		Assert.That(verified.Error, Is.EqualTo(SigningError.SignatureInvalid));
	}

	[TestCase(false, MaxEntries - 3)]
	[TestCase(true, MaxEntries - 5)]
	public async Task A_theme_may_fill_the_entry_bound_once_signed_but_not_exceed_it(bool withIssuer, int pictures)
	{
		var full = await Sign(CreateTheme(pictures, 0), withIssuer);
		var over = await Sign(CreateTheme(pictures + 1, 0), withIssuer);
		var verified = await Verify(full.Output);

		Assert.Multiple(() =>
		{
			Assert.That(full.Result.Success, Is.True, full.Result.Message);
			Assert.That(verified.Success, Is.True, verified.Message);
			Assert.That(over.Result.Error, Is.EqualTo(SigningError.TooManyEntries));
		});
	}

	[Test]
	public async Task The_verifier_refuses_a_theme_above_the_entry_bound()
	{
		var verified = await Verify(CreateTheme(MaxEntries, 0));

		Assert.That(verified.Error, Is.EqualTo(SigningError.TooManyEntries));
	}

	[Test]
	public async Task A_theme_manifest_above_its_bound_is_refused_by_signer_and_verifier()
	{
		var package = CreateTheme(1, MaxManifestBytes);

		var signed = await Sign(package, false);
		var verified = await Verify(package);

		Assert.Multiple(() =>
		{
			Assert.That(signed.Result.Error, Is.EqualTo(SigningError.ManifestTooLarge));
			Assert.That(verified.Error, Is.EqualTo(SigningError.ManifestTooLarge));
		});
	}

	private string CreateTheme(int pictures, int padding)
	{
		var files = Enumerable.Range(0, pictures)
			.Select(index => new PackageArchiveFixtures.DeclaredFile($"assets/{index}.png", $"image-{index}"))
			.ToList();
		var manifest = new JsonObject
		{
			["formatVersion"] = 1,
			["id"] = "midnight",
			["name"] = "Midnight",
			["author"] = "Jane Doe",
			["version"] = "1.0.0",
			["description"] = new string('x', padding),
			["files"] = new JsonArray(files.Select(file => (JsonNode)new JsonObject
				{
					["path"] = file.Path,
					["sha256"] = "sha256:" + PackageArchiveFixtures.Sha256Hex(file.Content),
					["size"] = Encoding.UTF8.GetByteCount(file.Content)
				})
				.ToArray())
		};

		var path = Path.Combine(_directory, $"{Guid.NewGuid():N}.macroDeckTheme");
		using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
		Write(archive, "manifest.json", manifest.ToJsonString());
		foreach (var file in files)
		{
			Write(archive, file.Path, file.Content);
		}

		return path;
	}

	private static void Write(ZipArchive archive, string name, string content)
	{
		using var stream = archive.CreateEntry(name, CompressionLevel.Fastest).Open();
		stream.Write(Encoding.UTF8.GetBytes(content));
	}

	private async Task<(PackageSignResult Result, string Output)> Sign(string package, bool withIssuer)
	{
		var issuer = withIssuer ? TestPki.IssueIssuer() : null;
		var certificate = TestPki.IssueCertificate(issuer: issuer);
		var chain = SigningCertificateChain.Verify(certificate.CertificateBytes,
			certificate.CertificateSignatureBytes,
			issuer?.CertificateBytes,
			issuer?.CertificateSignatureBytes,
			TestPki.Root.PublicKey,
			SigningCertificateChain.PackageKeyUsage);
		Assert.That(chain.Success, Is.True, chain.Message);
		using var signer = SigningMaterial.Create(certificate.PrivateKey, chain.TrustedCertificate!.Certificate)
			.Material!;

		var output = Path.Combine(_directory, "signed-" + Path.GetFileName(package));
		var result = await PackageSigner.SignAsync(package,
			output,
			signer,
			certificate.CertificateBytes,
			certificate.CertificateSignatureBytes,
			issuer?.CertificateBytes,
			issuer?.CertificateSignatureBytes,
			_manifestReader);
		return (result, output);
	}

	private static Task<PackageVerifyResult> Verify(string path)
	{
		return PackageVerifier.VerifyAsync(path, _manifestReader, TestPki.Root.PublicKey);
	}
}
