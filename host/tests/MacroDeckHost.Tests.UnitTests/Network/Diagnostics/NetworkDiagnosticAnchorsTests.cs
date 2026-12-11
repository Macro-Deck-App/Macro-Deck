using System.Text.RegularExpressions;
using MacroDeckHost.Application.Network.Diagnostics;

namespace MacroDeckHost.Tests.UnitTests.Network.Diagnostics;

[TestFixture]
internal sealed partial class NetworkDiagnosticAnchorsTests
{
	[Test]
	public void Every_learn_more_link_opens_a_section_the_user_guide_has()
	{
		var slugs = File.ReadLines(TroubleshootingGuidePath())
			.Where(line => line.StartsWith("## ", StringComparison.Ordinal))
			.Select(line => Slug(line[3..]))
			.ToHashSet(StringComparer.Ordinal);

		Assert.That(NetworkDiagnosticAnchors.All.Where(anchor => !slugs.Contains(anchor)), Is.Empty);
	}

	private static string Slug(string heading)
	{
		return NotSlugCharacters().Replace(heading.Trim().ToLowerInvariant(), string.Empty).Replace(' ', '-');
	}

	[GeneratedRegex("[^a-z0-9 -]")]
	private static partial Regex NotSlugCharacters();

	private static string TroubleshootingGuidePath()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null)
		{
			if (File.Exists(Path.Combine(directory.FullName, "MacroDeck.slnx")))
			{
				return Path.Combine(directory.FullName,
					"docs",
					"src",
					"content",
					"docs",
					"guide",
					"troubleshooting.md");
			}

			directory = directory.Parent;
		}

		throw new InvalidOperationException("Could not locate the repository root above the test output directory.");
	}
}
