using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Core.ViewModels.Admin
{
    public class PropertyEditVm
    {
        public int? PropertyId { get; set; }

        [Required]
        public int OwnerId { get; set; }

        [Required]
        public int CityId { get; set; }

        public int? WardId { get; set; }
        public int? ProjectId { get; set; }

        public string Title { get; set; }
        public string Description { get; set; }
        public string AddressLine { get; set; }

        public string Amenities { get; set; }

        // CSV code của infor_tag
        public string InforProperty { get; set; }

        // code hướng nhà dùng chung từ amenities_master(group_code='orientation')
        public string OrientationCode { get; set; }

        [Required]
        public string ListingType { get; set; }

        [Required]
        public string PropertyType { get; set; }

        [Required]
        public decimal Price { get; set; }

        [Required]
        public double AreaSqm { get; set; }

        [Required]
        public string Status { get; set; } = "draft";

        public bool IsVrAvailable { get; set; }
        public int? IsFeatured { get; set; }

        public string CoverImageUrl { get; set; }

        public string LangCode { get; set; } = "vi-VN";
        public string DisplayTitle { get; set; }

        public PropertyTranslationVm Vi { get; set; } = new PropertyTranslationVm { LangCode = "vi-VN" };
        public PropertyTranslationVm En { get; set; } = new PropertyTranslationVm { LangCode = "en-US" };
        public PropertyTranslationVm Zh { get; set; } = new PropertyTranslationVm { LangCode = "zh-CN" };

        public List<PropertyImageAdminVm> ExistingImages { get; set; } = new List<PropertyImageAdminVm>();
    }

    public class PropertyTranslationVm
    {
        public string LangCode { get; set; }

        [Required]
        [MaxLength(200)]
        public string Title { get; set; }

        public string DisplayTitle { get; set; }

        // mô tả sẽ để không bắt buộc
        public string Description { get; set; }

        [Required]
        [MaxLength(300)]
        public string AddressLine { get; set; }

        [MaxLength(50)]
        public string RoomType { get; set; }

        // giữ lại để tương thích logic cũ phía user
        [MaxLength(100)]
        public string Orientation { get; set; }

        [MaxLength(100)]
        public string MoveInStatus { get; set; }

        [MaxLength(100)]
        public string FloorInfo { get; set; }

        [MaxLength(100)]
        public string WaterInfo { get; set; }

        [MaxLength(100)]
        public string ElectricityInfo { get; set; }

        [MaxLength(100)]
        public string LeaseTerm { get; set; }

        [MaxLength(200)]
        public string ViewingNote { get; set; }

        public string Amenities { get; set; }
        public string PropertyType { get; set; }
        // giữ lại để tương thích logic cũ phía user
        public string InforProperty { get; set; }
    }

    public class PropertyImageAdminVm
    {
        public int ImageId { get; set; }
        public string ImageUrl { get; set; }
        public string ThumbUrl { get; set; }
        public string OriginalFileName { get; set; }
        public int SortOrder { get; set; }
        public bool IsCover { get; set; }
        public bool IsActive { get; set; }
    }
}