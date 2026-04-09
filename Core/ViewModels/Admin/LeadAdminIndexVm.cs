using System;
using System.Collections.Generic;

namespace Core.ViewModels.Admin
{
    public class LeadAdminListItemVm
    {
        public long LeadId { get; set; }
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

    public class LeadAdminIndexVm
    {
        public string Status { get; set; }
        public string Keyword { get; set; }
        public DateTime? DateFrom { get; set; }
        public DateTime? DateTo { get; set; }

        public IList<LeadAdminListItemVm> Items { get; set; } = new List<LeadAdminListItemVm>();
    }
}