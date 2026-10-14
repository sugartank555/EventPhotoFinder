using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventPhotoFinder.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Policy = "ChiQuanTriVien")]
public sealed class ChatController : Controller
{
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Index() => View();
}
