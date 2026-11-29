using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace NhaTrangTravel.Web.Areas.Admin.Controllers;

/// <summary>
/// Base controller for all Admin area endpoints. Enforces Admin-only RBAC at the class level
/// so derived controllers cannot accidentally expose unauthenticated or non-admin routes.
/// </summary>
[Area("Admin")]
[Authorize(Roles = "Admin")]
public abstract class AdminBaseController : Controller
{
}
