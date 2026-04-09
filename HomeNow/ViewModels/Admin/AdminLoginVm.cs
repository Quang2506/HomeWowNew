using System.ComponentModel.DataAnnotations;

namespace HomeNow.ViewModels.Admin
{
    public class AdminLoginVm
    {
        [Required]
        public string EmailOrPhone { get; set; }

        [Required]
        public string Password { get; set; }

        public string ReturnUrl { get; set; }
    }
}