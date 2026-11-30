using System.ComponentModel.DataAnnotations;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Dịch vụ quản trị danh mục địa điểm (CRUD, sinh slug duy nhất, kiểm tra trùng tên và chặn xóa khi còn địa điểm).
/// </summary>
public interface ICategoryService
{
    /// <summary>
    /// Lấy toàn bộ danh mục kèm tổng số bản ghi <see cref="Place"/> thuộc danh mục đó
    /// (đếm tất cả địa điểm gồm cả bài du khách và địa điểm quản trị để phản ánh đúng ràng buộc khóa ngoại).
    /// </summary>
    Task<IReadOnlyList<CategoryListItem>> GetAllWithPlaceCountAsync(CancellationToken ct = default);

    /// <summary>
    /// Đếm tổng số danh mục hiện có (dùng cho Dashboard quản trị).
    /// </summary>
    Task<int> GetCountAsync(CancellationToken ct = default);

    /// <summary>
    /// Lấy thông tin chi tiết một danh mục theo mã; trả về <c>null</c> nếu không tồn tại.
    /// </summary>
    Task<Category?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Tạo mới danh mục, tự động sinh slug duy nhất từ tên và chặn trùng tên (không phân biệt hoa thường/dấu).
    /// </summary>
    Task<int> CreateAsync(CategoryFormModel model, CancellationToken ct = default);

    /// <summary>
    /// Cập nhật danh mục; tự động sinh lại slug duy nhất khi đổi tên. Trả về <c>false</c> nếu không tìm thấy.
    /// </summary>
    Task<bool> UpdateAsync(int id, CategoryFormModel model, CancellationToken ct = default);

    /// <summary>
    /// Xóa danh mục nếu không còn địa điểm nào tham chiếu.
    /// </summary>
    Task<CategoryDeleteResult> DeleteAsync(int id, CancellationToken ct = default);
}

/// <summary>
/// Dữ liệu hiển thị một dòng danh mục trong bảng quản trị.
/// </summary>
public sealed class CategoryListItem
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string? Description { get; init; }
    public int DisplayOrder { get; init; }
    public int PlaceCount { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}

/// <summary>
/// Dữ liệu form tạo mới / chỉnh sửa danh mục.
/// </summary>
public sealed class CategoryFormModel
{
    [Required(ErrorMessage = "Vui lòng nhập tên danh mục.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Tên danh mục phải từ 2 đến 100 ký tự.")]
    [Display(Name = "Tên danh mục")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Mô tả không được vượt quá 500 ký tự.")]
    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    [Range(0, 9999, ErrorMessage = "Thứ tự hiển thị phải từ 0 đến 9999.")]
    [Display(Name = "Thứ tự hiển thị")]
    public int DisplayOrder { get; set; }
}

/// <summary>
/// Trạng thái kết quả thao tác xóa danh mục.
/// </summary>
public enum CategoryDeleteStatus
{
    Ok,
    NotFound,
    HasPlaces
}

/// <summary>
/// Kết quả xóa danh mục kèm thông báo tiếng Việt thân thiện.
/// </summary>
public sealed class CategoryDeleteResult
{
    public bool Succeeded { get; init; }
    public CategoryDeleteStatus Status { get; init; }
    public int PlaceCount { get; init; }
    public string Reason { get; init; } = string.Empty;

    public static CategoryDeleteResult Ok() => new()
    {
        Succeeded = true,
        Status = CategoryDeleteStatus.Ok,
        Reason = "Đã xóa danh mục thành công."
    };

    public static CategoryDeleteResult NotFound() => new()
    {
        Succeeded = false,
        Status = CategoryDeleteStatus.NotFound,
        Reason = "Không tìm thấy danh mục cần xóa."
    };

    public static CategoryDeleteResult HasPlaces(int placeCount) => new()
    {
        Succeeded = false,
        Status = CategoryDeleteStatus.HasPlaces,
        PlaceCount = placeCount,
        Reason = $"Không thể xóa danh mục vì vẫn còn {placeCount} địa điểm đang sử dụng."
    };
}

/// <summary>
/// Ngoại lệ khi tên danh mục bị trùng (không phân biệt hoa thường hoặc dấu tiếng Việt).
/// </summary>
public sealed class DuplicateCategoryException : Exception
{
    public string FieldName { get; }

    public DuplicateCategoryException(string fieldName, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        FieldName = fieldName;
    }
}
