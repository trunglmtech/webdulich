using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Tiếp nhận bài review địa điểm do khách du lịch gửi (UC-13).
/// Luôn khởi tạo thực thể qua <see cref="Place.CreateTouristReview"/> để khóa cứng bất biến INV-4
/// (<c>OwnerType = "tourist"</c>, <c>ApprovalStatus = "pending"</c>, <c>IsPublished = false</c>).
/// </summary>
public sealed partial class TouristPostService : ITouristPostService
{
    private const int SummaryMaxLength = 300;
    private static readonly EmailAddressAttribute EmailValidator = new();

    private readonly ApplicationDbContext _db;
    private readonly ISlugService _slugService;
    private readonly IFileUploadService _fileUploadService;
    private readonly ILogger<TouristPostService> _logger;

    public TouristPostService(
        ApplicationDbContext db,
        ISlugService slugService,
        IFileUploadService fileUploadService,
        ILogger<TouristPostService> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _slugService = slugService ?? throw new ArgumentNullException(nameof(slugService));
        _fileUploadService = fileUploadService ?? throw new ArgumentNullException(nameof(fileUploadService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<int> SubmitAsync(SubmitReviewViewModel model, string? userId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(model);

        var title = model.Title?.Trim() ?? string.Empty;
        if (title.Length is < SubmitReviewViewModel.TitleMinLength or > SubmitReviewViewModel.TitleMaxLength)
        {
            throw new TouristPostValidationException(
                nameof(SubmitReviewViewModel.Title),
                "Tiêu đề phải từ 10 đến 150 ký tự.");
        }

        var content = model.Content?.Trim() ?? string.Empty;
        if (content.Length is < SubmitReviewViewModel.ContentMinLength or > SubmitReviewViewModel.ContentMaxLength)
        {
            throw new TouristPostValidationException(
                nameof(SubmitReviewViewModel.Content),
                "Nội dung đánh giá phải từ 50 đến 2000 ký tự.");
        }

        if (!model.Rating.HasValue || model.Rating.Value is < SubmitReviewViewModel.RatingMin or > SubmitReviewViewModel.RatingMax)
        {
            throw new TouristPostValidationException(
                nameof(SubmitReviewViewModel.Rating),
                "Điểm đánh giá phải từ 1 đến 5 sao.");
        }

        var rating = model.Rating.Value;

        if (!RegionLabels.TryParse(model.Region, out var regionType))
        {
            throw new TouristPostValidationException(
                nameof(SubmitReviewViewModel.Region),
                "Khu vực không hợp lệ. Vui lòng chọn một trong 4 khu vực của Nha Trang.");
        }

        var authorName = model.AuthorName?.Trim() ?? string.Empty;
        if (authorName.Length is < SubmitReviewViewModel.AuthorNameMinLength or > SubmitReviewViewModel.AuthorNameMaxLength)
        {
            throw new TouristPostValidationException(
                nameof(SubmitReviewViewModel.AuthorName),
                "Tên người gửi phải từ 3 đến 100 ký tự.");
        }

        var authorEmail = string.IsNullOrWhiteSpace(model.AuthorEmail) ? null : model.AuthorEmail.Trim();
        if (authorEmail is not null)
        {
            if (authorEmail.Length > SubmitReviewViewModel.AuthorEmailMaxLength || !EmailValidator.IsValid(authorEmail))
            {
                throw new TouristPostValidationException(
                    nameof(SubmitReviewViewModel.AuthorEmail),
                    "Địa chỉ email không hợp lệ.");
            }
        }

        if (!model.CategoryId.HasValue || model.CategoryId.Value <= 0)
        {
            throw new TouristPostValidationException(
                nameof(SubmitReviewViewModel.CategoryId),
                "Vui lòng chọn danh mục địa điểm hợp lệ.");
        }

        var categoryId = model.CategoryId.Value;
        var categoryExists = await _db.Categories
            .AsNoTracking()
            .AnyAsync(c => c.Id == categoryId, ct);

        if (!categoryExists)
        {
            throw new TouristPostValidationException(
                nameof(SubmitReviewViewModel.CategoryId),
                "Danh mục địa điểm không tồn tại.");
        }

        var createdByUserId = await ResolveCreatedByUserIdAsync(userId, ct);

        string? imageUrl = null;
        if (model.ImageFile is not null)
        {
            var uploadResult = await _fileUploadService.SavePlaceImageAsync(model.ImageFile, ct);
            if (!uploadResult.Succeeded)
            {
                throw new TouristPostValidationException(
                    nameof(SubmitReviewViewModel.ImageFile),
                    uploadResult.ErrorMessage ?? "Tệp ảnh không hợp lệ.");
            }

            imageUrl = uploadResult.RelativeUrl;
        }

        var slug = await _slugService.GenerateUniquePlaceSlugAsync(title, ct);
        var summary = BuildSummary(content);
        var address = $"{RegionLabels.GetLabel(regionType)}, Khánh Hòa";

        // BẮT BUỘC khởi tạo qua Place.CreateTouristReview để khóa cứng INV-4:
        // OwnerType = "tourist", ApprovalStatus = "pending", IsPublished = false,
        // IsFeatured = false, ViewCount = 0, DonationTotal = 0, BoostUntil = null.
        var place = Place.CreateTouristReview(
            name: title,
            slug: slug,
            summary: summary,
            description: content,
            address: address,
            authorName: authorName,
            authorEmail: authorEmail,
            rating: rating,
            region: regionType,
            categoryId: categoryId,
            createdByUserId: createdByUserId,
            imageUrl: imageUrl);

        _db.Places.Add(place);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Tourist review {PlaceId} created in pending status (Region={Region}, CategoryId={CategoryId}, CreatedByUserId={CreatedByUserId}).",
            place.Id,
            place.Region,
            place.CategoryId,
            place.CreatedByUserId);

        return place.Id;
    }

    private async Task<int> ResolveCreatedByUserIdAsync(string? userId, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(userId) && int.TryParse(userId, out var parsedUserId) && parsedUserId > 0)
        {
            var exists = await _db.Users
                .AsNoTracking()
                .AnyAsync(u => u.Id == parsedUserId, ct);
            if (exists)
            {
                return parsedUserId;
            }
        }

        // Khách vãng lai chưa đăng nhập: gán CreatedByUserId về tài khoản admin mặc định
        // để giữ toàn vẹn khóa ngoại NOT NULL trên bảng Places (mô hình đúng 3 bảng).
        var defaultAdminId = await _db.Users
            .AsNoTracking()
            .Where(u => u.Username == DbSeeder.AdminUsername)
            .Select(u => (int?)u.Id)
            .FirstOrDefaultAsync(ct);

        if (defaultAdminId.HasValue)
        {
            return defaultAdminId.Value;
        }

        var fallbackAdminId = await _db.Users
            .AsNoTracking()
            .Where(u => u.Role == "Admin")
            .OrderBy(u => u.Id)
            .Select(u => (int?)u.Id)
            .FirstOrDefaultAsync(ct);

        if (fallbackAdminId.HasValue)
        {
            return fallbackAdminId.Value;
        }

        throw new InvalidOperationException(
            "Không tìm thấy tài khoản quản trị mặc định để lưu bài đánh giá của khách vãng lai.");
    }

    private static string BuildSummary(string content)
    {
        var collapsed = WhitespaceRegex().Replace(content, " ").Trim();
        if (collapsed.Length <= SummaryMaxLength)
        {
            return collapsed;
        }

        var truncated = collapsed[..(SummaryMaxLength - 3)].TrimEnd();
        return truncated + "...";
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();
}
