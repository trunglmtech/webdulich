namespace NhaTrangTravel.Web.Models;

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
}
