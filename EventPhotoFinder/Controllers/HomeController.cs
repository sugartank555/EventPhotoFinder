using System.Diagnostics;
using EventPhotoFinder.Models;
using Microsoft.AspNetCore.Mvc;

namespace EventPhotoFinder.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;

        public HomeController(ILogger<HomeController> logger)
        {
            _logger = logger;
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }
        public IActionResult Support() => View();

        [HttpGet("/sitemap.xml"), ResponseCache(Duration = 3600)]
        public IActionResult Sitemap([FromServices] Microsoft.Extensions.Options.IOptions<EventPhotoFinder.Options.PhotographerOptions> options)
        {
            var origin=options.Value.PublicBaseUrl;
            if(EventPhotoFinder.Services.PublicWebsite.Url(origin,"/")==null)return StatusCode(503,"Chưa cấu hình tên miền công khai HTTPS.");
            System.Xml.Linq.XNamespace ns="http://www.sitemaps.org/schemas/sitemap/0.9";
            var document=new System.Xml.Linq.XDocument(new System.Xml.Linq.XElement(ns+"urlset",
                new[]{"/","/Home/Privacy","/Home/Support"}.Select(path=>new System.Xml.Linq.XElement(ns+"url",new System.Xml.Linq.XElement(ns+"loc",EventPhotoFinder.Services.PublicWebsite.Url(origin,path))))));
            return Content(document.ToString(),"application/xml",System.Text.Encoding.UTF8);
        }

        [HttpGet("/robots.txt"), ResponseCache(Duration = 3600)]
        public IActionResult Robots([FromServices] Microsoft.Extensions.Options.IOptions<EventPhotoFinder.Options.PhotographerOptions> options)
        {
            var sitemap=EventPhotoFinder.Services.PublicWebsite.Url(options.Value.PublicBaseUrl,"/sitemap.xml");
            var content="User-agent: *\nDisallow: /a/\nDisallow: /Photographer/\nDisallow: /Admin/\nDisallow: /TaiKhoan/\nDisallow: /hubs/\n";
            if(sitemap!=null)content+="Sitemap: "+sitemap+"\n";
            return Content(content,"text/plain",System.Text.Encoding.UTF8);
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
