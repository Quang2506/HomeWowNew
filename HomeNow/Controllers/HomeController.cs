using Core.Models;
using Core.ViewModels;
using Data;
using Services.Implementations;
using Services.Interfaces;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using System.Web.Script.Serialization;

namespace HomeNow.Controllers
{
    public class HomeController : BaseController
    {
        private readonly IPropertyService _propertyService;
        private readonly IRedisCacheService _cache;

        private readonly JavaScriptSerializer _ser = new JavaScriptSerializer();

        private static readonly TimeSpan DropdownTtl = TimeSpan.FromHours(12);
        private static readonly TimeSpan FavMarkerTtl = TimeSpan.FromHours(6);
        private static readonly TimeSpan TotalCountTtl = TimeSpan.FromMinutes(5);

        private const string DropdownVersionDefault = "1";
        private static readonly TimeSpan DropdownVersionTtl = TimeSpan.FromDays(3650);

        public HomeController()
        {
            _propertyService = new PropertyService();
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
        private static List<string> SplitInforTags(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return new List<string>();

            return raw.Split(',')
                .Select(x => (x ?? "").Trim())
                .Where(x => x.Length > 0)
                .Distinct()
                .ToList();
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

        private bool CacheEnabled => _cache != null && _cache.IsEnabled;

        private static string CitiesVersionKey() => "hn:dd:cities:version";
        private static string PricesVersionKey() => "hn:dd:prices:version";
        private static string TypesVersionKey() => "hn:dd:types:version";

        private static string CitiesKey(string lang, string version) => $"hn:dd:cities:v{NormalizeVersion(version)}:{lang}";
        private static string PricesKey(string lang, string version) => $"hn:dd:prices:v{NormalizeVersion(version)}:{lang}";
        private static string TypesKey(string lang, string version) => $"hn:dd:types:v{NormalizeVersion(version)}:{lang}";

        private static string FavIdsKey(int userId) => $"hn:fav:ids:{userId}";
        private static string FavMarkerKey(int userId) => $"hn:fav:marker:{userId}";

        private static string TotalPublishedKey() => "hn:stat:total:published";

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
                var s = await _cache.GetStringAsync(versionKey).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(s))
                {
                    s = DropdownVersionDefault;
                    try
                    {
                        await _cache.SetStringAsync(versionKey, s, DropdownVersionTtl).ConfigureAwait(false);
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
            var t1 = GetCacheVersionAsync(CitiesVersionKey());
            var t2 = GetCacheVersionAsync(PricesVersionKey());
            var t3 = GetCacheVersionAsync(TypesVersionKey());

            await Task.WhenAll(t1, t2, t3).ConfigureAwait(false);

            return Tuple.Create(
                CitiesKey(lang, t1.Result),
                PricesKey(lang, t2.Result),
                TypesKey(lang, t3.Result)
            );
        }

        private async Task<T> CacheGetJsonAsync<T>(string key) where T : class
        {
            if (!CacheEnabled) return null;
            var s = await _cache.GetStringAsync(key).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(s)) return null;
            try { return _ser.Deserialize<T>(s); } catch { return null; }
        }

        private Task CacheSetJsonAsync<T>(string key, T value, TimeSpan ttl) where T : class
        {
            if (!CacheEnabled || value == null) return Task.CompletedTask;
            try
            {
                var s = _ser.Serialize(value);
                return _cache.SetStringAsync(key, s, ttl);
            }
            catch { return Task.CompletedTask; }
        }

        // ====================== FAVORITES ======================

        private static int ParseMarkerCount(string marker)
        {
            if (string.IsNullOrWhiteSpace(marker)) return -1;
            return int.TryParse(marker, out var n) ? n : -1;
        }

        private async Task<int[]> GetFavoriteIdsCachedAsync(int userId, string lang)
        {
            var setKey = FavIdsKey(userId);
            var markerKey = FavMarkerKey(userId);

            if (CacheEnabled)
            {
                try
                {
                    var marker = await _cache.GetStringAsync(markerKey).ConfigureAwait(false);
                    var markerCount = ParseMarkerCount(marker);

                    if (markerCount == 0) return Array.Empty<int>();

                    if (markerCount > 0)
                    {
                        var ids = await _cache.GetSetMembersIntAsync(setKey).ConfigureAwait(false);
                        if (ids != null && ids.Length > 0) return ids;
                    }
                    else
                    {
                        var ids = await _cache.GetSetMembersIntAsync(setKey).ConfigureAwait(false);
                        if (ids != null && ids.Length > 0)
                        {
                            await _cache.SetStringAsync(markerKey, ids.Length.ToString(), FavMarkerTtl).ConfigureAwait(false);
                            return ids;
                        }
                    }
                }
                catch
                {
                    // ignore -> DB fallback
                }
            }

            int[] idsDb;
            using (var db = new AppDbContext())
            {
                idsDb = await db.Favorites.AsNoTracking()
                    .Where(f => f.UserId == userId && f.Status == 1)
                    .Select(f => f.PropertyId)
                    .Distinct()
                    .ToArrayAsync()
                    .ConfigureAwait(false);
            }

            if (CacheEnabled)
            {
                try
                {
                    await _cache.ReplaceSetAsync(setKey, idsDb).ConfigureAwait(false);
                    await _cache.SetStringAsync(markerKey, (idsDb?.Length ?? 0).ToString(), FavMarkerTtl).ConfigureAwait(false);
                }
                catch { }
            }

            return idsDb ?? Array.Empty<int>();
        }

        private async Task<HashSet<int>> GetFavoriteSetCachedAsync(int? userId, string lang)
        {
            if (!userId.HasValue) return null;
            var ids = await GetFavoriteIdsCachedAsync(userId.Value, lang).ConfigureAwait(false);
            return new HashSet<int>(ids ?? Array.Empty<int>());
        }

        private async Task<int> GetFavoriteCountCachedAsync(int? userId, string lang)
        {
            if (!userId.HasValue) return 0;

            var uid = userId.Value;
            var setKey = FavIdsKey(uid);
            var markerKey = FavMarkerKey(uid);

            if (CacheEnabled)
            {
                try
                {
                    var marker = await _cache.GetStringAsync(markerKey).ConfigureAwait(false);
                    var markerCount = ParseMarkerCount(marker);

                    if (markerCount == 0) return 0;

                    var len = await _cache.GetSetLengthAsync(setKey).ConfigureAwait(false);
                    if (len > 0) return (int)len;

                    if (markerCount > 0)
                    {
                        var ids = await GetFavoriteIdsCachedAsync(uid, lang).ConfigureAwait(false);
                        return ids.Length;
                    }
                }
                catch
                {
                    // ignore -> DB fallback
                }
            }

            var idsDb = await GetFavoriteIdsCachedAsync(uid, lang).ConfigureAwait(false);
            return idsDb.Length;
        }

        [HttpGet]
        [OutputCache(NoStore = true, Duration = 0, VaryByParam = "*")]
        public async Task<ActionResult> FavoritesPopup()
        {
            Response.Cache.SetCacheability(HttpCacheability.NoCache);
            Response.Cache.SetNoStore();
            Response.Cache.SetExpires(DateTime.UtcNow.AddSeconds(-1));

            var userId = GetCurrentUserId();
            if (!userId.HasValue)
                return Json(new { needLogin = true }, JsonRequestBehavior.AllowGet);

            var lang = NormalizeLangCode(GetLang2());
            var list = await QueryFavoriteCardsAsync(userId.Value, lang).ConfigureAwait(false);
            var result = list ?? new List<PropertyListItemViewModel>();

            return PartialView("_PropertyRowListFavorite", result);
        }

        private async Task<List<PropertyListItemViewModel>> QueryFavoriteCardsAsync(int userId, string lang)
        {
            using (var db = new AppDbContext())
            {
                var q =
                    from f in db.Favorites.AsNoTracking()
                    join p in db.Properties.AsNoTracking() on f.PropertyId equals p.PropertyId
                    join tr in db.PropertyTranslations.AsNoTracking().Where(t => t.LangCode == lang)
                        on p.PropertyId equals tr.PropertyId into gj
                    from tr in gj.DefaultIfEmpty()
                    where f.UserId == userId
                       && f.Status == 1
                       && p.Status == "published"
                    orderby f.CreatedAt descending
                    select new { p, tr };

                var rows = await q.Take(200).ToListAsync().ConfigureAwait(false);

                return rows.Select(x =>
                {
                    var p = x.p;
                    var tr = x.tr;

                    var title = PickTranslated(tr != null ? tr.Title : null, p.Title);
                    var addr = PickTranslated(tr != null ? tr.AddressLine : null, p.AddressLine);
                    var inforProperty = PickTranslated(tr != null ? tr.InforProperty : null, p.InforProperty);

                    var price = p.Price ?? 0m;
                    var priceLabel = price > 0m ? FormatPriceLabel(price, p.ListingType) : "";

                    return new PropertyListItemViewModel
                    {
                        PropertyId = p.PropertyId,
                        Title = title,
                        Address = addr,
                        ThumbnailUrl = p.CoverImageUrl,

                        Area = p.AreaSqm ?? 0f,
                        InforProperty = inforProperty,
                        InforTags = SplitInforTags(inforProperty),

                        Price = price,
                        PriceLabel = priceLabel,

                        ListingType = p.ListingType,
                        PropertyType = p.PropertyType,
                        IsVrAvailable = p.IsVrAvailable ?? false,
                        IsFavorite = true,
                        ViewCount = p.ViewCount ?? 0
                    };
                }).ToList();
            }
        }

        // ====================== HẾT FAVORITES ======================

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
                var keys = await GetDropdownCacheKeysAsync(lang).ConfigureAwait(false);
                citiesKey = keys.Item1;
                pricesKey = keys.Item2;
                typesKey = keys.Item3;

                var t1 = CacheGetJsonAsync<List<CityDropDownItem>>(citiesKey);
                var t2 = CacheGetJsonAsync<List<PriceFilterDropDownItem>>(pricesKey);
                var t3 = CacheGetJsonAsync<List<PropertyTypeDropDownItem>>(typesKey);

                await Task.WhenAll(t1, t2, t3).ConfigureAwait(false);

                cities = t1.Result;
                prices = t2.Result;
                types = t3.Result;
            }

