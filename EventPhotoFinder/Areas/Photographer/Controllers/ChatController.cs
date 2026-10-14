using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventPhotoFinder.Areas.Photographer.Controllers;

[Area("Photographer"), Authorize(Policy = "ChiThoAnh")]
public sealed class ChatController : Controller
{
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Index() => View();
}
