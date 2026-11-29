using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Auth;

namespace NhaTrangTravel.Web.Controllers;

/// <summary>
/// Handles cookie-based authentication flows: login, logout, registration, and access-denied pages.
/// </summary>
[Route("Account/[action]")]
public class AccountController : Controller
{
    private readonly IAuthService _authService;
    private readonly ILogger<AccountController> _logger;

    public AccountController(IAuthService authService, ILogger<AccountController> logger)
    {
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        var safeReturnUrl = !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? returnUrl
            : null;

        return View(new LoginViewModel { ReturnUrl = safeReturnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var result = await _authService.ValidateCredentialsAsync(
            model.Username,
            model.Password,
            cancellationToken);

        if (!result.Succeeded || result.User is null)
        {
            switch (result.FailureReason)
            {
                case AuthFailureReason.AccountLocked:
                    _logger.LogWarning(
                        "Login blocked: account {Username} is temporarily locked out from {IpAddress} until {LockedUntilUtc}.",
                        model.Username,
                        ipAddress,
                        result.LockedUntilUtc);
                    ModelState.AddModelError(
                        string.Empty,
                        "Tài khoản tạm thời bị khóa do đăng nhập sai quá nhiều lần. Vui lòng thử lại sau 15 phút.");
                    break;

                case AuthFailureReason.AccountInactive:
                    _logger.LogWarning(
                        "Login failed: account {Username} is inactive (IP: {IpAddress}).",
                        model.Username,
                        ipAddress);
                    ModelState.AddModelError(
                        string.Empty,
                        "Tài khoản đang bị vô hiệu hóa. Vui lòng liên hệ quản trị viên.");
                    break;

                default:
                    _logger.LogWarning(
                        "Login failed for {Username} from {IpAddress} (failed attempts: {FailedAttempts}).",
                        model.Username,
                        ipAddress,
                        result.FailedAttempts);
                    ModelState.AddModelError(
                        string.Empty,
                        "Tên đăng nhập hoặc mật khẩu không đúng.");
                    break;
            }

            return View(model);
        }

        var principal = AuthClaimsFactory.CreatePrincipal(result.User);
        var authProperties = new AuthenticationProperties
        {
            IsPersistent = model.RememberMe,
            AllowRefresh = true
        };

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            authProperties);

        _logger.LogInformation(
            "User {UserId} ({Role}) logged in from {IpAddress}.",
            result.User.Id,
            result.User.Role,
            ipAddress);

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return LocalRedirect(model.ReturnUrl);
        }

        if (string.Equals(result.User.Role, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return LocalRedirect("/Admin/Dashboard");
        }

        return RedirectToAction("Index", "Home");
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown";
        var role = User.FindFirstValue(ClaimTypes.Role) ?? "unknown";
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        _logger.LogInformation(
            "User {UserId} ({Role}) logged out from {IpAddress}.",
            userId,
            role,
            ipAddress);

        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register()
    {
        return View(new RegisterViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var user = await _authService.RegisterAsync(model, cancellationToken);
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            _logger.LogInformation(
                "New user {UserId} ({Username}) registered from {IpAddress}.",
                user.Id,
                user.Username,
                ipAddress);

            TempData["SuccessMessage"] = "Đăng ký tài khoản thành công. Vui lòng đăng nhập.";
            return RedirectToAction(nameof(Login));
        }
        catch (DuplicateAccountException ex)
        {
            ModelState.AddModelError(ex.FieldName, ex.Message);
            return View(model);
        }
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }
}
