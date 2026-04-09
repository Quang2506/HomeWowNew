using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using System.Web.Script.Serialization;

using Core.Models;
using Core.ViewModels;
using Data;

using Services.Interfaces;
using Services.Implementations;

namespace HomeNow.Controllers
{
    public class PropertyController : Controller
    {
        private readonly IPropertyService _propertyService;
        private readonly IFavoriteService _favoriteService;
        private readonly IRedisCacheService _cache;

        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();
        private static readonly object SerializerLock = new object();

        private static readonly TimeSpan DropdownTtl = TimeSpan.FromHours(12);
        private static readonly TimeSpan FavMarkerTtl = TimeSpan.FromHours(6);

        private static readonly TimeSpan DetailTtl = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan SimilarTtl = TimeSpan.FromMinutes(15);

        private const int SimilarTake = 3;
        private const string DropdownVersionDefault = "1";
        private static readonly TimeSpan DropdownVersionTtl = TimeSpan.FromDays(3650);

        public PropertyController()
        {
            _propertyService = new PropertyService();
            _favoriteService = new FavoriteService();
            _cache = new RedisCacheService();
        }

        private static string NormalizeLangCode(string lang)
        {
            lang = (lang ?? "").Trim().ToLower();

            if (lang == "vi" || lang == "vi-vn") return "vi-VN";
            if (lang == "en" || lang == "en-us") return "en-US";
            if (lang == "zh" || lang == "zh-cn") return "zh-CN";

            return "vi-VN";
        }

        private int? GetCurrentUserId()
        {
            if (Session["CurrentUserId"] is int id1) return id1;
            if (Session["CurrentUserId"] != null && int.TryParse(Session["CurrentUserId"].ToString(), out var parsed)) return parsed;

            if (Session["UserId"] is int id2) return id2;
            if (Session["UserId"] != null && int.TryParse(Session["UserId"].ToString(), out var parsed2)) return parsed2;

            return null;
        }

        private string GetLang2()
        {
            var uiLang = System.Threading.Thread.CurrentThread.CurrentUICulture.Name;
            return uiLang.Length >= 2 ? uiLang.Substring(0, 2).ToLower() : "vi";
        }

        private string NormalizeMode(string mode)
        {
            var m = (mode ?? "rent").Trim().ToLower();
            return (m == "sale") ? "sale" : "rent";
        }

        private bool CacheEnabled => _cache != null && _cache.IsEnabled;

        private static string NormalizeKeyPart(string s, string fallback = "unknown")
        {
            s = (s ?? "").Trim().ToLower();
            return string.IsNullOrWhiteSpace(s) ? fallback : s;
        }

        private static string PickTranslated(string translatedValue, string fallbackValue)
        {
            return !string.IsNullOrWhiteSpace(translatedValue) ? translatedValue : fallbackValue;
        }
        private static string PickWardDisplayText(Ward w, string lang)
        {
            if (w == null) return "";

            lang = NormalizeLangCode(lang);

            if (lang == "en-US")
            {
                if (!string.IsNullOrWhiteSpace(w.PathWithTypeEn)) return w.PathWithTypeEn;
                if (!string.IsNullOrWhiteSpace(w.PathWithTypeVi)) return w.PathWithTypeVi;
                if (!string.IsNullOrWhiteSpace(w.NameWithType)) return w.NameWithType;
                return w.Name ?? "";
            }

            if (lang == "zh-CN")
            {
                if (!string.IsNullOrWhiteSpace(w.PathWithTypeZh)) return w.PathWithTypeZh;
                if (!string.IsNullOrWhiteSpace(w.PathWithTypeVi)) return w.PathWithTypeVi;
                if (!string.IsNullOrWhiteSpace(w.NameWithType)) return w.NameWithType;
                return w.Name ?? "";
            }

            if (!string.IsNullOrWhiteSpace(w.PathWithTypeVi)) return w.PathWithTypeVi;
            if (!string.IsNullOrWhiteSpace(w.NameWithType)) return w.NameWithType;
            return w.Name ?? "";
        }
        private static string FavIdsKey(int userId) => $"hn:fav:ids:{userId}";
        private static string FavMarkerKey(int userId) => $"hn:fav:marker:{userId}";

        private static string CitiesVersionKey() => "hn:dd:cities:version";
        private static string PricesVersionKey() => "hn:dd:prices:version";
        private static string TypesVersionKey() => "hn:dd:types:version";

        private static string CitiesKey(string lang, string version) => $"hn:dd:cities:v{NormalizeVersion(version)}:{lang}";
        private static string PricesKey(string lang, string version) => $"hn:dd:prices:v{NormalizeVersion(version)}:{lang}";
        private static string TypesKey(string lang, string version) => $"hn:dd:types:v{NormalizeVersion(version)}:{lang}";

        private static string DetailKey(string lang, int id) => $"hn:prop:detail:v3:{lang}:{id}";

        private static string SimilarKey(
            string lang,
            int? cityId,
            string listingType,
            string propertyType,
            long priceBucket,
            bool relaxed)
            => $"hn:prop:similar:{lang}:{cityId}:{NormalizeKeyPart(listingType)}:{NormalizeKeyPart(propertyType)}:pb:{priceBucket}:relax:{(relaxed ? 1 : 0)}";

        private static string SimilarKeyCityType(string lang, int? cityId, string listingType, string propertyType)
            => $"hn:prop:similar:ct:{lang}:{cityId}:{NormalizeKeyPart(listingType)}:{NormalizeKeyPart(propertyType)}";

        private static string SimilarKeyCityListing(string lang, int? cityId, string listingType)
            => $"hn:prop:similar:cl:{lang}:{cityId}:{NormalizeKeyPart(listingType)}";

