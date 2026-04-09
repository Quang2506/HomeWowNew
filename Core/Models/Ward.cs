using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Models
{
    [Table("wards")]
    public class Ward
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Column("province_id")]
        public int? ProvinceId { get; set; }

        [Column("cityid")]
        public int? Cityid { get; set; }

        [Column("name")]
        public string Name { get; set; }

        [Column("slug")]
        public string Slug { get; set; }

        [Column("type")]
        public string Type { get; set; }

        [Column("name_with_type")]
        public string NameWithType { get; set; }

        [Column("path")]
        public string Path { get; set; }

        [Column("path_with_type_vi")]
        public string PathWithTypeVi { get; set; }

        [Column("path_with_type_en")]
        public string PathWithTypeEn { get; set; }

        [Column("path_with_type_zh")]
        public string PathWithTypeZh { get; set; }
    }
}