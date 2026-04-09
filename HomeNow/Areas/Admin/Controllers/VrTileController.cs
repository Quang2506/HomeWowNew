using System.Web;
using System.Web.Mvc;
using Core.Tools;

namespace HomeNow.Areas.Admin.Controllers
{

    public class VrTileController : Controller
    {

        [HttpGet]
        public ActionResult Upload()
        {

            return View();

        }

        [HttpPost]
        public ActionResult Upload(HttpPostedFileBase file)
        {

            if (file == null)
                return View();

            var path = Server.MapPath("~/Assets/VrUpload/" + file.FileName);

            file.SaveAs(path);

            var outFolder = Server.MapPath("~/Assets/VrTiles/" + System.IO.Path.GetFileNameWithoutExtension(file.FileName));

            VrTileConverter.Convert(path, outFolder, 512);

            ViewBag.Ok = "Tiles generated";

            return View();

        }

    }

}