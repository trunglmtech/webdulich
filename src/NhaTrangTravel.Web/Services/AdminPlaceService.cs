using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Cài đặt <see cref="IAdminPlaceService"/> dùng EF Core.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>
/// <b>Tạo mới</b>: luôn khởi tạo qua <see cref="Place.CreateAdminPlace"/> để khóa cứng INV-1
/// (<c>OwnerType = "admin"</c>, <c>ApprovalStatus = "approved"</c>). Sinh slug qua <see cref="ISlugService"/>
/// kèm thử lại tối đa 3 lần khi gặp lỗi trùng unique index SQL Server (2601/2627). Nếu lưu CSDL lỗi,
/// tệp ảnh vừa tải lên sẽ được dọn dẹp ngay.
/// </item>
/// <item>
/// <b>Slug khi sửa tên</b>: KHÔNG sinh lại slug khi đổi tên địa điểm để giữ nguyên đường dẫn chia sẻ
/// cũ ổn định và tránh gãy liên kết.
/// </item>
/// <item>
/// <b>Xóa ảnh cũ / ảnh seed</b>: khi cập nhật ảnh mới hoặc xóa địa điểm, hệ thống gọi
/// <see cref="IFileUploadService.TryDeleteUploadedFile"/> — chỉ xóa tệp trong <c>/uploads/places/</c>
/// và tuyệt đối không xóa ảnh seed trong <c>/uploads/seed/</c>.
/// </item>
/// </list>
/// </remarks>
public sealed class AdminPlaceService : IAdminPlaceService
{
    public const int MaxSlugRetryAttempts = 3;
    private const int SqlUniqueIndexViolation = 2601;
    private const int SqlUniqueConstraintViolation = 2627;
    private const int MaxSlugLength = 180;

    private readonly ApplicationDbContext _db;
    private readonly ISlugService _slugService;
    private readonly IFileUploadService _fileUploadService;
    private readonly ILogger<AdminPlaceService> _logger;
    private readonly Func<CancellationToken, Task<int>> _saveChangesAsync;
    private readonly Func<DbUpdateException, bool> _isSlugUniqueViolation;

    [ActivatorUtilitiesConstructor]
    public AdminPlaceService(
        ApplicationDbContext db,
        ISlugService slugService,
        IFileUploadService fileUploadService,
        ILogger<AdminPlaceService> logger)
        : this(db, slugService, fileUploadService, logger, null, null)
    {
    }

    internal AdminPlaceService(
        ApplicationDbContext db,
        ISlugService slugService,
        IFileUploadService fileUploadService,
        ILogger<AdminPlaceService> logger,
        Func<CancellationToken, Task<int>>? saveChangesAsync,
        Func<DbUpdateException, bool>? isSlugUniqueViolation)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _slugService = slugService ?? throw new ArgumentNullException(nameof(slugService));
        _fileUploadService = fileUploadService ?? throw new ArgumentNullException(nameof(fileUploadService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _saveChangesAsync = saveChangesAsync ?? (ct => _db.SaveChangesAsync(ct));
        _isSlugUniqueViolation = isSlugUniqueViolation ?? IsSlugUniqueConstraintViolation;
    }

    public async Task<PagedResult<Place>> GetPagedAsync(AdminPlaceQuery query, CancellationToken ct = default)
    {
        query ??= new AdminPlaceQuery();

        var normalizedPage = Math.Max(query.Page, 1);
        var normalizedPageSize = Math.Clamp(
            query.PageSize <= 0 ? AdminPlaceQuery.DefaultPageSize : query.PageSize,
            1,
            AdminPlaceQuery.MaxPageSize);

        var placesQuery = _db.Places
            .AsNoTracking()
            .Include(p => p.Category)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim().ToLowerInvariant();
            placesQuery = placesQuery.Where(p =>
                p.Name.ToLower().Contains(keyword)
                || p.Address.ToLower().Contains(keyword)
                || p.Summary.ToLower().Contains(keyword));
        }

        if (query.CategoryId.HasValue && query.CategoryId.Value > 0)
        {
            var categoryId = query.CategoryId.Value;
            placesQuery = placesQuery.Where(p => p.CategoryId == categoryId);
        }

        if (!string.IsNullOrWhiteSpace(query.Region) && RegionLabels.TryParse(query.Region, out var regionType))
        {
            var regionKey = RegionLabels.ToKey(regionType);
            placesQuery = placesQuery.Where(p => p.Region == regionKey);
        }

        if (!string.IsNullOrWhiteSpace(query.ApprovalStatus))
        {
            var status = query.ApprovalStatus.Trim().ToLowerInvariant();
            if (status == "hidden")
            {
                placesQuery = placesQuery.Where(p => !p.IsPublished);
            }
            else if (status is ApprovalStatuses.Approved or ApprovalStatuses.Pending or ApprovalStatuses.Rejected)
            {
                placesQuery = placesQuery.Where(p => p.ApprovalStatus == status);
            }
        }

        if (!string.IsNullOrWhiteSpace(query.OwnerType))
        {
            var owner = query.OwnerType.Trim().ToLowerInvariant();
            if (owner is OwnerTypes.Admin or OwnerTypes.Tourist)
            {
                placesQuery = placesQuery.Where(p => p.OwnerType == owner);
            }
        }

        var totalCount = await placesQuery.CountAsync(ct);
        var skip = (long)(normalizedPage - 1) * normalizedPageSize;
        if (skip >= totalCount)
        {
            return new PagedResult<Place>(Array.Empty<Place>(), totalCount, normalizedPage, normalizedPageSize);
        }

        var items = await placesQuery
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Skip((int)skip)
            .Take(normalizedPageSize)
            .ToListAsync(ct);

        return new PagedResult<Place>(items, totalCount, normalizedPage, normalizedPageSize);
    }

