using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Controllers;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Infrastructure;
using NhaTrangTravel.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// Global Anti-Forgery validation for unsafe HTTP methods (POST/PUT/PATCH/DELETE); GET is unaffected.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<IPasswordHashService, BcryptPasswordHashService>();
builder.Services.AddSingleton<ILoginThrottle, LoginThrottle>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IPlaceService, PlaceService>();
builder.Services.AddScoped<IAdminPlaceService, AdminPlaceService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<ISlugService, VietnameseSlugService>();
builder.Services.AddScoped<IFileUploadService, LocalFileUploadService>();
builder.Services.AddScoped<IArticleService, ArticleService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddScoped<IDonationService, DonationService>();
builder.Services.AddScoped<AuthCookieEvents>();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "NhaTrangTravel.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.IsEssential = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(2);
        options.SlidingExpiration = true;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.EventsType = typeof(AuthCookieEvents);
    });

builder.Services.AddAuthorization();

// Fixed-window rate limiters:
// - "login": 10 requests / minute / IP for auth endpoints (/Account/Login, /Account/Register).
// - "submit-review": 3 requests / 10 minutes / IP for public tourist review submission (/dia-diem/gui-bai).
// - "donate": 3 requests / 10 minutes / IP for public donation request submission (/dia-diem/{id}/ung-ho).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy(RateLimitPolicies.Login, httpContext =>
    {
        var ipAddress = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: ipAddress,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });

    options.AddPolicy(RateLimitPolicies.SubmitArticle, httpContext =>
    {
        var ipAddress = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"submit-article:{ipAddress}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 3,
                Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });

    options.AddPolicy(RateLimitPolicies.Donate, httpContext =>
    {
        var ipAddress = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"donate:{ipAddress}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 3,
                Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });

    options.AddPolicy(RateLimitPolicies.Review, httpContext =>
    {
        var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var partitionKey = !string.IsNullOrWhiteSpace(userId)
            ? $"review:user:{userId}"
            : $"review:ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: partitionKey,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });

    options.OnRejected = async (context, cancellationToken) =>
    {
        var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>();
        var ipAddress = context.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        logger.LogWarning(
            "Rate limit exceeded (429) on {Path} from {IpAddress}.",
            context.HttpContext.Request.Path,
            ipAddress);

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";

        var pathValue = context.HttpContext.Request.Path.Value ?? string.Empty;
        string message;
        if (context.HttpContext.Request.Path.StartsWithSegments("/bai-viet/dang-bai", StringComparison.OrdinalIgnoreCase))
        {
            message = "Bạn đã gửi quá nhiều bài viết (tối đa 3 bài trong 10 phút). Vui lòng thử lại sau ít phút.";
        }
        else if (pathValue.EndsWith("/ung-ho", StringComparison.OrdinalIgnoreCase))
        {
            message = "Bạn đã tạo quá nhiều yêu cầu ủng hộ (tối đa 3 yêu cầu trong 10 phút). Vui lòng thử lại sau ít phút.";
        }
        else if (pathValue.EndsWith("/danh-gia", StringComparison.OrdinalIgnoreCase))
        {
            message = "Bạn đã gửi quá nhiều đánh giá (tối đa 10 lần trong 10 phút). Vui lòng thử lại sau ít phút.";
        }
        else
        {
            message = "Bạn đã gửi quá nhiều yêu cầu. Vui lòng thử lại sau 1 phút.";
        }

        await context.HttpContext.Response.WriteAsync(message, cancellationToken);
    };
});

var app = builder.Build();

// Sample data seeding is opt-in through SeedData:Enabled (default false), never implied by
// the environment, so tests and production do not touch the database at startup. The step
// logs and swallows failures: a missing database or unapplied migration never blocks startup.
app.UseSampleDataSeeding();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        return Task.CompletedTask;
    });

    await next();
});

app.UseStaticFiles();

app.UseStatusCodePagesWithReExecute("/Home/StatusCode/{0}");

app.UseRouting();

app.UseAuthentication();
// UseRateLimiter đặt sau UseAuthentication để policy "review" đọc được claim UserId.
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program
{
}
