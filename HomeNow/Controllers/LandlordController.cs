using System.Threading.Tasks;
using System.Web.Mvc;
using Core.Models;
using Services.Implementations;
using Services.Interfaces;

namespace HomeNow.Controllers
{
    public class LandlordController : Controller
    {
        private readonly ILeadService _leadService;

        public LandlordController()
        {
            _leadService = new LeadService();
        }

        [HttpGet]
        public ActionResult Request()
        {
            
         
            return View(new Lead());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Request(Lead model)
        {
            model.GuestName = (model.GuestName ?? "").Trim();
            model.GuestPhone = (model.GuestPhone ?? "").Trim();
            model.PropertyAddress = (model.PropertyAddress ?? "").Trim();
            model.CustomerNotes = (model.CustomerNotes ?? "").Trim();

            if (string.IsNullOrWhiteSpace(model.GuestName) ||
                string.IsNullOrWhiteSpace(model.GuestPhone) ||
                string.IsNullOrWhiteSpace(model.PropertyAddress))
            {
                ModelState.AddModelError("", "Vui lòng nhập đầy đủ Họ tên, Số điện thoại và Địa chỉ.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            await _leadService.CreateLandlordRequestAsync(model);

            TempData["Success"] = "Cảm ơn bạn! NhàNow sẽ liên hệ lại trong thời gian sớm nhất.";
            return RedirectToAction("Request");
        }
    }
}
