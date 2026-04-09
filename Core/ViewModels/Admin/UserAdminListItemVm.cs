using System;

namespace Core.ViewModels.Admin
{
    public class UserAdminListItemVm
    {
        public int Id { get; set; }
        public string Email { get; set; }
        public string PhoneNumber { get; set; }
        public string DisplayName { get; set; }
        public string GoogleId { get; set; }
        public string Status { get; set; }
        public string Role { get; set; }
        public bool EmailVerified { get; set; }
        public DateTime CreatedAt { get; set; }

        public bool IsLandlord { get; set; }
        public int PropertyQty { get; set; }
    }
}