        private static string ReqFavIdsKey(int userId) => $"__req:fav:ids:{userId}";
        private static string ReqFavCountKey(int userId) => $"__req:fav:count:{userId}";

        private static string NormalizeVersion(string version)
        {
            version = (version ?? "").Trim();
            return string.IsNullOrWhiteSpace(version) ? DropdownVersionDefault : version;
        }

        private async Task<string> GetCacheVersionAsync(string versionKey)
        {
            if (!CacheEnabled) return DropdownVersionDefault;

            try
            {
                var s = await _cache.GetStringAsync(versionKey);
                if (string.IsNullOrWhiteSpace(s))
                {
                    s = DropdownVersionDefault;
                    try
                    {
                        await _cache.SetStringAsync(versionKey, s, DropdownVersionTtl);
                    }
                    catch
                    {
                    }
                }

                return NormalizeVersion(s);
            }
            catch
            {
                return DropdownVersionDefault;
            }
        }

        private async Task<Tuple<string, string, string>> GetDropdownCacheKeysAsync(string lang)
        {
            var tCities = GetCacheVersionAsync(CitiesVersionKey());
            var tPrices = GetCacheVersionAsync(PricesVersionKey());
            var tTypes = GetCacheVersionAsync(TypesVersionKey());

            await Task.WhenAll(tCities, tPrices, tTypes);

            return Tuple.Create(
                CitiesKey(lang, tCities.Result),
                PricesKey(lang, tPrices.Result),
                TypesKey(lang, tTypes.Result)
            );
        }

        private async Task<T> CacheGetJsonAsync<T>(string key) where T : class
        {
            if (!CacheEnabled) return null;

            try
            {
                var s = await _cache.GetStringAsync(key);
                if (string.IsNullOrWhiteSpace(s)) return null;

                lock (SerializerLock)
                {
                    return Serializer.Deserialize<T>(s);
                }
            }
            catch
            {
                return null;
            }
        }

        private async Task CacheSetJsonAsync<T>(string key, T value, TimeSpan ttl) where T : class
        {
            if (!CacheEnabled || value == null) return;

            try
            {
                string s;
                lock (SerializerLock) { s = Serializer.Serialize(value); }
                await _cache.SetStringAsync(key, s, ttl);
            }
            catch
            {
            }
        }

        private static int ParseMarkerCount(string marker)
        {
            if (string.IsNullOrWhiteSpace(marker)) return -1;
            return int.TryParse(marker, out var n) ? n : -1;
        }

        private async Task<int[]> GetFavoriteIdsCachedAsync(int userId, string lang)
        {
            var reqKey = ReqFavIdsKey(userId);
            if (HttpContext?.Items[reqKey] is int[] cachedIds)
                return cachedIds;

            var setKey = FavIdsKey(userId);
            var markerKey = FavMarkerKey(userId);

            if (CacheEnabled)
            {
                try
                {
                    var marker = await _cache.GetStringAsync(markerKey);
                    var markerCount = ParseMarkerCount(marker);

                    if (markerCount == 0)
                    {
                        var empty = Array.Empty<int>();
                        if (HttpContext != null) HttpContext.Items[reqKey] = empty;
                        return empty;
                    }

                    var idsFromCache = await _cache.GetSetMembersIntAsync(setKey);
                    if (idsFromCache != null && idsFromCache.Length > 0)
                    {
                        if (markerCount <= 0)
                            await _cache.SetStringAsync(markerKey, idsFromCache.Length.ToString(), FavMarkerTtl);

                        if (HttpContext != null) HttpContext.Items[reqKey] = idsFromCache;
                        return idsFromCache;
                    }
                }
                catch
                {
                }
            }

            var idsDb = await _favoriteService.GetFavoriteIdsAsync(userId);
            idsDb = idsDb ?? new int[0];

            if (CacheEnabled)
            {
                try
                {
                    await _cache.ReplaceSetAsync(setKey, idsDb);
                    await _cache.SetStringAsync(markerKey, idsDb.Length.ToString(), FavMarkerTtl);
                }
                catch { }
            }

            if (HttpContext != null) HttpContext.Items[reqKey] = idsDb;
            return idsDb;
        }

        private async Task<HashSet<int>> GetFavoriteSetCachedAsync(int? userId, string lang)
        {
            if (!userId.HasValue) return null;
            var ids = await GetFavoriteIdsCachedAsync(userId.Value, lang);
            return new HashSet<int>(ids ?? Array.Empty<int>());
        }

        private async Task<int> GetFavoriteCountCachedAsync(int? userId, string lang)
        {
            if (!userId.HasValue) return 0;

            var uid = userId.Value;
            var reqKey = ReqFavCountKey(uid);
            if (HttpContext?.Items[reqKey] is int cachedCount)
                return cachedCount;

            var setKey = FavIdsKey(uid);
            var markerKey = FavMarkerKey(uid);

            if (CacheEnabled)
            {
                try
                {
                    var marker = await _cache.GetStringAsync(markerKey);
                    var markerCount = ParseMarkerCount(marker);

                    if (markerCount == 0)
                    {
                        if (HttpContext != null) HttpContext.Items[reqKey] = 0;
                        return 0;
                    }

                    var len = await _cache.GetSetLengthAsync(setKey);
                    if (len > 0)
                    {
                        var n = (int)len;
                        if (HttpContext != null) HttpContext.Items[reqKey] = n;
                        return n;
                    }

                    if (markerCount > 0)
                    {
                        var ids = await GetFavoriteIdsCachedAsync(uid, lang);
                        var n = ids.Length;
                        if (HttpContext != null) HttpContext.Items[reqKey] = n;
                        return n;
                    }
                }
                catch
                {
                }
            }

            var idsDb = await GetFavoriteIdsCachedAsync(uid, lang);
            var countDb = idsDb.Length;
            if (HttpContext != null) HttpContext.Items[reqKey] = countDb;
            return countDb;
        }

