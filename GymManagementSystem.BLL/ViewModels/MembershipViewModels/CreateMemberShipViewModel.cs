using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace GymManagementSystem.BLL.ViewModels.MembershipViewModels
{
    public class CreateMemberShipViewModel
    {
        [Required(ErrorMessage = "Plan is required.")]
        [Range(1, int.MaxValue, ErrorMessage = "Please select a valid plan.")]
        public int PlanId { get; set; }

        [Required(ErrorMessage = "Member is required.")]
        [Range(1, int.MaxValue, ErrorMessage = "Please select a valid member.")]
        public int MemberId { get; set; }

        public DateTime? StartDate { get; set; }

    }
}
