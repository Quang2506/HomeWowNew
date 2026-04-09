using Services.Interfaces;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Mvc;
using Core.ViewModels.Admin;
using HomeNow.Filters;

namespace HomeNow.Areas.Admin.Controllers
{
    [AdminAuthorize]
    public class VrHotspotController : Controller
    {
        private readonly IVrService _vr;

        public VrHotspotController(IVrService vr)
        {
            _vr = vr;
        }

        public async Task<ActionResult> Index(int sceneId)
        {
            ViewBag.SceneId = sceneId;

            var items = await _vr.AdminListHotspotsAsync(sceneId);
            var scene = await _vr.AdminGetSceneEditVmAsync(sceneId);

            if (scene != null)
            {
                ViewBag.SceneInfo = scene;
                ViewBag.Pano = scene.PanoramaUrl;
                ViewBag.PanoType = scene.PanoType;
                ViewBag.PreviewUrl = scene.PreviewUrl;
                ViewBag.TileResolution = scene.TileResolution;
                ViewBag.MaxLevel = scene.MaxLevel;
                ViewBag.CubeResolution = scene.CubeResolution;
                ViewBag.MrPath = scene.MrPath;
                ViewBag.MrFallbackPath = scene.MrFallbackPath;
                ViewBag.MrExtension = scene.MrExtension;
            }

            return View(items);
        }

