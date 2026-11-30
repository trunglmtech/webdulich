namespace NhaTrangTravel.Web.Models;

/// <summary>
/// Hằng số cho cột <c>Articles.Status</c> (tránh magic string trong toàn hệ thống).
/// </summary>
public static class ArticleStatuses
{
    public const string Pending = "pending";
    public const string Approved = "approved";
    public const string Rejected = "rejected";

    public static IReadOnlyList<string> All { get; } = [Pending, Approved, Rejected];
}
