using GymManagementSystem.BLL.Services.Interfaces;
using GymManagementSystem.BLL.ViewModels.HomeViewModels;
using GymManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace GymManagementSystem.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly IDashboardService _dashboardService;

        public HomeController(IDashboardService dashboardService)
        {
            _dashboardService = dashboardService;
        }

        public async Task<IActionResult> Index(CancellationToken cancellationToken = default)
        {
            var dashboardData = await _dashboardService.GetDashboardDataAsync(cancellationToken);
            if (!dashboardData.Success)
            {
                TempData["ErrorMessage"] = dashboardData.Error ?? "Failed to load dashboard data.";
                return View(new HomeDashboardViewModel());
            }

            return View(dashboardData.Value ?? new HomeDashboardViewModel());
        }

    }
}
