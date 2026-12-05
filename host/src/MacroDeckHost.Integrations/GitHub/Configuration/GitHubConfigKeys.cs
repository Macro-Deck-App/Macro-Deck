namespace MacroDeckHost.Integrations.GitHub.Configuration;

// Stored config keys of a GitHub account entry; renaming one orphans what users already saved.
internal static class GitHubConfigKeys
{
	public const string Name = "name";

	public const string Method = "method";

	public const string Token = "token";

	public const string PrivateRepositories = "privateRepositories";

	public const string WriteActions = "writeActions";

	public const string SecurityAlerts = "securityAlerts";

	public const string Projects = "projects";

	public const string EnterpriseUrl = "enterpriseUrl";

	public const string ClientId = "clientId";

	public const string Login = "login";

	public const string Scopes = "scopes";

	public const string TokenKind = "tokenKind";

	public const string Repositories = "repositories";

	public const string Workflows = "workflows";

	public const string WorkflowRepository = "repository";

	public const string WorkflowFile = "workflow";

	public const string RefreshMultiplier = "refreshMultiplier";

	public const string VariableKey = "variableKey";

	public const string DeviceMethod = "device";

	public const string TokenMethod = "token";

	public const string KeepMethod = "keep";
}
