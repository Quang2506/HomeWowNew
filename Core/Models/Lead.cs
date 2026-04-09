using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Models
{
    [Table("leads", Schema = "public")]
    public class Lead
    {
        [Column("lead_id")]
        public long LeadId { get; set; }

        [Column("property_id")]
        public int? PropertyId { get; set; }

        [Column("user_id")]
        public int? UserId { get; set; }

        [Column("lead_type")]
        public string LeadType { get; set; }   // 'landlord_request' | 'tenant_booking'

        [Column("guest_name")]
        public string GuestName { get; set; }

        [Column("guest_phone")]
        public string GuestPhone { get; set; }

        [Column("property_address")]
        public string PropertyAddress { get; set; }

        [Column("customer_notes")]
        public string CustomerNotes { get; set; }

        [Column("preferred_date")]
        public DateTime? PreferredDate { get; set; }

        [Column("status")]
        public string Status { get; set; }     // new/contacted/converted/closed

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }
    }
}