            if (cities != null && prices != null && types != null)
            {
                vm.Cities = cities;
                vm.PriceFilters = prices;
                vm.PropertyTypes = types;

                if (vm.CityId.HasValue)
                {
                    var cityForBg = vm.Cities.FirstOrDefault(c => c.CityId == vm.CityId.Value);
                    ViewBag.HeroBackground = cityForBg?.BackgroundUrl ?? "/Assets/Cities/Banner.png";
                }
                else
                {
                    ViewBag.HeroBackground = "/Assets/Cities/Banner.png";
                }

                return;
            }

            using (var db = new AppDbContext())
            {
                var cityEntities = db.Cities.Where(c => c.IsActive).OrderBy(c => c.DisplayOrder).ToList();
                vm.Cities = cityEntities.Select(c => new CityDropDownItem
                {
                    CityId = c.CityId,
                    Name = lang == "en-US" ? (c.NameEn ?? c.NameVi)
                         : lang == "zh-CN" ? (c.NameZh ?? c.NameVi)
                         : c.NameVi,
                    BackgroundUrl = c.BackgroundUrl
                }).ToList();

                var priceEntities = db.PriceFilters.Where(p => p.IsActive).OrderBy(p => p.DisplayOrder).ToList();
                vm.PriceFilters = priceEntities.Select(p => new PriceFilterDropDownItem
                {
                    Code = p.Code,
                    Name = lang == "en-US" ? (p.NameEn ?? p.NameVi)
                         : lang == "zh-CN" ? (p.NameZh ?? p.NameVi)
                         : p.NameVi,
                    MinPrice = p.MinPrice,
                    MaxPrice = p.MaxPrice
                }).ToList();

                var typeEntities = db.PropertyTypes.Where(t => t.IsActive).OrderBy(t => t.DisplayOrder).ToList();
                vm.PropertyTypes = typeEntities.Select(t => new PropertyTypeDropDownItem
                {
                    Code = t.Code,
                    Name = lang == "en-US" ? (t.NameEn ?? t.NameVi)
                         : lang == "zh-CN" ? (t.NameZh ?? t.NameVi)
                         : t.NameVi
                }).ToList();

                if (vm.CityId.HasValue)
                {
                    var cityForBg = cityEntities.FirstOrDefault(c => c.CityId == vm.CityId.Value);
                    ViewBag.HeroBackground = cityForBg?.BackgroundUrl ?? "/Assets/Cities/Banner.png";
                }
                else
                {
                    ViewBag.HeroBackground = "/Assets/Cities/Banner.png";
                }
            }

