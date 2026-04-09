using Core.Models;
using Core.ViewModels;
using Core.ViewModels.Admin;
using Data;
using Services.Interfaces;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;

namespace Services.Implementations
{
    public class PropertyService : IPropertyService
    {
        private static readonly object _randLock = new object();
        private static readonly Random _rand = new Random();

        private static string NormalizeLangCode(string langCode)
        {
            langCode = (langCode ?? "").Trim().ToLower();

            if (langCode == "vi" || langCode == "vi-vn") return "vi-VN";
            if (langCode == "en" || langCode == "en-us") return "en-US";
            if (langCode == "zh" || langCode == "zh-cn") return "zh-CN";

            return "vi-VN";
        }

        private static string PickTranslated(string translatedValue, string fallbackValue)
        {
            return !string.IsNullOrWhiteSpace(translatedValue) ? translatedValue : fallbackValue;
        }

        private static long NextRandomViewCount()
        {
            lock (_randLock)
            {
                return _rand.Next(10, 31);
            }
        }

        public async Task<List<PropertyListViewModel>> SearchAsync(
            string langCode,
            string listingType,
            int? cityId,
            int? wardId,
            string priceRange,
            string propertyType,
            string keyword)
        {
            var paged = await SearchPagedAsync(
                langCode,
                listingType,
                cityId,
                wardId,
                priceRange,
                propertyType,
                keyword,
                1,
                1000000);

            return paged.Items ?? new List<PropertyListViewModel>();
        }

        public async Task<PagedResult<PropertyListViewModel>> SearchPagedAsync(
            string langCode,
            string listingType,
            int? cityId,
            int? wardId,
            string priceRange,
            string propertyType,
            string keyword,
            int page,
            int pageSize)
        {
            langCode = NormalizeLangCode(langCode);

            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 16;

            listingType = (listingType ?? "").Trim().ToLower();
            propertyType = (propertyType ?? "").Trim();
            priceRange = (priceRange ?? "").Trim();
            keyword = (keyword ?? "").Trim().ToLower();

            using (var db = new AppDbContext())
            {
                var query = db.Properties
                    .AsNoTracking()
                    .Where(p => p.Status == "published");

                if (!string.IsNullOrWhiteSpace(listingType))
                    query = query.Where(p => p.ListingType == listingType);

                if (cityId.HasValue)
                    query = query.Where(p => p.CityId.HasValue && p.CityId.Value == cityId.Value);

                if (wardId.HasValue)
                    query = query.Where(p => p.WardId.HasValue && p.WardId.Value == wardId.Value);

                if (!string.IsNullOrWhiteSpace(propertyType))
                    query = query.Where(p => p.PropertyType == propertyType);

                if (!string.IsNullOrWhiteSpace(priceRange))
                {
                    var pf = await db.PriceFilters
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x => x.IsActive && x.Code == priceRange);

                    if (pf != null)
                    {
                        if (pf.MinPrice.HasValue)
                            query = query.Where(p => p.Price.HasValue && p.Price.Value >= pf.MinPrice.Value);

                        if (pf.MaxPrice.HasValue)
                            query = query.Where(p => p.Price.HasValue && p.Price.Value <= pf.MaxPrice.Value);
                    }
                }

                if (!string.IsNullOrWhiteSpace(keyword))
                {
                    query = query.Where(p =>
                        (p.Title ?? "").ToLower().Contains(keyword) ||
                        (p.AddressLine ?? "").ToLower().Contains(keyword));
                }

                var total = await query.CountAsync();

                var properties = await query
                    .OrderByDescending(p => p.IsFeatured)
                    .ThenByDescending(p => p.CreatedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                var ids = properties.Select(x => x.PropertyId).ToList();

                var translations = await db.PropertyTranslations
                    .AsNoTracking()
                    .Where(x => ids.Contains(x.PropertyId) && x.LangCode == langCode)
                    .ToListAsync();

                var items = properties.Select(p =>
                {
                    var tr = translations.FirstOrDefault(t => t.PropertyId == p.PropertyId);
                    return MapPropertyToListVm(p, tr);
                }).ToList();

                return new PagedResult<PropertyListViewModel>
                {
                    TotalItems = total,
                    Items = items
                };
            }
        }

