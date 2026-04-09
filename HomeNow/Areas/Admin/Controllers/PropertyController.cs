using Core.Models;
using Core.ViewModels.Admin;
using HomeNow.Filters;
using Services.Interfaces;
using Services.Implementations;
using Data;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;

namespace HomeNow.Areas.Admin.Controllers
{
    [AdminAuthorize]
    public class PropertyController : Controller
    {
        private readonly IPropertyService _propertyService;
        private readonly IRedisCacheService _cache;

        private class InforTagEntry
        {
            public string Code { get; set; }
            public int Quantity { get; set; }
        }
        private class PropertyTypeLookupItem
        {
            public string Code { get; set; }
            public string NameVi { get; set; }
            public string NameEn { get; set; }
            public string NameZh { get; set; }
            public bool IsActive { get; set; }
            public int DisplayOrder { get; set; }
        }
        public PropertyController(IPropertyService propertyService)
        {
            _propertyService = propertyService;
            _cache = new RedisCacheService();
        }

        public async Task<ActionResult> Index(
            string q = null,
            int? cityId = null,
            int? wardId = null,
            string status = null,
            string listingType = null)
        {
            ViewBag.Title = "Properties";

            LoadDropdowns(null, cityId, wardId);

            var items = await _propertyService.AdminSearchAsync(
                q,
                cityId,
                wardId,
                status,
                listingType,
                "vi-VN");

            return View(items);
        }

