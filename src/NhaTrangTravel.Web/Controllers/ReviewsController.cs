using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Reviews;

namespace NhaTrangTravel.Web.Controllers;

/// <summary>
/// Xử lý gửi, cập nhật và xóa đánh giá địa điểm của người dùng đã đăng nhập.
/// </summary>
[Authorize]
public class ReviewsController : Controller
{
    private readonly IReviewService _reviewService;

    public ReviewsController(IReviewService reviewService)
    {
        _reviewService = reviewService ?? throw new ArgumentNullException(nameof(reviewService));
    }

    [HttpPost("/dia-diem/{placeId:int}/danh-gia")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicies.Review)]
    public async Task<IActionResult> Submit(
        int placeId,
        [Bind(nameof(ReviewFormModel.Rating), nameof(ReviewFormModel.Comment))] ReviewFormModel model,
        CancellationToken ct = default)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        var result = await _reviewService.CreateOrUpdateAsync(
            placeId,
            userId.Value,
            model.Rating,
            model.Comment,
            ct);

        switch (result.Status)
        {
            case ReviewSubmitStatus.PlaceNotFound:
                return NotFound();

            case ReviewSubmitStatus.InvalidRating:
            case ReviewSubmitStatus.CommentTooLong:
                TempData["ReviewError"] = result.ErrorMessage ?? "Dữ liệu đánh giá không hợp lệ.";
                return RedirectToPlaceReviews(placeId);

            case ReviewSubmitStatus.Created:
                TempData["ReviewSuccess"] = "Cảm ơn bạn đã gửi đánh giá!";
                return RedirectToPlaceReviews(placeId);

            case ReviewSubmitStatus.Updated:
                TempData["ReviewSuccess"] = "Đánh giá của bạn đã được cập nhật.";
                return RedirectToPlaceReviews(placeId);

            default:
                TempData["ReviewError"] = "Không thể xử lý đánh giá lúc này. Vui lòng thử lại.";
                return RedirectToPlaceReviews(placeId);
        }
    }

    [HttpPost("/dia-diem/{placeId:int}/danh-gia/{reviewId:int}/xoa")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(
        int placeId,
        int reviewId,
        CancellationToken ct = default)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            return Challenge();
        }

        var deleted = await _reviewService.DeleteOwnAsync(placeId, reviewId, userId.Value, ct);
        if (deleted)
        {
            TempData["ReviewSuccess"] = "Đã xóa đánh giá của bạn.";
        }
        else
        {
            TempData["ReviewError"] = "Bạn không có quyền xóa đánh giá này hoặc đánh giá không tồn tại.";
        }

        return RedirectToPlaceReviews(placeId);
    }

    private int? GetCurrentUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out var userId) && userId > 0 ? userId : null;
    }

    private IActionResult RedirectToPlaceReviews(int placeId) =>
        RedirectToAction(
            actionName: nameof(PlacesController.Details),
            controllerName: "Places",
            routeValues: new { id = placeId },
            fragment: "reviews");
}