        public async Task<List<PropertyListViewModel>> GetHomeFeaturedAsync(string langCode, string listingType, int take)
        {
            langCode = NormalizeLangCode(langCode);
            if (take <= 0) take = 4;

            using (var db = new AppDbContext())
            {
                var baseQuery = db.Properties
                    .AsNoTracking()
                    .Where(p => p.Status == "published");

                if (!string.IsNullOrWhiteSpace(listingType))
                    baseQuery = baseQuery.Where(p => p.ListingType == listingType);

                var featured = await baseQuery
                    .Where(p => (p.IsFeatured ?? 0) > 0)
                    .OrderByDescending(p => p.CreatedAt)
                    .ThenByDescending(p => p.PropertyId)
                    .Take(take)
                    .ToListAsync();

                var result = new List<Property>(featured);

                var needMore = take - result.Count;
                if (needMore > 0)
                {
                    var pickedIds = result.Select(x => x.PropertyId).ToList();

                    var normalQuery = baseQuery
                        .Where(p => (p.IsFeatured ?? 0) <= 0);

                    if (pickedIds.Count > 0)
                        normalQuery = normalQuery.Where(p => !pickedIds.Contains(p.PropertyId));

                    var normal = await normalQuery
                        .OrderByDescending(p => p.ViewCount ?? 0)
                        .ThenByDescending(p => p.CreatedAt)
                        .ThenByDescending(p => p.PropertyId)
                        .Take(needMore)
                        .ToListAsync();

                    result.AddRange(normal);
                }

                var ids = result.Select(x => x.PropertyId).ToList();

                var translations = await db.PropertyTranslations
                    .AsNoTracking()
                    .Where(x => ids.Contains(x.PropertyId) && x.LangCode == langCode)
                    .ToListAsync();

                return result.Select(p =>
                {
                    var tr = translations.FirstOrDefault(x => x.PropertyId == p.PropertyId);
                    return MapPropertyToListVm(p, tr);
                }).ToList();
            }
        }

        public async Task<Property> GetByIdAsync(int id)
        {
            using (var db = new AppDbContext())
            {
                return await db.Properties
                    .Include(p => p.Translations)
                    .Include(p => p.Scenes)
                    .FirstOrDefaultAsync(p => p.PropertyId == id);
            }
        }

        public async Task<List<PropertyListViewModel>> AdminSearchAsync(
            string q,
            int? cityId,
            int? wardId,
            string status,
            string listingType,
            string langCode = "vi-VN")
        {
            langCode = NormalizeLangCode(langCode);

            using (var db = new AppDbContext())
            {
                IQueryable<Property> query = db.Properties.AsNoTracking();

                if (!string.IsNullOrWhiteSpace(q))
                {
                    q = q.ToLower();

                    query = query.Where(x =>
                        x.Title.ToLower().Contains(q) ||
                        x.AddressLine.ToLower().Contains(q));
                }

                if (cityId.HasValue)
                    query = query.Where(x => x.CityId == cityId);

                if (wardId.HasValue)
                    query = query.Where(x => x.WardId == wardId);

                if (!string.IsNullOrWhiteSpace(status))
                    query = query.Where(x => x.Status == status);

                if (!string.IsNullOrWhiteSpace(listingType))
                    query = query.Where(x => x.ListingType == listingType);

                var properties = await query
                    .OrderByDescending(x => x.CreatedAt)
                    .Take(2000)
                    .ToListAsync();

                var ids = properties.Select(x => x.PropertyId).ToList();

                var translations = await db.PropertyTranslations
                    .Where(x => ids.Contains(x.PropertyId) && x.LangCode == langCode)
                    .ToListAsync();

                var ownerIds = properties
                    .Where(x => x.OwnerId.HasValue)
                    .Select(x => x.OwnerId.Value)
                    .Distinct()
                    .ToList();

                var ownerPhoneMap = await db.Users.AsNoTracking()
                    .Where(x => ownerIds.Contains(x.Id))
                    .Select(x => new
                    {
                        x.Id,
                        x.PhoneNumber
                    })
                    .ToDictionaryAsync(x => x.Id, x => x.PhoneNumber);

                return properties.Select(p =>
                {
                    var tr = translations.FirstOrDefault(x => x.PropertyId == p.PropertyId);

                    var vm = MapPropertyToListVm(p, tr);

                    vm.OwnerId = p.OwnerId;
                    vm.OwnerPhone = p.OwnerId.HasValue && ownerPhoneMap.ContainsKey(p.OwnerId.Value)
                        ? (ownerPhoneMap[p.OwnerId.Value] ?? "")
                        : "";
                    vm.CreatedDate = p.CreatedAt?.ToString("yyyy-MM-dd");
                    vm.Status = p.Status;

                    return vm;
                }).ToList();
            }
        }

