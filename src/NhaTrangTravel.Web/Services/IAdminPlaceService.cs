using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Tham số lọc và phân trang cho danh sách quản trị địa điểm (<c>/Admin/Places</c>).
/// </summary>
public sealed class AdminPlaceQuery
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public string? Keyword { get; set; }

    public int? CategoryId { get; set; }

    public string? Region { get; set; }

    public string? ApprovalStatus { get; set; }

    public string? OwnerType { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = DefaultPageSize;
}

/// <summary>
/// Dữ liệu biểu mẫu thêm mới và chỉnh sửa địa điểm trong khu vực quản trị.
/// </summary>
public sealed class AdminPlaceFormModel
{
    public const int NameMinLength = 5;
    public const int NameMaxLength = 150;
    public const int SummaryMinLength = 10;
    public const int SummaryMaxLength = 300;
    public const int DescriptionMinLength = 20;
    public const int DescriptionMaxLength = 4000;
    public const int AddressMinLength = 5;
    public const int AddressMaxLength = 255;
    public const int OpeningHoursMaxLength = 100;
    public const int TicketPriceMaxLength = 100;

    [Display(Name = "Tên địa điểm")]
    [Required(ErrorMessage = "Vui lòng nhập tên địa điểm.")]
    [StringLength(NameMaxLength, MinimumLength = NameMinLength, ErrorMessage = "Tên địa điểm phải từ 5 đến 150 ký tự.")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Danh mục")]
    [Required(ErrorMessage = "Vui lòng chọn danh mục.")]
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn danh mục hợp lệ.")]
    public int? CategoryId { get; set; }

    [Display(Name = "Khu vực")]
    [Required(ErrorMessage = "Vui lòng chọn khu vực.")]
    public string Region { get; set; } = RegionLabels.NhaTrangKey;

    [Display(Name = "Tóm tắt ngắn")]
    [Required(ErrorMessage = "Vui lòng nhập tóm tắt ngắn.")]
    [StringLength(SummaryMaxLength, MinimumLength = SummaryMinLength, ErrorMessage = "Tóm tắt phải từ 10 đến 300 ký tự.")]
    public string Summary { get; set; } = string.Empty;

    [Display(Name = "Mô tả chi tiết")]
    [Required(ErrorMessage = "Vui lòng nhập mô tả chi tiết.")]
    [StringLength(DescriptionMaxLength, MinimumLength = DescriptionMinLength, ErrorMessage = "Mô tả chi tiết phải từ 20 đến 4000 ký tự.")]
    public string Description { get; set; } = string.Empty;

    [Display(Name = "Địa chỉ")]
    [Required(ErrorMessage = "Vui lòng nhập địa chỉ.")]
    [StringLength(AddressMaxLength, MinimumLength = AddressMinLength, ErrorMessage = "Địa chỉ phải từ 5 đến 255 ký tự.")]
    public string Address { get; set; } = string.Empty;

    [Display(Name = "Giờ mở cửa")]
    [StringLength(OpeningHoursMaxLength, ErrorMessage = "Giờ mở cửa tối đa 100 ký tự.")]
    public string? OpeningHours { get; set; }

    [Display(Name = "Giá vé tham khảo")]
    [StringLength(TicketPriceMaxLength, ErrorMessage = "Giá vé tối đa 100 ký tự.")]
    public string? TicketPrice { get; set; }

    [Display(Name = "Địa điểm nổi bật")]
    public bool IsFeatured { get; set; }

    [Display(Name = "Hiển thị công khai")]
    public bool IsPublished { get; set; } = true;

    [Display(Name = "Ảnh đại diện")]
    public IFormFile? ImageFile { get; set; }

    /// <summary>
    /// Đường dẫn ảnh hiện tại (dùng để hiển thị xem trước trên trang chỉnh sửa).
    /// </summary>
    public string? CurrentImageUrl { get; set; }
}

/// <summary>
/// Ngoại lệ kiểm tra dữ liệu đầu vào khi quản trị viên tạo hoặc cập nhật địa điểm.
/// </summary>
public sealed class AdminPlaceValidationException : Exception
{
    public string FieldName { get; }

    public AdminPlaceValidationException(string fieldName, string message)
        : base(message)
    {
        FieldName = fieldName;
    }
}

/// <summary>
/// Dịch vụ quản trị địa điểm (CRUD) dành cho quản trị viên (<c>/Admin/Places</c>).
/// Khác với <see cref="IPlaceService"/> công khai, dịch vụ này hiển thị toàn bộ bản ghi
/// ở mọi trạng thái kiểm duyệt và xuất bản để quản trị viên theo dõi và quản lý.
/// </summary>
public interface IAdminPlaceService
{
    Task<PagedResult<Place>> GetPagedAsync(AdminPlaceQuery query, CancellationToken ct = default);

    Task<Place?> GetByIdAsync(int id, CancellationToken ct = default);

    Task<int> GetTotalCountAsync(CancellationToken ct = default);

    Task<int> CreateAsync(AdminPlaceFormModel model, string adminName, CancellationToken ct = default);

    Task<bool> UpdateAsync(int id, AdminPlaceFormModel model, string adminName, CancellationToken ct = default);

    Task<bool> DeleteAsync(int id, string adminName, CancellationToken ct = default);
}
