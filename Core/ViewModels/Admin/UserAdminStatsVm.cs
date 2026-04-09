namespace Core.ViewModels.Admin
{
    public class UserAdminStatsVm
    {
        public int TotalUsers { get; set; }
        public int AdminUsers { get; set; }
        public int ActiveUsers { get; set; }
        public int VerifiedUsers { get; set; }
    }
}