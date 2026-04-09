using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Models
{
    [Table("amenities_master", Schema = "public")]
    public class AmenityMaster
    {
        [Key]
        [Column("amenity_id")]
        public int AmenityId { get; set; }

        [Required]
        [MaxLength(50)]
        [Column("code")]
        public string Code { get; set; }

        [Required]
        [MaxLength(200)]
        [Column("name_vi")]
        public string NameVi { get; set; }

        [MaxLength(200)]
        [Column("name_en")]
        public string NameEn { get; set; }

        [MaxLength(200)]
        [Column("name_zh")]
        public string NameZh { get; set; }

        [Column("icon_url")]
        public string IconUrl { get; set; }

        [Column("is_active")]
        public bool IsActive { get; set; }

        [Column("display_order")]
        public int DisplayOrder { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }
    }
}