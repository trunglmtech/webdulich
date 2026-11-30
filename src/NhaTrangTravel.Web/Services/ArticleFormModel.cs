using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Mô hình dữ liệu biểu mẫu gửi bài viết cộng đồng từ khách du lịch.
/// </summary>
public class ArticleFormModel
{
    public const int TitleMinLength = 10;
    public const int TitleMaxLength = 200;
    public const int ContentMinLength = 50;
    public const int ContentMaxLength = 8000;
    public const int SummaryMaxLength = 500;
    public const int AuthorNameMinLength = 3;
    public const int AuthorNameMaxLength = 100;
    public const int AuthorEmailMaxLength = 255;

    [Required(ErrorMessage = "Vui lòng nhập tiêu đề bài viết.")]
    [StringLength(TitleMaxLength, MinimumLength = TitleMinLength, ErrorMessage = "Tiêu đề phải từ 10 đến 200 ký tự.")]
    [Display(Name = "Tiêu đề bài viết")]
    public string Title { get; set; } = string.Empty;

    [StringLength(SummaryMaxLength, ErrorMessage = "Tóm tắt tối đa 500 ký tự.")]
    [Display(Name = "Tóm tắt ngắn (tùy chọn)")]
    public string? Summary { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập nội dung bài viết.")]
    [StringLength(ContentMaxLength, MinimumLength = ContentMinLength, ErrorMessage = "Nội dung bài viết phải từ 50 đến 8000 ký tự.")]
    [Display(Name = "Nội dung bài viết")]
    public string Content { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn khu vực.")]
    [Display(Name = "Khu vực")]
    public string Region { get; set; } = RegionLabels.NhaTrangKey;

    [Display(Name = "Danh mục (tùy chọn)")]
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên tác giả.")]
    [StringLength(AuthorNameMaxLength, MinimumLength = AuthorNameMinLength, ErrorMessage = "Tên tác giả phải từ 3 đến 100 ký tự.")]
    [Display(Name = "Tên tác giả")]
    public string AuthorName { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ.")]
    [StringLength(AuthorEmailMaxLength, ErrorMessage = "Email tối đa 255 ký tự.")]
    [Display(Name = "Email liên hệ (tùy chọn)")]
    public string? AuthorEmail { get; set; }

    [Display(Name = "Ảnh minh họa (JPG/PNG/WebP, tối đa 5MB)")]
    public IFormFile? ImageFile { get; set; }
}
