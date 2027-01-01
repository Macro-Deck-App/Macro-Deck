using System.Reflection;
using System.Text.Json;
using Newtonsoft.Json.Linq;
using SuchByte.MacroDeck.Language;
using SuchByte.MacroDeck.Services;
using SuchByte.MacroDeck.Utils;

namespace MacroDeck.Tests;

[TestFixture]
public class MacroDeck3UpgradeTests
{
    private const string OfficialUrl =
        "https://github.com/Macro-Deck-App/Macro-Deck/releases/download/v3.1.3/Macro.Deck_3.1.3_x64-setup.exe";

    [Test]
    public void ReadsVersionAndInstallerFromTheReleaseFeed()
    {
        var release = MacroDeck3UpgradeService.ParseManifest(Manifest(OfficialUrl));

        Assert.That(release.Version, Is.EqualTo("3.1.3"));
        Assert.That(release.InstallerUrl.AbsoluteUri, Is.EqualTo(OfficialUrl));
    }

    [TestCase("http://github.com/Macro-Deck-App/Macro-Deck/releases/download/v1/a-setup.exe")]
    [TestCase("https://github.com.example.com/Macro-Deck-App/Macro-Deck/releases/download/v1/a-setup.exe")]
    [TestCase("https://github.com/someone/else/releases/download/v1/a-setup.exe")]
    [TestCase("https://github.com/Macro-Deck-App/Macro-Deck/releases/download/../../../../x/y-setup.exe")]
    [TestCase("https://github.com/Macro-Deck-App/Macro-Deck/releases/download/v1/a.msi")]
    [TestCase("")]
    public void RefusesInstallersFromElsewhere(string url)
    {
        Assert.Throws<InvalidOperationException>(() => MacroDeck3UpgradeService.ParseManifest(Manifest(url)));
    }

    [Test]
    public void RefusesAnUnsignedInstaller()
    {
        Assert.That(AuthenticodeVerifier.IsSignedBy(typeof(MacroDeck3UpgradeTests).Assembly.Location, "Manuel Mayer"),
            Is.False);
    }

    [Test]
    public void AcceptsOnlyTheExpectedPublisherAndAnUntouchedFile()
    {
        // Ships with the .NET SDK and carries an embedded Microsoft signature.
        var signed = typeof(object).Assembly.Location;
        Assert.That(AuthenticodeVerifier.IsSignedBy(signed, ".NET"), Is.True);
        Assert.That(AuthenticodeVerifier.IsSignedBy(signed, "Manuel Mayer"), Is.False);

        var tampered = Path.Combine(TestContext.CurrentContext.WorkDirectory, "tampered.dll");
        var bytes = File.ReadAllBytes(signed);
        bytes[bytes.Length / 2] ^= 0xFF;
        File.WriteAllBytes(tampered, bytes);
        Assert.That(AuthenticodeVerifier.IsSignedBy(tampered, ".NET"), Is.False);
    }

    [Test]
    public void EveryLanguageTranslatesTheUpgradeTexts()
    {
        var keys = typeof(Strings).GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Select(x => x.Name)
            .Where(x => x.StartsWith("Upgrade") || x.StartsWith("StoreClosed"))
            .ToArray();
        var assembly = typeof(Strings).Assembly;
        var resources = assembly.GetManifestResourceNames()
            .Where(x => x.Contains(".Resources.Languages.") && !x.EndsWith(".English.json"))
            .ToArray();

        Assert.That(keys, Is.Not.Empty);
        Assert.That(resources, Is.Not.Empty);
        foreach (var resource in resources)
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);
            var translation = JObject.Parse(reader.ReadToEnd());
            Assert.That(keys.Where(x => string.IsNullOrWhiteSpace((string?)translation[x])), Is.Empty, resource);
        }
    }

    private static JsonElement Manifest(string url)
    {
        return JsonSerializer.SerializeToElement(new Dictionary<string, object>
        {
            ["version"] = "3.1.3",
            ["platforms"] = new Dictionary<string, object>
            {
                ["windows-x86_64"] = new { url }
            }
        });
    }
}