            if (CacheEnabled)
            {
                if (string.IsNullOrWhiteSpace(citiesKey) || string.IsNullOrWhiteSpace(pricesKey) || string.IsNullOrWhiteSpace(typesKey))
                {
                    var keys = await GetDropdownCacheKeysAsync(lang).ConfigureAwait(false);
                    citiesKey = keys.Item1;
                    pricesKey = keys.Item2;
                    typesKey = keys.Item3;
                }

                await CacheSetJsonAsync(citiesKey, vm.Cities, DropdownTtl).ConfigureAwait(false);
                await CacheSetJsonAsync(pricesKey, vm.PriceFilters, DropdownTtl).ConfigureAwait(false);
                await CacheSetJsonAsync(typesKey, vm.PropertyTypes, DropdownTtl).ConfigureAwait(false);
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
                    .ToListAsync()
                    .ConfigureAwait(false);

                vm.Wards = wards.Select(w => new WardDropDownItem
                {
                    WardId = w.Id,
                    CityId = w.Cityid,
                    Name = PickWardDisplayText(w, lang)
                }).ToList();
            }
        }

        private async Task<int> GetTotalPublishedCachedAsync()
        {
            if (CacheEnabled)
            {
                var s = await _cache.GetStringAsync(TotalPublishedKey()).ConfigureAwait(false);
                if (int.TryParse(s, out var n) && n >= 0) return n;
            }

            int total;
            using (var db = new AppDbContext())
            {
                total = db.Properties.AsNoTracking().Count(p => p.Status == "published");
            }

            if (CacheEnabled)
                await _cache.SetStringAsync(TotalPublishedKey(), total.ToString(), TotalCountTtl).ConfigureAwait(false);

            return total;
        }

