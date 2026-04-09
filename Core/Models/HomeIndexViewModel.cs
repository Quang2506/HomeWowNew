using System;
using System.Collections.Generic;
using System.Globalization;
using Core.Helpers;

namespace Core.Models
{
    public class HomeIndexViewModel
    {
        public string TransactionType { get; set; }

        public int? CityId { get; set; }
        public int? WardId { get; set; }

        public string PriceRange { get; set; }
        public string PropertyType { get; set; }
        public string Keyword { get; set; }

        public bool HasSearch { get; set; }
        public List<PropertyListItemViewModel> SearchResults { get; set; }

        public List<PropertyListItemViewModel> FeaturedRent { get; set; }
        public List<PropertyListItemViewModel> FeaturedSale { get; set; }

        public List<CityDropDownItem> Cities { get; set; }
        public List<WardDropDownItem> Wards { get; set; }
        public List<PriceFilterDropDownItem> PriceFilters { get; set; }
        public List<PropertyTypeDropDownItem> PropertyTypes { get; set; }

        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalItems { get; set; }
        public int TotalPages { get; set; }

        public HomeIndexViewModel()
        {
            SearchResults = new List<PropertyListItemViewModel>();
            FeaturedRent = new List<PropertyListItemViewModel>();
            FeaturedSale = new List<PropertyListItemViewModel>();

            Cities = new List<CityDropDownItem>();
            Wards = new List<WardDropDownItem>();
            PriceFilters = new List<PriceFilterDropDownItem>();
            PropertyTypes = new List<PropertyTypeDropDownItem>();
        }
    }

    public class PropertyListItemViewModel
    {
        public int PropertyId { get; set; }
        public string Title { get; set; }
        public string Address { get; set; }

        public decimal Price { get; set; }
        public string PriceLabel { get; set; }

        public float Area { get; set; }
        public string InforProperty { get; set; }
        public List<string> InforTags { get; set; } = new List<string>();
        public bool IsVrAvailable { get; set; }
        public string ThumbnailUrl { get; set; }

        public string ListingType { get; set; }
        public string PropertyType { get; set; }
        public int? CityId { get; set; }
        public bool IsFavorite { get; set; }

        public long ViewCount { get; set; }

        public string ViewCountText
        {
            get { return FormatViewCount(ViewCount); }
        }

        public string PriceShort
        {
            get { return MoneyText.ToPriceShort(Price, ListingType); }
        }

        private static string FormatViewCount(long n)
        {
            if (n < 1000) return n.ToString();

            decimal v = Math.Round(n / 1000m, 1, MidpointRounding.AwayFromZero);
            var s = v.ToString("0.#", CultureInfo.InvariantCulture).Replace(".", ",");
            return s + "k";
        }
    }

    public class CityDropDownItem
    {
        public int CityId { get; set; }
        public string Name { get; set; }
        public string BackgroundUrl { get; set; }
    }

    public class WardDropDownItem
    {
        public int WardId { get; set; }
        public int? CityId { get; set; }
        public string Name { get; set; }
    }

    public class PriceFilterDropDownItem
    {
        public string Code { get; set; }
        public string Name { get; set; }

        public decimal? MinPrice { get; set; }
        public decimal? MaxPrice { get; set; }
    }

    public class PropertyTypeDropDownItem
    {
        public string Code { get; set; }
        public string Name { get; set; }
    }
}