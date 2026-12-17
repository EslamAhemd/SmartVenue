using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Web.Models;
using SmartVenue.Web.ViewModels.Venue;

namespace SmartVenue.Web.Controllers
{
    [AllowAnonymous]
    public class HomeController : Controller
    {
        private readonly IVenueDiscoveryService _discoveryService;

        public HomeController(IVenueDiscoveryService discoveryService)
        {
            _discoveryService = discoveryService;
        }

        public async Task<IActionResult> Index()
        {
            var featured = await _discoveryService.GetAllVenuesAsync();
            var vm = new PublicHomeViewModel
            {
                FeaturedVenues = featured.Take(3).ToList()
            };

            return View(vm);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
