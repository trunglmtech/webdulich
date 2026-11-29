using Microsoft.AspNetCore.Mvc;

namespace NhaTrangTravel.Web.Areas.Admin.Controllers;

/// <summary>
/// Admin dashboard entry point. Inherits <see cref="AdminBaseController"/> ([Authorize(Roles = "Admin")]).
/// </summary>
public class DashboardController : AdminBaseController
{
    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }
}
