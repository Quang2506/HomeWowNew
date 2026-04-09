using System.Collections.Generic;

namespace Core.ViewModels.Admin
{
    public class UserPropertyListVm
    {
        public int OwnerId { get; set; }
        public string OwnerName { get; set; }
        public string OwnerEmail { get; set; }
        public string OwnerPhone { get; set; }
        public string OwnerRole { get; set; }
        public string OwnerStatus { get; set; }

        public bool IsLandlord { get; set; }
        public int PropertyQty { get; set; }

        public List<UserOwnedPropertyItemVm> Items { get; set; }
    }
}