        private async Task<bool> IsFavoriteDbAsync(int userId, int propertyId)
        {
            using (var db = new AppDbContext())
            {
                return await db.Favorites.AsNoTracking()
                    .AnyAsync(f => f.UserId == userId && f.PropertyId == propertyId && f.Status == 1);
            }
        }

        [HttpPost]
        public async Task<ActionResult> ToggleFavorite(int propertyId = 0, int id = 0)
        {
            if (propertyId <= 0) propertyId = id;

            var userId = GetCurrentUserId();
            if (!userId.HasValue)
                return Json(new { success = false, needLogin = true }, JsonRequestBehavior.DenyGet);

            var lang = NormalizeLangCode(GetLang2());

            var summary = await _favoriteService.ToggleFavoriteWithSummaryAsync(userId.Value, propertyId, lang);
            summary = summary ?? new FavoriteToggleResult { IsFavorite = false, FavoriteIds = new int[0], FavoriteCount = 0 };

            if (CacheEnabled)
            {
                var setKey = FavIdsKey(userId.Value);
                var markerKey = FavMarkerKey(userId.Value);

                try
                {
                    await _cache.ReplaceSetAsync(setKey, summary.FavoriteIds ?? Array.Empty<int>());
                    await _cache.SetStringAsync(markerKey, summary.FavoriteCount.ToString(), FavMarkerTtl);
                }
                catch { }
            }

            HttpContext?.Items.Remove(ReqFavIdsKey(userId.Value));
            HttpContext?.Items.Remove(ReqFavCountKey(userId.Value));

            return Json(new
            {
                success = true,
                isFavorite = summary.IsFavorite,
                favoriteCount = summary.FavoriteCount,
                favoriteIds = summary.FavoriteIds ?? new int[0]
            }, JsonRequestBehavior.DenyGet);
        }

        [HttpGet]
        [Authorize]
        public async Task<ActionResult> Favorites()
        {
            var userId = GetCurrentUserId();
            if (!userId.HasValue) return RedirectToAction("Index", "Home");

            var lang = NormalizeLangCode(GetLang2());
            ViewBag.FavoriteCount = await GetFavoriteCountCachedAsync(userId, lang);

            var list = await _favoriteService.GetFavoritesAsync(userId.Value, lang);
            return View(list);
        }

