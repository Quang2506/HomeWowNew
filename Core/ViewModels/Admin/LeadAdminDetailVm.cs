using System;

namespace Core.ViewModels.Admin
{
    public class LeadAdminDetailVm
    {
        public long LeadId { get; set; }
        public string LeadType { get; set; }
        public string GuestName { get; set; }
        public string GuestPhone { get; set; }
        public string PropertyAddress { get; set; }
        public string CustomerNotes { get; set; }
        public DateTime? PreferredDate { get; set; }
        public string Status { get; set; }
        public DateTime CreatedAt { get; set; }

        public int? UserId { get; set; }
        public string UserDisplayName { get; set; }

        public int? PropertyId { get; set; }
        public string PropertyDisplayName { get; set; }
    }
}