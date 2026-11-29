namespace NhaTrangTravel.Web.Models;

/// <summary>
/// Hằng số cho cột <c>Places.OwnerType</c> (tránh magic string trong toàn hệ thống).
/// </summary>
public static class OwnerTypes
{
    public const string Admin = "admin";
    public const string Tourist = "tourist";

    public static IReadOnlyList<string> All { get; } = [Admin, Tourist];
}