    public Task<Place?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        return _db.Places
            .AsNoTracking()
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    public Task<int> GetTotalCountAsync(CancellationToken ct = default)
    {
        return _db.Places.AsNoTracking().CountAsync(ct);
    }

    public async Task<int> CreateAsync(AdminPlaceFormModel model, string adminName, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(model);

        var validated = await ValidateAndNormalizeAsync(model, ct);
        var createdByUserId = await ResolveAdminUserIdAsync(adminName, ct);

        string? uploadedImageUrl = null;
        if (model.ImageFile is not null)
        {
            var uploadResult = await _fileUploadService.SavePlaceImageAsync(model.ImageFile, ct);
            if (!uploadResult.Succeeded)
            {
                throw new AdminPlaceValidationException(
                    nameof(AdminPlaceFormModel.ImageFile),
                    uploadResult.ErrorMessage ?? "Tệp ảnh không hợp lệ.");
            }

            uploadedImageUrl = uploadResult.RelativeUrl;
        }

        try
        {
            var baseSlug = _slugService.Slugify(validated.Name);
            var initialSlug = await _slugService.GenerateUniquePlaceSlugAsync(validated.Name, ct);

            var place = Place.CreateAdminPlace(
                name: validated.Name,
                slug: initialSlug,
                summary: validated.Summary,
                description: validated.Description,
                address: validated.Address,
                region: validated.Region,
                categoryId: validated.CategoryId,
                createdByUserId: createdByUserId,
                isPublished: model.IsPublished,
                isFeatured: model.IsFeatured,
                imageUrl: uploadedImageUrl,
                openingHours: validated.OpeningHours,
                ticketPrice: validated.TicketPrice);

            _db.Places.Add(place);
            await SaveWithSlugRetryAsync(place, baseSlug, ct);

            _logger.LogInformation(
                "Admin place action=Create PlaceId={PlaceId} Name={Name} Admin={AdminName}",
                place.Id,
                place.Name,
                SanitizeAdminName(adminName));

            return place.Id;
        }
        catch
        {
            if (!string.IsNullOrWhiteSpace(uploadedImageUrl))
            {
                _fileUploadService.TryDeleteUploadedFile(uploadedImageUrl);
            }

            throw;
        }
    }

