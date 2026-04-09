using System;
using System.ComponentModel.DataAnnotations;
using System.Web;

namespace HomeNow.ViewModels.Admin
{
    public class PropertyEditVm
    {
        public int? PropertyId { get; set; }

        [Required] public int OwnerId { get; set; }
        [Required] public int CityId { get; set; }
        [Required] public int WardId { get; set; }
        public int? ProjectId { get; set; }

        [Required, MaxLength(200)] public string Title { get; set; }
        public string Description { get; set; }

        [Required] public string ListingType { get; set; }   // rent/sale
        [Required] public string PropertyType { get; set; }  // apartment/house/...

        [Required] public decimal Price { get; set; }
        [Required] public float AreaSqm { get; set; }

        [Required, MaxLength(255)] public string AddressLine { get; set; }
        [Required] public string Status { get; set; } // draft/published/...

        public bool IsVrAvailable { get; set; }
        public int? IsFeatured { get; set; }

        public string Amenities { get; set; }
        public string InforProperty { get; set; }

        // Cover upload (lưu url)
        public HttpPostedFileBase CoverImage { get; set; }
        public string CoverImageUrl { get; set; }

        // Translation basic
        public string LangCode { get; set; } = "vi-VN";
        public string DisplayTitle { get; set; }
    }
}