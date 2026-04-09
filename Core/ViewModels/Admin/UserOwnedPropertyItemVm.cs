using System;

namespace Core.ViewModels.Admin
{
    public class UserOwnedPropertyItemVm
    {
        public int PropertyId { get; set; }
        public int OwnerId { get; set; }

        public string Title { get; set; }
        public string ListingType { get; set; }
        public string PropertyType { get; set; }
        public string Status { get; set; }

        public decimal Price { get; set; }
        public float AreaSqm { get; set; }

        public string AddressLine { get; set; }
        public string CityName { get; set; }
        public string WardName { get; set; }

        public bool IsVrAvailable { get; set; }
        public string CoverImageUrl { get; set; }
        public string Service { get; set; }

        public long ViewCount { get; set; }
        public bool IsFeatured { get; set; }

        public int LeadQty { get; set; }
        public int FavoriteQty { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}