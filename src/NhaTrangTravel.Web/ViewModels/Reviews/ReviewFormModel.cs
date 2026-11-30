using System.ComponentModel.DataAnnotations;

namespace NhaTrangTravel.Web.ViewModels.Reviews;

/// <summary>
/// Dữ liệu biểu mẫu gửi hoặc cập nhật đánh giá địa điểm.
/// </summary>
public sealed class ReviewFormModel
{
    public int PlaceId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn số sao đánh giá từ 1 đến 5.")]
    [Range(1, 5, ErrorMessage = "Điểm đánh giá phải từ 1 đến 5 sao.")]
    public int Rating { get; set; }

    [MaxLength(1000, ErrorMessage = "Nhận xét không được vượt quá 1000 ký tự.")]
    public string? Comment { get; set; }
}