        public async Task<PropertyEditVm> AdminGetEditVmAsync(int id, string langCode = "vi-VN")
        {
            using (var db = new AppDbContext())
            {
                var p = await db.Properties
                    .Include(x => x.Translations)
                    .FirstOrDefaultAsync(x => x.PropertyId == id);

                if (p == null) return null;

                var vi = p.Translations.FirstOrDefault(x => x.LangCode == "vi-VN");
                var en = p.Translations.FirstOrDefault(x => x.LangCode == "en-US");
                var zh = p.Translations.FirstOrDefault(x => x.LangCode == "zh-CN");

                return new PropertyEditVm
                {
                    PropertyId = p.PropertyId,
                    OwnerId = p.OwnerId ?? 0,
                    CityId = p.CityId ?? 0,
                    WardId = p.WardId ?? 0,
                    ProjectId = p.ProjectId,

                    ListingType = p.ListingType,
                    PropertyType = p.PropertyType,

                    Price = p.Price ?? 0,
                    AreaSqm = p.AreaSqm ?? 0,

                    Status = p.Status ?? "draft",

                    IsVrAvailable = p.IsVrAvailable ?? false,
                    IsFeatured = p.IsFeatured,

                    Amenities = p.Amenities,
                    InforProperty = p.InforProperty,
                    OrientationCode = p.OrientationCode,
                    CoverImageUrl = p.CoverImageUrl,

                    Vi = new PropertyTranslationVm
                    {
                        LangCode = "vi-VN",
                        Title = vi?.Title,
                        Description = vi?.Description,
                        AddressLine = vi?.AddressLine,
                        PropertyType = vi?.PropertyType,
                        Orientation = vi?.Orientation,
                        MoveInStatus = vi?.MoveInStatus,
                        FloorInfo = vi?.FloorInfo,
                        WaterInfo = vi?.WaterInfo,
                        ElectricityInfo = vi?.ElectricityInfo,
                        LeaseTerm = vi?.LeaseTerm,
                        ViewingNote = vi?.ViewingNote,
                        Amenities = vi?.Amenities,
                        InforProperty = vi?.InforProperty
                    },

                    En = new PropertyTranslationVm
                    {
                        LangCode = "en-US",
                        Title = en?.Title,
                        Description = en?.Description,
                        AddressLine = en?.AddressLine,
                        PropertyType = en?.PropertyType,
                        Orientation = en?.Orientation,
                        MoveInStatus = en?.MoveInStatus,
                        FloorInfo = en?.FloorInfo,
                        WaterInfo = en?.WaterInfo,
                        ElectricityInfo = en?.ElectricityInfo,
                        LeaseTerm = en?.LeaseTerm,
                        ViewingNote = en?.ViewingNote,
                        Amenities = en?.Amenities,
                        InforProperty = en?.InforProperty
                    },

                    Zh = new PropertyTranslationVm
                    {
                        LangCode = "zh-CN",
                        Title = zh?.Title,
                        Description = zh?.Description,
                        AddressLine = zh?.AddressLine,
                        PropertyType = zh?.PropertyType,
                        Orientation = zh?.Orientation,
                        MoveInStatus = zh?.MoveInStatus,
                        FloorInfo = zh?.FloorInfo,
                        WaterInfo = zh?.WaterInfo,
                        ElectricityInfo = zh?.ElectricityInfo,
                        LeaseTerm = zh?.LeaseTerm,
                        ViewingNote = zh?.ViewingNote,
                        Amenities = zh?.Amenities,
                        InforProperty = zh?.InforProperty
                    }
                };
            }
        }