        public async Task<ActionResult> Index(
    string transactionType,
    int? cityId,
    int? wardId,
    string priceRange,
    string propertyType,
    string keyword,
    int page = 1)
        {
            const int PageSize = 16;
            const int DefaultCityId = 34;

            var lang = NormalizeLangCode(GetLang2());

            var isInitialHome =
                !cityId.HasValue &&
                !wardId.HasValue &&
                string.IsNullOrWhiteSpace(transactionType) &&
                string.IsNullOrWhiteSpace(priceRange) &&
                string.IsNullOrWhiteSpace(propertyType) &&
                string.IsNullOrWhiteSpace(keyword);

            var effectiveCityId = isInitialHome ? (int?)DefaultCityId : cityId;

            var vm = new HomeIndexViewModel
            {
                TransactionType = transactionType,
                CityId = effectiveCityId,
                WardId = wardId,
                PriceRange = priceRange,
                PropertyType = propertyType,
                Keyword = keyword,
                Page = page <= 0 ? 1 : page,
                PageSize = PageSize
            };

            var userId = GetCurrentUserId();
            var tDrop = FillDropDownAndHeroCachedAsync(vm, lang);
            var tWard = FillWardDropDownAsync(vm, lang);
            var tTotal = GetTotalPublishedCachedAsync();
            var tFavSet = GetFavoriteSetCachedAsync(userId, lang);
            var tFavCount = GetFavoriteCountCachedAsync(userId, lang);

            await Task.WhenAll(tDrop, tWard, tTotal, tFavSet, tFavCount).ConfigureAwait(false);

            ViewBag.TotalListings = tTotal.Result;
            ViewBag.FavoriteCount = tFavCount.Result;
            ViewBag.DisplayVisitors = LiveVisitorService.GetFakeDisplayCount();

            var favoriteSet = tFavSet.Result;

            vm.HasSearch =
                !string.IsNullOrWhiteSpace(keyword) ||
                cityId.HasValue ||
                wardId.HasValue ||
                !string.IsNullOrWhiteSpace(priceRange) ||
                !string.IsNullOrWhiteSpace(propertyType) ||
                !string.IsNullOrWhiteSpace(transactionType);

            if (vm.HasSearch)
            {
                var listingType = string.IsNullOrWhiteSpace(transactionType) ? null : transactionType;

                var paged = await _propertyService.SearchPagedAsync(
                    lang, listingType, vm.CityId, vm.WardId, vm.PriceRange, vm.PropertyType, vm.Keyword,
                    vm.Page, vm.PageSize).ConfigureAwait(false);

                vm.TotalItems = paged.TotalItems;
                vm.TotalPages = (int)Math.Ceiling(vm.TotalItems / (double)vm.PageSize);
                if (vm.TotalPages <= 0) vm.TotalPages = 1;
                if (vm.Page > vm.TotalPages) vm.Page = vm.TotalPages;

                vm.SearchResults = (paged.Items ?? new List<PropertyListViewModel>())
                    .Select(x => ToHomeItem(x, favoriteSet))
                    .ToList();
            }
            else
            {
                vm.TransactionType = null;

                vm.FeaturedRent = await GetFeaturedTop4DbAsync(lang, "rent", favoriteSet).ConfigureAwait(false);
                vm.FeaturedSale = await GetFeaturedTop4DbAsync(lang, "sale", favoriteSet).ConfigureAwait(false);
            }

            return View(vm);
        }

