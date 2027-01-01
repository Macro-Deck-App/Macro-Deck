using System.Security.Claims;
using MacroDeckHost.Application.Mcp;
using MacroDeckHost.Application.Mcp.Assets;
using MacroDeckHost.Application.Secrets;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Infrastructure.Mcp;
using MacroDeckHost.Auth;
using MacroDeckHost.Mcp.Tools;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace MacroDeckHost.Mcp;

public static class McpServerSetup
{
	public static void AddMacroDeckMcp(this IServiceCollection services)
	{
		services.AddHttpContextAccessor();
		services.AddSingleton<McpConnectionRegistry>();
		services.AddSingleton<IMcpConnections>(provider => provider.GetRequiredService<McpConnectionRegistry>());
		services.AddSingleton<IMcpNetworkAccess, McpNetworkAccess>();
		services.AddScoped<McpTextResolver>();
		services.AddScoped<McpConfirmationText>();
		services.AddScoped<McpConfirmationGate>();
		services.AddSingleton<IMcpSecretEntryStore, McpSecretEntryStore>();
		services.AddSingleton<IMcpConfirmationStore, McpConfirmationStore>();
		services.AddSingleton<IMcpExecutionRegistry, McpExecutionRegistry>();
		services.AddSingleton<IMcpProtectedReferences, McpProtectedReferences>();
		services.AddSingleton<IMcpVariableWriteGuard, McpVariableWriteGuard>();
		services.AddSingleton<IMcpStateStore, McpStateStore>();
		services.AddScoped<IMcpSecretHolders, McpSecretHolders>();
		services.AddScoped<IMcpSecretLedger, McpSecretLedger>();
		services.AddScoped<IMcpJournal, McpJournal>();
		services.AddScoped<IMcpEntityStore, McpEntityStore>();
		services.AddScoped<IMcpRiskPolicy, McpRiskPolicy>();
		services.AddSingleton<IMcpRunInspector, McpRunInspector>();
		services.AddSingleton<IMcpPictureReader, McpPictureReader>();
		services.AddSingleton<IMcpImageStore, McpImageStore>();
		services.AddSingleton<IMcpIconArchive, McpIconArchive>();
		services.AddScoped<IMcpAssetChanges, McpIconChanges>();
		services.AddScoped<IMcpAssetChanges, McpThemeChanges>();
		services.AddScoped<IThemeAssetHolders, McpThemeAssetHolders>();
		services.AddScoped<McpAssetItems>();
		services.AddScoped<IMcpChangeSet, McpChangeSet>();
		services.AddHostedService<McpDeferredScrubService>();
		services.AddHostedService<McpConfirmationNotifier>();
		services.AddScoped<SecretScrubDeferral>();

		services.AddMcpServer(options =>
			{
				options.ServerInfo = new Implementation
				{
					Name = McpContract.ServerName,
					Version = typeof(McpServerSetup).Assembly.GetName().Version?.ToString() ?? "0.0.0"
				};
			})
			.WithHttpTransport(options =>
			{
				// Clients before the 2026-07-28 revision need a session to receive elicitation requests;
				// later clients are stateless and get elicitation as multi round-trip results instead.
				options.SessionMode = HttpServerSessionMode.StatefulForInitializeClients;
			})
			.WithMessageFilters(filters => filters.AddIncomingFilter(next => async (context, cancellationToken) =>
			{
				// Before next so a revoke finds a long first call; after next because initialize sets the client info.
				TrackClient(context.Services, context.Server, context.User);
				await next(context, cancellationToken);
				TrackClient(context.Services, context.Server, context.User);
			}))
			.WithTools<McpCatalogTools>(McpJson.Options)
			.WithTools<McpEntityTools>(McpJson.Options)
			.WithTools<McpSecretTools>(McpJson.Options)
			.WithTools<McpWriteTools>(McpJson.Options)
			.WithTools<McpImageTools>(McpJson.Options)
			.WithTools<McpRunTools>(McpJson.Options);
	}

	private static void TrackClient(IServiceProvider? services, McpServer server, ClaimsPrincipal? user)
	{
		var registry = services?.GetService<McpConnectionRegistry>();
		if (registry is null || !Guid.TryParse(user?.FindFirst(McpClaimTypes.TokenId)?.Value, out var tokenId))
		{
			return;
		}

		var name = server.ClientInfo?.Name;
		var version = server.ClientInfo?.Version;
		if (server.SessionId is { } sessionId)
		{
			registry.Touch(sessionId, name, version);
		}
		else
		{
			var request = services?.GetService<IHttpContextAccessor>()?.HttpContext;
			var remote = request is null || !LoopbackConnection.IsLocalRequest(request);
			if (!remote || services?.GetService<IMcpNetworkAccess>()?.Allowed == true)
			{
				registry.TouchStateless(tokenId, remote, name, version);
			}
		}
	}

	public static IApplicationBuilder UseMcpRequestGuard(this IApplicationBuilder app)
	{
		return app.UseWhen(context => McpPaths.IsMcpRequest(context.Request.Path),
			branch => branch.Use(async (context, next) =>
			{
				if (McpRequestGuard.Refusal(context) is { } status)
				{
					context.Response.StatusCode = status;
					return;
				}

				await next(context);
			}));
	}

	public static IApplicationBuilder UseMcpSessionBinding(this IApplicationBuilder app)
	{
		return app.UseWhen(context => McpPaths.IsTransportRequest(context.Request.Path),
			branch => branch.UseMiddleware<McpSessionBindingMiddleware>());
	}

	public static void MapMacroDeckMcp(this IEndpointRouteBuilder endpoints)
	{
		endpoints.MapMcp(McpPaths.Endpoint).RequireAuthorization(AuthPolicies.Mcp);
		endpoints.MapMcpSecretEntryPage();
		endpoints.MapMcpConfirmationPage();
		endpoints.MapMcpImageUploadPage();
	}
}
