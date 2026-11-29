using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Infrastructure;
using NhaTrangTravel.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// TODO (PR #4): DbSeeder will use IPasswordHashService to hash sample account passwords.
builder.Services.AddScoped<IPasswordHashService, BcryptPasswordHashService>();

// TODO (PR #5): Configure Cookie Authentication scheme and authorization policies.
builder.Services.AddAuthentication();
builder.Services.AddAuthorization();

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
app.UseAuthorization();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program
{
}
