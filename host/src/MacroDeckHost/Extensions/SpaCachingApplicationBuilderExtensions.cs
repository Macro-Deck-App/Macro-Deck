using Microsoft.Net.Http.Headers;

namespace MacroDeckHost.Extensions;

public static class SpaCachingApplicationBuilderExtensions
{
	private const string DesktopFrameAncestors = "frame-ancestors 'none'";

	private const string DesktopPath = "/admin";

	public static IApplicationBuilder UseSpaShellNoCache(this IApplicationBuilder app)
	{
		return app.Use(async (context, next) =>
		{
			var desktop = context.Request.Path.StartsWithSegments(DesktopPath);
			context.Response.OnStarting(() =>
			{
				var response = context.Response;
				if (StaticAssetCachePolicy.IsHtmlContentType(response.ContentType)
					&& !response.Headers.ContainsKey(HeaderNames.CacheControl))
				{
					response.Headers.CacheControl = StaticAssetCachePolicy.NoCache;
				}

				// A plugin page framed in the desktop UI may navigate its own frame; it must never land on the
				// desktop UI, whose origin the desktop shell trusts.
				if (StaticAssetCachePolicy.IsHtmlContentType(response.ContentType)
					&& desktop
					&& !response.Headers.ContainsKey(HeaderNames.ContentSecurityPolicy))
				{
					response.Headers.ContentSecurityPolicy = DesktopFrameAncestors;
				}

				return Task.CompletedTask;
			});
			await next();
		});
	}

	public static StaticFileOptions CreateSpaStaticFileOptions()
	{
		return new StaticFileOptions
		{
			OnPrepareResponse = context =>
			{
				var cacheControl = StaticAssetCachePolicy.ResolveForFile(context.File.Name);
				if (cacheControl is not null)
				{
					context.Context.Response.Headers.CacheControl = cacheControl;
				}
			}
		};
	}
}
