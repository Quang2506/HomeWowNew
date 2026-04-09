using Core.Models;   // Favorite, Property, PropertyTranslation, PropertyListItemViewModel
using Data;
using Services.Interfaces;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;

namespace Services.Implementations
{
    public class FavoriteService : IFavoriteService
    {
        private static string NormalizeLang(string langCode)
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

        private static List<string> ParseInforTags(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return new List<string>();

            return raw
                .Split(',')
                .Select(t => (t ?? "").Trim())
                .Where(t => !string.IsNullOrEmpty(t))
                .Distinct()
                .ToList();
        }

        /// <summary>
        /// Chỉ tính favorites cho property published (đúng theo UI).
        /// </summary>
        public async Task<List<PropertyListItemViewModel>> GetFavoritesAsync(int userId, string langCode)
        {
            using (var db = new AppDbContext())
            {
                langCode = NormalizeLang(langCode);

                var raw = await
                    (from f in db.Favorites.AsNoTracking()
                     join p in db.Properties.AsNoTracking() on f.PropertyId equals p.PropertyId
                     join tr in db.PropertyTranslations.AsNoTracking().Where(t => t.LangCode == langCode)
                        on p.PropertyId equals tr.PropertyId into gj
                     from tr in gj.DefaultIfEmpty()
                     where f.UserId == userId
                        && f.Status == 1
                        && p.Status == "published"
                     orderby f.CreatedAt descending
                     select new
                     {
                         Property = p,
                         Translation = tr
                     })
                    .ToListAsync()
                    .ConfigureAwait(false);

                var list = raw.Select(x =>
                {
                    var p = x.Property;
                    var tr = x.Translation;

                    var inforProperty = PickTranslated(tr != null ? tr.InforProperty : null, p.InforProperty);
                    var tags = ParseInforTags(inforProperty);

                    return new PropertyListItemViewModel
                    {
                        PropertyId = p.PropertyId,
                        Title = PickTranslated(tr != null ? tr.Title : null, p.Title),
                        Address = PickTranslated(tr != null ? tr.AddressLine : null, p.AddressLine),

                        Price = p.Price ?? 0m,
                        PriceLabel = p.Price.HasValue ? p.Price.Value.ToString("N0") : "",

                        Area = (float)(p.AreaSqm ?? 0),

                        ThumbnailUrl = p.CoverImageUrl,
                        ListingType = p.ListingType,
                        PropertyType = p.PropertyType,
                        IsFavorite = true,

                        // đa ngôn ngữ theo translation, fallback về bảng properties
                        InforProperty = inforProperty,
                        InforTags = tags
                    };
                }).ToList();

                return list;
            }
        }

        /// <summary>
        /// Chỉ trả id của property published + status=1
        /// </summary>
        public async Task<int[]> GetFavoriteIdsAsync(int userId)
        {
            using (var db = new AppDbContext())
            {
                var ids = await
                    (from f in db.Favorites.AsNoTracking()
                     join p in db.Properties.AsNoTracking() on f.PropertyId equals p.PropertyId
                     where f.UserId == userId
                        && f.Status == 1
                        && p.Status == "published"
                     select f.PropertyId)
                    .Distinct()
                    .ToArrayAsync()
                    .ConfigureAwait(false);

                return ids ?? new int[0];
            }
        }

        /// <summary>
        /// Toggle + trả summary (ids + count). Có dọn trùng và chỉ cho published.
        /// </summary>
        public async Task<FavoriteToggleResult> ToggleFavoriteWithSummaryAsync(int userId, int propertyId, string langCode)
        {
            using (var db = new AppDbContext())
            {
                //  chỉ cho toggle nếu property published (tránh UI ảo rồi revert)
                var isPublished = await db.Properties.AsNoTracking()
                    .AnyAsync(p => p.PropertyId == propertyId && p.Status == "published")
                    .ConfigureAwait(false);

                if (!isPublished)
                {
                    // nếu không published => coi như không favorite
                    var ids0 = await GetFavoriteIdsInternalAsync(db, userId).ConfigureAwait(false);
                    return new FavoriteToggleResult
                    {
                        IsFavorite = false,
                        FavoriteIds = ids0,
                        FavoriteCount = ids0.Length
                    };
                }

                var isFavNow = await ToggleInternalAsync(db, userId, propertyId).ConfigureAwait(false);

                // summary (published)
                var ids = await GetFavoriteIdsInternalAsync(db, userId).ConfigureAwait(false);

                return new FavoriteToggleResult
                {
                    IsFavorite = isFavNow,
                    FavoriteIds = ids,
                    FavoriteCount = ids.Length
                };
            }
        }

        /// <summary>
        /// Toggle chỉ trả bool. Có dọn trùng và chỉ cho published.
        /// </summary>
        public async Task<bool> ToggleFavoriteAsync(int userId, int propertyId)
        {
            using (var db = new AppDbContext())
            {
                var isPublished = await db.Properties.AsNoTracking()
                    .AnyAsync(p => p.PropertyId == propertyId && p.Status == "published")
                    .ConfigureAwait(false);

                if (!isPublished) return false;

                return await ToggleInternalAsync(db, userId, propertyId).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Toggle favorite:
        /// - Nếu đang favorite (Status=1) => XÓA record favorites trong DB (hard delete)
        /// - Nếu chưa favorite => tạo record (hoặc bật lại 1 record cũ), đồng thời dọn duplicates nếu có
        /// </summary>
        private static async Task<bool> ToggleInternalAsync(AppDbContext db, int userId, int propertyId)
        {
            var list = await db.Favorites
                .Where(x => x.UserId == userId && x.PropertyId == propertyId)
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync()
                .ConfigureAwait(false);

            // đang favorite?
            var hasActive = list.Any(x => x.Status == 1);

            if (hasActive)
            {
                // xóa hết record (kể cả duplicate)
                db.Favorites.RemoveRange(list);
                await db.SaveChangesAsync().ConfigureAwait(false);
                return false; // sau toggle => không còn favorite
            }

            // chưa favorite => bật/tạo
            Favorite main;

            if (list.Count > 0)
            {
                // reuse record cũ (status=0) để tránh đụng unique constraint
                main = list[0];
                main.Status = 1;
                main.CreatedAt = DateTime.Now;

                // dọn duplicates
                for (int i = 1; i < list.Count; i++)
                    db.Favorites.Remove(list[i]);
            }
            else
            {
                main = new Favorite
                {
                    UserId = userId,
                    PropertyId = propertyId,
                    Status = 1,
                    CreatedAt = DateTime.Now
                };
                db.Favorites.Add(main);
            }

            await db.SaveChangesAsync().ConfigureAwait(false);
            return true; // sau toggle => đã favorite
        }

        private static async Task<int[]> GetFavoriteIdsInternalAsync(AppDbContext db, int userId)
        {
            var ids = await
                (from f in db.Favorites.AsNoTracking()
                 join p in db.Properties.AsNoTracking() on f.PropertyId equals p.PropertyId
                 where f.UserId == userId
                    && f.Status == 1
                    && p.Status == "published"
                 select f.PropertyId)
                .Distinct()
                .ToArrayAsync()
                .ConfigureAwait(false);

            return ids ?? new int[0];
        }
    }
}