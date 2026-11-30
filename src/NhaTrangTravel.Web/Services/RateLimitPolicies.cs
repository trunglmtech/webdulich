namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Named ASP.NET Core RateLimiter policies.
/// </summary>
public static class RateLimitPolicies
{
    public const string Login = "login";
    public const string SubmitReview = "submit-review";
    public const string SubmitArticle = "submit-article";
    public const string Donate = "donate";
}