        [HttpGet]
        [AllowAnonymous]
        [OutputCache(NoStore = true, Duration = 0, VaryByParam = "*")]
        public async Task<ActionResult> HeaderFavoriteInfo()
        {
            Response.Cache.SetCacheability(HttpCacheability.NoCache);
            Response.Cache.SetNoStore();
            Response.Cache.SetExpires(DateTime.UtcNow.AddSeconds(-1));

            var userId = GetCurrentUserId();
            if (!userId.HasValue)
                return Json(new { isAuth = false, favoriteCount = 0, favoriteIds = new int[0] }, JsonRequestBehavior.AllowGet);

            var lang = NormalizeLangCode(GetLang2());
            var ids = await GetFavoriteIdsCachedAsync(userId.Value, lang);

            return Json(new
            {
                isAuth = true,
                favoriteCount = ids.Length,
                favoriteIds = ids
            }, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        [AllowAnonymous]
        public Task<ActionResult> FavoriteSummary() => HeaderFavoriteInfo();

        private async Task TryIncrementViewCountAsync(int propertyId)
        {
            if (propertyId <= 0) return;

            try
            {
                using (var db = new AppDbContext())
                {
                    await db.Database.ExecuteSqlCommandAsync(@"
                        UPDATE public.properties
                        SET view_count = COALESCE(view_count, 0) + 1
                        WHERE property_id = @p0
                          AND status = 'published';
                    ", propertyId);
                }
            }
            catch { }
        }

        private static decimal GetBucketStep(string listingType)
        {
            return string.Equals((listingType ?? "").Trim(), "rent", StringComparison.OrdinalIgnoreCase)
                ? 1_000_000m
                : 100_000_000m;
        }

        private static long ToPriceBucket(decimal price, decimal step)
        {
            if (step <= 0m) step = 1m;
            if (price <= 0m) return 0;
            var k = (long)Math.Round(price / step, MidpointRounding.AwayFromZero);
            return k;
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult> Detail(int id)
        {
            var uiLang = System.Threading.Thread.CurrentThread.CurrentUICulture.Name;
            var lang = (uiLang ?? "").Trim().ToLower();
            if (lang == "vi" || lang == "vi-vn") lang = "vi-VN";
            else if (lang == "en" || lang == "en-us") lang = "en-US";
            else if (lang == "zh" || lang == "zh-cn") lang = "zh-CN";
            else lang = "vi-VN";

            int? currentUserId = null;
            if (Session["CurrentUserId"] != null && int.TryParse(Session["CurrentUserId"].ToString(), out var s1))
                currentUserId = s1;
            else if (Session["UserId"] != null && int.TryParse(Session["UserId"].ToString(), out var s2))
                currentUserId = s2;

            using (var db = new AppDbContext())
            {
                var p = await db.Properties
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.PropertyId == id && x.Status == "published");

                if (p == null)
                    return HttpNotFound();

                await db.Database.ExecuteSqlCommandAsync(
                    "UPDATE public.properties SET view_count = COALESCE(view_count, 0) + 1 WHERE property_id = @p0",
                    id);

                var tr = await db.PropertyTranslations
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.PropertyId == id && x.LangCode == lang);

                string title = !string.IsNullOrWhiteSpace(tr != null ? tr.Title : null) ? tr.Title : p.Title;
                string addr = !string.IsNullOrWhiteSpace(tr != null ? tr.AddressLine : null) ? tr.AddressLine : p.AddressLine;
                string description = !string.IsNullOrWhiteSpace(tr != null ? tr.Description : null) ? tr.Description : p.Description;
                string inforProperty = !string.IsNullOrWhiteSpace(tr != null ? tr.InforProperty : null) ? tr.InforProperty : p.InforProperty;

                var orientation = tr != null ? (tr.Orientation ?? "") : "";
                var moveInStatus = tr != null ? (tr.MoveInStatus ?? "") : "";
                var floorInfo = tr != null ? (tr.FloorInfo ?? "") : "";
                var waterInfo = tr != null ? (tr.WaterInfo ?? "") : "";
                var electricityInfo = tr != null ? (tr.ElectricityInfo ?? "") : "";
                var leaseTerm = tr != null ? (tr.LeaseTerm ?? "") : "";
                var viewingNote = tr != null ? (tr.ViewingNote ?? "") : "";
                var updatedAgoText = FormatUpdatedAgoText(p.UpdatedAt ?? p.CreatedAt, lang);

                var images = await db.PropertyImages
                    .AsNoTracking()
                    .Where(x => x.PropertyId == id)
                    .OrderByDescending(x => x.IsCover)
                    .ThenBy(x => x.SortOrder)
                    .ThenBy(x => x.ImageId)
                    .Select(x => new PropertyImageItemVm
                    {
                        ImageId = x.ImageId,
                        ImageUrl = x.ImageUrl,
                        ThumbUrl = x.ThumbUrl,
                        OriginalFileName = x.OriginalFileName,
                        SortOrder = x.SortOrder,
                        IsCover = x.IsCover
                    })
                    .ToListAsync();

                var amenityCodes = (p.Amenities ?? "")
                    .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => (x ?? "").Trim())
                    .Where(x => x.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var amenityMasters = new List<AmenityMaster>();
                if (amenityCodes.Any())
                {
                    amenityMasters = await db.AmenitiesMaster
                        .AsNoTracking()
                        .Where(x => x.IsActive && amenityCodes.Contains(x.Code))
                        .OrderBy(x => x.DisplayOrder)
                        .ThenBy(x => x.AmenityId)
                        .ToListAsync();
                }

                var amenityItems = amenityMasters
                    .Select(x => new AmenityDisplayVm
                    {
                        Code = x.Code,
                        Name = lang == "en-US"
                            ? (!string.IsNullOrWhiteSpace(x.NameEn) ? x.NameEn : x.NameVi)
                            : lang == "zh-CN"
                                ? (!string.IsNullOrWhiteSpace(x.NameZh) ? x.NameZh : x.NameVi)
                                : x.NameVi,
                        IconUrl = x.IconUrl
                    })
                    .Where(x => !string.IsNullOrWhiteSpace(x.Name))
                    .ToList();

                bool isFavorite = false;
                if (currentUserId.HasValue)
                {
                    isFavorite = await db.Favorites
                        .AsNoTracking()
                        .AnyAsync(x => x.UserId == currentUserId.Value && x.PropertyId == id && x.Status == 1);
                }

                var cityName = "";
                if (p.CityId.HasValue)
                {
                    var city = await db.Cities
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x => x.CityId == p.CityId.Value);

                    if (city != null)
                    {
                        cityName = lang == "en-US"
                            ? (!string.IsNullOrWhiteSpace(city.NameEn) ? city.NameEn : city.NameVi)
                            : lang == "zh-CN"
                                ? (!string.IsNullOrWhiteSpace(city.NameZh) ? city.NameZh : city.NameVi)
                                : city.NameVi;
                    }
                }

                var mapQuery = (addr ?? "") + (string.IsNullOrWhiteSpace(cityName) ? "" : ", " + cityName);
                var mapEmbedUrl = string.IsNullOrWhiteSpace(mapQuery)
                    ? ""
                    : "https://www.google.com/maps?q=" + HttpUtility.UrlEncode(mapQuery) + "&output=embed";

                var mapClickUrl = string.IsNullOrWhiteSpace(mapQuery)
                    ? ""
                    : "https://www.google.com/maps/search/?api=1&query=" + HttpUtility.UrlEncode(mapQuery);

                var similarQuery = db.Properties
                .AsNoTracking()
                .Where(x => x.PropertyId != id && x.Status == "published");

                if (p.CityId.HasValue)
                    similarQuery = similarQuery.Where(x => x.CityId == p.CityId);

                if (p.WardId.HasValue)
                    similarQuery = similarQuery.Where(x => x.WardId == p.WardId);

                if (!string.IsNullOrWhiteSpace(p.ListingType))
                    similarQuery = similarQuery.Where(x => x.ListingType == p.ListingType);

                if (!string.IsNullOrWhiteSpace(p.PropertyType))
                    similarQuery = similarQuery.Where(x => x.PropertyType == p.PropertyType);

                var similarProps = await similarQuery
                    .OrderByDescending(x => x.IsFeatured ?? 0)
                    .ThenByDescending(x => x.ViewCount ?? 0)
                    .ThenByDescending(x => x.CreatedAt)
                    .Take(15)
                    .ToListAsync();

                var similarIds = similarProps.Select(x => x.PropertyId).ToList();
                var similarTranslations = await db.PropertyTranslations
                    .AsNoTracking()
                    .Where(x => similarIds.Contains(x.PropertyId) && x.LangCode == lang)
                    .ToListAsync();

                var similar = similarProps.Select(x =>
                {
                    var xtr = similarTranslations.FirstOrDefault(t => t.PropertyId == x.PropertyId);
                    var xTitle = !string.IsNullOrWhiteSpace(xtr != null ? xtr.Title : null) ? xtr.Title : x.Title;
                    var xAddr = !string.IsNullOrWhiteSpace(xtr != null ? xtr.AddressLine : null) ? xtr.AddressLine : x.AddressLine;
                    var xInfor = !string.IsNullOrWhiteSpace(xtr != null ? xtr.InforProperty : null) ? xtr.InforProperty : x.InforProperty;

                    return new PropertyListItemViewModel
                    {
                        PropertyId = x.PropertyId,
                        Title = xTitle,
                        Address = xAddr,
                        ThumbnailUrl = x.CoverImageUrl,
                        Area = x.AreaSqm ?? 0f,
                        InforProperty = xInfor,
                        InforTags = string.IsNullOrWhiteSpace(xInfor)
                         ? new List<string>()
                         : xInfor.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                             .Select(t => (t ?? "").Trim())
                             .Where(t => t.Length > 0)
                             .ToList(),
                        Price = x.Price ?? 0m,
                        ListingType = x.ListingType,
                        PropertyType = x.PropertyType,
                        IsVrAvailable = x.IsVrAvailable ?? false,
                        ViewCount = x.ViewCount ?? 0
                    };
                }).ToList();

                var vm = new PropertyDetailViewModel
                {
                    PropertyId = p.PropertyId,
                    Title = title,
                    AddressLine = addr,
                    CityName = cityName,
                    ListingType = p.ListingType,
                    PropertyType = PickTranslated(tr?.PropertyType, p.PropertyType),
                    Price = p.Price ?? 0m,
                    Area = p.AreaSqm ?? 0f,
                    InforProperty = inforProperty,
                    InforTags = string.IsNullOrWhiteSpace(inforProperty)
                        ? new List<string>()
                        : inforProperty.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(t => (t ?? "").Trim())
                            .Where(t => t.Length > 0)
                            .ToList(),
                    IsVrAvailable = p.IsVrAvailable ?? false,
                    CoverImageUrl = p.CoverImageUrl,
                    Description = description,

                    Orientation = orientation,
                    MoveInStatus = moveInStatus,
                    FloorInfo = floorInfo,
                    WaterInfo = waterInfo,
                    ElectricityInfo = electricityInfo,
                    LeaseTerm = leaseTerm,
                    ViewingNote = viewingNote,
                    UpdatedAgoText = updatedAgoText,

                    MapEmbedUrl = mapEmbedUrl,
                    MapClickUrl = mapClickUrl,

                    IsFavorite = isFavorite,
                    Similar = similar,
                    Amenities = amenityItems,
                    Images = images
                };

                return View(vm);
            }
        }


        private async Task<List<PropertyListItemViewModel>> QuerySimilarTierAsync(
            AppDbContext db,
            string lang,
            Property current,
            bool filterListingType,
            bool filterPropertyType,
            bool filterApproxPrice,
            decimal basePrice,
            decimal step,
            long bucket,
            int take)
        {
            var q =
                from pp in db.Properties.AsNoTracking()
                join tr2 in db.PropertyTranslations.AsNoTracking()
                    on new { Id = pp.PropertyId, Lang = lang }
                    equals new { Id = tr2.PropertyId, Lang = tr2.LangCode }
                    into gj
                from tr2 in gj.DefaultIfEmpty()
                where pp.Status == "published"
                   && pp.PropertyId != current.PropertyId
                   && pp.CityId == current.CityId
                select new { pp, tr2 };

            if (filterListingType)
                q = q.Where(x => x.pp.ListingType == current.ListingType);

            if (filterPropertyType)
                q = q.Where(x => x.pp.PropertyType == current.PropertyType);

            if (filterApproxPrice && basePrice > 0m)
            {
                var bucketValue = bucket * step;
                var min = Math.Max(0m, bucketValue - (2m * step));
                var max = bucketValue + (2m * step);

                q = q.Where(x => x.pp.Price.HasValue
                              && x.pp.Price.Value >= min
                              && x.pp.Price.Value <= max);
            }

            var rows = await q
                .OrderByDescending(x => x.pp.IsFeatured)
                .ThenByDescending(x => x.pp.CreatedAt)
                .ThenByDescending(x => x.pp.PropertyId)
                .Take(Math.Max(60, take))
                .ToListAsync();

            var mapped = rows.Select(x =>
            {
                var pp = x.pp;
                var tr2 = x.tr2;

                var tTitle = PickTranslated(tr2?.Title, pp.Title);
                var tAddr = PickTranslated(tr2?.AddressLine, pp.AddressLine);
                var tInforProperty = PickTranslated(tr2?.InforProperty, pp.InforProperty);

                var price = pp.Price ?? 0m;
                var isFeaturedBool = (pp.IsFeatured ?? 0) > 0;
                var createdAt = pp.CreatedAt ?? DateTime.MinValue;

                return new
                {
                    Item = new PropertyListItemViewModel
                    {
                        PropertyId = pp.PropertyId,
                        Title = tTitle,
                        Address = tAddr,
                        ThumbnailUrl = pp.CoverImageUrl,
                        InforProperty = tInforProperty,
                        InforTags = ParseStringList(tInforProperty),
                        Area = pp.AreaSqm ?? 0f,
                        Price = price,
                        PriceLabel = (price > 0m) ? FormatPriceLabel(price, pp.ListingType) : "",
                        ListingType = pp.ListingType,
                        PropertyType = pp.PropertyType,
                        IsVrAvailable = pp.IsVrAvailable ?? false,
                        IsFavorite = false,
                        ViewCount = pp.ViewCount ?? 0
                    },
                    IsFeatured = isFeaturedBool,
                    CreatedAt = createdAt
                };
            }).ToList();

            if (basePrice > 0m)
            {
                mapped = mapped
                    .OrderBy(x => (x.Item.Price > 0m) ? Math.Abs(x.Item.Price - basePrice) : decimal.MaxValue)
                    .ThenByDescending(x => x.IsFeatured)
                    .ThenByDescending(x => x.CreatedAt)
                    .ThenByDescending(x => x.Item.PropertyId)
                    .ToList();
            }
            else
            {
                mapped = mapped
                    .OrderByDescending(x => x.IsFeatured)
                    .ThenByDescending(x => x.CreatedAt)
                    .ThenByDescending(x => x.Item.PropertyId)
                    .ToList();
            }

            return mapped.Select(x => x.Item).Take(take).ToList();
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult> Vr(int id)
        {
            var lang = NormalizeLangCode(GetLang2());

            using (var db = new AppDbContext())
            {
                var p = await db.Properties.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.PropertyId == id);

                if (p == null) return HttpNotFound();
                if (!string.Equals(p.Status, "published", StringComparison.OrdinalIgnoreCase))
                    return HttpNotFound();

                if (!(p.IsVrAvailable ?? false))
                    return RedirectToAction("Detail", new { id });

                var scenes = await db.VrScenes
                    .Where(s => s.PropertyId == id)
                    .Include(s => s.Hotspots.Select(h => h.Translations))
                    .Include(s => s.Translations)
                    .ToListAsync();

                if (scenes == null || scenes.Count == 0)
                    return RedirectToAction("Detail", new { id });

                ViewBag.PropertyId = id;

                var vm = new HomeNow.ViewModels.VrViewModel
                {
                    Lang = lang,
                    Scenes = scenes
                };

                return View("Vr", vm);
            }
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult> List(
        string mode = "rent",
        int? cityId = null,
        int? wardId = null,
        string priceRange = null,
        string propertyType = null,
        string keyword = null,
        int page = 1,
        int pageSize = 10)
        {
            mode = NormalizeMode(mode);
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 10;
            if (pageSize > 60) pageSize = 60;

            var lang = NormalizeLangCode(GetLang2());

            var vm = new HomeIndexViewModel
            {
                TransactionType = mode,
                CityId = cityId,
                WardId = wardId,
                PriceRange = priceRange,
                PropertyType = propertyType,
                Keyword = keyword,
                HasSearch = true,
                Page = page,
                PageSize = pageSize
            };

            await FillDropDownAndHeroCachedAsync(vm, lang);

            // mặc định city = Nam Định nếu chưa có cityId
            if (!vm.CityId.HasValue)
            {
                var defaultNamDinh = (vm.Cities ?? new List<CityDropDownItem>())
                    .FirstOrDefault(c =>
                    {
                        var name = (c.Name ?? "").Trim().ToLower();
                        return name == "nam định" || name == "nam dinh";
                    });

                if (defaultNamDinh != null)
                {
                    vm.CityId = defaultNamDinh.CityId;
                }
            }

            await FillWardDropDownAsync(vm, lang);

            var userId = GetCurrentUserId();
            var favoriteSet = await GetFavoriteSetCachedAsync(userId, lang);
            ViewBag.FavoriteCount = await GetFavoriteCountCachedAsync(userId, lang);

            var pr = await _propertyService.SearchPagedAsync(
                lang,
                mode,
                vm.CityId,
                vm.WardId,
                vm.PriceRange,
                vm.PropertyType,
                vm.Keyword,
                vm.Page,
                vm.PageSize);

            vm.TotalItems = pr.TotalItems;
            vm.TotalPages = (int)Math.Ceiling(pr.TotalItems / (double)pageSize);
            if (vm.TotalPages <= 0) vm.TotalPages = 1;
            if (vm.Page > vm.TotalPages) vm.Page = vm.TotalPages;

            vm.SearchResults = (pr.Items ?? new List<PropertyListViewModel>())
                .Select(x => ToHomeItem(x, favoriteSet, mode))
                .ToList();

            return View(vm);
        }
        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult> LoadMoreList(
            string mode = "rent",
            int? cityId = null,
            int? wardId = null,
            string priceRange = null,
            string propertyType = null,
            string keyword = null,
            int page = 2,
            int pageSize = 10)
        {
            mode = NormalizeMode(mode);
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 10;

            var lang = NormalizeLangCode(GetLang2());
            var userId = GetCurrentUserId();
            var favoriteSet = await GetFavoriteSetCachedAsync(userId, lang);

            var pr = await _propertyService.SearchPagedAsync(lang, mode, cityId, wardId, priceRange, propertyType, keyword, page, pageSize);

            var totalPages = (int)Math.Ceiling(pr.TotalItems / (double)pageSize);
            if (totalPages <= 0) totalPages = 1;
            if (page > totalPages) return Content("");

            var list = (pr.Items ?? new List<PropertyListViewModel>())
                .Select(x => ToHomeItem(x, favoriteSet, mode))
                .ToList();

            return PartialView("~/Views/Home/_PropertyRowList.cshtml", list);
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<JsonResult> GetWardsByCity(int cityId)
        {
            var lang = NormalizeLangCode(GetLang2());

            using (var db = new AppDbContext())
            {
                var wards = await db.Wards.AsNoTracking()
                    .Where(w => w.Cityid.HasValue && w.Cityid.Value == cityId)
                    .OrderBy(w => w.PathWithTypeVi)
                    .ThenBy(w => w.NameWithType)
                    .ThenBy(w => w.Name)
                    .ToListAsync();

                var result = wards.Select(w => new
                {
                    id = w.Id,
                    name = PickWardDisplayText(w, lang)
                }).ToList();

                return Json(result, JsonRequestBehavior.AllowGet);
            }
        }

        private async Task FillDropDownAndHeroCachedAsync(HomeIndexViewModel vm, string lang)
        {
            List<CityDropDownItem> cities = null;
            List<PriceFilterDropDownItem> prices = null;
            List<PropertyTypeDropDownItem> types = null;

            string citiesKey = null;
            string pricesKey = null;
            string typesKey = null;

            if (CacheEnabled)
            {
                var keys = await GetDropdownCacheKeysAsync(lang);
                citiesKey = keys.Item1;
                pricesKey = keys.Item2;
                typesKey = keys.Item3;

                var tCities = CacheGetJsonAsync<List<CityDropDownItem>>(citiesKey);
                var tPrices = CacheGetJsonAsync<List<PriceFilterDropDownItem>>(pricesKey);
                var tTypes = CacheGetJsonAsync<List<PropertyTypeDropDownItem>>(typesKey);
                await Task.WhenAll(tCities, tPrices, tTypes);

                cities = tCities.Result;
                prices = tPrices.Result;
                types = tTypes.Result;
            }

            if (cities != null && prices != null && types != null)
            {
                vm.Cities = cities;
                vm.PriceFilters = prices;
                vm.PropertyTypes = types;

                var cityForBg = vm.CityId.HasValue
                    ? (vm.Cities ?? new List<CityDropDownItem>()).FirstOrDefault(c => c.CityId == vm.CityId.Value)
                    : (vm.Cities ?? new List<CityDropDownItem>()).FirstOrDefault();

                ViewBag.HeroBackground = cityForBg?.BackgroundUrl ?? "/Assets/Cities/Banner.png";
                return;
            }

            using (var db = new AppDbContext())
            {
                var cList = await db.Cities.AsNoTracking()
                    .Where(c => c.IsActive)
                    .OrderBy(c => c.DisplayOrder)
                    .ToListAsync();

                vm.Cities = cList.Select(c => new CityDropDownItem
                {
                    CityId = c.CityId,
                    Name = lang == "en-US" ? (c.NameEn ?? c.NameVi)
                         : lang == "zh-CN" ? (c.NameZh ?? c.NameVi)
                         : c.NameVi,
                    BackgroundUrl = c.BackgroundUrl
                }).ToList();

                var pList = await db.PriceFilters.AsNoTracking()
                    .Where(p => p.IsActive)
                    .OrderBy(p => p.DisplayOrder)
                    .ToListAsync();

                vm.PriceFilters = pList.Select(p => new PriceFilterDropDownItem
                {
                    Code = p.Code,
                    Name = lang == "en-US" ? (p.NameEn ?? p.NameVi)
                         : lang == "zh-CN" ? (p.NameZh ?? p.NameVi)
                         : p.NameVi,
                    MinPrice = p.MinPrice,
                    MaxPrice = p.MaxPrice
                }).ToList();

                var tList = await db.PropertyTypes.AsNoTracking()
                    .Where(t => t.IsActive)
                    .OrderBy(t => t.DisplayOrder)
                    .ToListAsync();

                vm.PropertyTypes = tList.Select(t => new PropertyTypeDropDownItem
                {
                    Code = t.Code,
                    Name = lang == "en-US" ? (t.NameEn ?? t.NameVi)
                         : lang == "zh-CN" ? (t.NameZh ?? t.NameVi)
                         : t.NameVi
                }).ToList();

                var cityForBg = vm.CityId.HasValue
                    ? cList.FirstOrDefault(c => c.CityId == vm.CityId.Value)
                    : cList.FirstOrDefault();

                ViewBag.HeroBackground = cityForBg?.BackgroundUrl ?? "/Assets/Cities/Banner.png";
            }

            if (CacheEnabled)
            {
                if (string.IsNullOrWhiteSpace(citiesKey) || string.IsNullOrWhiteSpace(pricesKey) || string.IsNullOrWhiteSpace(typesKey))
                {
                    var keys = await GetDropdownCacheKeysAsync(lang);
                    citiesKey = keys.Item1;
                    pricesKey = keys.Item2;
                    typesKey = keys.Item3;
                }

                await CacheSetJsonAsync(citiesKey, vm.Cities, DropdownTtl);
                await CacheSetJsonAsync(pricesKey, vm.PriceFilters, DropdownTtl);
                await CacheSetJsonAsync(typesKey, vm.PropertyTypes, DropdownTtl);
            }
        }

        private async Task FillWardDropDownAsync(HomeIndexViewModel vm, string lang)
        {
            if (vm == null)
                return;

            vm.Wards = new List<WardDropDownItem>();

            if (!vm.CityId.HasValue)
                return;

            using (var db = new AppDbContext())
            {
                var wards = await db.Wards.AsNoTracking()
                    .Where(w => w.Cityid.HasValue && w.Cityid.Value == vm.CityId.Value)
                    .OrderBy(w => w.PathWithTypeVi)
                    .ThenBy(w => w.NameWithType)
                    .ThenBy(w => w.Name)
                    .ToListAsync();

                vm.Wards = wards.Select(w => new WardDropDownItem
                {
                    WardId = w.Id,
                    CityId = w.Cityid,
                    Name = PickWardDisplayText(w, lang)
                }).ToList();
            }
        }

        private PropertyListItemViewModel ToHomeItem(PropertyListViewModel x, ISet<int> favoriteIds, string fallbackListingType)
        {
            var listingType = string.IsNullOrWhiteSpace(x.ListingType) ? fallbackListingType : x.ListingType;

            var price = x.Price ?? 0m;
            var priceLabel = price > 0m ? FormatPriceLabel(price, listingType) : "";

            var area = x.AreaSqm.HasValue ? (float)x.AreaSqm.Value : (float)(x.AreaM2 ?? 0m);

            var tags = (x.InforTags != null && x.InforTags.Any())
                ? x.InforTags.ToList()
                : ParseStringList(x.InforProperty);

            return new PropertyListItemViewModel
            {
                PropertyId = x.Id,
                Title = x.Title,
                Address = x.Address,

                Price = price,
                PriceLabel = priceLabel,

                Area = area,

                InforProperty = x.InforProperty,
                InforTags = tags,

                ThumbnailUrl = x.CoverImageUrl,
                ListingType = listingType,
                PropertyType = x.PropertyType,
                IsVrAvailable = x.IsVrAvailable,

                IsFavorite = favoriteIds != null && favoriteIds.Contains(x.Id),
                ViewCount = x.ViewCount
            };
        }

        private string FormatPriceLabel(decimal price, string listingType)
        {
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            var s = price.ToString("#,0", vi);

            if ((listingType ?? "").ToLower() == "rent")
                s += " /tháng";

            return s;
        }

        private static List<string> ParseStringList(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return new List<string>();
            raw = raw.Trim();

            try
            {
                if (raw.StartsWith("["))
                {
                    lock (SerializerLock)
                    {
                        var arr = Serializer.Deserialize<string[]>(raw);
                        return (arr ?? new string[0])
                            .Select(x => (x ?? "").Trim())
                            .Where(x => x.Length > 0)
                            .Distinct()
                            .ToList();
                    }
                }
            }
            catch { }

            return raw.Split(new[] { ',', ';', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => x.Length > 0)
                .Distinct()
                .ToList();
        }
        private static List<string> ParseAmenityCodes(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return new List<string>();

            return raw.Split(new[] { ',', ';', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => (x ?? "").Trim())
                .Where(x => x.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static string PickAmenityName(AmenityMaster item, string lang)
        {
            lang = NormalizeLangCode(lang);

            if (lang == "en-US")
                return !string.IsNullOrWhiteSpace(item.NameEn) ? item.NameEn : item.NameVi;

            if (lang == "zh-CN")
                return !string.IsNullOrWhiteSpace(item.NameZh) ? item.NameZh : item.NameVi;

            return item.NameVi;
        }

        private async Task<List<AmenityDisplayVm>> BuildAmenityDisplayListAsync(
        AppDbContext db,
        string lang,
        string amenityCodesRaw,
        string fallbackAmenitiesText)
        {
            var result = new List<AmenityDisplayVm>();

            // amenities trong property sẽ là code: air_conditioner,fan,...
            var normalizedCodes = ParseAmenityCodes(amenityCodesRaw);

            if (normalizedCodes.Any())
            {
                var masters = await db.AmenitiesMaster.AsNoTracking()
                    .Where(x => x.IsActive && normalizedCodes.Contains(x.Code))
                    .OrderBy(x => x.DisplayOrder)
                    .ThenBy(x => x.AmenityId)
                    .ToListAsync();

                if (masters.Any())
                {
                    foreach (var code in normalizedCodes)
                    {
                        var item = masters.FirstOrDefault(x =>
                            string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));

                        if (item == null) continue;

                        result.Add(new AmenityDisplayVm
                        {
                            Code = item.Code,
                            Name = PickAmenityName(item, lang),
                            IconUrl = item.IconUrl
                        });
                    }
                }
            }

            // fallback cũ: nếu property chưa lưu code thì dùng text cũ
            if (result.Any())
                return result;

            return ParseStringList(fallbackAmenitiesText)
                .Select(x => new AmenityDisplayVm
                {
                    Code = "",
                    Name = x,
                    IconUrl = ""
                })
                .ToList();
        }


        private static string BuildMapEmbedUrl(string query)
        {
            var q = Uri.EscapeDataString(query ?? "");
            return $"https://www.google.com/maps?q={q}&output=embed";
        }

        private static string BuildMapDirectionsUrl(string query)
        {
            var q = Uri.EscapeDataString(query ?? "");
            return $"https://www.google.com/maps/dir/?api=1&destination={q}&travelmode=driving";
        }
        private static string FormatUpdatedAgoText(DateTime? updatedAt, string lang)
        {
            if (!updatedAt.HasValue)
                return "";

            var now = DateTime.UtcNow;
            var diff = now - updatedAt.Value;

            if (diff.TotalMinutes < 1)
            {
                return lang == "en-US" ? "Just updated"
                     : lang == "zh-CN" ? "刚刚更新"
                     : "Vừa cập nhật";
            }

            if (diff.TotalHours < 1)
            {
                var minutes = Math.Max(1, (int)Math.Floor(diff.TotalMinutes));
                return lang == "en-US" ? minutes + " minutes ago"
                     : lang == "zh-CN" ? minutes + "分钟前"
                     : minutes + " phút trước";
            }

            if (diff.TotalDays < 1)
            {
                var hours = Math.Max(1, (int)Math.Floor(diff.TotalHours));
                return lang == "en-US" ? hours + " hours ago"
                     : lang == "zh-CN" ? hours + "小时前"
                     : hours + " giờ trước";
            }

            var days = Math.Max(1, (int)Math.Floor(diff.TotalDays));
            return lang == "en-US" ? days + " days ago"
                 : lang == "zh-CN" ? days + "天前"
                 : days + " ngày trước";
        }

    }
}