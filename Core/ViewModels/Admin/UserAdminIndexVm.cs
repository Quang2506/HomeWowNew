using System.Collections.Generic;

namespace Core.ViewModels.Admin
{
    public class UserAdminIndexVm
    {
        public List<UserAdminListItemVm> Items { get; set; }
        public UserAdminStatsVm Stats { get; set; }

        public string Q { get; set; }
        public string Status { get; set; }
        public string Role { get; set; }

        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalRows { get; set; }
        public int TotalPages { get; set; }
    }
}