    public async Task<bool> UpdateAsync(int id, AdminPlaceFormModel model, string adminName, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(model);

        var place = await _db.Places.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (place is null)
        {
            return false;
        }

        var validated = await ValidateAndNormalizeAsync(model, ct);

        string? newImageUrl = null;
        if (model.ImageFile is not null)
        {
            var uploadResult = await _fileUploadService.SavePlaceImageAsync(model.ImageFile, ct);
            if (!uploadResult.Succeeded)
            {
                throw new AdminPlaceValidationException(
                    nameof(AdminPlaceFormModel.ImageFile),
                    uploadResult.ErrorMessage ?? "Tệp ảnh không hợp lệ.");
            }

            newImageUrl = uploadResult.RelativeUrl;
        }

        var oldImageUrl = place.ImageUrl;

        // Không sinh lại slug khi đổi tên để giữ nguyên liên kết cũ ổn định.
        place.Name = validated.Name;
        place.CategoryId = validated.CategoryId;
        place.Region = RegionLabels.ToKey(validated.Region);
        place.Summary = validated.Summary;
        place.Description = validated.Description;
        place.Address = validated.Address;
        place.OpeningHours = validated.OpeningHours;
        place.TicketPrice = validated.TicketPrice;
        place.IsFeatured = model.IsFeatured;
        if (string.Equals(place.OwnerType, OwnerTypes.Tourist, StringComparison.OrdinalIgnoreCase))
        {
            // Chỉ bài đã duyệt mới được hiển thị; admin chỉnh sửa nội dung
            // không được tự bật hiển thị bài chưa duyệt (INV-3 + CHECK CK_Places_PublishedRequiresApproved).
            place.IsPublished = model.IsPublished
                && string.Equals(place.ApprovalStatus, ApprovalStatuses.Approved, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            place.IsPublished = model.IsPublished;
        }
        place.UpdatedAt = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(newImageUrl))
        {
            place.ImageUrl = newImageUrl;
        }

        try
        {
            await _saveChangesAsync(ct);
        }
        catch
        {
            if (!string.IsNullOrWhiteSpace(newImageUrl))
            {
                _fileUploadService.TryDeleteUploadedFile(newImageUrl);
            }

            throw;
        }

        // Chỉ xóa ảnh cũ sau khi CSDL đã cập nhật thành công; TryDeleteUploadedFile tự bỏ qua ảnh seed.
        if (!string.IsNullOrWhiteSpace(newImageUrl) && !string.IsNullOrWhiteSpace(oldImageUrl))
        {
            _fileUploadService.TryDeleteUploadedFile(oldImageUrl);
        }

        _logger.LogInformation(
            "Admin place action=Update PlaceId={PlaceId} Name={Name} Admin={AdminName}",
            place.Id,
            place.Name,
            SanitizeAdminName(adminName));

        return true;
    }

    public async Task<bool> DeleteAsync(int id, string adminName, CancellationToken ct = default)
    {
        var place = await _db.Places.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (place is null)
        {
            return false;
        }

        var placeName = place.Name;
        var ownerType = place.OwnerType;
        var imageUrl = place.ImageUrl;

        _db.Places.Remove(place);
        await _saveChangesAsync(ct);

        if (!string.IsNullOrWhiteSpace(imageUrl))
        {
            _fileUploadService.TryDeleteUploadedFile(imageUrl);
        }

        _logger.LogInformation(
            "Admin place action=Delete PlaceId={PlaceId} Name={Name} OwnerType={OwnerType} Admin={AdminName}",
            id,
            placeName,
            ownerType,
            SanitizeAdminName(adminName));

        return true;
    }