        public async Task<int> AdminCreateAsync(PropertyEditVm vm, string createdBy)
        {
            using (var db = new AppDbContext())
            {
                var baseTitle = vm.Vi?.Title ?? vm.Title;
                var baseAddress = vm.Vi?.AddressLine ?? vm.AddressLine;
                var baseDescription = vm.Vi?.Description ?? vm.Description;

                var p = new Property
                {
                    OwnerId = vm.OwnerId,
                    CityId = vm.CityId,
                    WardId = vm.WardId,
                    ProjectId = vm.ProjectId,

                    Title = baseTitle,
                    Description = baseDescription,

                    ListingType = vm.ListingType,
                    PropertyType = vm.PropertyType,

                    Price = vm.Price,
                    AreaSqm = (float)vm.AreaSqm,

                    AddressLine = baseAddress,
                    Status = vm.Status ?? "draft",

                    IsVrAvailable = vm.IsVrAvailable,
                    IsFeatured = vm.IsFeatured,

                    Amenities = vm.Amenities,
                    InforProperty = vm.InforProperty,
                    OrientationCode = vm.OrientationCode,

                    CoverImageUrl = vm.CoverImageUrl,
                    ViewCount = 0,

                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                db.Properties.Add(p);

                await db.SaveChangesAsync();

                await UpsertTranslation(db, p.PropertyId, vm);

                await db.SaveChangesAsync();

                return p.PropertyId;
            }
        }

        public async Task AdminUpdateAsync(PropertyEditVm vm, string updatedBy)
        {
            using (var db = new AppDbContext())
            {
                var p = await db.Properties
                    .Include(x => x.Translations)
                    .FirstOrDefaultAsync(x => x.PropertyId == vm.PropertyId);

                if (p == null)
                    throw new Exception("Property not found");

                p.OwnerId = vm.OwnerId;
                p.CityId = vm.CityId;
                p.WardId = vm.WardId;
                p.ProjectId = vm.ProjectId;

                p.Title = vm.Vi?.Title ?? vm.Title;
                p.Description = vm.Vi?.Description ?? vm.Description;

                p.ListingType = vm.ListingType;
                p.PropertyType = vm.PropertyType;

                p.Price = vm.Price;
                p.AreaSqm = (float)vm.AreaSqm;

                p.AddressLine = vm.Vi?.AddressLine ?? vm.AddressLine;
                p.Status = vm.Status;

                p.IsVrAvailable = vm.IsVrAvailable;
                p.IsFeatured = vm.IsFeatured;

                p.Amenities = vm.Amenities;
                p.InforProperty = vm.InforProperty;
                p.OrientationCode = vm.OrientationCode;

                if (!string.IsNullOrWhiteSpace(vm.CoverImageUrl))
                    p.CoverImageUrl = vm.CoverImageUrl;

                p.UpdatedAt = DateTime.UtcNow;
                p.ViewCount = NextRandomViewCount();

                await UpsertTranslation(db, p.PropertyId, vm);
                await db.SaveChangesAsync();
            }
        }

        public async Task AdminDeleteAsync(int id)
        {
            using (var db = new AppDbContext())
            {
                var p = await db.Properties
                    .Include(x => x.Translations)
                    .FirstOrDefaultAsync(x => x.PropertyId == id);

                if (p == null) return;

                var image = p.CoverImageUrl;

                db.PropertyTranslations.RemoveRange(p.Translations);
                db.Properties.Remove(p);

                await db.SaveChangesAsync();

                if (!string.IsNullOrWhiteSpace(image))
                {
                    var path = System.IO.Path.Combine(
                        AppDomain.CurrentDomain.BaseDirectory,
                        image.TrimStart('/').Replace("/", "\\")
                    );

                    if (System.IO.File.Exists(path))
                        System.IO.File.Delete(path);
                }
            }
        }

        private async Task UpsertTranslation(AppDbContext db, int propertyId, PropertyEditVm vm)
        {
            var list = new List<PropertyTranslationVm>
            {
                vm.Vi,
                vm.En,
                vm.Zh
            };

            foreach (var t in list)
            {
                if (t == null || string.IsNullOrWhiteSpace(t.Title))
                    continue;

                var tr = await db.PropertyTranslations
                    .FirstOrDefaultAsync(x =>
                        x.PropertyId == propertyId &&
                        x.LangCode == t.LangCode);

                if (tr == null)
                {
                    tr = new PropertyTranslation
                    {
                        PropertyId = propertyId,
                        LangCode = t.LangCode
                    };

                    db.PropertyTranslations.Add(tr);
                }

                tr.Title = t.Title;
                tr.Description = t.Description;
                tr.AddressLine = t.AddressLine;
                tr.PropertyType = t.PropertyType;
                tr.Orientation = t.Orientation;
                tr.MoveInStatus = t.MoveInStatus;
                tr.FloorInfo = t.FloorInfo;
                tr.WaterInfo = t.WaterInfo;
                tr.ElectricityInfo = t.ElectricityInfo;
                tr.LeaseTerm = t.LeaseTerm;
                tr.ViewingNote = t.ViewingNote;
                tr.Amenities = t.Amenities;
                tr.InforProperty = t.InforProperty;
            }
        }

        private PropertyListViewModel MapPropertyToListVm(Property p, PropertyTranslation tr)
        {
            var localizedInforProperty = PickTranslated(tr?.InforProperty, p.InforProperty);

            var vm = new PropertyListViewModel
            {
                Id = p.PropertyId,
                Title = PickTranslated(tr?.Title, p.Title),
                Address = PickTranslated(tr?.AddressLine, p.AddressLine),
                CoverImageUrl = p.CoverImageUrl,
                Price = p.Price,
                AreaSqm = p.AreaSqm,
                InforProperty = localizedInforProperty,
                ListingType = p.ListingType,
                PropertyType = PickTranslated(tr?.PropertyType, p.PropertyType),
                IsVrAvailable = p.IsVrAvailable ?? false,
                ViewCount = p.ViewCount ?? 0
            };

            if (!string.IsNullOrWhiteSpace(vm.InforProperty))
            {
                vm.InforTags = vm.InforProperty
                    .Split(',')
                    .Select(x => x.Trim())
                    .Where(x => x.Length > 0)
                    .ToList();
            }

            return vm;
        }
    }
}
