using System.Diagnostics;
using IT23_FINALPROJECT_MONTICALBO.Models;
using Microsoft.AspNetCore.Mvc;

namespace IT23_FINALPROJECT_MONTICALBO.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                if (User.IsInRole("System Administrator"))
                    return RedirectToAction("Dashboard", "Admin");
                if (User.IsInRole("Administrator"))
                    return RedirectToAction("Dashboard", "SocLead");
                if (User.IsInRole("SOC Analyst"))
                    return RedirectToAction("Dashboard", "Analyst");
                if (User.IsInRole("IT Security Officer"))
                    return RedirectToAction("Dashboard", "SecurityOfficer");
            }

            return RedirectToAction("Login", "Account");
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