    private async Task<ValidatedPlaceInput> ValidateAndNormalizeAsync(AdminPlaceFormModel model, CancellationToken ct)
    {
        var name = model.Name?.Trim() ?? string.Empty;
        if (name.Length is < AdminPlaceFormModel.NameMinLength or > AdminPlaceFormModel.NameMaxLength)
        {
            throw new AdminPlaceValidationException(
                nameof(AdminPlaceFormModel.Name),
                "Tên địa điểm phải từ 5 đến 150 ký tự.");
        }

        if (!model.CategoryId.HasValue || model.CategoryId.Value <= 0)
        {
            throw new AdminPlaceValidationException(
                nameof(AdminPlaceFormModel.CategoryId),
                "Vui lòng chọn danh mục hợp lệ.");
        }

        var categoryId = model.CategoryId.Value;
        var categoryExists = await _db.Categories
            .AsNoTracking()
            .AnyAsync(c => c.Id == categoryId, ct);
        if (!categoryExists)
        {
            throw new AdminPlaceValidationException(
                nameof(AdminPlaceFormModel.CategoryId),
                "Danh mục đã chọn không tồn tại.");
        }

        if (!RegionLabels.TryParse(model.Region, out var regionType))
        {
            throw new AdminPlaceValidationException(
                nameof(AdminPlaceFormModel.Region),
                "Khu vực không hợp lệ. Vui lòng chọn một trong 4 khu vực của Nha Trang.");
        }

        var summary = model.Summary?.Trim() ?? string.Empty;
        if (summary.Length is < AdminPlaceFormModel.SummaryMinLength or > AdminPlaceFormModel.SummaryMaxLength)
        {
            throw new AdminPlaceValidationException(
                nameof(AdminPlaceFormModel.Summary),
                "Tóm tắt phải từ 10 đến 300 ký tự.");
        }

        var description = model.Description?.Trim() ?? string.Empty;
        if (description.Length is < AdminPlaceFormModel.DescriptionMinLength or > AdminPlaceFormModel.DescriptionMaxLength)
        {
            throw new AdminPlaceValidationException(
                nameof(AdminPlaceFormModel.Description),
                "Mô tả chi tiết phải từ 20 đến 4000 ký tự.");
        }

        var address = model.Address?.Trim() ?? string.Empty;
        if (address.Length is < AdminPlaceFormModel.AddressMinLength or > AdminPlaceFormModel.AddressMaxLength)
        {
            throw new AdminPlaceValidationException(
                nameof(AdminPlaceFormModel.Address),
                "Địa chỉ phải từ 5 đến 255 ký tự.");
        }

        var openingHours = string.IsNullOrWhiteSpace(model.OpeningHours) ? null : model.OpeningHours.Trim();
        if (openingHours is not null && openingHours.Length > AdminPlaceFormModel.OpeningHoursMaxLength)
        {
            throw new AdminPlaceValidationException(
                nameof(AdminPlaceFormModel.OpeningHours),
                "Giờ mở cửa tối đa 100 ký tự.");
        }

        var ticketPrice = string.IsNullOrWhiteSpace(model.TicketPrice) ? null : model.TicketPrice.Trim();
        if (ticketPrice is not null && ticketPrice.Length > AdminPlaceFormModel.TicketPriceMaxLength)
        {
            throw new AdminPlaceValidationException(
                nameof(AdminPlaceFormModel.TicketPrice),
                "Giá vé tối đa 100 ký tự.");
        }

        return new ValidatedPlaceInput(
            name,
            categoryId,
            regionType,
            summary,
            description,
            address,
            openingHours,
            ticketPrice);
    }

    private async Task<int> ResolveAdminUserIdAsync(string? adminName, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(adminName))
        {
            var trimmed = adminName.Trim();
            var matchedId = await _db.Users
                .AsNoTracking()
                .Where(u => u.Username == trimmed)
                .Select(u => u.Id)
                .FirstOrDefaultAsync(ct);

            if (matchedId > 0)
            {
                return matchedId;
            }
        }

        var adminId = await _db.Users
            .AsNoTracking()
            .Where(u => u.Role == "Admin")
            .OrderBy(u => u.Id)
            .Select(u => u.Id)
            .FirstOrDefaultAsync(ct);

        if (adminId > 0)
        {
            return adminId;
        }

        var anyUserId = await _db.Users
            .AsNoTracking()
            .OrderBy(u => u.Id)
            .Select(u => u.Id)
            .FirstOrDefaultAsync(ct);

        return anyUserId > 0 ? anyUserId : 1;
    }

    private async Task SaveWithSlugRetryAsync(Place place, string baseSlug, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxSlugRetryAttempts; attempt++)
        {
            try
            {
                await _saveChangesAsync(ct);
                return;
            }
            catch (DbUpdateException ex) when (attempt < MaxSlugRetryAttempts && _isSlugUniqueViolation(ex))
            {
                place.Slug = BuildRetrySlug(baseSlug, attempt + 1);
            }
        }
    }

    private static string BuildRetrySlug(string baseSlug, int attempt)
    {
        var suffix = $"-{attempt}-{Guid.NewGuid().ToString("N")[..6]}";
        var maxBase = Math.Max(1, MaxSlugLength - suffix.Length);
        var trimmedBase = baseSlug.Length > maxBase ? baseSlug[..maxBase].TrimEnd('-') : baseSlug;
        return $"{trimmedBase}{suffix}";
    }

    private static bool IsSlugUniqueConstraintViolation(DbUpdateException ex)
    {
        return ex.InnerException is SqlException sqlEx
            && (sqlEx.Number == SqlUniqueIndexViolation || sqlEx.Number == SqlUniqueConstraintViolation);
    }

    private static string SanitizeAdminName(string? adminName)
    {
        if (string.IsNullOrWhiteSpace(adminName))
        {
            return "unknown";
        }

        return adminName.Replace("\r", string.Empty).Replace("\n", string.Empty).Trim();
    }

    private sealed record ValidatedPlaceInput(
        string Name,
        int CategoryId,
        RegionType Region,
        string Summary,
        string Description,
        string Address,
        string? OpeningHours,
        string? TicketPrice);
}