        [HttpGet]
        [AllowAnonymous]
        [OutputCache(NoStore = true, Duration = 0, VaryByParam = "*")]
        public JsonResult GetLiveVisitors()
        {
            Response.Cache.SetCacheability(HttpCacheability.NoCache);
            Response.Cache.SetNoStore();
            Response.Cache.SetExpires(DateTime.UtcNow.AddSeconds(-1));

            LiveVisitorService.Touch(HttpContext);

            return Json(new
            {
                display = LiveVisitorService.GetFakeDisplayCount(),
                real = LiveVisitorService.GetRealOnlineCount()
            }, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public async Task<ActionResult> LoadMore(
            string transactionType,
            int? cityId,
            int? wardId,
            string priceRange,
            string propertyType,
            string keyword,
            int page = 2,
            bool clientFav = false,
            bool useRow = false)
        {
            const int PageSize = 16;
            var lang = NormalizeLangCode(GetLang2());

            HashSet<int> favoriteSet = null;

            if (!clientFav)
            {
                var userId = GetCurrentUserId();
                favoriteSet = await GetFavoriteSetCachedAsync(userId, lang).ConfigureAwait(false);
            }

            var listingType = string.IsNullOrWhiteSpace(transactionType) ? null : transactionType;

            var paged = await _propertyService.SearchPagedAsync(
                lang, listingType, cityId, wardId, priceRange, propertyType, keyword,
                page <= 0 ? 1 : page, PageSize).ConfigureAwait(false);

            var list = (paged.Items ?? new List<PropertyListViewModel>())
                .Select(x => ToHomeItem(x, favoriteSet))
                .ToList();

            if (list.Count == 0) return Content("");

            var partialName = useRow ? "_PropertyRowList" : "_PropertyCardList";
            return PartialView(partialName, list);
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
                    .ToListAsync()
                    .ConfigureAwait(false);

                var result = wards.Select(w => new
                {
                    id = w.Id,
                    name = PickWardDisplayText(w, lang)
                }).ToList();

                return Json(result, JsonRequestBehavior.AllowGet);
            }
        }

        private async Task<List<PropertyListItemViewModel>> GetFeaturedTop4DbAsync(string lang, string mode, ISet<int> favoriteSet)
        {
            var list = await _propertyService.GetHomeFeaturedAsync(lang, mode, 4).ConfigureAwait(false);

            return (list ?? new List<PropertyListViewModel>())
                .Select(x => ToHomeItem(x, favoriteSet))
                .Take(4)
                .ToList();
        }

        private PropertyListItemViewModel ToHomeItem(PropertyListViewModel x, ISet<int> favoriteIds)
        {
            var price = x.Price ?? 0m;
            var priceLabel = price > 0m ? FormatPriceLabel(price, x.ListingType) : "";

            var area = x.AreaSqm.HasValue ? (float)x.AreaSqm.Value : 0f;

            var tags = (x.InforTags != null && x.InforTags.Any())
                ? x.InforTags.ToList()
                : (!string.IsNullOrWhiteSpace(x.InforProperty)
                    ? x.InforProperty
                        .Split(',')
                        .Select(s => s.Trim())
                        .Where(s => s.Length > 0)
                        .ToList()
                    : new List<string>());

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

                ListingType = x.ListingType,
                PropertyType = x.PropertyType,
                IsVrAvailable = x.IsVrAvailable,

                IsFavorite = favoriteIds != null && favoriteIds.Contains(x.Id),
                ViewCount = x.ViewCount
            };
        }

        private string FormatPriceLabel(decimal price, string listingType)
        {
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            return price.ToString("#,0", vi);
        }
    }
}