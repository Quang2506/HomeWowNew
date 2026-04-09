using HomeNow.Filters;
using System.Web.Mvc;

namespace HomeNow.Areas.Admin.Controllers
{
    [AdminAuthorize]
    public class DashboardController : Controller
    {
        public ActionResult Index()
        {
            return RedirectToAction("Index", "Property");
        }
    }
}