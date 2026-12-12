using MacroDeckHost.Application.Store.Model;
using MacroDeckHost.Application.Store.Reviews;
using MacroDeckHost.Application.Ui.Transport.Messages.Store;
using Microsoft.AspNetCore.Mvc;

namespace MacroDeckHost.Api.Controllers;

[ApiController]
[Route("api/store")]
public class StoreReviewsController : ControllerBase
{
	private readonly IStoreReviewService _reviews;
	private readonly IStoreRatingPromptService _ratingPrompt;
	private readonly IStoreReviewAvatarProxy _avatars;

	public StoreReviewsController(
		IStoreReviewService reviews,
		IStoreRatingPromptService ratingPrompt,
		IStoreReviewAvatarProxy avatars)
	{
		_reviews = reviews;
		_ratingPrompt = ratingPrompt;
		_avatars = avatars;
	}

	[HttpGet("ratings")]
	public async Task<ActionResult<GetStoreRatingsResponse>> GetRatings([FromQuery] string? ids, CancellationToken ct)
	{
		var packageIds = ParseIds(ids);
		if (packageIds.Count > StorePlatformOptions.MaxIdsPerRequest)
		{
			return BadRequest();
		}

		return packageIds.Count == 0
			? new GetStoreRatingsResponse { Available = true }
			: await _reviews.GetRatings(packageIds, ct);
	}

	[HttpGet("installs")]
	public async Task<ActionResult<GetStoreInstallsResponse>> GetInstalls([FromQuery] string? ids, CancellationToken ct)
	{
		var packageIds = ParseIds(ids);
		if (packageIds.Count > StorePlatformOptions.MaxIdsPerRequest)
		{
			return BadRequest();
		}

		return packageIds.Count == 0
			? new GetStoreInstallsResponse { Available = true }
			: await _reviews.GetInstalls(packageIds, ct);
	}

	[HttpGet("quality-scores")]
	public async Task<ActionResult<GetStoreQualityScoresResponse>> GetQualityScores(
		[FromQuery] string? ids,
		CancellationToken ct)
	{
		var packageIds = ParseIds(ids);
		if (packageIds.Count > StorePlatformOptions.MaxIdsPerRequest)
		{
			return BadRequest();
		}

		return packageIds.Count == 0
			? new GetStoreQualityScoresResponse { Available = true }
			: await _reviews.GetQualityScores(packageIds, ct);
	}

	[HttpGet("catalog/{kind}/{id}/rating")]
	public Task<GetStoreRatingResponse> GetRating(StoreExtensionKind kind, string id, CancellationToken ct)
	{
		return _reviews.GetRating(kind, id, ct);
	}

	[HttpGet("catalog/{kind}/{id}/reviews")]
	public Task<GetStoreReviewsResponse> GetReviews(
		StoreExtensionKind kind,
		string id,
		CancellationToken ct,
		[FromQuery] int page = 1,
		[FromQuery] int pageSize = 20,
		[FromQuery] StoreReviewSortOrder sort = StoreReviewSortOrder.Newest,
		[FromQuery] int? rating = null)
	{
		return _reviews.GetReviews(kind, id, page, pageSize, sort, rating, ct);
	}

	[HttpGet("catalog/{kind}/{id}/reviews/me")]
	public Task<GetStoreOwnReviewResponse> GetOwnReview(StoreExtensionKind kind, string id, CancellationToken ct)
	{
		return _reviews.GetOwnReview(kind, id, ct);
	}

	[HttpPut("catalog/{kind}/{id}/reviews/me")]
	public Task<StoreOwnReviewWriteResponse> PutOwnReview(
		StoreExtensionKind kind,
		string id,
		PutStoreOwnReviewRequest body,
		CancellationToken ct)
	{
		return _reviews.PutOwnReview(kind, id, body, ct);
	}

	[HttpDelete("catalog/{kind}/{id}/reviews/me")]
	public Task<StoreOwnReviewWriteResponse> DeleteOwnReview(StoreExtensionKind kind, string id, CancellationToken ct)
	{
		return _reviews.DeleteOwnReview(kind, id, ct);
	}

	[HttpPost("catalog/{kind}/{id}/report")]
	public Task<StoreReportResponse> ReportEntry(
		StoreExtensionKind kind,
		string id,
		ReportStoreContentRequest body,
		CancellationToken ct)
	{
		return _reviews.ReportEntry(kind, id, body, ct);
	}

	[HttpPost("catalog/{kind}/{id}/reviews/{reviewId:guid}/report")]
	public Task<StoreReportResponse> ReportReview(
		StoreExtensionKind kind,
		string id,
		Guid reviewId,
		ReportStoreContentRequest body,
		CancellationToken ct)
	{
		return _reviews.ReportReview(kind, id, reviewId, body, ct);
	}

	[HttpGet("rating-prompt")]
	public Task<GetStoreRatingPromptResponse> GetRatingPrompt(CancellationToken ct)
	{
		return _ratingPrompt.GetPrompt(ct);
	}

	[HttpPost("rating-prompt/shown")]
	public async Task<IActionResult> MarkRatingPromptShown(MarkStoreRatingPromptShownRequest body, CancellationToken ct)
	{
		await _ratingPrompt.MarkShown(body.Kind, body.Id, ct);
		return NoContent();
	}

	[HttpGet("creator-guidelines")]
	public Task<GetStoreCreatorGuidelinesResponse> GetCreatorGuidelines(CancellationToken ct)
	{
		return _reviews.GetCreatorGuidelines(ct);
	}

	[HttpGet("review-avatars")]
	public async Task<IActionResult> GetAvatar([FromQuery] string? src, CancellationToken ct)
	{
		if (await _avatars.Fetch(src, ct) is not { } avatar)
		{
			return NotFound();
		}

		Response.Headers.Append("X-Content-Type-Options", "nosniff");
		Response.Headers.CacheControl = "private, max-age=3600";
		return File(avatar.Content, avatar.ContentType);
	}

	private static List<string> ParseIds(string? ids)
	{
		return (ids ?? string.Empty)
			.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Distinct(StringComparer.Ordinal)
			.ToList();
	}
}
