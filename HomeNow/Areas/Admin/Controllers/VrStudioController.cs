using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;
using Services.Interfaces;
using HomeNow.Filters;

namespace HomeNow.Areas.Admin.Controllers
{
    [AdminAuthorize]
    public class VrStudioController : Controller
    {
        private readonly IVrService _vr;

        public VrStudioController(IVrService vr)
        {
            _vr = vr;
        }

        public async Task<ActionResult> Index(int propertyId)
        {
            var scenes = await _vr.AdminListScenesAsync(propertyId);

            ViewBag.PropertyId = propertyId;
            ViewBag.Scenes = scenes;

            return View();
        }

        public async Task<ActionResult> GetScene(int sceneId)
        {
            var scene = await _vr.AdminGetSceneAsync(sceneId);

            var hotspots = await _vr.AdminListHotspotsAsync(sceneId);

            var hs = hotspots.Select(h => new
            {
                id = h.Id,
                pitch = h.Pitch,
                yaw = h.Yaw,
                sceneId = h.TargetSceneKey,
                text = h.Text
            });

            return Json(new
            {
                pano = scene.PanoramaUrl,
                pitch = scene.Pitch,
                yaw = scene.Yaw,
                hfov = scene.Hfov,
                hotspots = hs
            }, JsonRequestBehavior.AllowGet);
        }
    }
}