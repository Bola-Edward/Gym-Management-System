using GymManagementSystem.BLL.Services.Interfaces;
using GymManagementSystem.BLL.ViewModels.MembershipViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GymManagementSystem.PL.Controllers
{
    [Authorize(Roles = "Admin,SuperAdmin")]
    public class MembershipsController : Controller
    {
        private readonly IMembershipService _membershipService;

        public MembershipsController(IMembershipService membershipService)
        {
            _membershipService = membershipService;
        }

        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var result = await _membershipService.GetAllMembershipsAsync(cancellationToken);
            if (!result.Success)
            {
                TempData["ErrorMessage"] = result.Error ?? "Failed to load memberships.";
                return View(Array.Empty<MemberShipViewModel>());
            }

            return View(result.Value ?? Array.Empty<MemberShipViewModel>());
        }

        [HttpGet]
        public async Task<IActionResult> Create(CancellationToken cancellationToken)
        {
            await PopulateDropdownsAsync(cancellationToken);
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateMemberShipViewModel model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                await PopulateDropdownsAsync(cancellationToken);
                return View(model);
            }

            var result = await _membershipService.CreateMembershipAsync(model, cancellationToken);
            if (result.Success)
            {
                TempData["SuccessMessage"] = "Membership created successfully.";
                return RedirectToAction(nameof(Index));
            }
            TempData["ErrorMessage"] = result.Error;
            await PopulateDropdownsAsync(cancellationToken);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int memberId, CancellationToken cancellationToken)
        {
            var result = await _membershipService.DeleteActiveMembershipAsync(memberId, cancellationToken);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] =
                result.Success ? "Membership cancelled." : result.Error;
            return RedirectToAction(nameof(Index));
        }

        private async Task PopulateDropdownsAsync(CancellationToken cancellationToken)
        {
            ViewBag.Plans = new SelectList(await _membershipService.GetPlansForDropDownAsync(cancellationToken), "Id", "Name");
            ViewBag.Members = new SelectList(await _membershipService.GetMembersForDropDownAsync(cancellationToken), "Id", "Name");
        }
    }
}
