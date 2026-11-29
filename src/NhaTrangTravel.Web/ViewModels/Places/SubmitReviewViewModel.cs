using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.ViewModels.Places;

/// <summary>
/// Input model cho form công khai khách du lịch gửi bài review địa điểm (UC-13).
/// Chỉ chứa đúng các trường được phép người dùng nhập nhằm chống Overposting / Mass Assignment.
/// </summary>
public class SubmitReviewViewModel : IValidatableObject
{
    public const int TitleMinLength = 10;
    public const int TitleMaxLength = 150;
    public const int ContentMinLength = 50;
    public const int ContentMaxLength = 2000;
    public const int AuthorNameMinLength = 3;
    public const int AuthorNameMaxLength = 100;
    public const int AuthorEmailMaxLength = 100;
    public const int RatingMin = 1;
    public const int RatingMax = 5;

    [Required(ErrorMessage = "Vui lòng nhập tiêu đề bài đánh giá.")]
    [StringLength(TitleMaxLength, MinimumLength = TitleMinLength, ErrorMessage = "Tiêu đề phải từ 10 đến 150 ký tự.")]
    [Display(Name = "Tiêu đề bài đánh giá")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập nội dung đánh giá chi tiết.")]
    [StringLength(ContentMaxLength, MinimumLength = ContentMinLength, ErrorMessage = "Nội dung đánh giá phải từ 50 đến 2000 ký tự.")]
    [Display(Name = "Nội dung đánh giá")]
    public string Content { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn điểm đánh giá từ 1 đến 5 sao.")]
    [Range(RatingMin, RatingMax, ErrorMessage = "Điểm đánh giá phải từ 1 đến 5 sao.")]
    [Display(Name = "Điểm đánh giá")]
    public int? Rating { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn khu vực tại Nha Trang.")]
    [Display(Name = "Khu vực")]
    public string Region { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn danh mục địa điểm.")]
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn danh mục địa điểm hợp lệ.")]
    [Display(Name = "Danh mục địa điểm")]
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên người gửi.")]
    [StringLength(AuthorNameMaxLength, MinimumLength = AuthorNameMinLength, ErrorMessage = "Tên người gửi phải từ 3 đến 100 ký tự.")]
    [Display(Name = "Tên của bạn")]
    public string AuthorName { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ.")]
    [StringLength(AuthorEmailMaxLength, ErrorMessage = "Địa chỉ email không được vượt quá 100 ký tự.")]
    [Display(Name = "Email (tùy chọn)")]
    public string? AuthorEmail { get; set; }

    [Display(Name = "Ảnh minh họa (tùy chọn)")]
    public IFormFile? ImageFile { get; set; }

    [BindNever]
    public IReadOnlyList<CategoryOption> Categories { get; set; } = Array.Empty<CategoryOption>();

    [BindNever]
    public IReadOnlyList<RegionOption> Regions { get; set; } = Array.Empty<RegionOption>();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(Title))
        {
            var trimmedTitle = Title.Trim();
            if (trimmedTitle.Length is < TitleMinLength or > TitleMaxLength)
            {
                yield return new ValidationResult(
                    "Tiêu đề phải từ 10 đến 150 ký tự.",
                    new[] { nameof(Title) });
            }
        }

        if (!string.IsNullOrWhiteSpace(Content))
        {
            var trimmedContent = Content.Trim();
            if (trimmedContent.Length is < ContentMinLength or > ContentMaxLength)
            {
                yield return new ValidationResult(
                    "Nội dung đánh giá phải từ 50 đến 2000 ký tự.",
                    new[] { nameof(Content) });
            }
        }

        if (!string.IsNullOrWhiteSpace(AuthorName))
        {
            var trimmedAuthor = AuthorName.Trim();
            if (trimmedAuthor.Length is < AuthorNameMinLength or > AuthorNameMaxLength)
            {
                yield return new ValidationResult(
                    "Tên người gửi phải từ 3 đến 100 ký tự.",
                    new[] { nameof(AuthorName) });
            }
        }

        if (!string.IsNullOrWhiteSpace(Region) && !RegionLabels.TryParse(Region, out _))
        {
            yield return new ValidationResult(
                "Khu vực không hợp lệ. Vui lòng chọn một trong 4 khu vực của Nha Trang.",
                new[] { nameof(Region) });
        }
    }
}
