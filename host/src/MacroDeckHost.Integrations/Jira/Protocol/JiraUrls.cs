using System.Globalization;
using MacroDeckHost.Integrations.Jira.Configuration;

namespace MacroDeckHost.Integrations.Jira.Protocol;

internal static class JiraUrls
{
	public static Uri Issue(Uri site, string key)
	{
		return new Uri($"{JiraSite.Origin(site)}/browse/{Uri.EscapeDataString(key)}");
	}

	public static Uri Project(Uri site, string key)
	{
		return new Uri($"{JiraSite.Origin(site)}/browse/{Uri.EscapeDataString(key)}");
	}

	public static Uri Board(Uri site, long boardId)
	{
		return new Uri(string.Create(CultureInfo.InvariantCulture,
			$"{JiraSite.Origin(site)}/secure/RapidBoard.jspa?rapidView={boardId}"));
	}

	public static Uri Search(Uri site, string jql)
	{
		return new Uri($"{JiraSite.Origin(site)}/issues/?jql={Uri.EscapeDataString(jql)}");
	}
}
