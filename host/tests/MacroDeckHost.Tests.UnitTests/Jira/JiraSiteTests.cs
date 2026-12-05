using MacroDeckHost.Integrations.Jira.Configuration;

namespace MacroDeckHost.Tests.UnitTests.Jira;

[TestFixture]
internal sealed class JiraSiteTests
{
	[TestCase("your-team", "https://your-team.atlassian.net/")]
	[TestCase("your-team.atlassian.net", "https://your-team.atlassian.net/")]
	[TestCase("https://your-team.atlassian.net/jira/software/projects?x=1#top", "https://your-team.atlassian.net/")]
	[TestCase("https://jira.example.com:8443/", "https://jira.example.com:8443/")]
	[TestCase("http://localhost:8080/jira", "http://localhost:8080/")]
	[TestCase("http://127.0.0.1:2990", "http://127.0.0.1:2990/")]
	[TestCase("http://[::1]:2990", "http://[::1]:2990/")]
	public void A_site_is_reduced_to_its_origin(string input, string expected)
	{
		Assert.That(JiraSite.TryBuild(input)?.ToString(), Is.EqualTo(expected));
	}

	[TestCase("http://your-team.atlassian.net")]
	[TestCase("ftp://your-team.atlassian.net")]
	[TestCase("https://user:secret@your-team.atlassian.net")]
	[TestCase("not a site")]
	[TestCase("")]
	[TestCase(null)]
	public void Anything_else_is_rejected(string? input)
	{
		Assert.That(JiraSite.TryBuild(input), Is.Null);
	}
}
