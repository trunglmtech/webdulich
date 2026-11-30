namespace NhaTrangTravel.Web.Models;

/// <summary>
/// Thực thể bài viết giới thiệu khu vực do cộng đồng gửi trên bảng <c>Articles</c>.
/// Trạng thái duyệt (<see cref="Status"/>) là nguồn chân lý duy nhất cho hiển thị công khai.
/// </summary>
public class Article
{
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string? Summary { get; set; }

    public string Content { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    public string Region { get; set; } = RegionLabels.NhaTrangKey;

    public int? CategoryId { get; set; }

    public int? AuthorUserId { get; set; }

    public string AuthorName { get; set; } = string.Empty;

    public string? AuthorEmail { get; set; }

    public string Status { get; set; } = ArticleStatuses.Pending;

    public bool IsFeatured { get; set; }

    public decimal DonationTotal { get; set; }

    public DateTime? BoostUntil { get; set; }

    public int ViewCount { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public Category? Category { get; set; }

    public User? AuthorUser { get; set; }
}