        public ActionResult Create(int? ownerId = null, long? sourceLeadId = null)
        {
            LoadDropdowns(ownerId, null, null);

            var vm = new PropertyEditVm
            {
                OwnerId = ownerId.GetValueOrDefault(),
                Status = "published",
                ListingType = "rent",
                IsVrAvailable = true,
                IsFeatured = 0
            };

            EnsureTranslationObjects(vm);

            if (sourceLeadId.HasValue && sourceLeadId.Value > 0)
            {
                PrefillFromLead(vm, sourceLeadId.Value, ownerId);
                ViewBag.SourceLeadId = sourceLeadId.Value;
            }

            return View("Edit", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(PropertyEditVm vm, long? sourceLeadId)
        {
            EnsureTranslationObjects(vm);

            SyncSelectedAmenities(vm);
            SyncSelectedInforTags(vm);
            SyncOrientationCode(vm);
            SyncInforPropertyFallback(vm);
            SyncSharedRawFields(vm);
            HydrateTextsFromMaster(vm);

            NormalizeAndValidateVm(vm, false);

            LoadDropdowns(vm.OwnerId, vm.CityId, vm.WardId);
            ViewBag.SourceLeadId = sourceLeadId;

            if (!ModelState.IsValid)
                return View("Edit", vm);

            var coverFile = Request.Files["CoverImage"];
            if (coverFile != null && coverFile.ContentLength > 0)
            {
                vm.CoverImageUrl = SaveCover(coverFile);
            }

            var id = await _propertyService.AdminCreateAsync(vm, User.Identity.Name);

            var galleryFiles = GetFilesByKey("GalleryImages");
            var galleryTokens = GetGalleryFileTokens();
            var selectedNewGalleryCoverToken = (Request["NewGalleryCoverToken"] ?? "").Trim();

            if (galleryFiles.Count > 0)
            {
                await SaveGalleryFilesAsync(
                    id,
                    galleryFiles,
                    galleryTokens,
                    User.Identity.Name,
                    selectedNewGalleryCoverToken);
            }

            await MarkLeadConvertedAfterCreateAsync(sourceLeadId, id, vm.OwnerId);
            await ClearPropertyDetailCacheAsync(id);

            TempData["ok"] = "Property created successfully.";
            return RedirectToAction("Edit", new { id });
        }

        public async Task<ActionResult> Edit(int id)
        {
            var vm = await _propertyService.AdminGetEditVmAsync(id, "vi-VN");

            if (vm == null)
                return HttpNotFound();

            EnsureTranslationObjects(vm);
            PrepareMasterSelections(vm);

            vm.ExistingImages = await LoadGalleryAsync(id);
            LoadDropdowns(vm.OwnerId, vm.CityId, vm.WardId);

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(PropertyEditVm vm)
        {
            EnsureTranslationObjects(vm);

            SyncSelectedAmenities(vm);
            SyncSelectedInforTags(vm);
            SyncOrientationCode(vm);
            SyncInforPropertyFallback(vm);
            SyncSharedRawFields(vm);
            HydrateTextsFromMaster(vm);

            NormalizeAndValidateVm(vm, true);

            LoadDropdowns(vm.OwnerId, vm.CityId, vm.WardId);

            if (vm.PropertyId.HasValue)
                vm.ExistingImages = await LoadGalleryAsync(vm.PropertyId.Value);

            if (!ModelState.IsValid)
                return View(vm);

            var selectedExistingCoverImageId = ToNullableInt(Request["SelectedExistingCoverImageId"]);
            var selectedNewGalleryCoverToken = (Request["NewGalleryCoverToken"] ?? "").Trim();
            var galleryTokens = GetGalleryFileTokens();

            var coverFile = Request.Files["CoverImage"];
            if (coverFile != null && coverFile.ContentLength > 0)
            {
                var old = vm.CoverImageUrl;
                vm.CoverImageUrl = SaveCover(coverFile);

                if (!string.IsNullOrWhiteSpace(old) && !UrlEquals(old, vm.CoverImageUrl))
                {
                    TryDeleteWebFile(old);
                }
            }

            await _propertyService.AdminUpdateAsync(vm, User.Identity.Name);

            var galleryFiles = GetFilesByKey("GalleryImages");
            if (vm.PropertyId.HasValue && galleryFiles.Count > 0)
            {
                await SaveGalleryFilesAsync(
                    vm.PropertyId.Value,
                    galleryFiles,
                    galleryTokens,
                    User.Identity.Name,
                    selectedNewGalleryCoverToken);
            }

            if (vm.PropertyId.HasValue && selectedExistingCoverImageId.HasValue && selectedExistingCoverImageId.Value > 0)
            {
                await ApplyGalleryCoverAsync(vm.PropertyId.Value, selectedExistingCoverImageId.Value, User.Identity.Name);
            }

            if (vm.PropertyId.HasValue)
            {
                await ClearPropertyDetailCacheAsync(vm.PropertyId.Value);
            }

            TempData["ok"] = "Saved successfully.";
            return RedirectToAction("Edit", new { id = vm.PropertyId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> SetGalleryCover(int propertyId, int imageId)
        {
            var ok = await ApplyGalleryCoverAsync(propertyId, imageId, User.Identity.Name);
            if (!ok)
            {
                TempData["err"] = "Image not found.";
                return RedirectToAction("Edit", new { id = propertyId });
            }

            await ClearPropertyDetailCacheAsync(propertyId);

            TempData["ok"] = "Cover image updated.";
            return RedirectToAction("Edit", new { id = propertyId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteGalleryImage(int propertyId, int imageId)
        {
            string imageUrl = null;
            string thumbUrl = null;

            using (var db = new AppDbContext())
            {
                var image = await db.PropertyImages
                    .FirstOrDefaultAsync(x => x.ImageId == imageId && x.PropertyId == propertyId);

                if (image == null)
                {
                    TempData["err"] = "Image not found.";
                    return RedirectToAction("Edit", new { id = propertyId });
                }

                imageUrl = image.ImageUrl;
                thumbUrl = image.ThumbUrl;

                db.PropertyImages.Remove(image);
                await db.SaveChangesAsync();

                await RefreshGalleryCoverAsync(db, propertyId, User.Identity.Name);
                await db.SaveChangesAsync();
            }

            TryDeleteWebFile(imageUrl);
            if (!UrlEquals(imageUrl, thumbUrl))
                TryDeleteWebFile(thumbUrl);

            await ClearPropertyDetailCacheAsync(propertyId);

            TempData["ok"] = "Gallery image deleted.";
            return RedirectToAction("Edit", new { id = propertyId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Delete(int id)
        {
            using (var db = new AppDbContext())
            using (var tx = db.Database.BeginTransaction())
            {
                try
                {
                    var property = await db.Properties
                        .FirstOrDefaultAsync(x => x.PropertyId == id);

                    if (property == null)
                    {
                        TempData["err"] = "Property not found.";
                        return RedirectToAction("Index");
                    }

                    var coverImageUrl = property.CoverImageUrl;

                    var propertyImages = await db.PropertyImages
                        .Where(x => x.PropertyId == id)
                        .ToListAsync();

                    var galleryUrls = propertyImages
                        .SelectMany(x => new[] { x.ImageUrl, x.ThumbUrl })
                        .Where(x => !string.IsNullOrWhiteSpace(x))
                        .Distinct()
                        .ToList();

                    if (propertyImages.Count > 0)
                    {
                        db.PropertyImages.RemoveRange(propertyImages);
                    }

                    var scenes = await db.VrScenes
                        .Where(x => x.PropertyId == id)
                        .ToListAsync();

                    var sceneIds = scenes.Select(x => x.Id).ToList();

                    var panoUrls = scenes
                        .Where(x => !string.IsNullOrWhiteSpace(x.PanoramaUrl))
                        .Select(x => x.PanoramaUrl)
                        .Distinct()
                        .ToList();

                    if (sceneIds.Count > 0)
                    {
                        var hotspotIds = await db.VrHotspots
                            .Where(x => sceneIds.Contains(x.SceneId))
                            .Select(x => x.Id)
                            .ToListAsync();

                        if (hotspotIds.Count > 0)
                        {
                            var hotspotTranslations = await db.VrHotspotTranslations
                                .Where(x => hotspotIds.Contains(x.HotspotId))
                                .ToListAsync();

                            if (hotspotTranslations.Count > 0)
                            {
                                db.VrHotspotTranslations.RemoveRange(hotspotTranslations);
                            }

                            var hotspots = await db.VrHotspots
                                .Where(x => hotspotIds.Contains(x.Id))
                                .ToListAsync();

                            if (hotspots.Count > 0)
                            {
                                db.VrHotspots.RemoveRange(hotspots);
                            }
                        }

                        var sceneTranslations = await db.VrSceneTranslations
                            .Where(x => sceneIds.Contains(x.SceneId))
                            .ToListAsync();

                        if (sceneTranslations.Count > 0)
                        {
                            db.VrSceneTranslations.RemoveRange(sceneTranslations);
                        }

                        if (scenes.Count > 0)
                        {
                            db.VrScenes.RemoveRange(scenes);
                        }
                    }

                    var propertyTranslations = await db.PropertyTranslations
                        .Where(x => x.PropertyId == id)
                        .ToListAsync();

                    if (propertyTranslations.Count > 0)
                    {
                        db.PropertyTranslations.RemoveRange(propertyTranslations);
                    }

                    db.Properties.Remove(property);

                    await db.SaveChangesAsync();
                    tx.Commit();

                    await ClearPropertyDetailCacheAsync(id);

                    TryDeleteWebFile(coverImageUrl);

                    foreach (var galleryUrl in galleryUrls)
                        TryDeleteWebFile(galleryUrl);

                    foreach (var panoUrl in panoUrls)
                        TryDeleteWebFile(panoUrl);

                    TryDeletePropertyImageFolder(id);
                    TryDeleteVrTileFolder(id);

                    TempData["ok"] = "Property deleted.";
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    tx.Rollback();
                    TempData["err"] = "Delete property failed: " + ex.Message;
                    return RedirectToAction("Index");
                }
            }
        }

        public JsonResult GetWards(int cityId)
        {
            using (var db = new AppDbContext())
            {
                var wardRows = db.Wards
                    .Where(x => x.Cityid == cityId)
                    .OrderBy(x => x.PathWithTypeVi)
                    .ThenBy(x => x.NameWithType)
                    .ThenBy(x => x.Name)
                    .ToList();

                var wards = wardRows
                    .Select(x => new
                    {
                        Value = x.Id,
                        Text = !string.IsNullOrWhiteSpace(x.PathWithTypeVi)
                            ? x.PathWithTypeVi
                            : (!string.IsNullOrWhiteSpace(x.NameWithType) ? x.NameWithType : x.Name)
                    })
                    .ToList();

                return Json(wards, JsonRequestBehavior.AllowGet);
            }
        }


        private void NormalizeAndValidateVm(PropertyEditVm vm, bool isEdit)
        {
            ModelState.Remove("OwnerId");
            ModelState.Remove("CityId");
            ModelState.Remove("WardId");
            ModelState.Remove("ListingType");
            ModelState.Remove("PropertyType");
            ModelState.Remove("Price");
            ModelState.Remove("AreaSqm");
            ModelState.Remove("Status");

            ModelState.Remove("Vi.Title");
            ModelState.Remove("Vi.Description");
            ModelState.Remove("Vi.AddressLine");
            ModelState.Remove("Vi.PropertyType");
            ModelState.Remove("Vi.Amenities");
            ModelState.Remove("Vi.InforProperty");

            ModelState.Remove("En.Title");
            ModelState.Remove("En.Description");
            ModelState.Remove("En.AddressLine");
            ModelState.Remove("En.PropertyType");
            ModelState.Remove("En.Amenities");
            ModelState.Remove("En.InforProperty");

            ModelState.Remove("Zh.Title");
            ModelState.Remove("Zh.Description");
            ModelState.Remove("Zh.AddressLine");
            ModelState.Remove("Zh.PropertyType");
            ModelState.Remove("Zh.Amenities");
            ModelState.Remove("Zh.InforProperty");

            NormalizeFeatured(vm);

            vm.ListingType = (Request["ListingType"] ?? "").Trim().ToLower();
            vm.PropertyType = (Request["PropertyType"] ?? "").Trim().ToLower();
            vm.Status = (Request["Status"] ?? vm.Status ?? "published").Trim().ToLower();
            vm.OrientationCode = (vm.OrientationCode ?? "").Trim();

            if (vm.OwnerId <= 0)
                ModelState.AddModelError("OwnerId", "Owner is required.");

            if (vm.CityId <= 0)
                ModelState.AddModelError("CityId", "City is required.");

            if (vm.WardId <= 0)
                ModelState.AddModelError("WardId", "Ward is required.");

            if (string.IsNullOrWhiteSpace(vm.ListingType))
                ModelState.AddModelError("ListingType", "Listing type is required.");

            if (string.IsNullOrWhiteSpace(vm.PropertyType))
                ModelState.AddModelError("PropertyType", "Property type is required.");

            if (string.IsNullOrWhiteSpace(vm.Status))
                ModelState.AddModelError("Status", "Status is required.");

            var rawPrice = (Request["Price"] ?? "").Trim();
            if (string.IsNullOrWhiteSpace(rawPrice))
            {
                ModelState.AddModelError("Price", "Price is required.");
            }
            else if (!TryParseDecimalFlexible(rawPrice, out decimal price))
            {
                ModelState.AddModelError("Price", "Price is invalid.");
            }
            else if (price <= 0)
            {
                ModelState.AddModelError("Price", "Price must be greater than 0.");
            }
            else
            {
                SetNumericProperty(vm, "Price", price);
            }

            var rawArea = (Request["AreaSqm"] ?? "").Trim();
            if (string.IsNullOrWhiteSpace(rawArea))
            {
                ModelState.AddModelError("AreaSqm", "Area is required.");
            }
            else if (!TryParseDecimalFlexible(rawArea, out decimal area))
            {
                ModelState.AddModelError("AreaSqm", "Area is invalid.");
            }
            else if (area <= 0)
            {
                ModelState.AddModelError("AreaSqm", "Area must be greater than 0.");
            }
            else
            {
                SetNumericProperty(vm, "AreaSqm", area);
            }

            ValidateOptionalPositiveDecimal("FloorInfoRaw", "Floor number");
            ValidateOptionalPositiveDecimal("WaterInfoRaw", "Water price");
            ValidateOptionalPositiveDecimal("ElectricityInfoRaw", "Electricity price");
            ValidateOptionalPositiveInteger("LeaseTermRaw", "Lease term (month)");
            ValidateSelectedInforTagQuantities();

            Action<string, string, string> requireNested = (langProp, childProp, label) =>
            {
                var value = GetNestedStringValue(vm, langProp, childProp);
                if (string.IsNullOrWhiteSpace(value))
                {
                    ModelState.AddModelError(langProp + "." + childProp, label + " is required.");
                }
            };

            requireNested("Vi", "Title", "Vietnamese title");
            requireNested("Vi", "AddressLine", "Vietnamese address");

            requireNested("En", "Title", "English title");
            requireNested("En", "AddressLine", "English address");

            requireNested("Zh", "Title", "Chinese title");
            requireNested("Zh", "AddressLine", "Chinese address");
        }

        private void LoadDropdowns(int? selectedOwnerId = null, int? selectedCityId = null, int? selectedWardId = null)
        {
            using (var db = new AppDbContext())
            {
                ViewBag.OwnerList = db.Users
                    .Where(x => x.Role == "landlord" || x.Role == "Landlord")
                    .OrderByDescending(x => x.CreatedAt)
                    .ToList()
                    .Select(x => new SelectListItem
                    {
                        Value = x.Id.ToString(),
                        Text = !string.IsNullOrWhiteSpace(x.Email)
                            ? ((x.DisplayName ?? ("User #" + x.Id)) + " (" + x.Email + ")")
                            : (!string.IsNullOrWhiteSpace(x.DisplayName) ? x.DisplayName : ("User #" + x.Id)),
                        Selected = selectedOwnerId.HasValue && x.Id == selectedOwnerId.Value
                    })
                    .ToList();

                ViewBag.CityList = db.Cities
                    .Where(x => x.IsActive)
                    .OrderBy(x => x.DisplayOrder)
                    .Select(x => new SelectListItem
                    {
                        Value = x.CityId.ToString(),
                        Text = x.NameVi
                    }).ToList();

                if (selectedCityId.HasValue && selectedCityId.Value > 0)
                {
                    var wardRows = db.Wards
                        .Where(x => x.Cityid == selectedCityId.Value)
                        .OrderBy(x => x.PathWithTypeVi)
                        .ThenBy(x => x.NameWithType)
                        .ThenBy(x => x.Name)
                        .ToList();

                    ViewBag.WardList = wardRows
                        .Select(x => new SelectListItem
                        {
                            Value = x.Id.ToString(),
                            Text = !string.IsNullOrWhiteSpace(x.PathWithTypeVi)
                                ? x.PathWithTypeVi
                                : (!string.IsNullOrWhiteSpace(x.NameWithType) ? x.NameWithType : x.Name),
                            Selected = selectedWardId.HasValue && x.Id == selectedWardId.Value
                        })
                        .ToList();
                }
                else
                {
                    ViewBag.WardList = Enumerable.Empty<SelectListItem>();
                }

                ViewBag.ListingTypeList = new[]
                {
            new SelectListItem{ Text="Rent", Value="rent"},
            new SelectListItem{ Text="Sale", Value="sale"}
        };

                var propertyTypeMaster = LoadPropertyTypeMaster(db);

                if (propertyTypeMaster.Any())
                {
                    ViewBag.PropertyTypeList = propertyTypeMaster
                        .OrderBy(x => x.DisplayOrder)
                        .ThenBy(x => x.Code)
                        .Select(x => new SelectListItem
                        {
                            Value = x.Code,
                            Text = x.NameVi
                        })
                        .ToList();
                }
                else
                {
                    ViewBag.PropertyTypeList = new[]
                    {
                new SelectListItem{ Text="Căn hộ", Value="apartment"},
                new SelectListItem{ Text="Nhà riêng", Value="house"},
                new SelectListItem{ Text="Biệt thự", Value="villa"},
                new SelectListItem{ Text="Văn phòng", Value="office"},
                new SelectListItem{ Text="Studio", Value="studio"}
            };
                }

                ViewBag.StatusList = new[]
                {
            new SelectListItem{ Text="published", Value="published"},
            new SelectListItem{ Text="draft", Value="draft"},
            new SelectListItem{ Text="rented", Value="rented"},
            new SelectListItem{ Text="sold", Value="sold"},
            new SelectListItem{ Text="hidden", Value="hidden"}
        };

                var amenityMaster = LoadMasterGroup(db, "amenity");
                var inforTagMaster = LoadMasterGroup(db, "infor_tag");
                var orientationMaster = LoadMasterGroup(db, "orientation");

                ViewBag.AmenityList = amenityMaster;
                ViewBag.InforTagList = inforTagMaster;
                ViewBag.OrientationList = orientationMaster
                    .Select(x => new SelectListItem
                    {
                        Value = x.Code,
                        Text = x.NameVi
                    })
                    .ToList();
            }
        }

        private void NormalizeFeatured(PropertyEditVm vm)
        {
            vm.IsFeatured = Request["IsFeatured"] == "1" ? 1 : 0;
        }

        private void SyncSelectedAmenities(PropertyEditVm vm)
        {
            var selectedAmenities = Request.Form.GetValues("SelectedAmenities") ?? new string[0];

            vm.Amenities = string.Join(",",
                selectedAmenities
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase));
        }

        private void SyncSelectedInforTags(PropertyEditVm vm)
        {
            var selectedInforTags = (Request.Form.GetValues("SelectedInforTags") ?? new string[0])
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var structured = new List<string>();

            foreach (var code in selectedInforTags)
            {
                var qtyRaw = (Request["InforTagQty_" + code] ?? "").Trim().Replace(",", "");

                if (int.TryParse(qtyRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int qty) && qty > 0)
                {
                    structured.Add(code + ":" + qty.ToString(CultureInfo.InvariantCulture));
                }
                else
                {
                    structured.Add(code);
                }
            }

            vm.InforProperty = string.Join(",", structured);
        }

        private void SyncOrientationCode(PropertyEditVm vm)
        {
            vm.OrientationCode = (Request["OrientationCode"] ?? vm.OrientationCode ?? "").Trim();
        }

        private void SyncInforPropertyFallback(PropertyEditVm vm)
        {
            if (vm == null)
                return;

            if (!string.IsNullOrWhiteSpace(vm.InforProperty))
                return;

            var viInfor = GetNestedStringValue(vm, "Vi", "InforProperty");
            var enInfor = GetNestedStringValue(vm, "En", "InforProperty");
            var zhInfor = GetNestedStringValue(vm, "Zh", "InforProperty");

            vm.InforProperty =
                !string.IsNullOrWhiteSpace(viInfor) ? viInfor :
                !string.IsNullOrWhiteSpace(enInfor) ? enInfor :
                !string.IsNullOrWhiteSpace(zhInfor) ? zhInfor :
                "";
        }

        private void SyncSharedRawFields(PropertyEditVm vm)
        {
            if (vm == null)
                return;

            EnsureTranslationObjects(vm);

            var floorInfo = NormalizePositiveDecimalString(Request["FloorInfoRaw"]);
            var waterInfo = NormalizePositiveDecimalString(Request["WaterInfoRaw"]);
            var electricityInfo = NormalizePositiveDecimalString(Request["ElectricityInfoRaw"]);
            var leaseTerm = NormalizePositiveIntegerString(Request["LeaseTermRaw"]);

            vm.Vi.FloorInfo = floorInfo;
            vm.En.FloorInfo = floorInfo;
            vm.Zh.FloorInfo = floorInfo;

            vm.Vi.WaterInfo = waterInfo;
            vm.En.WaterInfo = waterInfo;
            vm.Zh.WaterInfo = waterInfo;

            vm.Vi.ElectricityInfo = electricityInfo;
            vm.En.ElectricityInfo = electricityInfo;
            vm.Zh.ElectricityInfo = electricityInfo;

            vm.Vi.LeaseTerm = leaseTerm;
            vm.En.LeaseTerm = leaseTerm;
            vm.Zh.LeaseTerm = leaseTerm;
        }


        private void PrepareMasterSelections(PropertyEditVm vm)
        {
            if (vm == null)
                return;

            using (var db = new AppDbContext())
            {
                var orientationMaster = LoadMasterGroup(db, "orientation");
                var inforTagMaster = LoadMasterGroup(db, "infor_tag");
                var propertyTypeMaster = LoadPropertyTypeMaster(db);

                if (string.IsNullOrWhiteSpace(vm.OrientationCode))
                {
                    vm.OrientationCode = ResolveSingleCodeByAnyText(
                        orientationMaster,
                        vm.Vi?.Orientation,
                        vm.En?.Orientation,
                        vm.Zh?.Orientation);
                }

                if (string.IsNullOrWhiteSpace(vm.PropertyType))
                {
                    vm.PropertyType = ResolveSinglePropertyTypeCode(
                        propertyTypeMaster,
                        vm.Vi?.PropertyType,
                        vm.En?.PropertyType,
                        vm.Zh?.PropertyType);
                }

                var tokenSource = !string.IsNullOrWhiteSpace(vm.InforProperty)
                    ? vm.InforProperty
                    : string.Join(",",
                        new[]
                        {
                    vm.Vi?.InforProperty,
                    vm.En?.InforProperty,
                    vm.Zh?.InforProperty
                        }.Where(x => !string.IsNullOrWhiteSpace(x)));

                var normalizedInforTokens = NormalizeInforTagTokens(tokenSource, inforTagMaster);
                if (normalizedInforTokens.Any())
                {
                    vm.InforProperty = string.Join(",", normalizedInforTokens);
                }
            }
        }

        private void HydrateTextsFromMaster(PropertyEditVm vm)
        {
            if (vm == null)
                return;

            using (var db = new AppDbContext())
            {
                var orientationMaster = LoadMasterGroup(db, "orientation");
                var inforTagMaster = LoadMasterGroup(db, "infor_tag");
                var propertyTypeMaster = LoadPropertyTypeMaster(db);

                var orientation = orientationMaster.FirstOrDefault(x =>
                    string.Equals((x.Code ?? "").Trim(), (vm.OrientationCode ?? "").Trim(), StringComparison.OrdinalIgnoreCase));

                if (orientation != null)
                {
                    vm.Vi.Orientation = orientation.NameVi;
                    vm.En.Orientation = !string.IsNullOrWhiteSpace(orientation.NameEn) ? orientation.NameEn : orientation.NameVi;
                    vm.Zh.Orientation = !string.IsNullOrWhiteSpace(orientation.NameZh) ? orientation.NameZh : orientation.NameVi;
                }

                var propertyType = propertyTypeMaster.FirstOrDefault(x =>
                    string.Equals((x.Code ?? "").Trim(), (vm.PropertyType ?? "").Trim(), StringComparison.OrdinalIgnoreCase));

                if (propertyType != null)
                {
                    vm.Vi.PropertyType = propertyType.NameVi;
                    vm.En.PropertyType = !string.IsNullOrWhiteSpace(propertyType.NameEn) ? propertyType.NameEn : propertyType.NameVi;
                    vm.Zh.PropertyType = !string.IsNullOrWhiteSpace(propertyType.NameZh) ? propertyType.NameZh : propertyType.NameVi;
                }

                var parsedInforTags = ParseInforTagEntries(vm.InforProperty, inforTagMaster);
                if (parsedInforTags.Any())
                {
                    var viTexts = new List<string>();
                    var enTexts = new List<string>();
                    var zhTexts = new List<string>();

                    foreach (var entry in parsedInforTags)
                    {
                        var item = inforTagMaster.FirstOrDefault(x => EqualsIgnoreCase(x.Code, entry.Code));
                        if (item == null) continue;

                        viTexts.Add(FormatInforTagText(item.NameVi, entry.Quantity, "vi-VN"));
                        enTexts.Add(FormatInforTagText(!string.IsNullOrWhiteSpace(item.NameEn) ? item.NameEn : item.NameVi, entry.Quantity, "en-US"));
                        zhTexts.Add(FormatInforTagText(!string.IsNullOrWhiteSpace(item.NameZh) ? item.NameZh : item.NameVi, entry.Quantity, "zh-CN"));
                    }

                    vm.Vi.InforProperty = string.Join(", ", viTexts.Where(x => !string.IsNullOrWhiteSpace(x)));
                    vm.En.InforProperty = string.Join(", ", enTexts.Where(x => !string.IsNullOrWhiteSpace(x)));
                    vm.Zh.InforProperty = string.Join(", ", zhTexts.Where(x => !string.IsNullOrWhiteSpace(x)));
                }
            }
        }

        private List<AmenityMaster> LoadMasterGroup(AppDbContext db, string groupCode)
        {
            var sql = @"
         SELECT
            amenity_id    AS AmenityId,
            code          AS Code,
            name_vi       AS NameVi,
            name_en       AS NameEn,
            name_zh       AS NameZh,
            icon_url      AS IconUrl,
            is_active     AS IsActive,
            display_order AS DisplayOrder,
            created_at    AS CreatedAt,
            group_code    AS GroupCode
        FROM public.amenities_master
        WHERE is_active = TRUE
          AND COALESCE(group_code, 'amenity') = @p0
        ORDER BY display_order, amenity_id";

            return db.Database.SqlQuery<AmenityMaster>(sql, groupCode).ToList();
        }

        private string ResolveSingleCodeByAnyText(IEnumerable<AmenityMaster> source, params string[] values)
        {
            var items = source?.ToList() ?? new List<AmenityMaster>();
            foreach (var raw in values ?? new string[0])
            {
                var text = (raw ?? "").Trim();
                if (string.IsNullOrWhiteSpace(text))
                    continue;

                var found = items.FirstOrDefault(x =>
                    EqualsIgnoreCase(x.Code, text) ||
                    EqualsIgnoreCase(x.NameVi, text) ||
                    EqualsIgnoreCase(x.NameEn, text) ||
                    EqualsIgnoreCase(x.NameZh, text));

                if (found != null)
                    return found.Code;
            }

            return "";
        }

        private List<string> ResolveCodesFromMixedTexts(IEnumerable<AmenityMaster> source, params string[] values)
        {
            var items = source?.ToList() ?? new List<AmenityMaster>();
            var result = new List<string>();

            foreach (var raw in values ?? new string[0])
            {
                foreach (var token in SplitCsv(raw))
                {
                    var found = items.FirstOrDefault(x =>
                        EqualsIgnoreCase(x.Code, token) ||
                        EqualsIgnoreCase(x.NameVi, token) ||
                        EqualsIgnoreCase(x.NameEn, token) ||
                        EqualsIgnoreCase(x.NameZh, token));

                    if (found != null && !result.Contains(found.Code, StringComparer.OrdinalIgnoreCase))
                    {
                        result.Add(found.Code);
                    }
                }
            }

            return result;
        }

        private List<string> NormalizeInforTagTokens(string raw, IEnumerable<AmenityMaster> source)
        {
            var items = source?.ToList() ?? new List<AmenityMaster>();
            var result = new List<string>();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var token in SplitCsv(raw))
            {
                ParseInforTagToken(token, out string tokenText, out int qty);

                var found = items.FirstOrDefault(x =>
                    EqualsIgnoreCase(x.Code, tokenText) ||
                    EqualsIgnoreCase(x.NameVi, tokenText) ||
                    EqualsIgnoreCase(x.NameEn, tokenText) ||
                    EqualsIgnoreCase(x.NameZh, tokenText));

                if (found == null)
                    continue;

                if (qty <= 0)
                    qty = 1;

                if (!used.Add(found.Code))
                    continue;

                result.Add(found.Code + ":" + qty.ToString(CultureInfo.InvariantCulture));
            }

            return result;
        }

        private List<InforTagEntry> ParseInforTagEntries(string raw, IEnumerable<AmenityMaster> source)
        {
            var items = source?.ToList() ?? new List<AmenityMaster>();
            var result = new List<InforTagEntry>();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var token in SplitCsv(raw))
            {
                ParseInforTagToken(token, out string tokenText, out int qty);

                var found = items.FirstOrDefault(x =>
                    EqualsIgnoreCase(x.Code, tokenText) ||
                    EqualsIgnoreCase(x.NameVi, tokenText) ||
                    EqualsIgnoreCase(x.NameEn, tokenText) ||
                    EqualsIgnoreCase(x.NameZh, tokenText));

                if (found == null)
                    continue;

                if (qty <= 0)
                    qty = 1;

                if (!used.Add(found.Code))
                    continue;

                result.Add(new InforTagEntry
                {
                    Code = found.Code,
                    Quantity = qty
                });
            }

            return result;
        }

        private void ParseInforTagToken(string rawToken, out string tokenText, out int qty)
        {
            tokenText = (rawToken ?? "").Trim();
            qty = 1;

            if (string.IsNullOrWhiteSpace(tokenText))
                return;

            var idx = tokenText.IndexOf(':');
            if (idx <= 0)
                return;

            var left = tokenText.Substring(0, idx).Trim();
            var right = tokenText.Substring(idx + 1).Trim().Replace(",", "");

            tokenText = left;

            if (int.TryParse(right, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) && parsed > 0)
            {
                qty = parsed;
            }
        }

        private string FormatInforTagText(string text, int quantity, string langCode)
        {
            text = (text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(text))
                return "";

            if (quantity <= 0)
                quantity = 1;

            if (string.Equals(langCode, "zh-CN", StringComparison.OrdinalIgnoreCase))
                return quantity.ToString(CultureInfo.InvariantCulture) + " " + text;

            return quantity.ToString(CultureInfo.InvariantCulture) + " " + text;
        }

        private List<string> SplitCsv(string raw)
        {
            return (raw ?? "")
                .Split(new[] { ',', ';', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => (x ?? "").Trim())
                .Where(x => x.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private bool EqualsIgnoreCase(string a, string b)
        {
            return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private bool TryParseDecimalFlexible(string raw, out decimal value)
        {
            value = 0;

            if (string.IsNullOrWhiteSpace(raw))
                return false;

            raw = raw.Trim()
                     .Replace(" ", "")
                     .Replace("\u00A0", "");

            var commaCount = raw.Count(c => c == ',');
            var dotCount = raw.Count(c => c == '.');

            if (commaCount > 0 && dotCount > 0)
            {
                var lastComma = raw.LastIndexOf(',');
                var lastDot = raw.LastIndexOf('.');

                var decimalSep = lastComma > lastDot ? ',' : '.';
                var thousandSep = decimalSep == ',' ? '.' : ',';

                raw = raw.Replace(thousandSep.ToString(), "");
                raw = raw.Replace(decimalSep, '.');
            }
            else if (commaCount > 0)
            {
                if (commaCount > 1)
                {
                    raw = raw.Replace(",", "");
                }
                else
                {
                    var idx = raw.IndexOf(',');
                    var digitsAfter = raw.Length - idx - 1;

                    if (digitsAfter == 3)
                        raw = raw.Replace(",", "");
                    else
                        raw = raw.Replace(',', '.');
                }
            }
            else if (dotCount > 0)
            {
                if (dotCount > 1)
                {
                    var lastDot = raw.LastIndexOf('.');
                    raw = raw.Substring(0, lastDot).Replace(".", "") + "." + raw.Substring(lastDot + 1);
                }
                else
                {
                    var idx = raw.IndexOf('.');
                    var digitsAfter = raw.Length - idx - 1;

                    if (digitsAfter == 3)
                        raw = raw.Replace(".", "");
                }
            }

            return decimal.TryParse(raw, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out value);
        }


        private void ValidateOptionalPositiveInteger(string fieldName, string label)
        {
            var raw = (Request[fieldName] ?? "").Trim();

            if (string.IsNullOrWhiteSpace(raw))
                return;

            raw = raw.Replace(",", "");

            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) || value <= 0)
            {
                ModelState.AddModelError(fieldName, label + " must be a positive integer.");
            }
        }

        private void ValidateOptionalPositiveDecimal(string fieldName, string label)
        {
            var raw = (Request[fieldName] ?? "").Trim();

            if (string.IsNullOrWhiteSpace(raw))
                return;

            if (!TryParseDecimalFlexible(raw, out decimal value) || value <= 0)
            {
                ModelState.AddModelError(fieldName, label + " must be greater than 0.");
            }
        }

        private void ValidateSelectedInforTagQuantities()
        {
            var selectedInforTags = (Request.Form.GetValues("SelectedInforTags") ?? new string[0])
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var code in selectedInforTags)
            {
                var raw = (Request["InforTagQty_" + code] ?? "").Trim();

                if (string.IsNullOrWhiteSpace(raw))
                {
                    ModelState.AddModelError("InforTagQty_" + code, "Quantity is required.");
                    continue;
                }

                raw = raw.Replace(",", "");

                if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) || value <= 0)
                {
                    ModelState.AddModelError("InforTagQty_" + code, "Quantity must be a positive integer.");
                }
            }
        }

        private string NormalizePositiveIntegerString(string raw)
        {
            raw = (raw ?? "").Trim();

            if (string.IsNullOrWhiteSpace(raw))
                return "";

            raw = raw.Replace(",", "");

            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) || value <= 0)
                return "";

            return value.ToString(CultureInfo.InvariantCulture);
        }

        private string NormalizePositiveDecimalString(string raw)
        {
            raw = (raw ?? "").Trim();

            if (string.IsNullOrWhiteSpace(raw))
                return "";

            if (!TryParseDecimalFlexible(raw, out decimal value) || value <= 0)
                return "";

            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private void SetNumericProperty<TModel>(TModel model, string propertyName, decimal value)
        {
            var prop = typeof(TModel).GetProperty(propertyName);
            if (prop == null || !prop.CanWrite)
                return;

            var targetType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
            var converted = Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
            prop.SetValue(model, converted);
        }

        private void EnsureTranslationObjects(object obj)
        {
            EnsureSubObject(obj, "Vi", "vi-VN");
            EnsureSubObject(obj, "En", "en-US");
            EnsureSubObject(obj, "Zh", "zh-CN");
        }

        private void EnsureSubObject(object obj, string propertyName, string langCode)
        {
            if (obj == null)
                return;

            var prop = obj.GetType().GetProperty(propertyName);
            if (prop == null || !prop.CanWrite)
                return;

            var current = prop.GetValue(obj);
            if (current != null)
                return;

            var type = prop.PropertyType;
            if (type.GetConstructor(Type.EmptyTypes) == null)
                return;

            var instance = Activator.CreateInstance(type);

            var langProp = type.GetProperty("LangCode");
            if (langProp != null && langProp.CanWrite)
            {
                langProp.SetValue(instance, langCode);
            }

            prop.SetValue(obj, instance);
        }

        private string GetNestedStringValue(object obj, string subPropertyName, string childPropertyName)
        {
            if (obj == null)
                return "";

            var subProp = obj.GetType().GetProperty(subPropertyName);
            if (subProp == null)
                return "";

            var subObj = subProp.GetValue(obj);
            if (subObj == null)
                return "";

            var childProp = subObj.GetType().GetProperty(childPropertyName);
            if (childProp == null)
                return "";

            var value = childProp.GetValue(subObj);
            return (value ?? "").ToString().Trim();
        }

        private string SaveCover(HttpPostedFileBase file)
        {
            var ext = Path.GetExtension(file.FileName).ToLower();
            var allow = new[] { ".jpg", ".jpeg", ".png", ".webp" };

            if (!allow.Contains(ext))
                throw new Exception("Invalid image format");

            var urlFolder = "/Assets/properties/" + DateTime.Now.ToString("yyyyMMdd");
            var physicalFolder = MapVirtualToPhysical(urlFolder);

            if (!Directory.Exists(physicalFolder))
                Directory.CreateDirectory(physicalFolder);

            var name = Guid.NewGuid().ToString("N") + ext;
            file.SaveAs(Path.Combine(physicalFolder, name));

            return urlFolder + "/" + name;
        }

        private List<HttpPostedFileBase> GetFilesByKey(string key)
        {
            var result = new List<HttpPostedFileBase>();

            if (Request?.Files == null || Request.Files.Count == 0)
                return result;

            for (var i = 0; i < Request.Files.Count; i++)
            {
                var file = Request.Files[i];
                var name = Request.Files.AllKeys[i];

                if (!string.Equals(name, key, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (file == null || file.ContentLength <= 0)
                    continue;

                result.Add(file);
            }

            return result;
        }

        private List<string> GetGalleryFileTokens()
        {
            return (Request.Form.GetValues("GalleryFileTokens") ?? new string[0])
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .ToList();
        }

        private int? ToNullableInt(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return null;

            if (int.TryParse(raw.Trim(), out int v) && v > 0)
                return v;

            return null;
        }

        private async Task<List<PropertyImageAdminVm>> LoadGalleryAsync(int propertyId)
        {
            using (var db = new AppDbContext())
            {
                return await db.PropertyImages.AsNoTracking()
                    .Where(x => x.PropertyId == propertyId && x.IsActive)
                    .OrderByDescending(x => x.IsCover)
                    .ThenBy(x => x.SortOrder)
                    .ThenBy(x => x.ImageId)
                    .Select(x => new PropertyImageAdminVm
                    {
                        ImageId = x.ImageId,
                        ImageUrl = x.ImageUrl,
                        ThumbUrl = x.ThumbUrl,
                        OriginalFileName = x.OriginalFileName,
                        SortOrder = x.SortOrder,
                        IsCover = x.IsCover,
                        IsActive = x.IsActive
                    })
                    .ToListAsync();
            }
        }

        private async Task SaveGalleryFilesAsync(
            int propertyId,
            IList<HttpPostedFileBase> files,
            IList<string> fileTokens,
            string userName,
            string selectedNewCoverToken)
        {
            if (propertyId <= 0 || files == null || files.Count == 0)
                return;

            using (var db = new AppDbContext())
            {
                var property = await db.Properties.FirstOrDefaultAsync(x => x.PropertyId == propertyId);
                if (property == null)
                    return;

                var existingImages = await db.PropertyImages
                    .Where(x => x.PropertyId == propertyId && x.IsActive)
                    .ToListAsync();

                var nextSort = existingImages.Count > 0
                    ? existingImages.Max(x => x.SortOrder)
                    : 0;

                var useNewSelectedCover = !string.IsNullOrWhiteSpace(selectedNewCoverToken);

                if (useNewSelectedCover)
                {
                    foreach (var ex in existingImages)
                        ex.IsCover = false;
                }

                var hasAnyCover = existingImages.Any(x => x.IsCover);

                for (int i = 0; i < files.Count; i++)
                {
                    var file = files[i];
                    var token = (fileTokens != null && i < fileTokens.Count) ? (fileTokens[i] ?? "").Trim() : "";

                    var savedUrl = SaveGalleryFile(file, propertyId);
                    nextSort++;

                    var isSelectedCover = useNewSelectedCover &&
                                          !string.IsNullOrWhiteSpace(token) &&
                                          string.Equals(token, selectedNewCoverToken, StringComparison.OrdinalIgnoreCase);

                    var img = new PropertyImage
                    {
                        PropertyId = propertyId,
                        ImageUrl = savedUrl,
                        ThumbUrl = savedUrl,
                        OriginalFileName = Path.GetFileName(file.FileName),
                        SortOrder = nextSort,
                        IsCover = false,
                        IsActive = true,
                        CreatedAt = DateTime.Now,
                        CreatedUid = userName
                    };

                    if (isSelectedCover)
                    {
                        img.IsCover = true;
                        property.CoverImageUrl = savedUrl;
                        hasAnyCover = true;
                    }
                    else if (!useNewSelectedCover && !hasAnyCover)
                    {
                        img.IsCover = true;
                        property.CoverImageUrl = savedUrl;
                        hasAnyCover = true;
                    }

                    db.PropertyImages.Add(img);
                }

                property.UpdatedAt = DateTime.Now;
                property.UpdatedUid = userName;

                await db.SaveChangesAsync();
            }
        }

        private async Task<bool> ApplyGalleryCoverAsync(int propertyId, int imageId, string userName)
        {
            using (var db = new AppDbContext())
            {
                var property = await db.Properties.FirstOrDefaultAsync(x => x.PropertyId == propertyId);
                if (property == null)
                    return false;

                var images = await db.PropertyImages
                    .Where(x => x.PropertyId == propertyId && x.IsActive)
                    .ToListAsync();

                var target = images.FirstOrDefault(x => x.ImageId == imageId);
                if (target == null)
                    return false;

                foreach (var img in images)
                    img.IsCover = false;

                target.IsCover = true;
                property.CoverImageUrl = target.ImageUrl;
                property.UpdatedAt = DateTime.Now;
                property.UpdatedUid = userName;

                await db.SaveChangesAsync();
                return true;
            }
        }

        private async Task RefreshGalleryCoverAsync(AppDbContext db, int propertyId, string userName)
        {
            var property = await db.Properties.FirstOrDefaultAsync(x => x.PropertyId == propertyId);
            if (property == null)
                return;

            var images = await db.PropertyImages
                .Where(x => x.PropertyId == propertyId && x.IsActive)
                .OrderByDescending(x => x.IsCover)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.ImageId)
                .ToListAsync();

            if (images.Count == 0)
            {
                property.CoverImageUrl = null;
                property.UpdatedAt = DateTime.Now;
                property.UpdatedUid = userName;
                return;
            }

            foreach (var img in images)
                img.IsCover = false;

            var first = images.First();
            first.IsCover = true;

            property.CoverImageUrl = first.ImageUrl;
            property.UpdatedAt = DateTime.Now;
            property.UpdatedUid = userName;
        }

        private string SaveGalleryFile(HttpPostedFileBase file, int propertyId)
        {
            var ext = Path.GetExtension(file.FileName).ToLower();
            var allow = new[] { ".jpg", ".jpeg", ".png", ".webp" };

            if (!allow.Contains(ext))
                throw new Exception("Invalid image format");

            var urlFolder = "/Assets/properties/" + propertyId + "/gallery";
            var physicalFolder = MapVirtualToPhysical(urlFolder);

            if (!Directory.Exists(physicalFolder))
                Directory.CreateDirectory(physicalFolder);

            var name = Guid.NewGuid().ToString("N") + ext;
            file.SaveAs(Path.Combine(physicalFolder, name));

            return urlFolder + "/" + name;
        }

        private static string DetailCacheKey(string lang, int propertyId)
        {
            return $"hn:prop:detail:v2:{lang}:{propertyId}";
        }

        private async Task ClearPropertyDetailCacheAsync(int propertyId)
        {
            if (propertyId <= 0 || _cache == null)
                return;

            var langs = new[]
            {
                "vi-VN", "en-US", "zh-CN",
                "vi", "en", "zh"
            };

            foreach (var lang in langs.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    await _cache.DeleteAsync(DetailCacheKey(lang, propertyId));
                }
                catch
                {
                }
            }
        }

        private bool UrlEquals(string a, string b)
        {
            return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private string ToAppRelativePath(string path)
        {
            path = (path ?? "").Trim();

            if (string.IsNullOrWhiteSpace(path))
                return path;

            if (path.StartsWith("~/", StringComparison.OrdinalIgnoreCase))
                return path;

            if (path.StartsWith("/", StringComparison.OrdinalIgnoreCase))
                return "~" + path;

            return "~/" + path.TrimStart('/');
        }

        private string MapVirtualToPhysical(string virtualPath)
        {
            var appRelative = ToAppRelativePath(virtualPath);
            return Server.MapPath(appRelative);
        }

        private void TryDeleteWebFile(string virtualPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(virtualPath))
                    return;

                var path = MapVirtualToPhysical(virtualPath);
                if (!string.IsNullOrWhiteSpace(path) && System.IO.File.Exists(path))
                {
                    System.IO.File.Delete(path);
                }
            }
            catch
            {
            }
        }

        private void TryDeletePropertyImageFolder(int propertyId)
        {
            try
            {
                var physicalFolder = MapVirtualToPhysical("~/Assets/properties/" + propertyId);

                if (!string.IsNullOrWhiteSpace(physicalFolder) && Directory.Exists(physicalFolder))
                {
                    Directory.Delete(physicalFolder, true);
                }
            }
            catch
            {
            }
        }

        private void TryDeleteVrTileFolder(int propertyId)
        {
            try
            {
                var physicalFolder = MapVirtualToPhysical("~/Assets/VrTiles/" + propertyId);

                if (!string.IsNullOrWhiteSpace(physicalFolder) && Directory.Exists(physicalFolder))
                {
                    Directory.Delete(physicalFolder, true);
                }
            }
            catch
            {
            }
        }
        private List<PropertyTypeLookupItem> LoadPropertyTypeMaster(AppDbContext db)
        {
            var sql = @"
        SELECT
            code          AS Code,
            name_vi       AS NameVi,
            name_en       AS NameEn,
            name_zh       AS NameZh,
            is_active     AS IsActive,
            display_order AS DisplayOrder
        FROM public.property_types
        WHERE is_active = TRUE
        ORDER BY display_order, id";

            return db.Database.SqlQuery<PropertyTypeLookupItem>(sql).ToList();
        }

        private string ResolveSinglePropertyTypeCode(IEnumerable<PropertyTypeLookupItem> source, params string[] values)
        {
            var items = source?.ToList() ?? new List<PropertyTypeLookupItem>();

            foreach (var raw in values ?? new string[0])
            {
                var text = (raw ?? "").Trim();
                if (string.IsNullOrWhiteSpace(text))
                    continue;

                var found = items.FirstOrDefault(x =>
                    EqualsIgnoreCase(x.Code, text) ||
                    EqualsIgnoreCase(x.NameVi, text) ||
                    EqualsIgnoreCase(x.NameEn, text) ||
                    EqualsIgnoreCase(x.NameZh, text));

                if (found != null)
                    return found.Code;
            }

            return "";
        }

        private void PrefillFromLead(PropertyEditVm vm, long sourceLeadId, int? ownerId)
        {
            using (var db = new AppDbContext())
            {
                var lead = db.Leads.AsNoTracking()
                    .FirstOrDefault(x => x.LeadId == sourceLeadId && x.LeadType == "landlord_request");

                if (lead == null)
                    return;

                if ((!ownerId.HasValue || ownerId.Value <= 0) && lead.UserId.HasValue && lead.UserId.Value > 0)
                {
                    vm.OwnerId = lead.UserId.Value;
                }

                var address = (lead.PropertyAddress ?? "").Trim();
                var notes = (lead.CustomerNotes ?? "").Trim();

                if (!string.IsNullOrWhiteSpace(address))
                {
                    vm.Vi.AddressLine = address;
                    vm.En.AddressLine = address;
                    vm.Zh.AddressLine = address;
                }

                if (!string.IsNullOrWhiteSpace(notes))
                {
                    vm.Vi.Description = notes;
                    vm.En.Description = notes;
                    vm.Zh.Description = notes;
                }
            }
        }

        private async Task MarkLeadConvertedAfterCreateAsync(long? sourceLeadId, int propertyId, int? ownerId)
        {
            if (!sourceLeadId.HasValue || sourceLeadId.Value <= 0 || propertyId <= 0)
                return;

            using (var db = new AppDbContext())
            {
                var lead = await db.Leads.FirstOrDefaultAsync(x =>
                    x.LeadId == sourceLeadId.Value &&
                    x.LeadType == "landlord_request");

                if (lead == null)
                    return;

                lead.PropertyId = propertyId;

                if (ownerId.HasValue && ownerId.Value > 0)
                {
                    lead.UserId = ownerId.Value;
                }

                lead.Status = "converted";
                await db.SaveChangesAsync();
            }
        }
    }
}