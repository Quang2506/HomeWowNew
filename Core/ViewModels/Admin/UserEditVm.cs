using System;
using System.ComponentModel.DataAnnotations;

namespace Core.ViewModels.Admin
{
    public class UserEditVm
    {
        public int? Id { get; set; }

        [Display(Name = "Email")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng.")]
        [StringLength(200)]
        public string Email { get; set; }

        [Display(Name = "Số điện thoại")]
        [StringLength(20)]
        public string PhoneNumber { get; set; }

        [Display(Name = "Google ID")]
        [StringLength(200)]
        public string GoogleId { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên hiển thị.")]
        [Display(Name = "Tên hiển thị")]
        [StringLength(100)]
        public string DisplayName { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn trạng thái.")]
        [Display(Name = "Trạng thái")]
        [StringLength(20)]
        public string Status { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn quyền.")]
        [Display(Name = "Vai trò")]
        [StringLength(20)]
        public string Role { get; set; }

        [Display(Name = "Đã xác thực email")]
        public bool EmailVerified { get; set; }

        public DateTime? CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
        public DateTime? EmailVerifiedAt { get; set; }
        public bool HasPassword { get; set; }
    }
}