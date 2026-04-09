using System.Web.Mvc;

namespace HomeNow.Controllers
{
    public class VrAnalyticsController : Controller
    {
        [HttpPost]
        public ActionResult Log()
        {
            // save to db
            return Json(new { ok = true });
        }
    }
}
