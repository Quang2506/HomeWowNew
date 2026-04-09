using Core.Models;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Core.ViewModels
{
    public class PropertyListViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Address { get; set; }
        public string AreaName { get; set; }
        public string CommunityName { get; set; }
        public string District { get; set; }
        public string RoomType { get; set; }
        public string Orientation { get; set; }

        public string CoverImageUrl { get; set; }
        public decimal? Price { get; set; }
        public string PriceUnit { get; set; }
        public decimal? AreaM2 { get; set; }

        public bool IsVrAvailable { get; set; }

        public bool IsFavorite { get; set; }
        public string ListingType { get; set; }
        public string InforProperty { get; set; }
        public List<string> InforTags { get; set; }
        public float? AreaSqm { get; set; }

        public string PropertyType { get; set; }
        public int? OwnerId { get; set; }
        public string CreatedDate { get; set; }
        public string Status { get; set; }
        public string OwnerPhone { get; set; }
        // NEW
        public long ViewCount { get; set; }

        public string ViewCountText
        {
            get { return FormatViewCount(ViewCount); }
        }

        private static string FormatViewCount(long n)
        {
            if (n < 1000) return n.ToString();

            decimal v = Math.Round(n / 1000m, 1, MidpointRounding.AwayFromZero);
            var s = v.ToString("0.#", CultureInfo.InvariantCulture).Replace(".", ",");
            return s + "k";
        }
    }
}