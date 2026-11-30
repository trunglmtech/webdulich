namespace NhaTrangTravel.Web.Models;

/// <summary>
/// Thực thể đánh giá địa điểm du lịch bởi người dùng đã đăng nhập trên bảng <c>Reviews</c>.
/// Mỗi người dùng chỉ có tối đa 1 đánh giá cho mỗi địa điểm (<c>UQ_Reviews_Place_User</c>).
/// </summary>
public class Review
{
    public int Id { get; set; }

    public int PlaceId { get; set; }

    public int UserId { get; set; }

    public int Rating { get; set; }

    public string? Comment { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public Place Place { get; set; } = null!;

    public User User { get; set; } = null!;
}
