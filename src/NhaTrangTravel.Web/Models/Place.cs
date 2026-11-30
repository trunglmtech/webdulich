namespace NhaTrangTravel.Web.Models;

/// <summary>
/// Thực thể địa điểm du lịch và bài review khách trên bảng <c>Places</c>.
/// Mọi nơi tạo mới <see cref="Place"/> trong tầng nghiệp vụ phải dùng factory
/// (<see cref="CreateAdminPlace"/> hoặc <see cref="CreateTouristReview"/>), không khởi tạo trực tiếp
/// để bảo toàn các bất biến INV-1, INV-3, INV-4.
/// </summary>
public class Place
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string Summary { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    public string? OpeningHours { get; set; }

    public string? TicketPrice { get; set; }

    public bool IsFeatured { get; set; }

    public bool IsPublished { get; set; } = true;

    public int ViewCount { get; set; }

    public string Region { get; set; } = RegionLabels.NhaTrangKey;

    public string OwnerType { get; set; } = OwnerTypes.Admin;

    public string ApprovalStatus { get; set; } = ApprovalStatuses.Approved;

    public string? AuthorName { get; set; }

    public string? AuthorEmail { get; set; }

    public int? Rating { get; set; }

    public decimal DonationTotal { get; set; }

    public DateTime? BoostUntil { get; set; }

    public int CategoryId { get; set; }

    public int CreatedByUserId { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public Category Category { get; set; } = null!;

    public User CreatedByUser { get; set; } = null!;

    public ICollection<Review> Reviews { get; set; } = new List<Review>();

    /// <summary>
    /// Tạo bài review do khách du lịch gửi, luôn khóa cứng INV-4:
    /// <c>OwnerType = "tourist"</c>, <c>ApprovalStatus = "pending"</c>, <c>IsPublished = false</c>,
    /// <c>IsFeatured = false</c>, <c>DonationTotal = 0</c>, <c>BoostUntil = null</c>.
    /// </summary>
    public static Place CreateTouristReview(
        string name,
        string slug,
        string summary,
        string description,
        string address,
        string? authorName,
        string? authorEmail,
        int rating,
        RegionType region,
        int categoryId,
        int createdByUserId,
        string? imageUrl = null)
    {
        if (rating is < 1 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(rating), rating, "Rating phải nằm trong khoảng 1 đến 5.");
        }

        return new Place
        {
            Name = name,
            Slug = slug,
            Summary = summary,
            Description = description,
            Address = address,
            ImageUrl = imageUrl,
            Region = RegionLabels.ToKey(region),
            OwnerType = OwnerTypes.Tourist,
            ApprovalStatus = ApprovalStatuses.Pending,
            IsPublished = false,
            IsFeatured = false,
            AuthorName = authorName,
            AuthorEmail = authorEmail,
            Rating = rating,
            DonationTotal = 0m,
            BoostUntil = null,
            CategoryId = categoryId,
            CreatedByUserId = createdByUserId,
            CreatedAt = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Tạo địa điểm du lịch chính thức do Admin quản lý, luôn khóa cứng INV-1:
    /// <c>OwnerType = "admin"</c>, <c>ApprovalStatus = "approved"</c>.
    /// </summary>
    public static Place CreateAdminPlace(
        string name,
        string slug,
        string summary,
        string description,
        string address,
        RegionType region,
        int categoryId,
        int createdByUserId,
        bool isPublished = true,
        bool isFeatured = false,
        string? imageUrl = null,
        string? openingHours = null,
        string? ticketPrice = null)
    {
        return new Place
        {
            Name = name,
            Slug = slug,
            Summary = summary,
            Description = description,
            Address = address,
            ImageUrl = imageUrl,
            OpeningHours = openingHours,
            TicketPrice = ticketPrice,
            Region = RegionLabels.ToKey(region),
            OwnerType = OwnerTypes.Admin,
            ApprovalStatus = ApprovalStatuses.Approved,
            IsPublished = isPublished,
            IsFeatured = isFeatured,
            DonationTotal = 0m,
            BoostUntil = null,
            CategoryId = categoryId,
            CreatedByUserId = createdByUserId,
            CreatedAt = DateTime.UtcNow
        };
    }
}
