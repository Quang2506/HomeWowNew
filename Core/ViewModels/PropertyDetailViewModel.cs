using System.Collections.Generic;
using System.Linq;

namespace Core.ViewModels
{
    public class AmenityDisplayVm
    {
        public string Code { get; set; }
        public string Name { get; set; }
        public string IconUrl { get; set; }
    }

    public class PropertyDetailViewModel
    {
        public int PropertyId { get; set; }
        public string Title { get; set; }
        public string AddressLine { get; set; }
        public string CityName { get; set; }

        public string ListingType { get; set; }
        public string PropertyType { get; set; }

        public decimal Price { get; set; }
        public string PriceLabel { get; set; }

        public float Area { get; set; }
        public string InforProperty { get; set; }
        public List<string> InforTags { get; set; }
        public List<string> InfoTags { get; set; } = new List<string>();

        public bool IsVrAvailable { get; set; }
        public string CoverImageUrl { get; set; }

        public string Description { get; set; }

        public string Orientation { get; set; }
        public string MoveInStatus { get; set; }
        public string FloorInfo { get; set; }
        public string WaterInfo { get; set; }
        public string ElectricityInfo { get; set; }
        public string LeaseTerm { get; set; }
        public string ViewingNote { get; set; }
        public string UpdatedAgoText { get; set; }

        public string MapEmbedUrl { get; set; }
        public string MapClickUrl { get; set; }

        public bool IsFavorite { get; set; }

        public List<Core.Models.PropertyListItemViewModel> Similar { get; set; } = new List<Core.Models.PropertyListItemViewModel>();

        public List<AmenityDisplayVm> Amenities { get; set; } = new List<AmenityDisplayVm>();

        public List<PropertyImageItemVm> Images { get; set; } = new List<PropertyImageItemVm>();

        public string MainImageUrl
        {
            get
            {
                return (Images ?? new List<PropertyImageItemVm>())
                           .OrderByDescending(x => x.IsCover)
                           .ThenBy(x => x.SortOrder)
                           .Select(x => x.ImageUrl)
                           .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))
                       ?? CoverImageUrl
                       ?? "";
            }
        }
    }

    public class PropertyImageItemVm
    {
        public int ImageId { get; set; }
        public string ImageUrl { get; set; }
        public string ThumbUrl { get; set; }
        public string OriginalFileName { get; set; }
        public int SortOrder { get; set; }
        public bool IsCover { get; set; }
    }
}