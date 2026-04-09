using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Models
{
    [Table("property_images", Schema = "public")]
    public class PropertyImage
    {
        [Key]
        [Column("image_id")]
        public int ImageId { get; set; }

        [Column("property_id")]
        [ForeignKey("Property")]
        public int PropertyId { get; set; }

        [Column("image_url")]
        public string ImageUrl { get; set; }

        [Column("thumb_url")]
        public string ThumbUrl { get; set; }

        [Column("original_file_name")]
        public string OriginalFileName { get; set; }

        [Column("sort_order")]
        public int SortOrder { get; set; }

        [Column("is_cover")]
        public bool IsCover { get; set; }

        [Column("is_active")]
        public bool IsActive { get; set; }

        [Column("created_at")]
        public DateTime? CreatedAt { get; set; }

        [Column("created_uid")]
        public string CreatedUid { get; set; }

        public virtual Property Property { get; set; }
    }
}
