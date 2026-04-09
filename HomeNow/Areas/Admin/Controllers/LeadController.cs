using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;
using Data;
using HomeNow.Filters;
using Services.Implementations;
using Services.Interfaces;

namespace HomeNow.Areas.Admin.Controllers
{
    [AdminAuthorize]
    public class LeadController : Controller
    {
        private readonly ILeadService _leadService;

        public LeadController()
        {
            _leadService = new LeadService();
        }

        public async Task<ActionResult> Index(string status = null, string keyword = null, DateTime? dateFrom = null, DateTime? dateTo = null)
        {
            var vm = await _leadService.AdminSearchAsync(status, keyword, dateFrom, dateTo);
            LoadStatusList(status);
            return View(vm);
        }

        public async Task<ActionResult> Detail(long id)
        {
            var vm = await _leadService.AdminGetDetailAsync(id);
            if (vm == null)
                return HttpNotFound();

            LoadStatusList(vm.Status);
            LoadLandlordList(vm.UserId);
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> UpdateStatus(long id, string status)
        {
            var ok = await _leadService.UpdateStatusAsync(id, status);
            TempData[ok ? "ok" : "err"] = ok ? "Cập nhật trạng thái thành công." : "Cập nhật trạng thái thất bại.";
            return RedirectToAction("Detail", new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> AttachUser(long id, int userId)
        {
            var ok = await _leadService.AttachUserAsync(id, userId);
            TempData[ok ? "ok" : "err"] = ok ? "Đã gắn lead với chủ nhà." : "Không thể gắn chủ nhà.";
            return RedirectToAction("Detail", new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Delete(long id)
        {
            var ok = await _leadService.DeleteAsync(id);
            TempData[ok ? "ok" : "err"] = ok ? "Đã xóa lead thành công." : "Không thể xóa lead.";
            return RedirectToAction("Index");
        }

        public async Task<ActionResult> CreateUser(long id)
        {
            var lead = await _leadService.AdminGetDetailAsync(id);
            if (lead == null)
            {
                TempData["err"] = "Lead không tồn tại.";
                return RedirectToAction("Index");
            }

            return RedirectToAction(
                "Create",
                "User",
                new
                {
                    area = "Admin",
                    sourceLeadId = lead.LeadId
                });
        }

        public async Task<ActionResult> CreateProperty(long id)
        {
            var lead = await _leadService.AdminGetDetailAsync(id);
            if (lead == null)
            {
                TempData["err"] = "Lead không tồn tại.";
                return RedirectToAction("Index");
            }

            if (!lead.UserId.HasValue || lead.UserId.Value <= 0)
            {
                TempData["err"] = "Vui lòng gắn chủ nhà trước khi tạo property.";
                return RedirectToAction("Detail", new { id });
            }

            return RedirectToAction(
                "Create",
                "Property",
                new
                {
                    area = "Admin",
                    ownerId = lead.UserId.Value,
                    sourceLeadId = lead.LeadId
                });
        }

        private void LoadStatusList(string selected)
        {
            ViewBag.StatusList = new List<SelectListItem>
            {
                new SelectListItem { Text = "new", Value = "new", Selected = string.Equals(selected, "new", StringComparison.OrdinalIgnoreCase) },
                new SelectListItem { Text = "contacted", Value = "contacted", Selected = string.Equals(selected, "contacted", StringComparison.OrdinalIgnoreCase) },
                new SelectListItem { Text = "converted", Value = "converted", Selected = string.Equals(selected, "converted", StringComparison.OrdinalIgnoreCase) },
                new SelectListItem { Text = "closed", Value = "closed", Selected = string.Equals(selected, "closed", StringComparison.OrdinalIgnoreCase) }
            };
        }

        private void LoadLandlordList(int? selectedUserId)
        {
            using (var db = new AppDbContext())
            {
                ViewBag.LandlordList = db.Users
                    .Where(x => x.Role == "landlord" || x.Role == "Landlord")
                    .OrderByDescending(x => x.CreatedAt)
                    .ToList()
                    .Select(x => new SelectListItem
                    {
                        Value = x.Id.ToString(),
                        Text = !string.IsNullOrWhiteSpace(x.Email)
                            ? ((x.DisplayName ?? ("User #" + x.Id)) + " (" + x.Email + ")")
                            : (!string.IsNullOrWhiteSpace(x.DisplayName) ? x.DisplayName : ("User #" + x.Id)),
                        Selected = selectedUserId.HasValue && x.Id == selectedUserId.Value
                    })
                    .ToList();
            }
        }
    }
}