        public async Task<ActionResult> Create(int sceneId)
        {
            var scene = await _vr.AdminGetSceneEditVmAsync(sceneId);

            if (scene == null)
                return HttpNotFound();

            ViewBag.SceneInfo = scene;
            ViewBag.AllScenes = await _vr.AdminListScenesAsync(scene.PropertyId);
            ViewBag.Pano = scene.PanoramaUrl;

            ViewBag.PanoType = scene.PanoType;
            ViewBag.PreviewUrl = scene.PreviewUrl;
            ViewBag.TileResolution = scene.TileResolution;
            ViewBag.MaxLevel = scene.MaxLevel;
            ViewBag.CubeResolution = scene.CubeResolution;
            ViewBag.MrPath = scene.MrPath;
            ViewBag.MrFallbackPath = scene.MrFallbackPath;
            ViewBag.MrExtension = scene.MrExtension;

            var vm = new VrHotspotEditVm
            {
                SceneId = sceneId,
                Pitch = 0,
                Yaw = 0,
                Text = "Hotspot",
                TargetSceneKey = "",
                TargetPitch = 0,
                TargetYaw = 0,
                TargetHfov = 110
            };

            return View("Edit", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(VrHotspotEditVm vm)
        {
            NormalizeAndValidateHotspotVm(vm, false);

            var sceneReload = await _vr.AdminGetSceneEditVmAsync(vm.SceneId);

            if (!ModelState.IsValid)
            {
                if (sceneReload != null)
                {
                    ViewBag.SceneInfo = sceneReload;
                    ViewBag.AllScenes = await _vr.AdminListScenesAsync(sceneReload.PropertyId);
                    ViewBag.Pano = sceneReload.PanoramaUrl;

                    ViewBag.PanoType = sceneReload.PanoType;
                    ViewBag.PreviewUrl = sceneReload.PreviewUrl;
                    ViewBag.TileResolution = sceneReload.TileResolution;
                    ViewBag.MaxLevel = sceneReload.MaxLevel;
                    ViewBag.CubeResolution = sceneReload.CubeResolution;
                    ViewBag.MrPath = sceneReload.MrPath;
                    ViewBag.MrFallbackPath = sceneReload.MrFallbackPath;
                    ViewBag.MrExtension = sceneReload.MrExtension;
                }

                return View("Edit", vm);
            }

            await _vr.AdminCreateHotspotAsync(vm);

            TempData["ok"] = "Hotspot created successfully.";

            return RedirectToAction("Index", new { area = "Admin", sceneId = vm.SceneId });
        }

        public async Task<ActionResult> Edit(int id)
        {
            var vm = await _vr.AdminGetHotspotEditVmAsync(id);

            if (vm == null)
                return HttpNotFound();

            var scene = await _vr.AdminGetSceneEditVmAsync(vm.SceneId);

            if (scene == null)
                return HttpNotFound();

            ViewBag.SceneInfo = scene;
            ViewBag.AllScenes = await _vr.AdminListScenesAsync(scene.PropertyId);
            ViewBag.Pano = scene.PanoramaUrl;

            ViewBag.PanoType = scene.PanoType;
            ViewBag.PreviewUrl = scene.PreviewUrl;
            ViewBag.TileResolution = scene.TileResolution;
            ViewBag.MaxLevel = scene.MaxLevel;
            ViewBag.CubeResolution = scene.CubeResolution;
            ViewBag.MrPath = scene.MrPath;
            ViewBag.MrFallbackPath = scene.MrFallbackPath;
            ViewBag.MrExtension = scene.MrExtension;

            if (!vm.TargetPitch.HasValue) vm.TargetPitch = 0;
            if (!vm.TargetYaw.HasValue) vm.TargetYaw = 0;
            if (!vm.TargetHfov.HasValue) vm.TargetHfov = 110;

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(VrHotspotEditVm vm)
        {
            NormalizeAndValidateHotspotVm(vm, true);

            var sceneReload = await _vr.AdminGetSceneEditVmAsync(vm.SceneId);

            if (!ModelState.IsValid)
            {
                if (sceneReload != null)
                {
                    ViewBag.SceneInfo = sceneReload;
                    ViewBag.AllScenes = await _vr.AdminListScenesAsync(sceneReload.PropertyId);
                    ViewBag.Pano = sceneReload.PanoramaUrl;

                    ViewBag.PanoType = sceneReload.PanoType;
                    ViewBag.PreviewUrl = sceneReload.PreviewUrl;
                    ViewBag.TileResolution = sceneReload.TileResolution;
                    ViewBag.MaxLevel = sceneReload.MaxLevel;
                    ViewBag.CubeResolution = sceneReload.CubeResolution;
                    ViewBag.MrPath = sceneReload.MrPath;
                    ViewBag.MrFallbackPath = sceneReload.MrFallbackPath;
                    ViewBag.MrExtension = sceneReload.MrExtension;
                }

                return View(vm);
            }

            await _vr.AdminUpdateHotspotAsync(vm);

            TempData["ok"] = "Hotspot updated successfully.";

            return RedirectToAction("Index", new { area = "Admin", sceneId = vm.SceneId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Delete(int id, int sceneId)
        {
            await _vr.AdminDeleteHotspotAsync(id);

            TempData["ok"] = "Hotspot deleted successfully.";

            return RedirectToAction("Index", new { area = "Admin", sceneId });
        }

        private void NormalizeAndValidateHotspotVm(VrHotspotEditVm vm, bool isEdit)
        {
            ModelState.Remove("Pitch");
            ModelState.Remove("Yaw");
            ModelState.Remove("TargetPitch");
            ModelState.Remove("TargetYaw");
            ModelState.Remove("TargetHfov");

            vm.Text = (Request["Text"] ?? "").Trim();
            vm.TargetSceneKey = (Request["TargetSceneKey"] ?? "").Trim();

            var rawPitch = (Request["Pitch"] ?? "").Trim();
            if (string.IsNullOrWhiteSpace(rawPitch))
            {
                ModelState.AddModelError("Pitch", "Please select hotspot position (Pitch).");
            }
            else if (!TryParseDoubleFlexible(rawPitch, out double pitch))
            {
                ModelState.AddModelError("Pitch", "Pitch is invalid.");
            }
            else
            {
                vm.Pitch = pitch;
            }

            var rawYaw = (Request["Yaw"] ?? "").Trim();
            if (string.IsNullOrWhiteSpace(rawYaw))
            {
                ModelState.AddModelError("Yaw", "Please select hotspot position (Yaw).");
            }
            else if (!TryParseDoubleFlexible(rawYaw, out double yaw))
            {
                ModelState.AddModelError("Yaw", "Yaw is invalid.");
            }
            else
            {
                vm.Yaw = yaw;
            }

            if (string.IsNullOrWhiteSpace(vm.Text))
            {
                ModelState.AddModelError("Text", "Text is required.");
            }

            if (string.IsNullOrWhiteSpace(vm.TargetSceneKey))
            {
                ModelState.AddModelError("TargetSceneKey", "Please select target scene.");
            }

            var rawTargetPitch = (Request["TargetPitch"] ?? "").Trim();
            if (string.IsNullOrWhiteSpace(rawTargetPitch))
            {
                vm.TargetPitch = isEdit ? 0 : vm.Pitch;
            }
            else if (!TryParseDoubleFlexible(rawTargetPitch, out double targetPitch))
            {
                ModelState.AddModelError("TargetPitch", "TargetPitch is invalid.");
            }
            else
            {
                vm.TargetPitch = targetPitch;
            }

            var rawTargetYaw = (Request["TargetYaw"] ?? "").Trim();
            if (string.IsNullOrWhiteSpace(rawTargetYaw))
            {
                vm.TargetYaw = isEdit ? 0 : vm.Yaw;
            }
            else if (!TryParseDoubleFlexible(rawTargetYaw, out double targetYaw))
            {
                ModelState.AddModelError("TargetYaw", "TargetYaw is invalid.");
            }
            else
            {
                vm.TargetYaw = targetYaw;
            }

            var rawTargetHfov = (Request["TargetHfov"] ?? "").Trim();
            if (string.IsNullOrWhiteSpace(rawTargetHfov))
            {
                vm.TargetHfov = 110;
            }
            else if (!TryParseDoubleFlexible(rawTargetHfov, out double targetHfov))
            {
                ModelState.AddModelError("TargetHfov", "TargetHfov is invalid.");
            }
            else
            {
                vm.TargetHfov = targetHfov;
            }
        }

        private bool TryParseDoubleFlexible(string raw, out double value)
        {
            value = 0;

            if (string.IsNullOrWhiteSpace(raw))
                return false;

            raw = raw.Trim();

            if (double.TryParse(raw, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out value))
                return true;

            if (double.TryParse(raw, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out value))
                return true;

            var normalized = raw.Replace(",", ".");
            if (double.TryParse(normalized, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out value))
                return true;

            return false;
        }
    }
}