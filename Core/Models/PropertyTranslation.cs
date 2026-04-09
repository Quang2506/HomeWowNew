using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Models
{
    [Table("property_translations", Schema = "public")]
    public class PropertyTranslation
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Column("property_id")]
        public int PropertyId { get; set; }

        [Column("lang_code")]
        public string LangCode { get; set; }

        [Column("title")]
        public string Title { get; set; }

        //[Column("display_title")]
        //public string DisplayTitle { get; set; }

        [Column("description")]
        public string Description { get; set; }

        [Column("address_line")]
        public string AddressLine { get; set; }

        [Column("property_type")]
        public string PropertyType { get; set; }

        [Column("orientation")]
        public string Orientation { get; set; }

        [Column("move_in_status")]
        public string MoveInStatus { get; set; }

        [Column("floor_info")]
        public string FloorInfo { get; set; }

        [Column("water_info")]
        public string WaterInfo { get; set; }

        [Column("electricity_info")]
        public string ElectricityInfo { get; set; }

        [Column("lease_term")]
        public string LeaseTerm { get; set; }

        [Column("viewing_note")]
        public string ViewingNote { get; set; }

        [Column("amenities")]
        public string Amenities { get; set; }

        [ForeignKey("PropertyId")]
        public virtual Property Property { get; set; }

        [Column("infor_property")]
        public string InforProperty { get; set; }
    }
}
