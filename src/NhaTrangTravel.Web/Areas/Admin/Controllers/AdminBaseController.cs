using Microsoft.AspNetCore.Mvc;

namespace NhaTrangTravel.Web.Areas.Admin.Controllers;

// TODO (PR #5): Add [Authorize(Roles = "Admin")] after Cookie Authentication is configured.
[Area("Admin")]
public abstract class AdminBaseController : Controller
{
}
