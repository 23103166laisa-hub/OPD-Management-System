using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using OPDManagementSystem.Models;

namespace OPDManagementSystem.Controllers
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
            if (User.Identity?.IsAuthenticated != true)
            {
                return Redirect("/Identity/Account/Login");
            }

            // FEATURE 28: Admin opens the Admin dashboard.
            if (User.IsInRole("Administrator"))
            {
                return RedirectToAction("Index", "Admin");
            }

            if (User.IsInRole("Doctor"))
            {
                return RedirectToAction("Index", "Doctor");
            }

            if (User.IsInRole("Receptionist"))
            {
                return RedirectToAction("Index", "Receptionist");
            }

            if (User.IsInRole("BillingStaff"))
            {
                return RedirectToAction("Index", "Billing");
            }

            return RedirectToAction("Index", "Patient");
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
