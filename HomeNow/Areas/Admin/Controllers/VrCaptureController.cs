using System.IO;
using System.Web;
using System.Web.Mvc;

namespace HomeNow.Areas.Admin.Controllers
{
    public class VrCaptureController : Controller
    {


    [HttpPost]
        public ActionResult Upload(int propertyId)
        {

            foreach (string file in Request.Files)
            {
                HttpPostedFileBase f = Request.Files[file];

                var path = Server.MapPath("/VR/" + propertyId);

                if (!Directory.Exists(path))
                    Directory.CreateDirectory(path);

                var full = Path.Combine(path, f.FileName);

                f.SaveAs(full);
            }

            return Json(new { ok = true });

        }

    }


}
