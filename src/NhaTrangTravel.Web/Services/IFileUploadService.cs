using Microsoft.AspNetCore.Http;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Kết quả kiểm tra và lưu tệp ảnh tải lên.
/// </summary>
public sealed record FileUploadResult(bool Succeeded, string? RelativeUrl, string? ErrorMessage)
{
    public static FileUploadResult Success(string relativeUrl) => new(true, relativeUrl, null);

    public static FileUploadResult Failure(string errorMessage) => new(false, null, errorMessage);
}

/// <summary>
/// Dịch vụ kiểm tra 4 lớp (dung lượng, phần mở rộng, MIME, magic bytes) và lưu ảnh địa điểm cục bộ.
/// Phiên bản tối giản tại PR #12 phục vụ form review của khách; PR #14 sẽ mở rộng thêm thao tác quản trị (vd: xóa ảnh).
/// </summary>
public interface IFileUploadService
{
    Task<FileUploadResult> SavePlaceImageAsync(IFormFile file, CancellationToken ct = default);

    /// <summary>
    /// Xóa tệp ảnh đã tải lên trong <c>wwwroot/uploads/places/</c> khi lưu CSDL thất bại.
    /// Kiểm tra path containment và tuyệt đối không xóa tệp trong <c>uploads/seed/</c> hoặc ngoài thư mục cho phép.
    /// </summary>
    bool TryDeleteUploadedFile(string? relativeUrl);
}
