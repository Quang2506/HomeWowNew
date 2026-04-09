using Core.ViewModels.Admin;
using HomeNow.ViewModels.Admin;
using Services.Interfaces;
using System;
using System.Data.Entity;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using System.Text;
using HomeNow.Filters;
using Data;
using Core.Models;

namespace HomeNow.Areas.Admin.Controllers
{
    [AdminAuthorize]
    public class VrSceneController : Controller
    {
        private readonly IVrService _vr;

        public VrSceneController(IVrService vr)
        {
            _vr = vr;
        }

        public async Task<ActionResult> Index(int? propertyId)
        {
            if (propertyId == null)
            {
                return RedirectToAction("Index", "Property", new { area = "Admin" });
            }

            ViewBag.PropertyId = propertyId.Value;
            ViewBag.Title = "VR Scenes";

            var items = await _vr.AdminListScenesAsync(propertyId.Value);

            return View(items);
        }

        public ActionResult Create(int propertyId)
        {
            SetSceneMultiresViewBag(null);
            SetSceneTranslationViewBag(null, null, null);

            return View("Edit", new VrSceneUploadVm
            {
                PropertyId = propertyId,
                Hfov = 110,
                Pitch = 0,
                Yaw = 0
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(VrSceneUploadVm vm)
        {
            NormalizeAndValidateSceneVm(vm, false);

            if (!ModelState.IsValid)
            {
                SetSceneMultiresViewBag(null);
                SetSceneTranslationViewBag(
                    Request["TitleVi"],
                    Request["TitleEn"],
                    Request["TitleZh"]);
                return View("Edit", vm);
            }

            if (string.IsNullOrWhiteSpace(vm.SceneKey))
                vm.SceneKey = GenerateSceneKey(vm.Title);

            var panoFile = GetPanoramaFile(vm);
            vm.PanoramaUrl = SaveVrPano(vm.PropertyId, vm.SceneKey, panoFile);

            var core = new VrSceneEditVm
            {
                PropertyId = vm.PropertyId,
                SceneKey = vm.SceneKey,
                Title = vm.Title,
                IsDefault = vm.IsDefault,
                Hfov = vm.Hfov,
                Pitch = vm.Pitch,
                Yaw = vm.Yaw,
                PanoramaUrl = vm.PanoramaUrl
            };

            var id = await _vr.AdminCreateSceneAsync(core);

            await SaveSceneTranslationsAsync(
                id,
                Request["TitleVi"],
                Request["TitleEn"],
                Request["TitleZh"]);

            TempData["ok"] = "VR Scene created successfully";

            return RedirectToAction("Edit", new { area = "Admin", id });
        }

        public async Task<ActionResult> Edit(int id)
        {
            var core = await _vr.AdminGetSceneEditVmAsync(id);
            if (core == null)
                return HttpNotFound();

            SetSceneMultiresViewBag(core);

            var vm = new VrSceneUploadVm
            {
                Id = core.Id,
                PropertyId = core.PropertyId,
                SceneKey = core.SceneKey,
                Title = core.Title,
                IsDefault = core.IsDefault,
                Hfov = core.Hfov,
                Pitch = core.Pitch,
                Yaw = core.Yaw,
                PanoramaUrl = core.PanoramaUrl
            };

            var tr = await LoadSceneTranslationsAsync(id);
            SetSceneTranslationViewBag(tr.TitleVi, tr.TitleEn, tr.TitleZh);

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(VrSceneUploadVm vm)
        {
            if (!vm.Id.HasValue)
            {
                return RedirectToAction("Index", "Property", new { area = "Admin" });
            }

            var oldCore = await _vr.AdminGetSceneEditVmAsync(vm.Id.Value);
            if (oldCore == null)
                return HttpNotFound();

            NormalizeAndValidateSceneVm(vm, true);

            if (!ModelState.IsValid)
            {
                if (string.IsNullOrWhiteSpace(vm.PanoramaUrl))
                {
                    vm.PanoramaUrl = oldCore.PanoramaUrl;
                }

                SetSceneMultiresViewBag(oldCore);
                SetSceneTranslationViewBag(
                    Request["TitleVi"],
                    Request["TitleEn"],
                    Request["TitleZh"]);
                return View(vm);
            }

            var panoFile = GetPanoramaFile(vm);
            if (panoFile != null && panoFile.ContentLength > 0)
            {
                vm.PanoramaUrl = SaveVrPano(vm.PropertyId, vm.SceneKey, panoFile);
            }
            else
            {
                vm.PanoramaUrl = oldCore.PanoramaUrl;
            }

            var update = new VrSceneEditVm
            {
                Id = vm.Id,
                PropertyId = vm.PropertyId,
                SceneKey = vm.SceneKey,
                Title = vm.Title,
                IsDefault = vm.IsDefault,
                Hfov = vm.Hfov,
                Pitch = vm.Pitch,
                Yaw = vm.Yaw,
                PanoramaUrl = vm.PanoramaUrl,

                PanoType = oldCore.PanoType,
                PreviewUrl = oldCore.PreviewUrl,
                TileResolution = oldCore.TileResolution,
                MaxLevel = oldCore.MaxLevel,
                CubeResolution = oldCore.CubeResolution,
                MrPath = oldCore.MrPath,
                MrFallbackPath = oldCore.MrFallbackPath,
                MrExtension = oldCore.MrExtension
            };

            await _vr.AdminUpdateSceneAsync(update);

            await SaveSceneTranslationsAsync(
                vm.Id.Value,
                Request["TitleVi"],
                Request["TitleEn"],
                Request["TitleZh"]);

            TempData["ok"] = "VR Scene saved successfully";

            return RedirectToAction("Edit", new { area = "Admin", id = vm.Id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Delete(int id, int propertyId)
        {
            var scene = await _vr.AdminGetSceneForDeleteAsync(id);

            if (scene != null)
            {
                DeleteSceneFiles(scene);
            }

            await _vr.AdminDeleteSceneAsync(id);

            TempData["ok"] = "VR Scene deleted successfully";
            return RedirectToAction("Index", new { area = "Admin", propertyId });
        }

        private void DeleteSceneFiles(Core.Models.VrScene scene)
        {
            try
            {
                if (scene == null) return;

                if (!string.IsNullOrWhiteSpace(scene.PanoramaUrl))
                {
                    var panoPhysical = MapAppPath(scene.PanoramaUrl);
                    if (!string.IsNullOrWhiteSpace(panoPhysical) && System.IO.File.Exists(panoPhysical))
                    {
                        System.IO.File.Delete(panoPhysical);
                    }
                }

                if (!string.IsNullOrWhiteSpace(scene.SceneKey))
                {
                    var tileVirtual = "~/Assets/VrTiles/" + scene.PropertyId + "/" + scene.SceneKey;
                    var tilePhysical = Server.MapPath(tileVirtual);

                    if (!string.IsNullOrWhiteSpace(tilePhysical) && Directory.Exists(tilePhysical))
                    {
                        Directory.Delete(tilePhysical, true);
                    }
                }
            }
            catch
            {
            }
        }

        private void SetSceneMultiresViewBag(VrSceneEditVm scene)
        {
            if (scene == null)
            {
                ViewBag.PanoType = "equirectangular";
                ViewBag.PreviewUrl = null;
                ViewBag.TileResolution = null;
                ViewBag.MaxLevel = null;
                ViewBag.CubeResolution = null;
                ViewBag.MrPath = null;
                ViewBag.MrFallbackPath = null;
                ViewBag.MrExtension = null;
                return;
            }

            ViewBag.PanoType = string.IsNullOrWhiteSpace(scene.PanoType)
                ? "equirectangular"
                : scene.PanoType;

            ViewBag.PreviewUrl = scene.PreviewUrl;
            ViewBag.TileResolution = scene.TileResolution;
            ViewBag.MaxLevel = scene.MaxLevel;
            ViewBag.CubeResolution = scene.CubeResolution;
            ViewBag.MrPath = scene.MrPath;
            ViewBag.MrFallbackPath = scene.MrFallbackPath;
            ViewBag.MrExtension = scene.MrExtension;
        }

        private void SetSceneTranslationViewBag(string titleVi, string titleEn, string titleZh)
        {
            ViewBag.TitleVi = titleVi ?? "";
            ViewBag.TitleEn = titleEn ?? "";
            ViewBag.TitleZh = titleZh ?? "";
        }

        private async Task<(string TitleVi, string TitleEn, string TitleZh)> LoadSceneTranslationsAsync(int sceneId)
        {
            using (var db = new AppDbContext())
            {
                var rows = await db.VrSceneTranslations
                    .Where(x => x.SceneId == sceneId)
                    .ToListAsync();

                var titleVi = rows.FirstOrDefault(x => x.LangCode == "vi")?.Title ?? "";
                var titleEn = rows.FirstOrDefault(x => x.LangCode == "en")?.Title ?? "";
                var titleZh = rows.FirstOrDefault(x => x.LangCode == "zh-CN")?.Title ?? "";

                return (titleVi, titleEn, titleZh);
            }
        }

        private async Task SaveSceneTranslationsAsync(int sceneId, string titleVi, string titleEn, string titleZh)
        {
            using (var db = new AppDbContext())
            {
                await UpsertSceneTranslationAsync(db, sceneId, "vi", titleVi);
                await UpsertSceneTranslationAsync(db, sceneId, "en", titleEn);
                await UpsertSceneTranslationAsync(db, sceneId, "zh-CN", titleZh);

                await db.SaveChangesAsync();
            }
        }

        private async Task UpsertSceneTranslationAsync(AppDbContext db, int sceneId, string langCode, string title)
        {
            title = (title ?? "").Trim();

            var row = await db.VrSceneTranslations
                .FirstOrDefaultAsync(x => x.SceneId == sceneId && x.LangCode == langCode);

            if (string.IsNullOrWhiteSpace(title))
            {
                if (row != null)
                {
                    db.VrSceneTranslations.Remove(row);
                }
                return;
            }

            if (row == null)
            {
                row = new VrSceneTranslation
                {
                    SceneId = sceneId,
                    LangCode = langCode,
                    Title = title
                };
                db.VrSceneTranslations.Add(row);
            }
            else
            {
                row.Title = title;
            }
        }

        private string SaveVrPano(int propertyId, string sceneKey, HttpPostedFileBase file)
        {
            var today = DateTime.Now.ToString("yyyyMMdd");

            var virtualFolder = "~/Assets/Vr/" + today + "/" + propertyId;
            var physical = Server.MapPath(virtualFolder);

            if (!Directory.Exists(physical))
                Directory.CreateDirectory(physical);

            var ext = Path.GetExtension(file.FileName);
            if (string.IsNullOrEmpty(ext))
                ext = ".jpg";

            var fileName =
                sceneKey + "_" +
                DateTime.Now.ToString("yyyyMMddHHmmss") +
                ext;

            var fullPath = Path.Combine(physical, fileName);

            file.SaveAs(fullPath);

            return "/Assets/Vr/" + today + "/" + propertyId + "/" + fileName;
        }

        private HttpPostedFileBase GetPanoramaFile(VrSceneUploadVm vm)
        {
            if (vm != null && vm.PanoramaFile != null && vm.PanoramaFile.ContentLength > 0)
                return vm.PanoramaFile;

            var reqFile = Request.Files["PanoramaFile"];
            if (reqFile != null && reqFile.ContentLength > 0)
                return reqFile;

            return null;
        }

        private void NormalizeAndValidateSceneVm(VrSceneUploadVm vm, bool isEdit)
        {
            ModelState.Remove("SceneKey");
            ModelState.Remove("Title");
            ModelState.Remove("Hfov");
            ModelState.Remove("Pitch");
            ModelState.Remove("Yaw");
            ModelState.Remove("PanoramaFile");

            var panoFile = GetPanoramaFile(vm);
            var fileBaseName = GetUploadedFileBaseName(panoFile);

            vm.SceneKey = (Request["SceneKey"] ?? "").Trim();
            vm.Title = (Request["Title"] ?? "").Trim();

            // Chỉ tự sinh mặc định khi tạo mới
            if (!isEdit)
            {
                if (string.IsNullOrWhiteSpace(vm.Title) && !string.IsNullOrWhiteSpace(fileBaseName))
                {
                    vm.Title = fileBaseName;
                }

                if (string.IsNullOrWhiteSpace(vm.SceneKey) && !string.IsNullOrWhiteSpace(fileBaseName))
                {
                    vm.SceneKey = GenerateSceneKeyFromFileName(fileBaseName);
                }
            }

            if (vm.PropertyId <= 0)
            {
                ModelState.AddModelError("PropertyId", "Invalid property.");
            }

            if (isEdit && !vm.Id.HasValue)
            {
                ModelState.AddModelError("Id", "Invalid scene.");
            }

            if (isEdit && string.IsNullOrWhiteSpace(vm.SceneKey))
            {
                ModelState.AddModelError("SceneKey", "Scene key is required.");
            }

            if (string.IsNullOrWhiteSpace(vm.Title))
            {
                ModelState.AddModelError("Title", "Scene title is required.");
            }

            var rawHfov = (Request["Hfov"] ?? "").Trim();
            if (string.IsNullOrWhiteSpace(rawHfov))
            {
                ModelState.AddModelError("Hfov", "HFOV is required.");
            }
            else if (!TryParseDoubleFlexible(rawHfov, out double hfov))
            {
                ModelState.AddModelError("Hfov", "HFOV is invalid.");
            }
            else
            {
                vm.Hfov = hfov;
            }

            var rawPitch = (Request["Pitch"] ?? "").Trim();
            if (string.IsNullOrWhiteSpace(rawPitch))
            {
                ModelState.AddModelError("Pitch", "Pitch is required.");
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
                ModelState.AddModelError("Yaw", "Yaw is required.");
            }
            else if (!TryParseDoubleFlexible(rawYaw, out double yaw))
            {
                ModelState.AddModelError("Yaw", "Yaw is invalid.");
            }
            else
            {
                vm.Yaw = yaw;
            }

            if (!isEdit && panoFile == null)
            {
                ModelState.AddModelError("PanoramaFile", "Please select panorama image.");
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

        private string MapAppPath(string virtualOrAppRelativePath)
        {
            if (string.IsNullOrWhiteSpace(virtualOrAppRelativePath))
                return null;

            var p = virtualOrAppRelativePath.Trim();

            if (p.StartsWith("~/"))
                return Server.MapPath(p);

            if (p.StartsWith("/"))
                return Server.MapPath("~" + p);

            return Server.MapPath("~/" + p);
        }

        private string GetUploadedFileBaseName(HttpPostedFileBase file)
        {
            if (file == null || string.IsNullOrWhiteSpace(file.FileName))
                return "";

            var fileName = Path.GetFileNameWithoutExtension(file.FileName) ?? "";
            return fileName.Trim();
        }

        private string GenerateSceneKeyFromFileName(string fileBaseName)
        {
            var safeBase = BuildSafeSceneKeyBase(fileBaseName);
            return safeBase + "-" + DateTime.Now.ToString("MMddHHmmss");
        }

        private string BuildSafeSceneKeyBase(string raw)
        {
            raw = RemoveDiacritics(raw ?? "").Trim().ToLowerInvariant();

            raw = System.Text.RegularExpressions.Regex
                .Replace(raw, @"[^a-z0-9]+", "-")
                .Trim('-');

            if (string.IsNullOrWhiteSpace(raw))
                raw = "scene";

            return raw;
        }

        private string RemoveDiacritics(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return "";

            var normalized = text.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();

            foreach (var c in normalized)
            {
                var uc = CharUnicodeInfo.GetUnicodeCategory(c);
                if (uc != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c);
                }
            }

            return sb.ToString()
                     .Normalize(NormalizationForm.FormC)
                     .Replace('đ', 'd')
                     .Replace('Đ', 'D');
        }

        private string GenerateSceneKey(string title)
        {
            if (string.IsNullOrWhiteSpace(title))
                return Guid.NewGuid().ToString("N");

            title = title.ToLower();

            title = System.Text.RegularExpressions.Regex
                .Replace(title, @"[^a-z0-9]+", "-")
                .Trim('-');

            if (string.IsNullOrWhiteSpace(title))
                title = "scene";

            return title + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
        }
    }
}